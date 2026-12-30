using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DamageType = global::Refactor.Combat.DamageType;
using EntityBrain = global::Refactor.Task.EntityBrain;
using ExecutionContext = global::Refactor.Combat.ExecutionContext;
using TargetType = global::Refactor.Combat.TargetType;
using UseSkill = global::Refactor.Task.UseSkill;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DamageType = Il2CppRefactor.Combat.DamageType;
using EntityBrain = Il2CppRefactor.Task.EntityBrain;
using ExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using TargetType = Il2CppRefactor.Combat.TargetType;
using UseSkill = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

// The beginning of an area skill that can hit the own side, at the end of the walk to its target (UseSkill.OnStart, the one place every
// skill begins at). The game keeps the target's cell from the choice, but the unit may come to stand elsewhere than planned, and an area
// behind the target then lies on other cells. So the area is looked at again from where the unit stands: a skill the group AI chose or
// found free (GroupAiLedArea) does not begin while a comrade is in it and rests for the next free one. Every other one begins, the player's
// click above all, and its area is announced for the comrades. What has begun runs through.
internal static class GroupAiAreaStart
{
    private static readonly Dictionary<string, string> chosen = new(StringComparer.Ordinal);

    internal static void Reset() => chosen.Clear();

    internal static void Chosen(string guid, string skill) => chosen[guid] = skill;

    // A later choice of something else, or of the same skill from a place of the player's, is not asked again.
    internal static void Keep(string guid, string skill)
    {
        if (chosen.TryGetValue(guid, out var last) && last != skill) chosen.Remove(guid);
    }

    internal static void Forget(string guid) => chosen.Remove(guid);

    private readonly struct Area
    {
        internal readonly Vector2Int From;
        internal readonly Vector2Int At;
        internal readonly List<Vector2Int> Cells;
        internal readonly List<UnitEntity> Inside;

        internal Area(Vector2Int from, Vector2Int at, List<Vector2Int> cells, List<UnitEntity> inside)
        {
            From = from;
            At = at;
            Cells = cells;
            Inside = inside;
        }
    }

    // True when the skill does not begin: the unit chooses again, and this one rests.
    internal static bool HoldsStart(UseSkill use)
    {
        if (chosen.Count == 0) return false;
        var brain = use?.EntityBrain?.Value;
        var owner = brain?.Owner?.TryCast<UnitEntity>();
        if (owner == null) return false;
        var guid = owner.Guid.ToString();
        if (!chosen.TryGetValue(guid, out var key)) return false;
        var context = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetCombatBehaviour();
        var skill = context?.Publisher?.TryCast<ActiveSkill_Base>();
        if (skill?.Key != key) return false;
        chosen.Remove(guid);
        var side = GroupAiZones.SideOf(owner);
        if (!GroupAiZoneRules.AsksAtStart(side != null, side == GroupAiZones.Players, GroupAiSettings.Enabled, brain.HasInputTask())) return false;
        var inMap = brain.Read?.InMap;
        if (Look(owner, side, skill, context, inMap) is not { Inside.Count: > 0 } area) return false;
        // The game's end of the step reads both.
        use._context = context;
        use._inMapData = inMap;
        GroupAiZones.Clear(guid, key);
        if (side == GroupAiZones.Players) GroupAiPolicy.RestAtStart(guid, key);
        else GroupAiBandits.RestAtStart(guid, key);
        if (GroupAiLedArea.Leads(owner)) GroupAiLedArea.Note(owner, key, "start", area.Inside);
        Log(guid, side, key, area, "blocked");
        return true;
    }

    // A skill that has begun: its area as it lies now, for the comrades inside, on their way into it and about to set out.
    internal static void Announce(UseSkill use)
    {
        var context = use?._context;
        var skill = context?.Publisher?.TryCast<ActiveSkill_Base>();
        var data = skill == null ? null : DataSheetManager.Instance?.GetSkillData(skill.Key);
        if (data == null || data.DamageType == DamageType.None || !GroupAiRules.CanHitAllies((int)data.AffectTarget)) return;
        var brain = use.EntityBrain?.Value;
        var owner = brain?.Owner?.TryCast<UnitEntity>();
        if (owner == null || !brain.HasActiveExecution()) return;
        var side = GroupAiZoneRules.AnnouncesFor(owner.Faction == FactionType.Player, GroupAiSettings.Enabled, owner.Faction == FactionType.Enemy && CoreUnitRules.IsCoreUnit(owner.Key));
        var inMap = use._inMapData;
        if (side == null || Look(owner, side, skill, context, inMap) is not { Cells: not null } area) return;
        var guid = owner.Guid.ToString();
        GroupAiZones.Mark(side, guid, skill.Key, GroupAiRules.FlagText((int)data.AffectTarget), area.Cells, GameClock.Now + GroupAiRules.HoldSeconds);
        foreach (var ally in area.Inside)
        {
            if (side == GroupAiZones.Players) GroupAiPolicy.StepsOut(ally, inMap, guid, skill.Key);
            else GroupAiBandits.StepsOut(ally, inMap);
        }
        GroupAiZones.TurnAway(inMap, side);
        Log(guid, side, skill.Key, area, "begun");
    }

    // The skill's area from where the unit stands to the cell the game aims at, and the comrades it would hit; a member the player steers
    // counts as inside when it is about to walk in.
    private static Area? Look(UnitEntity owner, string side, ActiveSkill_Base skill, ExecutionContext context, IInMapDataSupplier inMap)
    {
        var data = DataSheetManager.Instance?.GetSkillData(skill.Key);
        if (data == null || inMap == null) return null;
        var from = inMap.GetLogicalPosition(owner.Guid);
        var at = data.TargetType == TargetType.SelfTarget ? from
            : context.TargetGrid is { } grid ? grid.Position
            : context.TargetEntity is { } target ? inMap.GetLogicalPosition(target.Guid) : from;
        var cells = GroupAiZones.AreaCells(data, from, at);
        var hit = new HashSet<string>(StringComparer.Ordinal);
        var targets = skill.GetAffectTargets(inMap, owner.Cast<IEntity>(), at);
        for (var i = 0; targets != null && i < targets.Count; i++)
            if (targets[i] != null) hit.Add(targets[i].Guid.ToString());
        var inside = new List<UnitEntity>();
        foreach (var ally in Comrades(owner, side, from, inMap))
            if (hit.Contains(ally.Guid.ToString()) || (cells != null && side == GroupAiZones.Players && GroupAiPlayerHand.Steers(ally)
                && GroupAiPlayerHand.CellsSoon(ally, inMap).Exists(cell => cells.Contains(new Vector2Int(cell.X, cell.Y))))) inside.Add(ally);
        return new Area(from, at, cells, inside);
    }

    private static List<UnitEntity> Comrades(UnitEntity owner, string side, Vector2Int from, IInMapDataSupplier inMap)
    {
        var found = new List<UnitEntity>();
        var units = side == GroupAiZones.Players ? inMap.GetAllPlayerUnits() : inMap.GetAliveUnitsOnMap();
        for (var i = 0; units != null && i < units.Count; i++)
        {
            var unit = units[i];
            if (unit == null || unit.IsDead || unit.Guid == owner.Guid || GroupAiExcluded.Has(unit.Guid.ToString())) continue;
            if (side == GroupAiZones.Bandits && (!CoreUnitRules.IsCoreUnit(unit.Key)
                || !GroupAiRules.IsGroupAlly(GroupAiSituation.Distance(from, inMap.GetLogicalPosition(unit.Guid))))) continue;
            found.Add(unit);
        }
        return found;
    }

    private static void Log(string guid, string side, string skill, Area area, string result)
        => GroupAiPolicy.Log(GroupAiZoneRules.AreaStartLine(guid, skill, (area.From.x, area.From.y), (area.At.x, area.At.y), area.Inside.Count, result, side,
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}

// After every other prefix of this method, and after the game's own beginning.
[HarmonyLib.HarmonyPatch(typeof(UseSkill), nameof(UseSkill.OnStart))]
internal static class GroupAiAreaStartPatch
{
    private static int failures;

    [HarmonyLib.HarmonyPriority(HarmonyLib.Priority.Last)]
    private static bool Prefix(UseSkill __instance, bool __runOriginal)
    {
        if (!__runOriginal) return true;
        try { return !GroupAiAreaStart.HoldsStart(__instance); }
        catch (Exception ex)
        {
            Warn(ex);
            return true;
        }
    }

    private static void Postfix(UseSkill __instance, bool __runOriginal)
    {
        if (!__runOriginal) return;
        try { GroupAiAreaStart.Announce(__instance); }
        catch (Exception ex) { Warn(ex); }
        try { GroupAiRoleMoves.OnSkillStart(__instance); }
        catch (Exception ex) { Warn(ex); }
    }

    private static void Warn(Exception ex)
    {
        if (++failures <= 3) DelversHost.Warning("CORE_AI_AREA_START_FAILED: " + ex.Message);
    }
}
