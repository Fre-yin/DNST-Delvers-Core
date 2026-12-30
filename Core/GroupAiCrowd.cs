using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// An enemy the game finds no way to can be shut off by walls, or only crowded: every cell around it is taken by units for now. Which of
// the two it is, by the game's own map of connected cells, which knows walls and no units. Asked again only after AskSeconds for each
// member and enemy.
internal static class GroupAiCrowd
{
    private const float AskSeconds = 1f;

    private static readonly Dictionary<(Guid Member, Guid Foe), (float At, bool Crowded)> answers = new();

    internal static void Reset() => answers.Clear();

    // True when cells without a wall lead into the range of the enemy. While the game builds its map anew the last answer stays, and
    // without one the enemy counts as crowded: the member goes on as if the way were there.
    internal static bool Crowded(UnitEntity member, UnitEntity foe, int range) => Crowded(member, foe.Cast<IEntity>(), range);

    internal static bool Crowded(UnitEntity member, IEntity foe, int range)
    {
        var pair = (CoreGame.GuidOf(member), Guid.Parse(foe.Guid.ToString()));
        var now = GameClock.Now;
        var asked = answers.TryGetValue(pair, out var last);
        if (asked && now >= last.At && now - last.At < AskSeconds) return last.Crowded;
        var inMap = CoreGame.InMap;
        if (inMap == null) return false;
        var from = inMap.GetLogicalPosition(member.Guid);
        if (!inMap.IsSameRegion(from, from)) return !asked || last.Crowded;
        var crowded = GroupAiRoleRules.LeadsInto(Cells(inMap, foe), range, (x, y) => inMap.IsSameRegion(from, new Vector2Int(x, y)));
        answers[pair] = (now, crowded);
        return crowded;
    }

    // Whether nobody stands on one of the cells the enemy is struck from. The game's answer alone does not tell: a member on its way is not
    // asked for and counts as if the way were there (GroupAiOrderReach.CanGetTo). While the game builds its map anew there is a free one.
    internal static bool HasFreeCell(UnitEntity member, IEntity foe, int range)
    {
        var inMap = CoreGame.InMap;
        if (inMap == null) return false;
        var from = inMap.GetLogicalPosition(member.Guid);
        if (!inMap.IsSameRegion(from, from)) return true;
        var taken = new HashSet<(int X, int Y)>();
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && unit.Guid != member.Guid) taken.UnionWith(Cells(inMap, unit.Cast<IEntity>()));
        return GroupAiRoleRules.LeadsInto(Cells(inMap, foe), range, (x, y) => !taken.Contains((x, y)) && inMap.IsSameRegion(from, new Vector2Int(x, y)));
    }

    internal static List<(int X, int Y)> Cells(IInMapDataSupplier inMap, IEntity foe)
    {
        var cells = new List<(int X, int Y)>();
        var held = inMap.GetOccupyPositions(foe.Guid);
        for (var i = 0; held != null && i < held.Count; i++) cells.Add((held[i].x, held[i].y));
        if (cells.Count > 0) return cells;
        var at = inMap.GetLogicalPosition(foe.Guid);
        cells.Add((at.x, at.y));
        return cells;
    }
}
