namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationSleepRules
{
    internal enum Step { None, Leave, Return, Forget }

    internal static Step OnRest(bool restFirst, bool formationOn, bool asleep)
    {
        if (restFirst) return formationOn && !asleep ? Step.Leave : Step.None;
        return asleep ? Step.Return : Step.None;
    }

    // After a load: a sleeper whose Prioritize Sleep is off again comes back; one whose formation is on again leaves the list.
    // The game's bit and Core's list are saved together, so this only mends a save where
    // they differ.
    internal static Step OnLoad(bool restFirst, bool formationOn, bool asleep)
    {
        if (!asleep) return Step.None;
        if (!restFirst) return Step.Return;
        return formationOn ? Step.Forget : Step.None;
    }

    internal static string Line(string cause, Guid unit, Step step, bool restFirst)
        => $"CORE_TACTICAL_SLEEP cause={cause} unit={unit:D} step={step} rest={(restFirst ? 1 : 0)}";
}
