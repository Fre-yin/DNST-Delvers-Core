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

    internal static (int Steps, int PassFoes, int MinFoeDistance) StanceApproach(bool emergency, int castDistance)
        => emergency ? (StanceEmergencySteps, 1, 1) : (StanceInSteps, 0, castDistance);
}
