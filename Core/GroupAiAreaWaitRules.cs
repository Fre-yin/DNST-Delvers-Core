using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The walks of the group AI that wait outside an enemy area as long as it runs, and how long each wait takes. Rules without the game.
internal static class GroupAiAreaWaitRules
{
    internal const string Reach = "reach";
    internal const string Roam = "roam";
    internal const string WalkBack = "walk-back";
    internal const string GatherBack = "gather-back";
    internal const string GatherEdge = "gather-edge";

    private static readonly HashSet<string> Walks = new(StringComparer.Ordinal)
    {
        GroupAiPlayerHandRules.FormationWalk, GroupAiPlayerHandRules.FormationAside, Reach, Roam, WalkBack, GatherBack, GatherEdge, GroupAiHandPlaceRules.BackWalk,
        "stance-back", "stance-in", "stance-return", "stance-taunt",
    };

    // Only while the group AI runs. The walk to somebody in need, to the attacker of a comrade and to a seed or a healer does not wait, nor
    // does the formation while it carries out an order of the player.
    internal static bool Waits(string reason, bool groupAi, bool carriesOrder)
        => groupAi && reason != null && Walks.Contains(reason)
            && !(carriesOrder && reason is (GroupAiPlayerHandRules.FormationWalk or GroupAiPlayerHandRules.FormationAside));

    // Why a walk waits: the unit still steps out of an area, it stands in one and would stay in one, or one lies ahead of it.
    internal const string Dodging = "dodging";
    internal const string Inside = "inside";
    internal const string Ahead = "ahead";

    // Why this walk is held back now, null when it goes out (GroupAiAreaRules.WalkEntersZone). dodging: a step out of an area is under way.
    internal static string Holds(string reason, bool groupAi, bool carriesOrder, bool dodging, (int X, int Y) from, (int X, int Y) to, Func<int, int, bool> inZone)
        => !Waits(reason, groupAi, carriesOrder) ? null
            : dodging ? Dodging
            : !GroupAiAreaRules.WalkEntersZone(from, to, inZone) ? null
            : inZone(from.X, from.Y) ? Inside : Ahead;

    // Whether a step out of an area under way still keeps other walks back: no longer than an area runs that it leaves or
    // that the unit stands in. A step that got stuck holds nobody after that.
    internal static bool KeepsStep(float leftUntil, bool standsInArea, float now) => now < leftUntil || standsInArea;

    // The waits under way, one for each unit. A wait lasts until a walk of the list goes out, or until none was asked for in a while; areas one
    // after another count as one wait, with their number.
    internal sealed class Book
    {
        // So long without the question, the unit no longer wants to go.
        internal const float GapSeconds = 3f;

        private sealed class Wait
        {
            internal readonly List<string> Reasons = new();
            internal readonly HashSet<string> Whys = new(StringComparer.Ordinal);
            internal readonly HashSet<float> Ends = new();
            internal float Since, Last;
        }

        private readonly Dictionary<string, Wait> waits = new(StringComparer.Ordinal);

        internal int Count => waits.Count;

        internal void Clear() => waits.Clear();

        // A walk was held back by an area that runs until then. The line for the first time and for each new cause, null after that.
        internal string Held(string unit, string reason, string why, (int X, int Y) from, (int X, int Y) to, float until, float now)
        {
            if (!waits.TryGetValue(unit, out var wait)) waits[unit] = wait = new Wait { Since = now };
            wait.Last = now;
            wait.Ends.Add(until);
            if (!wait.Reasons.Contains(reason)) wait.Reasons.Add(reason);
            return wait.Whys.Add(why) ? string.Format(CultureInfo.InvariantCulture, "CORE_AI_AREA_WAIT unit={0} reason={1} at={2},{3} to={4},{5} until={6:0.0} why={7}",
                unit, reason, from.X, from.Y, to.X, to.Y, until, why) : null;
        }

        // A walk of the list went out: the wait is over. Null when there was none.
        internal string Sent(string unit, float now) => waits.Remove(unit, out var wait) ? EndLine(unit, wait, now - wait.Since, "sent") : null;

        // The waits nobody asks about any more.
        internal List<string> Dropped(float now)
        {
            var lines = new List<string>();
            foreach (var unit in new List<string>(waits.Keys))
            {
                var wait = waits[unit];
                if (now >= wait.Last && now - wait.Last <= GapSeconds) continue;
                waits.Remove(unit);
                lines.Add(EndLine(unit, wait, wait.Last - wait.Since, "dropped"));
            }
            return lines;
        }

        private static string EndLine(string unit, Wait wait, float seconds, string end)
            => string.Format(CultureInfo.InvariantCulture, "CORE_AI_AREA_WAIT_END unit={0} reason={1} seconds={2:0.0} areas={3} end={4}",
                unit, string.Join("+", wait.Reasons), seconds, wait.Ends.Count, end);
    }
}
