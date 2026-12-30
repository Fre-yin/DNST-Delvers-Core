namespace DungeonSettlersDelvers.Core;

// A healer on its place that an enemy strikes in melee walks to the main tank with it, so that the tank takes it over, and goes back to its
// place afterwards. Rules without the game.
internal static class GroupAiKiteRules
{
    internal const string Walk = "kite-tank";

    // An attack counts this long.
    internal const float StruckSeconds = 2f;
    // An emergency heal that is ready goes first, but the healer waits no longer than this for it.
    internal const float HealSeconds = 2f;
    // How far from the tank it still stops, when no cell beside the tank will do.
    internal const int TankCells = 2;

    // With the group AI a support and a healer without a role, with the formation alone only a member the player made a support.
    internal static bool Kites(TacticalRole role, bool groupAi, bool healerKit) => role == TacticalRole.Support || (groupAi && role == TacticalRole.Neutral && healerKit);

    internal static bool Strikes(bool targetsHealer, int distance, int range, float since) => targetsHealer && distance <= 1 && range <= 1 && since is >= 0f and <= StruckSeconds;

    // Why the healer stays for an enemy that strikes it, null when it goes. tankTaunts: from its place and at once. tankComes: it is at that
    // enemy or on its way to it. secondHelps: a second tank does the same for its rescue. ran: it has walked because of this enemy already, and the enemy has had no other target since.
    internal static string Stays(bool ran, bool tank, bool tauntOnBar, bool beside, bool tankTaunts, bool tankComes, bool secondHelps)
        => ran ? "once" : !tank ? "no-tank" : !tauntOnBar ? "no-taunt" : beside ? "beside" : tankTaunts ? "taunt" : tankComes ? "coming" : secondHelps ? "second" : null;

    // The cell beside the tank, else at TankCells from it: within the grid, next to no other enemy, the shortest way first, then one that is
    // nobody's place, then the farthest from the others, then the straight way. passes: a way may lead over the cell. Null without one, or when it stands on such a cell.
    internal static (int X, int Y)? Cell((int X, int Y) from, (int X, int Y) tank, (int X, int Y) center, IReadOnlyList<(int X, int Y)> others,
        Func<int, int, bool> passes, Func<int, int, bool> free, Func<int, int, bool> place)
    {
        var steps = Steps(from, Math.Max(GroupAiRoleRules.GridReach, GroupAiRules.Distance(from.X, from.Y, center.X, center.Y)), center, passes);
        for (var away = 1; away <= TankCells; away++)
        {
            (int X, int Y)? best = null;
            var bestRank = (int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue);
            for (var x = tank.X - away; x <= tank.X + away; x++)
            for (var y = tank.Y - away; y <= tank.Y + away; y++)
            {
                if (GroupAiRules.Distance(x, y, tank.X, tank.Y) != away || !GroupAiGuardRules.InGrid((x, y), center, 0) || !steps.TryGetValue((x, y), out var way)) continue;
                var near = int.MaxValue;
                foreach (var other in others) near = Math.Min(near, GroupAiRules.Distance(x, y, other.X, other.Y));
                if (near <= 1) continue;
                if ((x, y) == from) return null;
                var rank = (way, place(x, y) ? 1 : 0, -near, GroupAiRules.Manhattan(x, y, from.X, from.Y));
                if (rank.CompareTo(bestRank) >= 0 || !free(x, y)) continue;
                best = (x, y);
                bestRank = rank;
            }
            if (best != null) return best;
        }
        return null;
    }

    // The steps to each cell in reach. No way squeezes through between two shut corners.
    private static Dictionary<(int X, int Y), int> Steps((int X, int Y) from, int reach, (int X, int Y) center, Func<int, int, bool> passes)
    {
        var steps = new Dictionary<(int X, int Y), int> { [from] = 0 };
        var open = new Queue<(int X, int Y)>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                var cell = (X: at.X + dx, Y: at.Y + dy);
                if (steps.ContainsKey(cell) || GroupAiRules.Distance(cell.X, cell.Y, center.X, center.Y) > reach || !passes(cell.X, cell.Y)
                    || (dx != 0 && dy != 0 && !passes(at.X + dx, at.Y) && !passes(at.X, at.Y + dy))) continue;
                steps[cell] = steps[at] + 1;
                open.Enqueue(cell);
            }
        }
        return steps;
    }

    // Whether it goes back: no enemy beside it has attacked it for as long as a tank waits, and it neither walks nor casts. Shots do not count.
    internal static bool GoesBack(bool fight, float now, float since, float lastStruck, bool busy) => !busy && GroupAiRoleRules.GatherEnds(fight, now, since, lastStruck);

    // Whether it is still on its way back, so that the formation fetches it under fire too: not once it is there or an enemy beside it struck it.
    internal static bool StillHome(bool fight, bool order, bool atPlace, float sent, float lastStruck) => fight && !order && !atPlace && lastStruck <= sent;

    internal static string Line(string unit, string step, string foe, string tank, (int X, int Y)? cell, string reason, long tick)
        => $"CORE_AI_KITE unit={unit} step={step} foe={foe ?? "-"} tank={tank ?? "-"} to={(cell is { } at ? at.X + "," + at.Y : "-")} reason={reason ?? "-"} tick={tick}";
}
