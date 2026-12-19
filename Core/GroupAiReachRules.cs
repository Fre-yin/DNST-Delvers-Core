using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiReachRules
{
    internal const float CounterSecondsDefault = 8f;
    internal const string CounterSecondsKey = "groupai.shield.counterSeconds";
    internal const float CounterShare = 0.35f;
    internal const float CounterHoldSeconds = 1f;
    internal const int FocusReachRanged = 8;
    internal const int ReachMinEnemyDistance = 3;
    internal const int ReachSteps = 2;

    internal static float CounterSeconds(double? setting)
        => setting is double value && value >= 1 && value <= 60 ? (float)value : CounterSecondsDefault;

    internal static string CounterVictim(string healer, IReadOnlyList<(string Guid, float Share, int Attackers)> allies)
    {
        if (allies == null) return null;
        string low = null;
        var lowShare = float.MaxValue;
        foreach (var ally in allies)
        {
            if (ally.Attackers <= 0) continue;
            if (ally.Guid == healer) return ally.Guid;
            if (ally.Share < CounterShare && ally.Share < lowShare)
            {
                low = ally.Guid;
                lowShare = ally.Share;
            }
        }
        return low;
    }

    internal static (string Action, string Why) CounterAction(bool tauntFree, bool inTauntReach, bool tauntDue, float onVictimSeconds, bool onPick,
        bool onOtherAttacker)
    {
        if (tauntFree && inTauntReach && tauntDue) return ("taunt", "taunt");
        if (onPick) return ("wait", "on-attacker");
        if (onOtherAttacker) return onVictimSeconds >= CounterHoldSeconds ? ("retarget", "switch") : ("wait", "hold");
        return ("retarget", "free");
    }

    internal static bool CounterDue(bool forHealer, bool tauntedBefore, float now, float lastAt, float seconds)
        => forHealer || !tauntedBefore || GameClockRules.Elapsed(now, lastAt, seconds);

    internal static bool RangedReachable(int distance, int skillRange, int nearestDistance, bool keep = false)
        => distance <= FocusReachRanged && (distance <= Math.Max(1, skillRange) || keep || nearestDistance > ReachMinEnemyDistance);

    internal static bool RangedInterim(int focusDistance, int skillRange, int nearestDistance)
        => focusDistance > Math.Max(1, skillRange) && nearestDistance <= ReachMinEnemyDistance;

    internal static bool RainOnFocus(int rank, bool inRange) => rank >= 0 && rank <= 1 && inRange;

    internal static bool TauntWasted(int inReach, int breaking) => inReach > 0 && breaking >= inReach;

    internal static int TauntReach(int areaRadius) => Math.Max(1, areaRadius);

    internal static bool InTauntReach(int manhattan, int areaRadius) => manhattan <= TauntReach(areaRadius);

    internal static bool KiteAllowed(int capableHostiles) => capableHostiles > 0;

    internal static string ReachAction(bool hasTarget, int targetDistance, int kitRange, int nearestDistance)
    {
        if (!hasTarget || targetDistance <= Math.Max(1, kitRange)) return "none";
        if (nearestDistance <= ReachMinEnemyDistance) return "blocked";
        return "walk";
    }

    internal static (int X, int Y) ReachStep(int fromX, int fromY, int toX, int toY, int kitRange)
    {
        var distance = Math.Max(Math.Abs(toX - fromX), Math.Abs(toY - fromY));
        var steps = Math.Min(ReachSteps, Math.Max(0, distance - Math.Max(1, kitRange)));
        var x = fromX;
        var y = fromY;
        for (var i = 0; i < steps; i++)
        {
            x += Math.Sign(toX - x);
            y += Math.Sign(toY - y);
        }
        return (x, y);
    }

    internal static string CounterLine(string unit, string victim, string attacker, string action, string reason, string why, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_COUNTERTANK unit={0} victim={1} attacker={2} action={3} reason={4} why={5} tick={6}",
            unit, victim ?? "-", attacker ?? "-", action, reason ?? "-", why ?? "-", tick);

    internal static string ReachLine(string unit, string action, string target, string to, int distance, int range, int nearest, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_REACH unit={0} action={1} target={2} to={3} distance={4} range={5} nearest={6} tick={7}",
            unit, action, target ?? "-", to ?? "-", distance, range, nearest == int.MaxValue ? -1 : nearest, tick);
}
