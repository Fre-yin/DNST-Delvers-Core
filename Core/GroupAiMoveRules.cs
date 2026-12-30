namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    // Half a second after the order the task in the unit's brain is noted (task=).
    internal const int MoveProbeTicks = 30;

    internal static int MoveDeadlineTicks(int cells) => Math.Min(60 + 60 * Math.Max(0, cells), 1200);

    internal static bool MoveArrived(int distance, int startDistance, bool exact = false)
        => distance == 0 || (!exact && distance == 1 && startDistance >= 2);

    // Without a step off the start cell within MoveBlockTicks (1.5 s) the move counts as blocked.
    internal const int MoveBlockTicks = 90;

    internal static string MoveResult(int distance, int startDistance, long elapsed, int deadline, int moved, bool held, bool lost, bool exact = false)
    {
        if (MoveArrived(distance, startDistance, exact)) return "arrived";
        if (held) return "held";
        if (lost) return "interrupted";
        if (moved == 0 && elapsed >= MoveBlockTicks) return "blocked";
        if (elapsed < deadline) return null;
        return "timeout";
    }

    internal const double SlowedBelow = 0.995;

    internal static bool Slowed(double speed) => speed < SlowedBelow;

    internal const string VinesSkill = "SKILL_ClingingVines";
    internal const string RainSkill = "SKILL_ArrowRain";

    internal const int VinesRange = 7;

    internal const int VinesNearCells = 3;

    internal static bool VinesAllowed(bool free, bool provoked) => free && !provoked;

    internal static string VinesNoneReason(bool friendCut, bool blocked) => friendCut ? "friend" : blocked ? "blocked" : "no-hit";

    internal static bool RecentHit(float now, float at, float window) => now >= at && now - at <= window;

    internal static int? VinesPick(IReadOnlyList<(bool HitsThreat, int NearHits)> lines)
    {
        int? best = null;
        for (var i = 0; lines != null && i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.NearHits <= 0) continue;
            if (best == null)
            {
                best = i;
                continue;
            }
            var held = lines[best.Value];
            if (line.HitsThreat != held.HitsThreat ? line.HitsThreat : line.NearHits > held.NearHits) best = i;
        }
        return best;
    }

    internal static int KiteStepFor(double speed, int full)
        => speed <= 0.5 ? 1 : Slowed(speed) ? Math.Max(1, full - 1) : full;

    // The game's movement modifier (StatType.MovementSpeedPerModifier: Slow -30, Limping -40, in percent or as
    // a fraction) as a factor for the deadline's clock; 1 without a value, 0.2 to 2.
    internal static double MoveSpeedFactor(double perModifier)
    {
        if (double.IsNaN(perModifier) || double.IsInfinity(perModifier)) return 1.0;
        var fraction = Math.Abs(perModifier) >= 1.0 ? perModifier / 100.0 : perModifier;
        return Math.Clamp(1.0 + fraction, 0.2, 2.0);
    }

    internal static bool MoveHolds(bool open, long elapsed, int deadline) => open && elapsed >= 0 && elapsed < deadline;

    internal static bool CoreVinesHits(int otherFaction) => otherFaction is 1 or 2;

    internal static (bool HitsThreat, int NearHits) VinesLineHits(bool hitsThreat, int nearHits, bool throughFriend)
        => throughFriend ? (false, 0) : (hitsThreat, nearHits);
}
