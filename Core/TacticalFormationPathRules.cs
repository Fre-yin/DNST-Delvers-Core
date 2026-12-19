namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationPathRules
{
    internal enum Line { Game, Leader, Follower }

    internal const float LeaderWidth = 1.6f, FollowerAlpha = 0.35f;
    // A dash and a gap per world unit along a follower's line.
    internal const int DashPixels = 4;

    internal static HashSet<Guid> Followers(Guid leader, IEnumerable<Guid> placed, Func<Guid, bool> on)
    {
        var result = new HashSet<Guid>();
        if (leader == Guid.Empty || placed == null) return result;
        foreach (var unit in placed)
            if (unit != leader && unit != Guid.Empty && on(unit)) result.Add(unit);
        return result;
    }

    internal static (Guid Leader, HashSet<Guid> Followers) Read(TacticalFormationBook.Set set, IReadOnlyCollection<Guid> present, Func<Guid, bool> on)
    {
        if (!TacticalFormationBook.Apply(set, present, out var leader, out var slots)) return (Guid.Empty, new HashSet<Guid>());
        return (leader, Followers(leader, slots.Select(slot => slot.Unit), on));
    }
    internal static Line LineOf(bool enabled, bool inDungeon, Guid unit, Guid leader, IReadOnlyCollection<Guid> followers)
    {
        if (!enabled || !inDungeon || unit == Guid.Empty || leader == Guid.Empty || followers == null || followers.Count == 0) return Line.Game;
        if (unit == leader) return Line.Leader;
        return followers.Contains(unit) ? Line.Follower : Line.Game;
    }
}
