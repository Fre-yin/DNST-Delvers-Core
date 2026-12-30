namespace DungeonSettlersDelvers.Core;

// When a skill can still be stopped. Rules without the game.
internal static class SkillBreakRules
{
    // The game's numbers for the time a unit prepares a skill and for the time the skill takes effect, a channel and every further shot
    // or wave included. After them comes the recovery, when an end would only spare the unit the rest of it.
    private const int Preparing = 1;
    private const int TakingEffect = 2;

    // Skills whose last step takes back what an earlier one set: the called ones wait until then and do not fight, the old form lives
    // on beside the new one, a warning or a full charge stays. Once they take effect they run to their end.
    private static readonly HashSet<string> needEnd = new(StringComparer.Ordinal)
    {
        "SKILL_CallGloth", "SKILL_CallFemaleGloth", "SKILL_RatSwarm", "SKILL_SummonLadybug", "SKILL_Evolve", "SKILL_SentinelWarning",
        "SKILL_StoneCharge", "SKILL_StoneThrow", "SKILL_Split", "SKILL_ResurrectionGoblin"
    };

    internal static bool CanStop(string skill, int phase) => phase == Preparing || (phase == TakingEffect && !needEnd.Contains(skill));

    // From this many seconds of preparation a magical basic attack counts as a spell. By the game's skill table only the goblin chief
    // shaman's reaches it (3); the next longest take 1.2.
    internal const float LongPreparation = 2f;

    internal static bool IsLongBasic(bool basic, bool magical, float preparation) => basic && magical && preparation >= LongPreparation;

    // A long basic attack ends only while it is being prepared; silence leaves it, so the unit may begin it anew at once.
    internal static bool CanStopBasic(bool isLong, int phase) => isLong && phase == Preparing;

    // The game lets nothing end a skill that takes effect; the unit is locked then.
    internal static bool IsLocked(int phase) => phase == TakingEffect;
}

// When a skill that nothing stops goes on although the game finds its user unfit.
internal static class SkillProtectionRules
{
    // Once begun only unconsciousness and death end it; before that the unit must be able to begin, and silence alone does not count.
    internal static bool Allows(bool begun, bool unconscious, bool stunned, bool silenced) => !unconscious && (begun || (silenced && !stunned));
}
