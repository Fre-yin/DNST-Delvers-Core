namespace DungeonSettlersDelvers.Core;

// A skill that is ready before the global cooldown ends, counted in seconds of that cooldown. Rules without the game.
internal static class EarlySkillRules
{
    // What is still to wait: noted is the length of the global cooldown the skill may shorten, left and duration are the game's now. Null when
    // another global cooldown runs since, such as the one after a change of weapons, or none does.
    internal static float? Wait(float left, float duration, float noted, float early)
        => left <= 0f || early < 0f || Math.Abs(duration - noted) > 0.001f ? null : Math.Max(0f, early - (noted - left));

    // No target yet: the player has only pressed the key.
    internal static bool On(string wanted, string target) => target == null || target == wanted;
}
