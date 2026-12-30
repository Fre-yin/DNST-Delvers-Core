namespace DungeonSettlersDelvers.Core;

// When enemies that have not noticed the group are left asleep (GroupAiSleepers): only while an enemy that is awake counts for the group.
// The game counts a fight from the moment an enemy comes into view, also when none of them has noticed anybody.
internal static class GroupAiSleepersRules
{
    // Whether an enemy fights. One that has only just noticed the group is still surprised: it loses sight of a member that steps back and is
    // unaware again, so it ends the choice of nobody. One that fought a moment ago and is surprised anew still fights.
    internal static bool Fights(bool inCombat, bool surprised, float now, float foughtAt) => inCombat || (surprised && Recent(now, foughtAt));

    // Whether an enemy that is awake counts: it fights and the player sees it near a member, or it has just struck one from farther away or unseen.
    internal static bool CountsAwake(bool fights, int distance, bool seen, float now, float struckAt)
        => (fights && GroupAiFightStartRules.InSight(distance, seen)) || Recent(now, struckAt);

    private static bool Recent(float now, float at) => now >= at && now - at <= GroupAiFightStartRules.HitSeconds;

    // Whether an unaware or surprised enemy is a target like any other: nobody is awake, and the player sees it near a member that stands in the grid.
    // A member gone beyond the grid does not count, so the group is not drawn from one group of sleepers to the next.
    internal static bool IsTarget(bool anyAwake, int distance, bool seen) => !anyAwake && GroupAiFightStartRules.InSight(distance, seen);

    // Whether a member may go for such a sleeper: for one in the grid, beyond it only one that strikes from afar, which stays in the grid.
    internal static bool GoesFor(bool inGrid, bool fromAfar) => inGrid || fromAfar;

    internal const int LogCap = 400;

    // Nobody is awake: the nearest target, and how many of the targets are surprised and how many unaware. again: only these numbers changed.
    internal static string Line(string foe, int distance, int count, int surprised, bool again, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_AI_ASLEEP action={0} foe={1} distance={2} foes={3} surprised={4} unaware={5} tick={6}",
            again ? "states" : "nobody-awake", foe, distance, count, surprised, count - surprised, tick);

    // The enemy that ended this, its state, and whether it stands near or has struck a member.
    internal static string AwakeLine(string foe, int distance, bool inCombat, bool near, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_AI_ASLEEP action=awake foe={0} distance={1} state={2} why={3} tick={4}",
            foe, distance, inCombat ? "fights" : "surprised", near ? "near" : "struck", tick);
}
