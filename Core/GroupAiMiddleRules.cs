namespace DungeonSettlersDelvers.Core;

// The group's middle without a formation while the others fight: a member the player steers does not count, so the others go on however
// far it walks. It counts again once it stands near the others' middle or their fight is over, never from far away, so the middle does
// not jump and nobody breaks off. Outside a fight everyone counts. Rules without the game.
internal sealed class GroupMiddle
{
    private readonly HashSet<string> apart = new(StringComparer.Ordinal);
    private float foughtAt = float.NegativeInfinity;

    internal void Reset()
    {
        apart.Clear();
        foughtAt = float.NegativeInfinity;
    }

    // The member stands far from the others since the player steered it there, and the player steers it no more.
    internal bool IsApart(string guid) => apart.Contains(guid);

    // Whether such a member, held from a target it does not reach, walks back to the others instead of standing there: free to act, not
    // forced to attack and no walk of Core's under way.
    internal static bool WalksBack(bool apart, bool freeToAct, bool forced, bool walks) => apart && freeToAct && !forced && !walks;

    internal static string BackLine(string unit, (int X, int Y) from, (int X, int Y) to, long tick)
        => FormattableString.Invariant($"CORE_AI_WALK_BACK unit={unit} from={from.X},{from.Y} to={to.X},{to.Y} tick={tick}");

    // A saved formation counts only while one of the members the player does not steer keeps its place in it. Switched off for all of
    // them it is like none.
    internal static bool InFormation(IEnumerable<MiddleMember> members) => members.Any(member => member.InPlace && !member.Steered);

    // near: how close to the others' middle a member counts again. With nobody left the ones not steered now count, and else everyone.
    internal (int X, int Y)? Of(IReadOnlyList<MiddleMember> members, bool formation, int near, float now)
    {
        if (!formation) foreach (var member in members) if (member.Steered) apart.Add(member.Guid);
        var others = members.Where(member => !apart.Contains(member.Guid)).ToList();
        if (others.Any(member => member.InCombat)) foughtAt = now;
        if (formation || (others.Count > 0 && (now < foughtAt || now - foughtAt >= GroupAiRules.StanceFightEndSeconds)))
        {
            apart.Clear();
            return Mean(members);
        }
        if (others.Count == 0) others = members.Where(member => !member.Steered).ToList();
        if (Mean(others) is not { } middle) return Mean(members);
        foreach (var member in members)
        {
            if (member.Steered || others.Contains(member) || GroupAiRules.Distance(member.Cell.X, member.Cell.Y, middle.X, middle.Y) > near) continue;
            apart.Remove(member.Guid);
            others.Add(member);
        }
        return Mean(others);
    }

    private static (int X, int Y)? Mean(IEnumerable<MiddleMember> members) => GroupAiChaseRules.Middle(members.Select(member => member.Cell).ToList());
}

internal sealed class MiddleMember
{
    internal string Guid { get; init; }
    internal (int X, int Y) Cell { get; init; }
    internal bool Steered { get; init; }
    internal bool InCombat { get; init; }
    // It belongs to the formation in use and its own is switched on.
    internal bool InPlace { get; init; }
}
