#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using EntityBrain = global::Refactor.Task.EntityBrain;
using IMoveTask = global::Refactor.Task.IMoveTask;
using IMoveToEntityTask = global::Refactor.Task.IMoveToEntityTask;
using MoveTask = global::Refactor.Task.MoveTask;
using TaskBase = global::Refactor.Task.Task_Base;
using TaskTypeExtension = global::Refactor.Task.TaskTypeExtension;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using EntityBrain = Il2CppRefactor.Task.EntityBrain;
using IMoveTask = Il2CppRefactor.Task.IMoveTask;
using IMoveToEntityTask = Il2CppRefactor.Task.IMoveToEntityTask;
using MoveTask = Il2CppRefactor.Task.MoveTask;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using TaskTypeExtension = Il2CppRefactor.Task.TaskTypeExtension;
#endif

namespace DungeonSettlersDelvers.Core;

// The last task the player gave each member (GroupAiPlayerActionRules), noted by GroupAiDirectOrderPatch and looked at every
// game tick; while it goes on, GroupAiStance's quiet starts anew.
internal static class GroupAiPlayerAction
{
    private sealed class Entry
    {
        internal UnitEntity Unit;
        internal IntPtr Task;
        internal string Type;
        internal bool Walk;
        internal bool UsesSkill;
        internal bool EndsInCombat;
        internal bool Goes = true;
        internal string Target;
        internal string Skill;
        internal readonly PlayerAction Action = new();
    }

    private static readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private static readonly List<string> over = new();

    internal static void Reset() => entries.Clear();

    internal static void Note(UnitEntity unit, TaskBase task)
    {
        var guid = unit.Guid.ToString();
        var walk = task.TryCast<MoveTask>() != null;
        var skill = task.TryCast<ActCombatBehaviourTask>();
        var now = GameClock.Now;
        var entry = new Entry { Unit = unit, Task = task.Pointer, Type = task.GetIl2CppType().Name, Walk = walk, UsesSkill = skill != null, EndsInCombat = TaskTypeExtension.IsCombatCancelable(task.Type), Target = skill?.TargetEntity?.Guid.ToString(), Skill = skill?.Skill?.Key };
        entry.Action.At = entry.Action.Last = now;
        entries[guid] = entry;
    }

    // Whether the member carries out a task of the player's that the game drops when the member enters combat (feeding, picking up, work).
    internal static bool CombatWouldEnd(string guid) => entries.TryGetValue(guid, out var entry) && entry.EndsInCombat && entry.Goes;

    // Whether the player's task goes on for something else than this enemy.
    internal static bool Elsewhere(string guid, string foe) => entries.TryGetValue(guid, out var entry) && entry.Action.Seen && entry.Target != foe;

    // Whether the skill the member begins now is the one the player had it use.
    internal static bool Orders(string guid, string skill) => entries.TryGetValue(guid, out var entry) && entry.Skill != null && entry.Skill == skill;

    // Whether a walk the player ordered goes on.
    internal static bool Walks(string guid) => entries.TryGetValue(guid, out var entry) && entry.Walk;

    // Whether the player gave the member itself a task other than a walk, and it is not over.
    internal static bool Ordered(string guid) => entries.TryGetValue(guid, out var entry) && !entry.Walk;

    internal static void OnGameTick()
    {
        if (entries.Count == 0) return;
        var now = GameClock.Now;
        over.Clear();
        foreach (var pair in entries)
        {
            var entry = pair.Value;
            if (entry.Unit == null || entry.Unit.IsDead)
            {
                over.Add(pair.Key);
                continue;
            }
            var brain = Brain(entry.Unit);
            var task = brain?.GetTask();
            var same = task != null && GroupAiFormationRules.SameTask(task.Pointer == entry.Task, task.GetIl2CppType().Name == entry.Type);
            var runs = GroupAiPlayerActionRules.Runs(same, entry.Walk, task?.TryCast<MoveTask>() != null, GroupAiMoveWatch.Holds(entry.Unit));
            var at = CoreGame.Position(entry.Unit);
            var acts = runs && (brain.HasActiveExecution() || WorksInPlace(entry, task, at));
            var goes = GroupAiPlayerActionRules.Goes(entry.Action, runs, (at.x, at.y), acts, Speed(entry.Unit), now);
            if (goes) GroupAiStance.StillSteered(pair.Key, now);
            entry.Goes = goes || !entry.Action.Seen;
            if (GroupAiPlayerActionRules.Over(entry.Action, runs, now)) over.Add(pair.Key);
        }
        foreach (var guid in over) entries.Remove(guid);
    }

    private static bool WorksInPlace(Entry entry, TaskBase task, UnityEngine.Vector2Int at)
    {
        return !entry.Walk && !entry.UsesSkill && AtTarget(entry.Unit, task, at);
    }

    // Whether the member stands where the task is done from, not stunned.
    internal static bool AtTarget(UnitEntity unit, TaskBase task, UnityEngine.Vector2Int at)
    {
        if (task.TryCast<IMoveTask>() is not { } place) return false;
        var target = place.TargetPosition;
        if (task.TryCast<IMoveToEntityTask>()?.TargetEntity is { } entity && CoreGame.TryMapOfUnit(unit, out var map) && CoreGame.InMapOf(map) is { } inMap)
            target = GroupAiFormation.NearestCell(inMap, at, entity);
        return GroupAiPlayerActionRules.WorksInPlace(false, false, GroupAiMoveWatch.IsStunned(unit),
            GroupAiSituation.Distance(at, target), place.InteractionRange);
    }

    internal static EntityBrain Brain(UnitEntity unit)
        => CoreGame.TryMapOfUnit(unit, out var map) ? CoreGame.TickHandler(map)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>()) : null;

    internal static double Speed(UnitEntity unit) => GroupAiRules.MoveSpeedFactor(CoreGame.Stat(unit, StatType.MovementSpeedPerModifier));
}
