using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using SetSkillMoveTarget = global::Refactor.Task.SetSkillMoveTarget;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using SetSkillMoveTarget = Il2CppRefactor.Task.SetSkillMoveTarget;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiZoneLock
{
    private const int LogCap = 400;
    private static int lines;
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Skill, string Target, float Until)> skipped = new(StringComparer.Ordinal);
    private static readonly HashSet<string> holdLogged = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lines = 0;
        lastLogged.Clear();
        skipped.Clear();
        holdLogged.Clear();
    }

    internal static IEntity Retarget(IEntity owner, ActiveSkill_Base skill, IEntity target, IInMapDataSupplier inMap)
    {
        if (owner == null) return null;
        skipped.Remove(owner.Guid.ToString());
        if (GroupAiZones.AreaZones == 0 || skill == null || target == null || inMap == null) return null;
        if (target.Guid == owner.Guid) return null;
        var from = inMap.GetLogicalPosition(owner.Guid);
        if (GroupAiZones.InEnemyAreaCell(from.x, from.y)) return null;
        var range = GroupAiChase.SkillRange(owner.TryCast<UnitEntity>(), skill.Key);
        var to = GroupAiFormation.NearestCell(inMap, from, target);
        if (!GroupAiAreaRules.ApproachEntersZone(from.x, from.y, to.x, to.y, range, GroupAiZones.InEnemyAreaCell)) return null;
        var hostile = target.Faction != owner.Faction;
        var candidates = new List<UnitEntity>();
        var spots = new List<(int X, int Y)>();
        foreach (var unit in hostile ? CoreGame.MapUnits() : CoreGame.PlayerUnits(false))
        {
            if (unit == null || unit.IsDead || unit.Guid == owner.Guid) continue;
            if (hostile ? unit.Faction != FactionType.Enemy : unit.Faction != owner.Faction) continue;
            var at = GroupAiFormation.NearestCell(inMap, from, unit.Cast<IEntity>());
            candidates.Add(unit);
            spots.Add((at.x, at.y));
        }
        var nearest = GroupAiZoneRules.NearestInReach(from.x, from.y, range, spots);
        // A seed for a hurt member goes to no other enemy: it waits until the area is over.
        UnitEntity best = nearest < 0 || GroupAiPolicy.KeepsSeed(owner.TryCast<UnitEntity>(), skill) ? null : candidates[nearest];
        var guid = owner.Guid.ToString();
        var swapped = best?.Cast<IEntity>();
        if (swapped == null)
            skipped[guid] = (skill.Key, target.Guid.ToString(), GroupAiZones.UntilCrossed(GroupAiAreaRules.Approach(from.x, from.y, to.x, to.y, range)));
        Log(guid, GroupAiAreaRules.LockLine(guid, GroupAiRules.Short(skill.Key), target.Guid.ToString(),
            swapped != null ? swapped.Guid.ToString() : "-", swapped != null ? "swap" : "skip reason=zone"));
        return swapped;
    }

    // At the game's skill move step (SetSkillMoveTarget.ShouldCancelSkill): true makes the game take its own cancel branch (OnUpdate:
    // CombatBehaviourApplyData(owner, null) through EntityBrain.ApplyData, then Failure, the way it ends a skill whose target left
    // its reach), so the unit takes no step and decides anew. Only for a party unit whose last choice found nothing in reach, while
    // the crossed zone holds and its way still crosses it; not while a player's order goes first (GroupAiStance.PlayerQuiet).
    internal static bool ShouldHold(IEntity owner)
    {
        if (owner == null || GroupAiZones.AreaZones == 0) return false;
        var guid = owner.Guid.ToString();
        if (!skipped.TryGetValue(guid, out var s)) return false;
        var now = GameClock.Now;
        if (GroupAiZoneRules.HoldExpired(now, s.Until))
        {
            skipped.Remove(guid);
            return false;
        }
        var unit = owner.TryCast<UnitEntity>();
        if (unit == null || !GroupAiZoneRules.MayHold(unit.Faction == FactionType.Player, GroupAiExcluded.Has(guid), GroupAiGate.OpenFor(unit), GroupAiStance.PlayerQuiet(guid)))
            return false;
        var inMap = CoreGame.InMap;
        var target = Guid.TryParse(s.Target, out var targetGuid) ? CoreGame.FindUnit(targetGuid) : null;
        if (inMap == null || target == null || target.IsDead) return false;
        var from = inMap.GetLogicalPosition(owner.Guid);
        var to = GroupAiFormation.NearestCell(inMap, from, target.Cast<IEntity>());
        var range = GroupAiChase.SkillRange(unit, s.Skill);
        var enters = GroupAiAreaRules.ApproachEntersZone(from.x, from.y, to.x, to.y, range, GroupAiZones.InEnemyAreaCell);
        if (!GroupAiAreaRules.HoldApplies(true, now, s.Until, enters)) return false;
        if (holdLogged.Add(guid + "|" + s.Until.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)) && lines++ < LogCap)
            DelversHost.Info(GroupAiAreaRules.HoldLine(guid, GroupAiRules.Short(s.Skill), s.Target, s.Until));
        return true;
    }

    // Whether the game's walk of a bandit or of a member the group AI leads would take it to this enemy through an announced area of its own side.
    private static bool WaitsForOwn(UnitEntity owner, IEntity target, int range, IInMapDataSupplier inMap)
    {
        if (!GroupAiZones.Any || owner == null || target == null || inMap == null || target.Faction == owner.Faction) return false;
        // A bandit's side is asked in AttackMustWait.
        if (owner.Faction == FactionType.Player && !GroupAiZoneRules.WaitsToAttack(GroupAiSettings.Enabled, owner.Faction == FactionType.Player, GroupAiExcluded.Has(owner.Guid.ToString()),
                GroupAiPlayerHand.Steers(owner), GroupAiChase.Ordered(owner, target))) return false;
        var from = inMap.GetLogicalPosition(owner.Guid);
        return GroupAiZones.AttackMustWait(owner, from, GroupAiFormation.NearestCell(inMap, from, target), range);
    }

    // At the choice of a target: instead of an enemy beyond such an area one in reach, null to leave the choice.
    internal static IEntity RetargetFromOwn(UnitEntity owner, ActiveSkill_Base skill, IEntity target, IInMapDataSupplier inMap)
    {
        if (skill == null || owner?.Faction != FactionType.Player || GroupAiPolicy.KeepsSeed(owner, skill)) return null;
        var range = GroupAiChase.SkillRange(owner, skill.Key);
        return WaitsForOwn(owner, target, range, inMap) ? GroupAiFormation.NearestFoeInReach(owner, inMap.GetLogicalPosition(owner.Guid), range, inMap) : null;
    }

    // At the step toward the skill's target: the skill ends there and the member decides anew.
    internal static bool HoldsBeforeOwn(UnitEntity owner, ActCombatBehaviourTask task)
        => task?.Skill != null && WaitsForOwn(owner, task.TargetEntity, GroupAiChase.SkillRange(owner, task.Skill.Key), CoreGame.InMap);

    // At the game's walk to the enemy of the last fight step, which goes right up to it. A walk Core ordered asked already.
    internal static bool StandsBeforeOwn(UnitEntity owner)
        => GroupAiZones.Any && owner != null && !GroupAiMoveWatch.Holds(owner)
            && WaitsForOwn(owner, CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetCombatBehaviour()?.TargetEntity, 1, CoreGame.InMap);

    private static void Log(string unit, string line)
    {
        if (lastLogged.TryGetValue(unit, out var last) && last == line) return;
        lastLogged[unit] = line;
        if (lines++ < LogCap) DelversHost.Info(line);
    }
}

// The hold at the game's skill move step: ShouldCancelSkill is the game's own test whether the chosen skill still makes sense;
// Core only adds GroupAiZoneLock.ShouldHold and HoldsBeforeOwn, the rest of OnUpdate runs as the game wrote it. Arguments by name.
[HarmonyPatch(typeof(SetSkillMoveTarget), "ShouldCancelSkill")]
internal static class GroupAiZoneHoldPatch
{
    private static void Postfix(SetSkillMoveTarget __instance, ref bool __result)
    {
        if (__result || !GroupAiZones.Any) return;
        try
        {
            if (GroupAiZoneLock.ShouldHold(__instance._owner)
                || GroupAiZoneLock.HoldsBeforeOwn(__instance._owner?.TryCast<UnitEntity>(), __instance._task?.TryCast<ActCombatBehaviourTask>())) __result = true;
        }
        catch (Exception ex) { ApocalypseHooks.Report("zone-hold", ex); }
    }
}
