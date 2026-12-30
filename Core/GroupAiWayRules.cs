namespace DungeonSettlersDelvers.Core;

// Where a walk may really end. The game keeps a walk to a taken cell and lets it end on a free cell near it, which it picks itself.
internal static class GroupAiWayRules
{
    // How far around the ordered cell the game looks for a free one.
    internal const int MaxRing = 8;

    // The ordered cell while it is free; else every free cell of the nearest ring around it that has one. The cell the unit stands on
    // counts as none, as the unit may still be sent past it.
    internal static List<(int X, int Y)> Ends((int X, int Y) from, (int X, int Y) to, Func<int, int, bool> free)
    {
        var ends = new List<(int X, int Y)>();
        if (from == to || free(to.X, to.Y))
        {
            ends.Add(to);
            return ends;
        }
        for (var ring = 1; ring <= MaxRing && ends.Count == 0; ring++)
            for (var dy = -ring; dy <= ring; dy++)
                for (var dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                    var cell = (X: to.X + dx, Y: to.Y + dy);
                    if (cell != from && free(cell.X, cell.Y)) ends.Add(cell);
                }
        return ends;
    }

    // The cells still ahead of a unit under way: the one it steps on now (next), which the game takes off the path before the step, then
    // the rest of the path. next counts only right beside the unit; anything else is not its step.
    internal static List<(int X, int Y)> Ahead((int X, int Y) at, (int X, int Y)? next, IEnumerable<(int X, int Y)> path)
    {
        var cells = new List<(int X, int Y)>();
        if (next is { } step && Math.Max(Math.Abs(step.X - at.X), Math.Abs(step.Y - at.Y)) == 1) cells.Add(step);
        cells.AddRange(path);
        return cells;
    }
}
