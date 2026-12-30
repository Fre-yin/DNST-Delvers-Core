namespace DungeonSettlersDelvers.Core;

// A narrow cell: with something standing on it for good, cells beside it that are free now can no longer reach each other. A way around
// of a few cells is enough for it not to count. Rules without the game.
internal static class GroupAiNarrowRules
{
    // How far from the cell the way around may lead.
    internal const int AroundCells = 3;

    private static readonly (int X, int Y)[] Steps = { (-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1) };

    // walkable: neither a wall nor a building; whoever stands there walks on and does not count.
    internal static bool Closes((int X, int Y) cell, Func<int, int, bool> walkable)
    {
        var free = new HashSet<(int X, int Y)>();
        for (var x = cell.X - AroundCells; x <= cell.X + AroundCells; x++)
            for (var y = cell.Y - AroundCells; y <= cell.Y + AroundCells; y++)
                if ((x, y) != cell && walkable(x, y)) free.Add((x, y));
        var beside = new List<(int X, int Y)>();
        foreach (var step in Steps)
            if (CanStep(cell, step, free)) beside.Add((cell.X + step.X, cell.Y + step.Y));
        if (beside.Count < 2) return false;
        var reached = Reached(beside[0], free);
        foreach (var next in beside)
            if (!reached.Contains(next)) return true;
        return false;
    }

    private static HashSet<(int X, int Y)> Reached((int X, int Y) from, HashSet<(int X, int Y)> free)
    {
        var reached = new HashSet<(int X, int Y)> { from };
        var open = new Queue<(int X, int Y)>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            var at = open.Dequeue();
            foreach (var step in Steps)
                if (CanStep(at, step, free) && reached.Add((at.X + step.X, at.Y + step.Y))) open.Enqueue((at.X + step.X, at.Y + step.Y));
        }
        return reached;
    }

    // A diagonal step counts only past two free cells, so a doubtful way counts as closed.
    private static bool CanStep((int X, int Y) at, (int X, int Y) step, HashSet<(int X, int Y)> free)
        => free.Contains((at.X + step.X, at.Y + step.Y))
           && (step.X == 0 || step.Y == 0 || (free.Contains((at.X + step.X, at.Y)) && free.Contains((at.X, at.Y + step.Y))));
}
