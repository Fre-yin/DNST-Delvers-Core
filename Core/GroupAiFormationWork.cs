#if BEPINEX
using SharedTask = global::Refactor.Task.SharedTask_Base;
using TaskBase = global::Refactor.Task.Task_Base;
#else
using SharedTask = Il2CppRefactor.Task.SharedTask_Base;
using TaskBase = Il2CppRefactor.Task.Task_Base;
#endif

namespace DungeonSettlersDelvers.Core;

// Work the player ordered in the dungeon and the formation (GroupAiFormationWorkRules). The game hands out the work of an area
// order by itself, so it counts as no order of the player to the single member; the formation leaves a member at such work, and the
// places stay where they are while the leader works. A fight and the player's order to the leader end both.
internal static partial class GroupAiFormation
{
    private static readonly Dictionary<Guid, (float At, int Kind)> workedAt = new();
    private static readonly Dictionary<Guid, (float At, string Why)> needAt = new();
    private static readonly HashSet<Guid> atWork = new();
    private static ((int X, int Y) Cell, TacticalFormationRules.Facing Facing)? workAnchor;
    private static bool leaderLed;
    private static int workLines;

    private static void ForgetWork()
    {
        workedAt.Clear();
        needAt.Clear();
        atWork.Clear();
        workAnchor = null;
        leaderLed = false;
    }

    private static void LookAtWork(List<UnitEntity> party, Guid leader, (int X, int Y) at, bool playerLeads, float now)
    {
        leaderLed = playerLeads;
        if (fight || playerLeads)
        {
            workedAt.Clear();
            needAt.Clear();
        }
        else
            foreach (var unit in party)
            {
                if (WorkOf(unit) is { } kind) NoteWork(CoreGame.GuidOf(unit), kind, now);
                if (GroupAiFormationRules.FinishesNeed(fight, playerLeads, (int?)TaskOf(unit)?.Type) is { } need) needAt[CoreGame.GuidOf(unit)] = (now, need);
            }
        if (StaysAtWork(leader))
        {
            if (workAnchor != null) return;
            workAnchor = (lastLeader is { } before ? (before.x, before.y) : at, turn.Facing);
            trail.Clear();
        }
        else if (workAnchor != null)
        {
            workAnchor = null;
            walk = GroupAiFormationRules.Restart(at);
            trail.Clear();
        }
    }

    private static void NoteWork(Guid unit, int kind, float now)
    {
        workedAt[unit] = (now, kind);
        if (memberOrders.TryGetValue(unit, out var order) && now - order.At > GroupAiFormationRules.PlanSeconds) memberOrders.Remove(unit);
    }

    private static int? WorkOf(UnitEntity unit) => WorkOf(TaskOf(unit));

    internal static int? WorkOf(TaskBase task)
        => task?.TryCast<SharedTask>()?.SharedTaskData is { } data && GroupAiFormationWorkRules.IsWork((int)data.TaskType) ? (int)data.TaskType : null;

    private static bool StaysAtWork(Guid unit)
        => GroupAiFormationWorkRules.Stays(fight, leaderLed, workedAt.TryGetValue(unit, out var last) ? GameClock.Now - last.At : null);

    private static string AfterNeed(Guid unit)
        => needAt.TryGetValue(unit, out var last) ? GroupAiFormationRules.LingersAfterNeed(fight, leaderLed, last.Why, GameClock.Now - last.At) : null;

    private static void LogWork(List<UnitEntity> party, Guid leader)
    {
        foreach (var unit in party)
        {
            var guid = CoreGame.GuidOf(unit);
            if (!members.Contains(guid)) continue;
            var skip = NotKept(unit);
            var stays = skip == GroupAiFormationWorkRules.Why;
            if (stays == atWork.Contains(guid)) continue;
            if (stays) atWork.Add(guid);
            else atWork.Remove(guid);
            if (workLines++ >= GroupAiFormationWorkRules.LogCap) continue;
            var at = CoreGame.Position(unit);
            var end = stays ? null : GroupAiFormationWorkRules.EndReason(skip, fight, leaderLed, workedAt.ContainsKey(guid));
            GroupAiPolicy.Log(GroupAiFormationWorkRules.Line(guid.ToString("D"), guid == leader, stays ? workedAt[guid].Kind : null, end, (at.x, at.y), Center, Tick()));
        }
    }
}
