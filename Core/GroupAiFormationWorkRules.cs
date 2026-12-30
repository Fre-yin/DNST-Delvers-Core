using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Which work the formation leaves a member at, and for how long (GroupAiFormationWork). Pure, for the tests.
internal static class GroupAiFormationWorkRules
{
    // The reason in CORE_AI_FORMATION_SKIP.
    internal const string Why = "work";
    // Without work for longer than this the member goes to its place: the way from one plant to the next is no end of the work.
    internal const float IdleSeconds = 3f;
    internal const int LogCap = 400;

    // The game's TaskType: picking up; building, bringing material, tearing down; harvesting, gathering, logging, mining. In the dungeon
    // they come from the player's orders, picking up also from the automatic pick-up the player switched on.
    internal static bool IsWork(int taskType) => taskType is 101 or (>= 110 and <= 112) or (>= 150 and <= 153);

    // sinceWork: seconds since the member was last seen at work, null when it was not.
    internal static bool Stays(bool fight, bool leaderLed, float? sinceWork) => !fight && !leaderLed && sinceWork <= IdleSeconds;

    // Why the member no longer stays: a fight, the leader sent on, another reason that keeps it from its place, a new order, or no work left.
    internal static string EndReason(string skip, bool fight, bool leaderLed, bool worked)
        => fight ? "fight" : leaderLed ? "leader" : skip ?? (worked ? "idle" : "order");

    internal static string Line(string unit, bool leader, int? work, string end, (int X, int Y) at, (int X, int Y) center, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FORMATION_WORK unit={0} role={1} state={2} {3} at={4},{5} center={6},{7} tick={8}",
            unit, leader ? "leader" : "member", work != null ? "stays" : "ends", work != null ? "type=" + work : "why=" + end, at.X, at.Y, center.X, center.Y, tick);
}
