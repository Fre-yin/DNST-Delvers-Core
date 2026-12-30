namespace DungeonSettlersDelvers.Core;

// Whether a member gets to the enemy the player ordered. Out of its reach and on one cell for BlockedSeconds, it does not (the way
// blocked or rooted), and it strikes an enemy it reaches from where it stands meanwhile. It goes back to the ordered one at once when
// that comes into reach, or once the game has a way there for BlockedSeconds; a way back that failed doubles that wait up to
// WaitCap, so it does not go back and forth. Rules without the game.
internal sealed class OrderReach
{
    internal bool Blocked;
    internal int Failed;
    internal (int X, int Y) Cell;
    internal (int X, int Y)? BlockedAt;
    internal float Still;
    internal float Free;
    internal float Last;
    internal bool Seen;
    internal int Distance = int.MaxValue;
    internal string Instead;
}

// Whether a member had a way into this range of an enemy when the game was last asked.
internal readonly struct KnownWay
{
    internal readonly string Foe;
    internal readonly int Range;
    internal readonly bool Way;

    internal KnownWay(string foe, int range, bool way) => (Foe, Range, Way) = (foe, range, way);
}

internal static class GroupAiOrderReachRules
{
    // Whether a member with a task walks: by a move order to a cell it has not reached, or with a way left to go for any other task.
    internal static bool OnItsWay(bool walksToCell, bool hasPath) => walksToCell || hasPath;

    // The answer for a member on its way: the last one for the same enemy and range, else that there is a way until it stands again.
    internal static bool StandingAnswer(KnownWay? last, string foe, int range) => last is not { } known || known.Foe != foe || known.Range != range || known.Way;

    internal const float BlockedSeconds = GroupAiChaseRules.StuckSeconds;
    internal const float WaitCap = 16f;

    // How long the way has to be free before the member tries again.
    internal static float FreeWait(int failed) => Math.Min(WaitCap, BlockedSeconds * (1 << Math.Clamp(failed, 0, 10)));

    // One look. counts: the member is free to walk there now, nothing else holds or occupies it; casts: a skill is under way, the time
    // stands still. wayFree is asked only while blocked.
    internal static void Look(OrderReach reach, bool inReach, (int X, int Y) cell, bool counts, bool casts, double speed, Func<bool> wayFree, float now)
    {
        var passed = !reach.Seen || now < reach.Last ? 0f : now - reach.Last;
        var moved = reach.Seen && cell != reach.Cell;
        reach.Last = now;
        reach.Cell = cell;
        reach.Seen = true;
        if (reach.BlockedAt is { } before && before != cell) (reach.BlockedAt, reach.Failed) = (null, 0);
        if (inReach || moved)
        {
            reach.Still = reach.Free = 0f;
            if (inReach) reach.Failed = 0;
            if (inReach) reach.BlockedAt = null;
            reach.Blocked = false;
            return;
        }
        if (reach.Blocked)
        {
            reach.Free = wayFree() ? reach.Free + passed : 0f;
            if (reach.Free < FreeWait(reach.Failed)) return;
            reach.Blocked = false;
            reach.Still = reach.Free = 0f;
            return;
        }
        if (!counts) reach.Still = 0f;
        else if (!casts) reach.Still += (float)(passed * speed);
        if (reach.Still < BlockedSeconds) return;
        if (reach.BlockedAt == cell) reach.Failed++;
        reach.BlockedAt = cell;
        reach.Blocked = true;
        reach.Still = reach.Free = 0f;
    }

    // The enemy struck meanwhile: the one already struck while the member reaches it, else the nearest it reaches; null for none.
    internal static string Instead(string current, string ordered, IEnumerable<(string Guid, int Distance)> foes, int range)
    {
        string pick = null;
        var nearest = int.MaxValue;
        foreach (var (guid, distance) in foes)
        {
            if (guid == ordered || !GroupAiChaseRules.InReach(distance, range)) continue;
            if (guid == current) return guid;
            if (distance >= nearest) continue;
            nearest = distance;
            pick = guid;
        }
        return pick;
    }

    // Whether a skill of this range goes at that other enemy: not when it reaches the ordered one.
    internal static bool Turns(OrderReach reach, int? range)
        => reach is { Blocked: true, Instead: not null } && !(range is { } cells && GroupAiChaseRules.InReach(reach.Distance, cells));

    internal static string Line(string unit, string target, string step, string instead, int distance, int failed, long tick)
        => FormattableString.Invariant($"CORE_AI_ORDER_REACH unit={unit} target={target} step={step} instead={instead ?? "-"} distance={distance} failed={failed} tick={tick}");
}
