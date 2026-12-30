namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal const int StanceDistanceDefault = 7;
    internal const int StanceCastDistanceDefault = 5;
    internal const string StanceDistanceKey = "groupai.healer.distance";
    internal const string StanceCastDistanceKey = "groupai.healer.castDistance";
    internal const float StanceQuietSeconds = 3f;
    internal const float StanceOrderSeconds = 1f;
    internal const int StanceBackSteps = 2;
    internal const int StanceInSteps = 8;
    internal const int StanceEmergencySteps = 12;

    internal const double EmergencyHeadShare = 0.3;
    internal const double EmergencyWoundShare = 0.7;

    internal static bool HealerEmergency(double body, double head, double maxHead, double woundBuffer, double maxTotal)
        => body <= 0 || (maxHead > 0 && head <= EmergencyHeadShare * maxHead) || (maxTotal > 0 && woundBuffer >= EmergencyWoundShare * maxTotal);

    internal static int StanceCells(double? value, int fallback)
        => value is { } v && !double.IsNaN(v) && v >= 3 && v <= 10 ? (int)Math.Round(v) : fallback;

    internal static bool StanceMovesHeld(bool held, string mode) => !held || mode == "emergency";

    internal static string HealerStance(int nearestFoe, int distance, bool castPending, bool justCast, bool emergencyUnreached, bool quiet,
        bool tauntApproach = false, bool waitsToCast = false)
        => quiet ? "none"
            : emergencyUnreached ? "emergency"
            : tauntApproach ? "taunt"
            : castPending ? "in"
            : justCast ? "return"
            : waitsToCast ? "hold"
            : nearestFoe < distance - 1 ? "back"
            : "hold";

    internal static bool StancePlayerQuiet(float now, float lastPlayerOrder) => !GameClockRules.Elapsed(now, lastPlayerOrder, StanceQuietSeconds);

    internal const float StanceFightEndSeconds = 3f;

    internal static bool StanceFightOver(bool down, bool inCombat, float outOfCombatFor)
        => down || (!inCombat && outOfCombatFor >= StanceFightEndSeconds);

    internal const int StanceTauntMinDistance = 3;

    internal static bool StanceTauntApproach(bool taunted, int distanceToTaunter, int maxReach)
        => taunted && maxReach > 0 && distanceToTaunter > maxReach;

    // How far a support leaves its place for its healing seed.
    internal const int SeedStepCells = 2;
    // Arrived without having cast, it goes back after this.
    internal const float SeedStepCastSeconds = 2f;
    // After such a step it takes none for the same member for a while.
    internal const float SeedStepRetrySeconds = 5f;
    // A cast just chosen has not begun yet.
    private const float SeedStepBeginSeconds = 0.5f;

    // The cell within SeedStepCells steps from which the seed reaches the member: the fewest steps, then one that is nobody's place, then the
    // farthest from the nearest enemy. No step squeezes through between two taken corners. Null without one.
    internal static (int X, int Y)? SeedStepCell((int X, int Y) from, Func<(int X, int Y), bool> reaches, Func<int, int, bool> free, Func<int, int, bool> place,
        IReadOnlyList<(int X, int Y)> foes)
    {
        var seen = new HashSet<(int X, int Y)> { from };
        var ring = new List<(int X, int Y)> { from };
        for (var step = 1; step <= SeedStepCells; step++)
        {
            var next = new List<(int X, int Y)>();
            foreach (var (x, y) in ring)
                for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    var cell = (X: x + dx, Y: y + dy);
                    if (seen.Contains(cell) || !free(cell.X, cell.Y) || (dx != 0 && dy != 0 && !free(x + dx, y) && !free(x, y + dy))) continue;
                    seen.Add(cell);
                    next.Add(cell);
                }
            (int X, int Y)? best = null;
            var bestRank = (Place: 0, Near: 0);
            foreach (var cell in next)
            {
                var near = int.MaxValue;
                foreach (var foe in foes) near = Math.Min(near, Distance(cell.X, cell.Y, foe.X, foe.Y));
                var rank = (place(cell.X, cell.Y) ? 1 : 0, -near);
                if ((best != null && rank.CompareTo(bestRank) >= 0) || !reaches(cell)) continue;
                best = cell;
                bestRank = rank;
            }
            if (best != null) return best;
            ring = next;
        }
        return null;
    }

    // Whether the support stays out at the cell of its step: until its cast is over, or until none came. since: the cast, else the arrival.
    internal static bool SeedStepWaits(bool cast, float since, bool skillRuns)
        => cast ? skillRuns || since < SeedStepBeginSeconds : since < SeedStepCastSeconds;

    internal static (int Steps, int PassFoes, int MinFoeDistance) StanceApproach(bool emergency, int castDistance)
        => emergency ? (StanceEmergencySteps, 1, 1) : (StanceInSteps, 0, castDistance);
}
