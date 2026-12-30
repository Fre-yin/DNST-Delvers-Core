#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using SequenceType = global::Refactor.Combat.ExecutionProcess.SequenceType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using SequenceType = Il2CppRefactor.Combat.ExecutionProcess.SequenceType;
#endif

namespace DungeonSettlersDelvers.Core;

// The skill a unit is using right now and how far it is.
internal static class SkillUnderWay
{
    // Whatever the unit is using, its basic attack and items included; null for none.
    internal static ActiveSkill_Base Of(UnitEntity unit, out MapType map, out SequenceType phase)
    {
        phase = SequenceType.None;
        if (!CoreGame.TryMapOfUnit(unit, out map)) return null;
        var running = CoreGame.TickHandler(map)?._executionSystem?._dataContainer?.RoutineContainer?.GetActiveRoutine(unit.Cast<IEntity>());
        var skill = running?.Context?.Publisher?.TryCast<ActiveSkill_Base>();
        if (skill != null) phase = running.CurrentSequence;
        return skill;
    }

    // The skill a step out of an area of the own side waits for (GroupAiZoneRules.RunsThrough); null for none.
    internal static string RunsThrough(UnitEntity unit, out int phase)
    {
        var skill = Of(unit, out _, out var sequence);
        phase = (int)sequence;
        return skill != null && GroupAiZoneRules.RunsThrough(skill.IsBasicAttackSkill, phase) ? skill.Key : null;
    }
}
