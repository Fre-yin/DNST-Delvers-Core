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

    // Whether the main tank uses a skill that is ready and reaches an attacker instead of walking to one: it helps on foot only while its
    // taunts cool down. An attacker it stands beside already is not walked to.
    internal static bool BeforeWalk(string action, bool onPick, bool beside, bool mainTank, bool ready)
        => mainTank && ready && (action == "retarget" || (onPick && !beside));

    internal static bool CounterDue(bool forHealer, bool tauntedBefore, float now, float lastAt, float seconds)
        => forHealer || !tauntedBefore || GameClockRules.Elapsed(now, lastAt, seconds);

    internal static bool RangedReachable(int distance, int skillRange, int nearestDistance, bool keep = false)
        => distance <= FocusReachRanged && (distance <= Math.Max(1, skillRange) || keep || nearestDistance > ReachMinEnemyDistance);

    internal static bool RangedInterim(int focusDistance, int skillRange, int nearestDistance)
        => focusDistance > Math.Max(1, skillRange) && nearestDistance <= ReachMinEnemyDistance;

    internal static bool RainOnFocus(int rank, bool inRange) => rank >= 0 && rank <= 1 && inRange;

    // Why the taunt around the caster is wasted, null when it is not: nobody stands in its reach, or every enemy there would break it at once.
    // hits: the game's own look at the area, which also finds a large enemy that only reaches into it.
    internal static string TauntWasted(int inReach, int breaking, bool hits)
        => inReach == 0 ? hits ? null : "nobody" : breaking >= inReach ? "taunt" : null;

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

    // The step's own cell when it is free, else the free cell beside it no farther from the target, the nearest to the member; null for
    // none.
    internal static (int X, int Y)? FreeStep((int X, int Y) from, (int X, int Y) step, (int X, int Y) to, Func<int, int, bool> free)
    {
        if (free(step.X, step.Y)) return step;
        (int X, int Y)? best = null;
        var limit = GroupAiRules.Distance(step.X, step.Y, to.X, to.Y);
        var nearest = int.MaxValue;
        for (var x = step.X - 1; x <= step.X + 1; x++)
            for (var y = step.Y - 1; y <= step.Y + 1; y++)
            {
                var distance = GroupAiRules.Distance(from.X, from.Y, x, y);
                if (distance >= nearest || GroupAiRules.Distance(x, y, to.X, to.Y) > limit || !free(x, y)) continue;
                best = (x, y);
                nearest = distance;
            }
        return best;
    }

    internal static string CounterLine(string unit, string victim, string attacker, string action, string reason, string why, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_COUNTERTANK unit={0} victim={1} attacker={2} action={3} reason={4} why={5} tick={6}",
            unit, victim ?? "-", attacker ?? "-", action, reason ?? "-", why ?? "-", tick);

    internal static string ReachLine(string unit, string action, string target, string to, int distance, int range, int nearest, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_REACH unit={0} action={1} target={2} to={3} distance={4} range={5} nearest={6} tick={7}",
            unit, action, target ?? "-", to ?? "-", distance, range, nearest == int.MaxValue ? -1 : nearest, tick);
}

// The enemies a ranged member found no way to: a walk toward one ended without a step, or there was none to begin with. Each stays closed
// while the member stands where it stood, at most ClosedSeconds.
internal sealed class WayTries
{
    internal const float ClosedSeconds = 3f;

    private readonly Dictionary<string, float> closed = new(StringComparer.Ordinal);
    private (int X, int Y) from;
    private string sentTo;

    // unmoved: the member's last walk ended without a step.
    internal void Look((int X, int Y) at, bool unmoved, float now)
    {
        if (at != from)
        {
            closed.Clear();
            sentTo = null;
        }
        from = at;
        if (sentTo != null && unmoved) Close(sentTo, now);
        sentTo = null;
        foreach (var foe in closed.Keys.ToList())
            if (GameClockRules.Elapsed(now, closed[foe], ClosedSeconds)) closed.Remove(foe);
    }

    internal void Sent(string foe, (int X, int Y) at)
    {
        sentTo = foe;
        from = at;
    }

    internal void Close(string foe, float now) => closed[foe] = now;

    internal bool Closed(string foe) => foe != null && closed.ContainsKey(foe);
}
