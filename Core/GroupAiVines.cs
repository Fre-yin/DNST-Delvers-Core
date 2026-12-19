using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiVines
{
    internal sealed class Pick
    {
        internal IEntity Target;
        internal (int X, int Y) Direction;
        internal bool HitsThreat;
        internal int NearHits;
    }

    internal static Pick Choose(IInMapDataSupplier inMap, Vector2Int from, IReadOnlyList<(IEntity Entity, Vector2Int Position)> near, IEntity threat,
        IReadOnlyList<Vector2Int> friends = null)
        => Choose(inMap, from, near, threat, friends, null, out _);

    internal static Pick Choose(IInMapDataSupplier inMap, Vector2Int from, IReadOnlyList<(IEntity Entity, Vector2Int Position)> near, IEntity threat,
        IReadOnlyList<Vector2Int> friends, HashSet<long> occupied, out string reason)
    {
        reason = "no-hit";
        if (inMap == null || near == null || near.Count == 0) return null;
        var friendCut = false;
        var blockedNear = new bool[1];
        var lines = new List<(bool HitsThreat, int NearHits)>(CoreLineRules.Directions.Count);
        var firsts = new List<IEntity>(CoreLineRules.Directions.Count);
        foreach (var (dx, dy) in CoreLineRules.Directions)
        {
            var cells = new HashSet<long>();
            foreach (var (x, y) in CoreLineRules.DirectionTiles(from.x, from.y, dx, dy, GroupAiRules.VinesRange, (x, y) => Blocked(inMap, x, y, occupied, blockedNear)))
                cells.Add(GroupAiRules.CellKey(x, y));
            var hits = 0;
            var hitsThreat = false;
            IEntity first = null;
            var firstDistance = int.MaxValue;
            foreach (var (entity, position) in near)
            {
                if (entity == null || !cells.Contains(GroupAiRules.CellKey(position.x, position.y))) continue;
                hits++;
                if (threat != null && entity.Pointer == threat.Pointer) hitsThreat = true;
                var distance = GroupAiRules.Distance(from.x, from.y, position.x, position.y);
                if (distance < firstDistance)
                {
                    firstDistance = distance;
                    first = entity;
                }
            }
            var throughFriend = false;
            if (friends != null)
                foreach (var friend in friends)
                    if (friend != from && cells.Contains(GroupAiRules.CellKey(friend.x, friend.y))) throughFriend = true;
            if (throughFriend && hits > 0) friendCut = true;
            lines.Add(GroupAiRules.VinesLineHits(hitsThreat, hits, throughFriend));
            firsts.Add(first);
        }
        var index = GroupAiRules.VinesPick(lines);
        if (index == null)
        {
            reason = GroupAiRules.VinesNoneReason(friendCut, blockedNear[0]);
            return null;
        }
        return new Pick
        {
            Target = lines[index.Value].HitsThreat ? threat : firsts[index.Value],
            Direction = CoreLineRules.Directions[index.Value],
            HitsThreat = lines[index.Value].HitsThreat,
            NearHits = lines[index.Value].NearHits
        };
    }

    internal static bool Provoked(UnitEntity unit)
        => unit != null && CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null;

    private const int ProbeCap = 10;
    private static int probes;

    internal static void Reset() => probes = 0;

    private static bool Blocked(IInMapDataSupplier inMap, int x, int y, HashSet<long> occupied, bool[] blockedNear)
    {
        bool blocked;
        try { blocked = inMap.IsBlocked(new Vector2Int(x, y)); }
        catch (Exception) { return true; }
        if (!blocked) return false;
        var unitCell = occupied != null && occupied.Contains(GroupAiRules.CellKey(x, y));
        if (unitCell && probes < ProbeCap)
        {
            probes++;
            DelversHost.Info(GroupAiRules.VinesProbeLine(x, y));
        }
        if (unitCell) return false;
        blockedNear[0] = true;
        return true;
    }
}
