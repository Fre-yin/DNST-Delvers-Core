using Il2CppInterop.Runtime;
using UnityEngine;
#if BEPINEX
using EaseType = global::Util.EaseType;
using Execution = global::Refactor.Combat.Execution;
using ExecutionDataList = Il2CppSystem.Collections.Generic.List<global::Refactor.Combat.IExecutionData>;
using ExecutionDataSequence = Il2CppSystem.Collections.Generic.IEnumerable<global::Refactor.Combat.IExecutionData>;
using IExecutionData = global::Refactor.Combat.IExecutionData;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
#else
using EaseType = Il2CppUtil.EaseType;
using Execution = Il2CppRefactor.Combat.Execution;
using ExecutionDataList = Il2CppSystem.Collections.Generic.List<Il2CppRefactor.Combat.IExecutionData>;
using ExecutionDataSequence = Il2CppSystem.Collections.Generic.IEnumerable<Il2CppRefactor.Combat.IExecutionData>;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // Runs steps beside whatever the unit is doing, as the game's own passive effects do: no cost, no cooldown, and no task of the
    // unit ends for it. skill names the skill they come from, the game's or a registered one: it lends its look and sound, and
    // RegisterSkillHits reports the strikes under it. Each step is asked for when its turn comes. False when the unit is on no
    // loaded map or the game does not know the skill. Since API 1.20.0.
    public static bool RunSteps(string skill, IEntity user, IEntity target, IEnumerable<IExecutionData> steps)
        => SkillRuns.Run(skill, user, target, steps);

    // A step that carries the unit to the cell within the seconds, whatever it is doing; its own way there ends. Since API 1.20.0.
    public static IExecutionData MoveStep(IEntity unit, Vector2Int cell, float seconds) => SkillRuns.Move(unit, cell, seconds);
}

internal static class SkillRuns
{
    // The game's mark of a run that is not the unit's own use of an active skill.
    private const int BesideTheUse = 0;
    private const int OwnUse = -1;

    // Whether a place handed to the game comes back unchanged; asked once.
    private static bool? placesArrive;

    internal static bool Run(string skill, IEntity user, IEntity target, IEnumerable<IExecutionData> steps)
    {
        var unit = user?.TryCast<UnitEntity>();
        if (unit == null || steps == null || !CoreGame.TryMapOfUnit(unit, out var map)) return false;
        var row = string.IsNullOrEmpty(skill) ? null : DataSheetManager.Instance?.GetSkillData(skill);
        var passive = row?.SkillType == SkillType.Passive;
        var skills = row == null ? null : CombatDataManager.Instance;
        var publisher = passive ? skills?.GetPassiveSkillData(skill)?.Cast<IExecutionPublisher>() : skills?.GetActiveSkillData(skill)?.Cast<IExecutionPublisher>();
        var system = CoreGame.TickHandler(map)?._executionSystem;
        if (publisher == null || system == null)
        {
            DelversHost.Warning($"CORE_SKILL_RUN_REFUSED skill={skill} reason={(publisher == null ? "skill-unknown" : "map-not-ready")}");
            return false;
        }
        var builder = system.GetBuilder();
        builder.CreateExecution(publisher, user, target, null, null, passive ? OwnUse : BesideTheUse);
        if (DelversChannelRoutine.TryCreate(Guarded(skill, steps), out var routine)) builder.AddRoutine(routine);
        else
        {
            var all = new ExecutionDataList();
            foreach (var step in Guarded(skill, steps)) all.Add(step);
            builder.AddRoutine(all.Cast<ExecutionDataSequence>().GetEnumerator());
        }
        var run = builder.Build();
        if (passive) run.SetPassivePublisherOwner(user);
        system.Publish(run);
        return true;
    }

    // A run whose next step fails ends there; what it did before stays.
    private static IEnumerable<IExecutionData> Guarded(string skill, IEnumerable<IExecutionData> steps)
    {
        using var made = steps.GetEnumerator();
        while (true)
        {
            try
            {
                if (!made.MoveNext()) yield break;
            }
            catch (Exception ex)
            {
                DelversHost.Error($"CORE_SKILL_RUN_FAILED skill={skill}: {ex}");
                yield break;
            }
            if (made.Current != null) yield return made.Current;
        }
    }

    internal static IExecutionData Move(IEntity unit, Vector2Int cell, float seconds)
    {
        if (unit == null) return null;
        var place = VectorExtensions.ToWorldPosition(cell);
        try
        {
            var getter = DelegateSupport.ConvertDelegate<Il2CppSystem.Func<Vector2>>(new Func<Vector2>(() => place));
            placesArrive ??= getter.Invoke() == place;
            if (placesArrive == true) return Execution.MoveToByTime(unit, getter, DataValue.FixedValue(seconds), EaseType.EaseOutQuard, true);
        }
        catch (Exception ex)
        {
            placesArrive = false;
            DelversHost.Warning("CORE_MOVE_STEP_DIRECT the unit is set down at once: " + ex.Message);
        }
        var data = new MoveApplyData();
        data.Set(unit, place, true);
        return Execution.Custom(data.Cast<IApplyData>());
    }
}
