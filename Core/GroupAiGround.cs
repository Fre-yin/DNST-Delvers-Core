using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// Whether a member of the group or a bandit can take a cell. The game's search for a free cell counts one with the dead on it as taken,
// although its units walk and stand there. Every walk of the group and of the bandits asks here, those of summons keep the game's search.
internal static class GroupAiGround
{
    private static readonly HashSet<(int X, int Y)> stood = new();
    private static long stoodTick = -1;
    private static int stoodFrame = -1;
    private static IntPtr stoodMap;

    internal static void Reset() => stoodTick = stoodFrame = -1;

    internal static bool Takes(IInMapDataSupplier inMap, int x, int y)
    {
        var cell = new Vector2Int(x, y);
        return GroupAiSeedCellRules.CanStand(inMap.GetNearMovablePosition(cell) == cell, () => Of(inMap, cell), () => Stood(inMap).Contains((x, y)));
    }

    // Whether it can take the cell only because the dead do not count.
    internal static bool OverDead(IInMapDataSupplier inMap, Vector2Int cell) => inMap.GetNearMovablePosition(cell) != cell && Takes(inMap, cell.x, cell.y);

    // Whether a way may lead over the cell, whoever stands or lies on it: units walk past each other and stop on a free cell.
    internal static bool Passes(IInMapDataSupplier inMap, int x, int y) => Of(inMap, new Vector2Int(x, y)) != GroupAiSeedCellRules.Ground.Shut;

    internal static GroupAiSeedCellRules.Ground Of(IInMapDataSupplier inMap, Vector2Int cell)
        => GroupAiSeedCellRules.GroundOf(inMap.GetGrid(cell) == null || inMap.IsBlocked(cell), inMap.IsOccupied(cell, false), inMap.GetNearMovablePosition(cell) == cell);

    // Every cell a living unit holds, a large one all of its cells, and one that lies unconscious too. Read once for all decisions of the
    // same moment on this map; a fight may run on another one than the shown.
    internal static HashSet<(int X, int Y)> Stood(IInMapDataSupplier inMap)
    {
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        if (tick == stoodTick && Time.frameCount == stoodFrame && inMap.Pointer == stoodMap) return stood;
        stood.Clear();
        Reset();
        var units = inMap.GetAliveUnitsOnMap();
        for (var n = 0; units != null && n < units.Count; n++)
        {
            var unit = units[n];
            if (unit == null || unit.IsDead) continue;
            var at = inMap.GetLogicalPosition(unit.Guid);
            stood.Add((at.x, at.y));
            var held = inMap.GetOccupyPositions(unit.Guid);
            for (var i = 0; held != null && i < held.Count; i++) stood.Add((held[i].x, held[i].y));
        }
        (stoodTick, stoodFrame, stoodMap) = (tick, Time.frameCount, inMap.Pointer);
        return stood;
    }
}
