using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// A healer with a member in an emergency in reach and a heal that is ready heals before anything else it would do of its own accord: before
// it steps back from an enemy and before a strike that has not begun. Rules without the game.
internal static class GroupAiHealFirstRules
{
    // A strike gave way and no heal came of it: the next one starts, and none gives way for this long.
    internal const float AgainSeconds = 2f;

    internal const string Step = "step";
    internal const string Strike = "strike";
    internal const string Walk = "walk";
    internal const string Back = "back";

    // Where a strike or its walk gave way: on the way, when the game went on with a walk that had ended, or at its start.
    internal const string UnderWay = "under-way";
    internal const string Resumed = "resumed";
    internal const string Start = "start";

    // Whether the step back waits for the heal. due: it would go out now. late: the choice was made already and brought no heal.
    internal static bool Waits(string mode, bool due, bool late) => mode == "back" && due && !late;

    // Whether the choice made instead of the step back is a rescue. role: the player's role chose it ahead of all else for a support.
    internal static bool Rescues(string skill, bool role) => role || (skill != null && GroupAiRules.HealSkills.Contains(skill));

    // Whether a chosen strike gives way: not one that has begun, not the player's or a taunt's (ordered), and not a heal.
    internal static bool GivesWay(bool led, bool ordered, bool begun, string skill, bool hostile)
        => led && !ordered && !begun && hostile && !string.IsNullOrEmpty(skill) && !GroupAiRules.HealSkills.Contains(skill);

    // gave: what gave way to the heal; "back" when no heal came and the healer steps back after all.
    internal static string Line(string unit, string gave, string member, float share, string skill, string at, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_HEAL_FIRST unit={0} gave={1} for={2} share={3:0.00} skill={4} at={5} tick={6}",
            unit, gave, member ?? "-", share, string.IsNullOrEmpty(skill) ? "-" : skill, at ?? "-", tick);
}

// When a healer's strike may give way. The end of a walk stops the feet only, the chosen strike stays and the game walks on: that walk is
// refused once as well, which makes the healer choose again. Then nothing gives way for AgainSeconds, so it never stands for a heal that
// does not come.
internal sealed class HealFirstTurns
{
    private readonly Dictionary<string, (float At, bool Ended)> gave = new(StringComparer.Ordinal);

    internal void Clear() => gave.Clear();

    // Where the healer's strike would give way now, null when it goes on. underWay: its walk is running.
    internal string At(string unit, bool underWay, float now)
    {
        if (!gave.TryGetValue(unit, out var last) || GameClockRules.Elapsed(now, last.At, GroupAiHealFirstRules.AgainSeconds))
            return underWay ? GroupAiHealFirstRules.UnderWay : GroupAiHealFirstRules.Start;
        return last.Ended && !underWay ? GroupAiHealFirstRules.Resumed : null;
    }

    // It gave way at the place At named.
    internal void Took(string unit, string at, float now) => gave[unit] = (now, at == GroupAiHealFirstRules.UnderWay);

    // The healer chooses anew: what it walks to from here on is a new choice.
    internal void Chose(string unit)
    {
        if (gave.TryGetValue(unit, out var last)) gave[unit] = (last.At, false);
    }
}
