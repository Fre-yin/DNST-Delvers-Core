using HarmonyLib;
#if BEPINEX
using CombatPattern = global::Refactor.Combat.CombatPattern;
using DecideNonPlayerCombatBehaviour = global::Refactor.Task.DecideNonPlayerCombatBehaviour;
using Pattern_WaterSummoned = global::Refactor.Combat.PatternRelated.Pattern_WaterSummoned;
using TaskStatus = global::BehaviorDesigner.Runtime.Tasks.TaskStatus;
#else
using CombatPattern = Il2CppRefactor.Combat.CombatPattern;
using DecideNonPlayerCombatBehaviour = Il2CppRefactor.Task.DecideNonPlayerCombatBehaviour;
using Pattern_WaterSummoned = Il2CppRefactor.Combat.PatternRelated.Pattern_WaterSummoned;
using TaskStatus = Il2CppBehaviorDesigner.Runtime.Tasks.TaskStatus;
#endif

namespace DungeonSettlersDelvers.Core;

// The game remembers an enemy's combat target only after a melee attack (RefreshCombatTarget) and an order's for the player's side alone
// (SetSkillMoveTarget), so a bandit water mage, who strikes from afar, has none. Its target is therefore the one the group AI named last
// (Chosen), and like the party's it goes before the game's preference for a foe with AFFECTER_TidalMark.
internal static class SummonFollowTarget
{
    private static readonly Dictionary<string, string> last = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> forcedByCore = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Calls, int Followed, string Why)> seen = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (UnitEntity Summon, UnitEntity Owner)> watched = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, IEntity> chosen = new(StringComparer.Ordinal);
    private const int WatchCap = 64;
    private static int lines;
    private static int markLines;

    internal static void Reset()
    {
        last.Clear();
        forcedByCore.Clear();
        watched.Clear();
        chosen.Clear();
        seen.Clear();
        lines = 0;
        markLines = 0;
    }

    internal static string Seen(string summon)
        => seen.TryGetValue(summon, out var count) ? count.Calls + "/" + count.Followed + "/" + count.Why : "0/0/-";

    internal static void Choose(UnitEntity mage, IEntity target)
    {
        if (mage == null || !BanditSummonRules.IsMage(mage.Key) || !CoreUnitRules.IsCoreUnit(mage.Key)) return;
        if (target == null) chosen.Remove(mage.Guid.ToString());
        else if (Usable(mage.Cast<IEntity>(), target)) chosen[mage.Guid.ToString()] = target;
    }

    internal static void OnFightEnd(UnitEntity mage)
    {
        if (chosen.Remove(mage.Guid.ToString())) OnOwnerTarget(mage);
    }

    internal static void DropOwnerless()
    {
        List<string> gone = null;
        foreach (var pair in watched)
        {
            var (unit, owner) = pair.Value;
            if (owner == null || !owner.IsDead || !CoreUnitRules.IsCoreUnit(owner.Key)) continue;
            (gone ??= new List<string>()).Add(pair.Key);
            chosen.Remove(owner.Guid.ToString());
            if (unit == null || unit.IsDead || !forcedByCore.TryGetValue(pair.Key, out var mine)) continue;
            var info = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>());
            var forced = info?.GetForceAttackTarget()?.Guid.ToString();
            if (SummonFollowRules.Forced(forced, mine, null) == SummonFollowRules.ForcedStep.Clear) info.SetForceAttackTarget(null);
        }
        if (gone == null) return;
        foreach (var id in gone)
        {
            watched.Remove(id);
            forcedByCore.Remove(id);
        }
    }

    // Whether the game's chase order goes out (SummonFollowRules.SkipsMarkWalk). A skipped one never begins, so nothing is broken off:
    // the game would drop the summon's running strike for it (TaskSystem.NPCUnitOrder).
    internal static bool ChaseRuns(ChaseUnitRequested msg)
    {
        var unit = msg?.Owner?.TryCast<UnitEntity>();
        if (unit == null || msg.Target != null || !BanditSummonRules.IsSummon(unit.Key)) return true;
        var owner = DelversSummons.OwnerUnitOf(msg.Owner);
        if (owner == null || owner.IsDead) return true;
        var mage = BanditSummonRules.IsMage(owner.Key) && CoreUnitRules.IsCoreUnit(owner.Key);
        if (!mage) return true;
        var target = TargetOf(owner, true, out _);
        var fights = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;
        if (!SummonFollowRules.SkipsMarkWalk(mage, fights, target != null && Usable(msg.Owner, target), msg.Target != null)) return true;
        if (markLines++ < SummonFollowRules.LogCap)
            DelversHost.Info(SummonFollowRules.MarkWalkLine(unit.Guid.ToString(), owner.Guid.ToString(), target.Guid.ToString(), msg.Position.x, msg.Position.y));
        return false;
    }

    private static void Note(UnitEntity unit, bool followed, string why)
    {
        if (!SummonProbe.On) return;
        var id = unit.Guid.ToString();
        if (!seen.ContainsKey(id) && seen.Count >= 256) return;
        seen.TryGetValue(id, out var count);
        seen[id] = (count.Calls + 1, count.Followed + (followed ? 1 : 0), followed ? count.Why : why);
    }

    internal static void Decide(Pattern_WaterSummoned pattern, UnitEntity unit, ref CombatPattern.CombatBehaviour result)
    {
        if (pattern == null || unit == null || unit.IsDead) return;
        var summon = unit.Cast<IEntity>();
        var owner = DelversSummons.OwnerUnitOf(summon);
        if (owner == null || owner.IsDead) return;
        var id = unit.Guid.ToString();
        if (watched.ContainsKey(id) || watched.Count < WatchCap) watched[id] = (unit, owner);
        var why = Follow(unit, owner, out var target);
        if (why != "-")
        {
            Note(unit, false, why);
            return;
        }
        Note(unit, true, "-");
        result = pattern.BasicAttackTo(EntityTargetSelector.SpecificTarget(target).Cast<ICombatTargetSelector>());
    }

    internal static void OnOwnerTarget(UnitEntity decider)
    {
        if (watched.Count == 0 || decider == null) return;
        DropOwnerless();
        var deciderId = decider.Guid.ToString();
        List<string> gone = null;
        foreach (var pair in watched)
        {
            var (unit, owner) = pair.Value;
            if (unit == null || unit.IsDead || owner == null || owner.IsDead)
            {
                (gone ??= new List<string>()).Add(pair.Key);
                continue;
            }
            if (owner.Guid.ToString() == deciderId) Follow(unit, owner, out _);
        }
        if (gone != null)
            foreach (var id in gone)
            {
                watched.Remove(id);
                forcedByCore.Remove(id);
            }
    }

    private static string Follow(UnitEntity unit, UnitEntity owner, out IEntity target)
    {
        var summon = unit.Cast<IEntity>();
        var core = CoreUnitRules.IsCoreUnit(owner.Key);
        var party = owner.Faction == FactionType.Player;
        var option = CoreSettings.SummonsFollowTarget;
        var id = unit.Guid.ToString();
        var from = "-";
        target = core || (party && option) ? TargetOf(owner, core, out from) : null;
        var follows = SummonFollowRules.Follows(core, party, option, target != null && Usable(summon, target));
        var info = CoreGame.Component<CombatInfoComponent>(summon);
        if (info == null) return "unusable";
        var forced = info.GetForceAttackTarget()?.Guid.ToString();
        forcedByCore.TryGetValue(id, out var mine);
        var to = follows ? target.Guid.ToString() : null;
        switch (SummonFollowRules.Forced(forced, mine, to))
        {
            case SummonFollowRules.ForcedStep.Order:
                return "order";
            case SummonFollowRules.ForcedStep.Set:
                info.SetForceAttackTarget(target);
                forcedByCore[id] = to;
                break;
            case SummonFollowRules.ForcedStep.Clear:
                info.SetForceAttackTarget(null);
                forcedByCore.Remove(id);
                break;
        }
        if (!follows) return !core && !(party && option) ? "option" : target == null ? "no-target" : "unusable";
        if (!last.TryGetValue(id, out var before) || before != to)
        {
            last[id] = to;
            if (lines++ < SummonFollowRules.LogCap) DelversHost.Info(SummonFollowRules.Line(id, owner.Guid.ToString(), to, core, from));
        }
        return "-";
    }

    private static IEntity TargetOf(UnitEntity owner, bool core, out string from)
    {
        var info = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>());
        var forced = info?.GetForceAttackTarget();
        var named = core && forced == null ? Chosen(owner, info) : null;
        from = SummonFollowRules.From(forced != null, named != null);
        return forced ?? named ?? info?.GetCombatTarget();
    }

    private static IEntity Chosen(UnitEntity owner, CombatInfoComponent info)
    {
        var id = owner.Guid.ToString();
        if (!chosen.TryGetValue(id, out var target)) return null;
        var state = CoreGame.Component<CombatInfoComponent>(target)?.GetCombatState();
        if (SummonFollowRules.Keeps(info?.GetCombatState() == CombatState.InCombat, Usable(owner.Cast<IEntity>(), target), state != CombatState.Unawared)) return target;
        chosen.Remove(id);
        return null;
    }

    // Alive and hostile to the summon by the game's relation (faction and sub faction).
    private static bool Usable(IEntity summon, IEntity target)
    {
        var unit = target.TryCast<UnitEntity>();
        var building = unit == null ? target.TryCast<BuildingEntity>() : null;
        var alive = unit != null ? !unit.IsDead : building != null && !building.IsDead;
        return alive && FactionRelationInfo.GetRelation(summon, target) == RelationType.Hostile;
    }
}

// A unit's own combat decision (a bandit's: the game's NPC decision): its summons follow its target at once (SummonFollowTarget).
[HarmonyPatch(typeof(DecideNonPlayerCombatBehaviour), "OnUpdate")]
internal static class SummonFollowOwnerPatch
{
    // A summon Core holds decides nothing (SummonControl).
    private static bool Prefix(DecideNonPlayerCombatBehaviour __instance, ref TaskStatus __result) => SummonControl.DecisionRuns(__instance, ref __result);

    private static void Postfix(DecideNonPlayerCombatBehaviour __instance)
    {
        try { SummonFollowTarget.OnOwnerTarget(__instance?.EntityBrain?.Value?.Owner?.TryCast<UnitEntity>()); }
        catch (Exception ex) { ApocalypseHooks.Report("summon-follow-owner", ex); }
    }
}

// The game's chase orders: a summon's walk to a mark, its way back to its mage (SummonFollowTarget.ChaseRuns).
[HarmonyPatch(typeof(EntityEventHandler), nameof(EntityEventHandler.OnEvent), new[] { typeof(ChaseUnitRequested) })]
internal static class SummonMarkWalkPatch
{
    private static bool Prefix(ChaseUnitRequested msg)
    {
        try { return SummonFollowTarget.ChaseRuns(msg); }
        catch (Exception ex) { ApocalypseHooks.Report("summon-mark-walk", ex); return true; }
    }
}

// The bubbleling's own choice of target, turned to its owner's (SummonFollowTarget). Arguments bound by name.
[HarmonyPatch(typeof(Pattern_WaterSummoned), "Pattern")]
internal static class SummonFollowTargetPatch
{
    private static void Postfix(Pattern_WaterSummoned __instance, UnitEntity unit, ref CombatPattern.CombatBehaviour __result)
    {
        try { SummonFollowTarget.Decide(__instance, unit, ref __result); }
        catch (Exception ex) { ApocalypseHooks.Report("summon-follow", ex); }
    }
}
