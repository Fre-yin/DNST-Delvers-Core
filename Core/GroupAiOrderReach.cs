#if BEPINEX
using EntityBrain = global::Refactor.Task.EntityBrain;
using MoveTask = global::Refactor.Task.MoveTask;
using TaskType = global::Refactor.Task.TaskType;
#else
using EntityBrain = Il2CppRefactor.Task.EntityBrain;
using MoveTask = Il2CppRefactor.Task.MoveTask;
using TaskType = Il2CppRefactor.Task.TaskType;
#endif

namespace DungeonSettlersDelvers.Core;

// The game side of GroupAiOrderReachRules: a look at a member with an order of the player every LookSeconds, with the group AI on.
internal static class GroupAiOrderReach
{
    private const float LookSeconds = GroupAiFormationRules.LookSeconds;

    // The last answer to CanGetTo for each member.
    private static readonly Dictionary<Guid, KnownWay> known = new();

    internal static void Reset() => known.Clear();

    internal static void Look(UnitEntity unit, IEntity ordered, OrderReach reach, float now)
    {
        if (reach.Seen && now >= reach.Last && now - reach.Last < LookSeconds) return;
        var inMap = CoreGame.InMap;
        if (inMap == null) return;
        var guid = unit.Guid.ToString();
        var target = ordered.Guid.ToString();
        var from = inMap.GetLogicalPosition(unit.Guid);
        var range = GroupAiChase.SkillRange(unit, CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill());
        reach.Distance = GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, ordered));
        var brain = GroupAiPlayerAction.Brain(unit);
        if (brain == null) return;
        var forced = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null;
        var counts = GroupAiGate.OpenFor(unit) && !forced && !GroupAiMoveWatch.Holds(unit) && !GroupAiPlayerAction.Elsewhere(guid, target) && !GroupAiFormation.Lying(unit)
            && !GroupAiMoveWatch.IsStunned(unit);
        var before = reach.Blocked;
        GroupAiOrderReachRules.Look(reach, GroupAiChaseRules.InReach(reach.Distance, range), (from.x, from.y), counts, brain.HasActiveExecution(),
            GroupAiPlayerAction.Speed(unit), () => WayFree(unit, brain, ordered, range), now);
        var instead = reach.Blocked ? GroupAiOrderReachRules.Instead(reach.Instead, target, Foes(inMap, from), range) : null;
        if (before != reach.Blocked || instead != reach.Instead)
            GroupAiPolicy.Log(GroupAiOrderReachRules.Line(guid, target, reach.Blocked ? "blocked" : "back", instead, reach.Distance, reach.Failed,
                CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        reach.Instead = instead;
    }

    // The game's own question for a way into the reach of an attack; a member that cannot walk has none.
    private static bool WayFree(UnitEntity unit, EntityBrain brain, IEntity ordered, int range)
        => CanWalk(unit) && HasWay(brain, ordered, range);

    // Not held in place, and with a speed to walk at.
    internal static bool CanWalk(UnitEntity unit) => !GroupAiMoveWatch.IsHeld(unit) && CoreGame.Stat(unit, StatType.MovementSpeed) > 0f;

    private static bool HasWay(EntityBrain brain, IEntity foe, int range)
        => brain.Move?.IsReachable(foe, Math.Max(1, range), TaskType.CombatBehaviour) == true;

    // Whether the member can walk next to the enemy. A member the game gives no orders to is not held back by it.
    internal static bool CanStepTo(UnitEntity unit, IEntity foe) => CanGetTo(unit, foe, 1);

    // The same for a member that strikes from this range. The game's question is no mere look: the way it finds becomes the one the unit
    // follows, also in the middle of a walk to another cell. So a member on its way is not asked for, its last answer stands.
    internal static bool CanGetTo(UnitEntity unit, IEntity foe, int range)
    {
        if (GroupAiPlayerAction.Brain(unit) is not { } brain) return true;
        var guid = CoreGame.GuidOf(unit);
        var to = foe.Guid.ToString();
        if (OnItsWay(unit, brain)) return GroupAiOrderReachRules.StandingAnswer(known.TryGetValue(guid, out var last) ? last : null, to, range);
        var way = HasWay(brain, foe, range);
        known[guid] = new KnownWay(to, range, way);
        return way;
    }

    private static bool OnItsWay(UnitEntity unit, EntityBrain brain)
    {
        if (brain.GetTask() is not { } task) return false;
        var at = CoreGame.Position(unit);
        return GroupAiOrderReachRules.OnItsWay(task.TryCast<MoveTask>() is { } walk && walk.TargetPosition != at, brain.Move?.HasPath() == true);
    }

    private static IEnumerable<(string Guid, int Distance)> Foes(IInMapDataSupplier inMap, UnityEngine.Vector2Int from)
    {
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy || GroupAiBandits.IsDowned(unit)) continue;
            yield return (unit.Guid.ToString(), GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, unit.Cast<IEntity>())));
        }
    }
}
