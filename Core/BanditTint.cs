using HarmonyLib;
using UnityEngine;
#if BEPINEX
using UnitEntityHUD = global::Refactor.View.UnitEntityHUD;
using VFXView = global::Refactor.FX.VFXView;
#else
using UnitEntityHUD = Il2CppRefactor.View.UnitEntityHUD;
using VFXView = Il2CppRefactor.FX.VFXView;
#endif

namespace DungeonSettlersDelvers.Core;

// - Buildings: every ScanSeconds the map's summoned buildings whose summoner is a bandit, dead or alive (IsBanditBuilding): the
//   plants, the glacier's five parts and whatever else one summons. Their sprites are tracked until their object is gone, so a
//   building that falls apart stays orange to the end. A glacier shows its colours soon after it lands, so from its warning on
//   the buildings are looked at every frame (Expect).
internal static partial class BanditTint
{
    private static readonly Dictionary<string, Il2CppSystem.Guid> buildings = new(StringComparer.Ordinal);
    private static float expectedFrom = float.NegativeInfinity;
    private static readonly Dictionary<string, Il2CppSystem.Guid> summons = new(StringComparer.Ordinal);
    private static readonly HashSet<string> noted = new(StringComparer.Ordinal);
    private const int NotedCap = 256;

    internal static void NoteSummon(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (noted.Count >= NotedCap) noted.Clear();
        noted.Add(id);
    }

    private static int skillLines;

    internal static bool IsBanditSummon(string id) => id != null && summons.ContainsKey(id);

    internal static bool IsBanditBuildingSeen(string id) => id != null && buildings.ContainsKey(id);
    private static readonly List<(Il2CppSystem.Guid Guid, string Target, float At)> hits = new();
    private static readonly Dictionary<string, int> pending = new(StringComparer.Ordinal);
    private static VFXView view;
    private static double? hue = BanditTintRules.DefaultHue;
    private static double plant;
    private static int lines;
    private static int summonLines;

    internal static void Reset()
    {
        RestoreAll("reset");
        buildings.Clear();
        expectedFrom = float.NegativeInfinity;
        summons.Clear();
        noted.Clear();
        skipped.Clear();
        buildingTops.Clear();
        ownerLines = 0;
        sourceLines = 0;
        BanditTintSource.Reset();
        BanditTintSkill.Reset();
        BanditTintSign.Reset();
        skillLines = 0;
        hits.Clear();
        pending.Clear();
        view = null;
        hue = BanditTintRules.Hue(CoreSettings.Number(BanditTintRules.HueKey));
        plant = BanditTintRules.Plant(CoreSettings.Number(BanditTintRules.PlantKey));
        lines = 0;
        summonLines = 0;
        DropCopies();
        BanditBar.Reset();
        BanditTintProbe.Reset();
        BanditBossBarProbe.Reset();
        BanditBossBar.Reset();
    }

    internal static void SeeView(VFXView seen)
    {
        if (seen != null && (view == null || view.Pointer != seen.Pointer)) view = seen;
    }

    internal static void NoteHit(UnitEntity target)
    {
        if (hue == null || target == null) return;
        var now = Time.unscaledTime;
        hits.RemoveAll(h => now - h.At > BanditTintRules.HitSeconds);
        if (hits.Count < 64) hits.Add((target.Guid, target.Guid.ToString(), now));
    }

    internal static void OnVfx(VFXView seen, Il2CppSystem.Guid fx, int id, Vector2 position)
    {
        SeeView(seen);
        if (hue == null) return;
        var key = fx.ToString();
        var skill = BanditTintSkill.Take(key);
        var caster = BanditTintSign.OnDrawn(key, id, (seen?._vfxContainer?.GetStack(fx) ?? 0) > 1, out var sign);
        if (!sign) caster = skill;
        else if (caster == null) return;
        if (caster != null)
        {
            var skillTop = seen?._vfxContainer?.GetVFX(fx)?.transform;
            var skillCount = skillTop == null ? 0 : Track(skillTop, caster, key, TintKind.Skill);
            if (skillLines++ < BanditTintRules.SkillLogCap) DelversHost.Info(BanditTintRules.Line(sign ? "sign" : "skill", caster, skillCount, tracked.Count, key));
            return;
        }
        if (!BanditTintRules.Watches(id)) return;
        if (BanditTintRules.IsBuildingVfx(id))
        {
            var building = BanditTintSource.Take(key);
            var bandit = building != null && IsBanditBuildingId(building);
            if (sourceLines++ < BanditTintRules.OwnerLogCap) DelversHost.Info(BanditTintRules.SourceLine(id, key, building, bandit));
            if (!bandit) return;
            var top = seen?._vfxContainer?.GetVFX(fx)?.transform;
            var count = top == null ? 0 : Track(top, building, key);
            if (count > 0 && lines++ < BanditTintRules.LogCap)
                DelversHost.Info(BanditTintRules.Line(id == BanditTintRules.AreaVfx ? "area" : "spray", building, count, tracked.Count, key));
            return;
        }
        if (pending.Count >= BanditTintRules.PendingCap) pending.Clear();
        pending[key] = id;
    }

    // The game binds an effect to its owner (VFXView.SetVFXOwner, the effect hangs under the owner's object): the seed's area
    // (122) and the sprayer's spray (128) to their building, the sprayer's hit (129) to the unit it hit. Orange only for a
    // bandit building that Core confirmed by its summoner, or for the very unit a Core sprayer hit within HitSeconds.
    internal static void OnOwner(VFXView seen, Il2CppSystem.Guid fx, IEntity owner)
    {
        if (hue == null || owner == null || pending.Count == 0) return;
        var key = fx.ToString();
        if (!pending.TryGetValue(key, out var id)) return;
        pending.Remove(key);
        var ownerId = owner.Guid.ToString();
        var now = Time.unscaledTime;
        var hit = false;
        if (id == BanditTintRules.HitVfx)
            foreach (var h in hits)
                if (h.Target == ownerId && BanditTintRules.HitRecent(now - h.At)) { hit = true; break; }
        var top = (seen ?? view)?._vfxContainer?.GetVFX(fx)?.transform;
        var byOwner = IsBanditBuilding(owner);
        var under = top != null && BanditTintRules.IsBuildingVfx(id) ? UnderBanditBuilding(top) : null;
        var at = BanditTintRules.OwnerKind(id, byOwner || under != null, hit);
        if (id != BanditTintRules.HitVfx && ownerLines++ < BanditTintRules.OwnerLogCap)
            DelversHost.Info(BanditTintRules.OwnerLine(id, ownerId, SafeKey(owner), byOwner, under, top?.parent?.name, at));
        if (at == null || top == null) return;
        var count = Track(top, ownerId, key);
        if (count > 0 && lines++ < BanditTintRules.LogCap) DelversHost.Info(BanditTintRules.Line(at, ownerId, count, tracked.Count, key));
    }

    private static int ownerLines;
    private static readonly Dictionary<string, Transform> buildingTops = new(StringComparer.Ordinal);

    private static string UnderBanditBuilding(Transform t)
    {
        for (var at = t; at != null; at = at.parent)
            foreach (var pair in buildingTops)
                if (pair.Value != null && pair.Value.Pointer == at.Pointer) return pair.Key;
        return null;
    }

    private static string SafeKey(IEntity entity)
    {
        try { return entity?.Key; }
        catch (Exception) { return "?"; }
    }

    private static int sourceLines;

    private static bool IsBanditBuildingId(string id)
    {
        if (buildings.ContainsKey(id)) return true;
        var list = CoreGame.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; list != null && i < list.Count; i++)
        {
            var building = list[i];
            if (building != null && building.Cast<IEntity>().Guid.ToString() == id) return IsBanditBuilding(building.Cast<IEntity>());
        }
        return false;
    }

    // A building a bandit summoned, whatever its key; a dead bandit's too.
    private static bool IsBanditBuilding(IEntity entity)
        => buildings.ContainsKey(entity.Guid.ToString()) || (entity.TryCast<BuildingEntity>() != null && DelversSummons.IsCoreOwned(entity));

    // A bandit's glacier is about to land: its buildings are looked for every frame for a while.
    internal static void Expect(int vfx)
    {
        if (vfx == GameVfxIds.GlacierDropArea) expectedFrom = GameClock.Now;
    }

    internal static void OnStop(VFXView seen, Il2CppSystem.Guid fx)
    {
        var key = fx.ToString();
        pending.Remove(key);
        if (BanditTintSign.Stays(key, () => (seen ?? view)?._vfxContainer?.GetStack(fx) ?? 0)) return;
        GiveBack(key);
    }

    internal static void GiveBack(string key)
    {
        if (tracked.Count == 0) return;
        var gone = 0;
        foreach (var pair in new List<KeyValuePair<IntPtr, Tracked>>(tracked))
        {
            if (pair.Value.Fx != key) continue;
            Restore(pair.Value);
            tracked.Remove(pair.Key);
            gone++;
        }
        if (gone > 0 && lines++ < BanditTintRules.LogCap) DelversHost.Info(BanditTintRules.Line("restore", key, gone, tracked.Count));
    }

    private static void Scan()
    {
        if (CoreProbes.Tint) ProbeHuds(CoreGame.InMap);
        BanditBossBarProbe.Run();
        ScanBuildings();
        ScanSummons();
    }

    // The map's bandit buildings: new ones are tracked, gone ones let go.
    private static void ScanBuildings()
    {
        var inMap = CoreGame.InMap;
        var list = inMap?.GetCombatableBuildingsOnMap();
        var alive = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; list != null && i < list.Count; i++)
        {
            var building = list[i];
            if (building == null || building.IsDead) continue;
            var entity = building.Cast<IEntity>();
            var id = entity.Guid.ToString();
            if (buildings.ContainsKey(id))
            {
                alive.Add(id);
                continue;
            }
            if (CoreProbes.Tint && BanditTintRules.IsPlant(building.Key))
            {
                var probeTop = ObjectOf(entity.Guid);
                if (probeTop != null) BanditTintProbe.Building(id, probeTop, probeTop.Find("Sprite")?.GetComponent<SpriteRenderer>());
            }
            if (!DelversSummons.IsCoreOwned(entity)) continue;
            var top = ObjectOf(entity.Guid);
            if (top == null) continue;
            alive.Add(id);
            buildings[id] = entity.Guid;
            buildingTops[id] = top;
            var isPlant = BanditTintRules.IsPlant(building.Key);
            var count = hue == null ? 0 : Track(top, id, null, isPlant ? TintKind.Building : BanditTintRules.IsGlacier(building.Key) ? TintKind.Glacier : TintKind.Skill);
            if (lines++ < BanditTintRules.LogCap) DelversHost.Info(BanditTintRules.Line("building:" + building.Key, id, count, tracked.Count));
            if (isPlant) BanditBar.OnTracked(id, entity, top);
        }
        foreach (var id in new List<string>(buildings.Keys))
        {
            if (alive.Contains(id) || ObjectOf(buildings[id]) != null) continue;
            buildings.Remove(id);
            buildingTops.Remove(id);
            BanditBar.OnGone(id);
            var gone = 0;
            foreach (var pair in new List<KeyValuePair<IntPtr, Tracked>>(tracked))
            {
                if (pair.Value.Owner != id || pair.Value.Fx != null) continue;
                Restore(pair.Value);
                tracked.Remove(pair.Key);
                gone++;
            }
            if (lines++ < BanditTintRules.LogCap) DelversHost.Info(BanditTintRules.Line("restore", id, gone, tracked.Count));
        }
    }

    // The bandits' summoned units: new living ones tracked under their pivot (the body), and kept while their object is there, so
    // the death on the same object (ApplyDeadAnimation: dead layer, its animation; a bubbleling's BloodType is None, no pooled FX)
    // stays orange too; once the object is gone their sprites go back (the game pools the objects; a reused one must not stay
    // orange for a player's bubbleling).
    private static void ScanSummons()
    {
        var alive = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit.IsDead) continue;
            var entity = unit.Cast<IEntity>();
            var id = unit.Guid.ToString();
            var known = noted.Contains(id);
            if (!known && DelversSummons.OwnerOf(entity).Length == 0) continue;
            if (summons.ContainsKey(id))
            {
                alive.Add(id);
                continue;
            }
            if (hue == null || !(known || DelversSummons.IsCoreOwned(entity)))
            {
                if (known) SkipLine(id, unit.Key, DelversSummons.OwnerOf(entity), hue == null ? "nohue" : "notcore");
                continue;
            }
            var pivot = PivotOf(unit.Guid);
            if (pivot == null)
            {
                SkipLine(id, unit.Key, DelversSummons.OwnerOf(entity), CoreGame.EntityObjectOf(view?._objectContainer, unit.Guid) == null ? "noobject" : "nopivot");
                continue;
            }
            alive.Add(id);
            summons[id] = unit.Guid;
            var count = Track(pivot, id, null, TintKind.Summon);
            if (summonLines++ < BanditTintRules.SummonLogCap) DelversHost.Info(BanditTintRules.Line("summon:" + unit.Key, id, count, tracked.Count));
        }
        foreach (var pair in summons)
            if (!alive.Contains(pair.Key) && PivotOf(pair.Value) is { } pivot && pivot.gameObject.activeInHierarchy) alive.Add(pair.Key);
        foreach (var id in new List<string>(summons.Keys))
        {
            if (alive.Contains(id)) continue;
            summons.Remove(id);
            var gone = 0;
            foreach (var pair in new List<KeyValuePair<IntPtr, Tracked>>(tracked))
            {
                if (pair.Value.Owner != id || pair.Value.Kind != TintKind.Summon) continue;
                Restore(pair.Value);
                tracked.Remove(pair.Key);
                gone++;
            }
            if (lines++ < BanditTintRules.LogCap) DelversHost.Info(BanditTintRules.Line("restore", id, gone, tracked.Count));
        }
    }

    private static readonly HashSet<string> skipped = new(StringComparer.Ordinal);

    private static void SkipLine(string id, string key, string owner, string why)
    {
        if (!CoreProbes.Tint || skipped.Count >= BanditTintRules.OwnerLogCap || !skipped.Add(id + why)) return;
        DelversHost.Info("CORE_SEED_TINT_SUMMON_SKIP id=" + id + " key=" + key + " owner=" + owner + " why=" + why);
    }

    private static Transform PivotOf(Il2CppSystem.Guid guid)
        => CoreGame.EntityObjectOf(view?._objectContainer, guid)?.Graphic?.TryCast<UnitGraphic>()?._pivotTransform;

    internal static Transform ObjectOf(Il2CppSystem.Guid guid) => CoreGame.EntityObjectOf(view?._objectContainer, guid)?.Transform;

    internal static IEntityObject EntityObjectOf(Il2CppSystem.Guid guid) => CoreGame.EntityObjectOf(view?._objectContainer, guid);

    private static void ProbeHuds(IInMapDataSupplier inMap)
    {
        var container = view?._objectContainer;
        var alive = inMap?.GetAliveUnitsOnMap();
        for (var i = 0; container != null && alive != null && i < alive.Count; i++)
        {
            var unit = alive[i];
            if (unit == null) continue;
            var hud = ObjectOf(unit.Guid)?.GetComponentInChildren<UnitEntityHUD>(true);
            if (hud == null) continue;
            BanditTintProbe.Hud(unit, hud);
            BanditHudFlowProbe.CheckStuck(hud);
            BanditHudFlowProbe.CheckActive(hud);
        }
    }
}

// The game binds an effect to its owner (VFXView.SetVFXOwner): the tint reads the owner.
[HarmonyPatch(typeof(VFXView), nameof(VFXView.SetVFXOwner))]
internal static class BanditTintOwnerPatch
{
    private static void Postfix(VFXView __instance, Il2CppSystem.Guid guid, IEntity owner)
    {
        try { BanditTint.OnOwner(__instance, guid, owner); }
        catch (Exception ex) { DelversHost.Warning("CORE_SEED_TINT_FAILED owner: " + ex.Message); }
    }
}

// The game stops an effect (VFXView.StopVFX): before it does, the tint gives the game's sprite back (OnStop).
[HarmonyPatch(typeof(VFXView), nameof(VFXView.StopVFX))]
internal static class BanditTintStopPatch
{
    private static void Prefix(VFXView __instance, Il2CppSystem.Guid guid)
    {
        try { BanditTint.OnStop(__instance, guid); }
        catch (Exception ex) { DelversHost.Warning("CORE_SEED_TINT_FAILED stop: " + ex.Message); }
    }
}
