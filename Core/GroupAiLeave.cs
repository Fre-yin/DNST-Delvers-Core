using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DamageExecutionData = global::Refactor.Combat.DamageExecutionData;
using DamageExecutionLog = global::Refactor.Combat.DamageExecutionLog;
using IExecutionData = global::Refactor.Combat.IExecutionData;
using MoveTask = global::Refactor.Task.MoveTask;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DamageExecutionData = Il2CppRefactor.Combat.DamageExecutionData;
using DamageExecutionLog = Il2CppRefactor.Combat.DamageExecutionLog;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
using MoveTask = Il2CppRefactor.Task.MoveTask;
#endif

namespace DungeonSettlersDelvers.Core;

// Watches the held members of the formation in a fight (GroupAiLeaveRules): where the enemy stood when one walked off its place, and
// whether the hold at the move step was asked at all. CORE_AI_FORMATION_LEFT, once for each time. It changes nothing.
internal static class GroupAiLeave
{
    private static readonly Dictionary<Guid, LeaveWatch> watches = new();
    private static int lines;

    internal static void Reset()
    {
        watches.Clear();
        lines = 0;
    }

    // After the formation's own look, every game tick.
    internal static void OnGameTick()
    {
        if (lines >= GroupAiLeaveRules.LineCap) return;
        foreach (var guid in GroupAiFormation.Watchable())
            if (!watches.ContainsKey(guid)) watches[guid] = new LeaveWatch();
        if (watches.Count == 0) return;
        foreach (var (guid, watch) in watches) Look(guid, watch);
    }

    private static void Look(Guid guid, LeaveWatch watch)
    {
        var place = GroupAiFormation.WatchedPlace(guid);
        if (place == null && !watch.Armed) return;
        var unit = CoreGame.FindUnit(guid);
        if (unit == null || unit.IsDead)
        {
            watch.Armed = watch.Out = false;
            return;
        }
        var cell = CoreGame.Position(unit);
        var at = (cell.x, cell.y);
        var walks = GroupAiMoveWatch.Holds(unit);
        switch (GroupAiLeaveRules.Next(watch, place != null, walks, at, place ?? watch.Place))
        {
            case GroupAiLeaveRules.Step.Arm:
                watch.Arm(at);
                watch.Place = place.Value;
                break;
            case GroupAiLeaveRules.Step.Disarm:
                watch.Armed = false;
                break;
            case GroupAiLeaveRules.Step.Leave:
                watch.Place = place.Value;
                Left(unit, watch, at);
                break;
            case GroupAiLeaveRules.Step.End:
                lines++;
                GroupAiPolicy.Log(GroupAiLeaveRules.Line(guid.ToString("D"), watch, at, GroupAiLeaveRules.EndOf(place != null, walks), Tick()));
                watch.Armed = watch.Out = false;
                break;
        }
    }

    // The first step off the place: what the member is doing and whom it is after.
    private static void Left(UnitEntity unit, LeaveWatch watch, (int X, int Y) at)
    {
        watch.Out = true;
        watch.At = at;
        watch.LeftAt = Tick();
        var task = CoreGame.TickHandler(CoreGame.CurrentMap)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.GetTask();
        var act = task?.TryCast<ActCombatBehaviourTask>();
        watch.Task = task?.GetIl2CppType().Name ?? "-";
        watch.Goal = act != null ? (act.TargetPosition.x, act.TargetPosition.y)
            : task?.TryCast<MoveTask>() is { } move ? (move.TargetPosition.x, move.TargetPosition.y) : null;
        var target = act != null ? act.TargetEntity : CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatBehaviour()?.TargetEntity;
        watch.Aim = AskOf(null, unit, target, act?.Skill);
    }

    // The move step asked whether the member's walk to its target ends here; reason: why it does, null when it goes on.
    internal static void Asked(UnitEntity unit, ActCombatBehaviourTask task, string reason)
    {
        if (watches.Count == 0 || !watches.TryGetValue(CoreGame.GuidOf(unit), out var watch) || !watch.Armed || watch.Out) return;
        watch.Note(AskOf(reason, unit, GroupAiFormation.StepTarget(unit, task), task?.Skill));
    }

    // A damage execution of a member that is off its place.
    internal static void OnDamage(IExecutionData data)
    {
        if (data == null || watches.Count == 0) return;
        var damage = data.TryCast<DamageExecutionData>();
        var user = damage?.User?.TryCast<UnitEntity>();
        if (user == null || user.Faction != FactionType.Player || !watches.TryGetValue(CoreGame.GuidOf(user), out var watch) || !watch.Out) return;
        if (damage.Target?.TryCast<UnitEntity>() is not { Faction: FactionType.Enemy }) return;
        watch.Struck((damage.GetLog()?.TryCast<DamageExecutionLog>()?.TotalDamage ?? 0f) > 0f,
            damage.BaseExecution?.Context?.Publisher?.TryCast<ActiveSkill_Base>()?.Key, Tick());
    }

    private static LeaveAsk AskOf(string reason, UnitEntity unit, IEntity target, ActiveSkill_Base skill)
    {
        (int X, int Y)? foe = null;
        int? distance = null;
        var inMap = CoreGame.InMap;
        if (target != null && inMap != null)
        {
            var from = inMap.GetLogicalPosition(unit.Guid);
            var cell = GroupAiFormation.NearestCell(inMap, from, target);
            foe = (cell.x, cell.y);
            distance = GroupAiRules.Distance(from.x, from.y, cell.x, cell.y);
        }
        return new LeaveAsk(reason, target?.Guid.ToString(), foe, skill?.Key, skill == null ? null : GroupAiChase.SkillRange(unit, skill.Key), distance, Tick());
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
