using HarmonyLib;
#if BEPINEX
using CombatStateApplier = global::Refactor.Tick.DataApply.CombatStateApplier;
using CombatStateApplyData = global::Refactor.CombatStateApplyData;
#else
using CombatStateApplier = Il2CppRefactor.Tick.DataApply.CombatStateApplier;
using CombatStateApplyData = Il2CppRefactor.CombatStateApplyData;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class BanditGroupWake
{
    private static readonly List<(UnitEntity Trigger, string Cause)> queued = new();
    private static readonly HashSet<string> triggered = new(StringComparer.Ordinal);
    private static readonly List<(Guid Unit, MapType Map, float Due)> delayed = new();
    private static bool waking;
    private static int lines;

    internal static void Reset()
    {
        queued.Clear();
        triggered.Clear();
        delayed.Clear();
        lines = 0;
    }

    internal static bool Waking(UnitEntity unit)
    {
        if (unit == null || delayed.Count == 0 || !Guid.TryParse(unit.Guid.ToString(), out var guid)) return false;
        foreach (var entry in delayed) if (entry.Unit == guid) return true;
        return false;
    }

    internal static void WakeLater(UnitEntity unit, MapType map)
    {
        if (unit == null || !Guid.TryParse(unit.Guid.ToString(), out var guid)) return;
        delayed.Add((guid, map, GameClock.Now + GroupAiRules.WakeDelay(CoreRandom.Next01(CoreRandomRules.BanditWake, guid))));
    }

    // On the game tick: the delayed bandits whose time has come enter combat through the game's applier; one that died, fell or
    // is fighting already in the meantime is left as it is.
    internal static void FlushDelayed()
    {
        if (delayed.Count == 0) return;
        var now = GameClock.Now;
        waking = true;
        try
        {
            for (var i = delayed.Count - 1; i >= 0; i--)
            {
                var (guid, map, due) = delayed[i];
                if (!GroupAiRules.WakeDue(due, now)) continue;
                delayed.RemoveAt(i);
                var unit = CoreGame.FindUnit(map, guid);
                if (unit == null || unit.IsDead || GroupAiBandits.IsDowned(unit)) continue;
                var state = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() ?? CombatState.Unawared;
                if (state == CombatState.InCombat) continue;
                CoreGame.Apply(map, new CombatStateApplyData(unit.Cast<IEntity>(), CombatState.InCombat, false).Cast<IApplyData>());
            }
        }
        finally
        {
            waking = false;
        }
    }

    internal static void OnHit(UnitEntity target, UnitEntity attacker)
    {
        if (target == null || attacker == null || attacker.Faction == FactionType.Enemy || !CoreUnitRules.IsCoreUnit(target.Key)) return;
        Queue(target, "hit");
    }

    // After the game's applier: a Core bandit entering combat under a forced target (a player's taunt). A Core bandit leaving its
    // fight (the game's combat state tick builds a CombatStateApplyData for that too) ends what
    // Core noted for that fight (GroupAiBandits.FightOver), so its next fight starts fresh.
    internal static void After(CombatStateApplyData data)
    {
        if (data != null && data.State != CombatState.InCombat)
        {
            var left = data.Target?.TryCast<UnitEntity>();
            if (left != null && CoreUnitRules.IsCoreUnit(left.Key)) GroupAiBandits.FightOver(left.Guid.ToString());
            return;
        }
        if (waking || data == null) return;
        var trigger = data.Target?.TryCast<UnitEntity>();
        if (trigger == null || !CoreUnitRules.IsCoreUnit(trigger.Key)) return;
        if (CoreGame.Component<CombatInfoComponent>(trigger.Cast<IEntity>())?.GetForceAttackTarget() != null) Queue(trigger, "taunt");
    }

    internal static void Forget(string guid) => triggered.Remove(guid);

    private static void Queue(UnitEntity trigger, string cause)
    {
        if (!CoreSettings.GroupWake || trigger.IsDead || !triggered.Add(trigger.Guid.ToString())) return;
        queued.Add((trigger, cause));
    }

    internal static void Flush()
    {
        if (queued.Count == 0) return;
        var batch = new List<(UnitEntity Trigger, string Cause)>(queued);
        queued.Clear();
        foreach (var (trigger, cause) in batch)
        {
            try { Wake(trigger, cause); }
            catch (Exception ex) { ApocalypseHooks.Report("bandit-group-wake", ex); }
        }
    }

    private static void Wake(UnitEntity trigger, string cause)
    {
        if (trigger == null || trigger.IsDead || !CoreGame.TryMapOfUnit(trigger, out var map)) return;
        var inMap = CoreGame.InMapOf(map);
        var alive = inMap?.GetAliveUnitsOnMap();
        if (alive == null) return;
        var from = inMap.GetLogicalPosition(trigger.Guid);
        var candidates = new List<(string Guid, int Distance, bool Awake, bool Fallen)>();
        var units = new Dictionary<string, UnitEntity>(StringComparer.Ordinal);
        for (var i = 0; i < alive.Count; i++)
        {
            var unit = alive[i];
            if (unit == null || unit.IsDead || unit.Pointer == trigger.Pointer || !CoreUnitRules.IsCoreUnit(unit.Key)
                || unit.Faction != FactionType.Enemy || GroupAiExcluded.Has(unit.Guid.ToString())) continue;
            var at = inMap.GetLogicalPosition(unit.Guid);
            var state = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() ?? CombatState.Unawared;
            var guid = unit.Guid.ToString();
            units[guid] = unit;
            candidates.Add((guid, GroupAiRules.Distance(from.x, from.y, at.x, at.y), state == CombatState.InCombat, GroupAiBandits.IsDowned(unit)));
        }
        var woken = GroupAiRules.WakeGroup(candidates);
        if (woken.Count == 0) return;
        foreach (var guid in woken) WakeLater(units[guid], map);
        if (lines++ < GroupAiBandits.LogCap)
            DelversHost.Info(GroupAiRules.GroupWakeLine(trigger.Guid.ToString(), woken.Count, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0) + " cause=" + cause);
    }
}

[HarmonyPatch(typeof(CombatStateApplier), "Apply", new[] { typeof(CombatStateApplyData), typeof(Il2CppSystem.Collections.Generic.List<IApplyData>) })]
internal static class BanditGroupWakePatch
{
    private static void Postfix(CombatStateApplyData data)
    {
        if (!CoreUnits.Active) return;
        try
        {
            BanditGroupWake.After(data);
        }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("bandit-group-wake", ex);
        }
    }
}
