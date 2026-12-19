namespace DungeonSettlersDelvers.Core;

internal static class BanditCampFootprintRules
{
    internal static bool Applies(Guid building, bool onDungeon, bool spawningMarked, ICollection<Guid> marked)
        => building != Guid.Empty && onDungeon && (spawningMarked || (marked != null && marked.Contains(building)));

    internal static (int MinX, int MaxX)? Box(IEnumerable<IReadOnlyList<(int X, int Y)>> lists)
    {
        int min = int.MaxValue, max = int.MinValue;
        foreach (var list in lists)
            foreach (var (x, _) in list ?? Array.Empty<(int X, int Y)>())
            {
                min = Math.Min(min, x);
                max = Math.Max(max, x);
            }
        return min == int.MaxValue ? null : (min, max);
    }

    internal static int MirrorX(int x, int minX, int maxX) => minX + maxX - x;

    internal static List<List<(int X, int Y)>> Mirror(IReadOnlyList<IReadOnlyList<(int X, int Y)>> lists)
    {
        var result = new List<List<(int X, int Y)>>();
        var box = Box(lists);
        foreach (var list in lists)
        {
            var mirrored = new List<(int X, int Y)>();
            foreach (var (x, y) in list ?? Array.Empty<(int X, int Y)>())
                mirrored.Add(box == null ? (x, y) : (MirrorX(x, box.Value.MinX, box.Value.MaxX), y));
            result.Add(mirrored);
        }
        return result;
    }
}
