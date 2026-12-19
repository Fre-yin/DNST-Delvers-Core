namespace DungeonSettlersDelvers.Core;

internal readonly struct BanditCampAnchor
{
    internal BanditCampAnchor(int minX, int minY, int maxX, int maxY)
    {
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
    }

    internal int MinX { get; }
    internal int MinY { get; }
    internal int MaxX { get; }
    internal int MaxY { get; }
}

internal readonly struct BanditCampWrite
{
    internal BanditCampWrite(int x, int y, BanditCampTerrain terrain)
    {
        X = x;
        Y = y;
        Terrain = terrain;
    }

    internal int X { get; }
    internal int Y { get; }
    internal BanditCampTerrain Terrain { get; }
}

internal sealed class BanditCampPlan
{
    private BanditCampPlan(string reason) => Reason = reason;

    private BanditCampPlan(BanditCampSide side, int length, int campOriginX, int campOriginY, int exitX, int exitY,
        IReadOnlyList<(int X, int Y)> corridor, IReadOnlyList<(int X, int Y)> joint, IReadOnlyList<BanditCampWrite> writes)
    {
        Side = side;
        Length = length;
        CampOriginX = campOriginX;
        CampOriginY = campOriginY;
        ExitX = exitX;
        ExitY = exitY;
        Corridor = corridor;
        Joint = joint;
        Writes = writes;
    }

    internal static BanditCampPlan Failed(string reason) => new(reason);

    internal static BanditCampPlan Found(BanditCampSide side, int length, int campOriginX, int campOriginY, int exitX, int exitY,
        IReadOnlyList<(int X, int Y)> corridor, IReadOnlyList<(int X, int Y)> joint, IReadOnlyList<BanditCampWrite> writes)
        => new(side, length, campOriginX, campOriginY, exitX, exitY, corridor, joint, writes);

    internal string Reason { get; }
    internal bool IsPlaced => Reason == null;
    internal BanditCampSide Side { get; }
    internal int Length { get; }
    internal int CampOriginX { get; }
    internal int CampOriginY { get; }
    internal int ExitX { get; }
    internal int ExitY { get; }
    internal IReadOnlyList<(int X, int Y)> Corridor { get; }
    internal IReadOnlyList<(int X, int Y)> Joint { get; }
    internal IReadOnlyList<BanditCampWrite> Writes { get; }
}

internal static class BanditCampPlacement
{
    internal const int CorridorHeight = 2, MinLength = 4, MaxLength = 40;

    internal const string NoSpace = "no-space";
    internal const string NoExit = "no-exit";

    private sealed class Shape
    {
        internal int Length;
        internal int FromX, ToX, FromY, ToY;
        internal int CampX;
        internal readonly List<BanditCampWrite> Writes = new();
        internal readonly List<BanditCampWrite> JointWrites = new();
        internal readonly List<(int X, int Y)> Strip = new();
        internal readonly List<(int X, int Y)> Joint = new();
    }

    internal static BanditCampPlan Place(BanditCampRoom room, BanditCampAnchor anchor, bool[,] isVoid, bool wholeRect = false, int maxLength = MaxLength,
        Func<BanditCampPlan, bool> accept = null)
    {
        var exit = BanditCampLayout.ExitOf(room);
        if (exit == null || exit.Value.Row + CorridorHeight > room.Height) return BanditCampPlan.Failed(NoExit);
        var shapes = ShapesOf(room, exit.Value, maxLength);
        foreach (var bottom in RowsFromMiddle(anchor))
            for (var length = MinLength; length <= maxLength; length++)
            {
                var plan = TryPlace(room, exit.Value, shapes[length], anchor, bottom, isVoid, wholeRect);
                if (plan != null && (accept == null || accept(plan))) return plan;
            }
        return BanditCampPlan.Failed(NoSpace);
    }

    internal static List<int> RowsFromMiddle(BanditCampAnchor anchor)
    {
        var rows = new List<int>();
        for (var y = anchor.MinY; y + CorridorHeight - 1 <= anchor.MaxY; y++) rows.Add(y);
        var middle = anchor.MinY + anchor.MaxY;
        rows.Sort((a, b) => DistanceKey(a, middle).CompareTo(DistanceKey(b, middle)));
        return rows;
    }

    private static int DistanceKey(int bottom, int anchorMiddle)
    {
        var offset = 2 * bottom + CorridorHeight - 1 - anchorMiddle;
        return Math.Abs(offset) * 2 + (offset > 0 ? 1 : 0);
    }

    private static Shape[] ShapesOf(BanditCampRoom room, BanditCampExit exit, int maxLength)
    {
        var shapes = new Shape[maxLength + 1];
        for (var length = MinLength; length <= maxLength; length++) shapes[length] = ShapeOf(room, exit, length);
        return shapes;
    }

    private static Shape ShapeOf(BanditCampRoom room, BanditCampExit exit, int length)
    {
        var right = exit.Side == BanditCampSide.Right;
        var unionWidth = room.Width + length;
        var shape = new Shape
        {
            Length = length,
            CampX = right ? 0 : length,
            FromX = right ? -BanditCampLayout.RoofRing : 0,
            ToX = right ? unionWidth - 1 : unionWidth + BanditCampLayout.RoofRing - 1,
            FromY = -BanditCampLayout.RoofRing,
            ToY = room.Height + BanditCampLayout.SideRows + BanditCampLayout.RoofRing - 1,
        };
        AddFramedWrites(shape, BanditCampLayout.Frame(UnionWithCorridor(room, exit, length, shape.CampX)));
        AddStripAndJoint(shape, exit, right ? room.Width : 0, right ? unionWidth : -BanditCampLayout.RoofRing, length);
        return shape;
    }

    private static BanditCampCell[,] UnionWithCorridor(BanditCampRoom room, BanditCampExit exit, int length, int campX)
    {
        var union = new BanditCampCell[room.Width + length, room.Height];
        for (var x = 0; x < room.Width; x++)
            for (var y = 0; y < room.Height; y++)
                union[campX + x, y] = room.Cells[x, y];
        BanditRoomFeatureRules.GroundUnderBridges(union, room.Features, campX);
        var stripX = exit.Side == BanditCampSide.Right ? room.Width : 0;
        for (var i = 0; i < length; i++)
            for (var row = 0; row < CorridorHeight; row++)
                union[stripX + i, exit.Row + row] = BanditCampCell.Grass;
        return union;
    }

    private static void AddFramedWrites(Shape shape, BanditCampFramed framed)
    {
        for (var x = shape.FromX; x <= shape.ToX; x++)
            for (var y = shape.FromY; y <= shape.ToY; y++)
            {
                var fx = x + framed.OffsetX;
                var fy = y + framed.OffsetY;
                if (framed.Grid[fx, fy] == BanditCampLayout.GridVoid) continue;
                shape.Writes.Add(new BanditCampWrite(x, y, new BanditCampTerrain(framed.Grid[fx, fy], framed.Low[fx, fy], framed.High[fx, fy])));
            }
    }

    private static void AddStripAndJoint(Shape shape, BanditCampExit exit, int stripX, int jointX, int length)
    {
        var ground = BanditCampLayout.TerrainOf(BanditCampCell.Grass);
        for (var row = 0; row < CorridorHeight; row++)
        {
            for (var i = 0; i < length; i++) shape.Strip.Add((stripX + i, exit.Row + row));
            for (var i = 0; i < BanditCampLayout.RoofRing; i++)
            {
                shape.Joint.Add((jointX + i, exit.Row + row));
                shape.JointWrites.Add(new BanditCampWrite(jointX + i, exit.Row + row, ground));
            }
        }
    }

    private static BanditCampPlan TryPlace(BanditCampRoom room, BanditCampExit exit, Shape shape, BanditCampAnchor anchor, int bottom, bool[,] isVoid,
        bool wholeRect)
    {
        var length = shape.Length;
        var right = exit.Side == BanditCampSide.Right;
        var campX = right ? anchor.MinX - BanditCampLayout.RoofRing - length - room.Width : anchor.MaxX + BanditCampLayout.RoofRing + 1 + length;
        var originX = campX - shape.CampX;
        var originY = bottom - exit.Row;
        var free = wholeRect
            ? RectIsVoid(isVoid, originX + shape.FromX, originY + shape.FromY, originX + shape.ToX, originY + shape.ToY)
            : WritesAreVoid(isVoid, shape.Writes, originX, originY);
        if (!free) return null;
        var joint = Moved(shape.Joint, originX, originY);
        if (!OnMap(isVoid, joint)) return null;
        var exitX = campX + (right ? room.Width - 1 : 0);
        return BanditCampPlan.Found(exit.Side, length, campX, originY, exitX, originY + exit.Row,
            Moved(shape.Strip, originX, originY), joint, MovedWrites(shape, originX, originY));
    }

    private static bool RectIsVoid(bool[,] isVoid, int fromX, int fromY, int toX, int toY)
    {
        if (fromX < 0 || fromY < 0 || toX >= isVoid.GetLength(0) || toY >= isVoid.GetLength(1)) return false;
        for (var x = fromX; x <= toX; x++)
            for (var y = fromY; y <= toY; y++)
                if (!isVoid[x, y]) return false;
        return true;
    }

    private static bool WritesAreVoid(bool[,] isVoid, List<BanditCampWrite> writes, int dx, int dy)
    {
        int width = isVoid.GetLength(0), height = isVoid.GetLength(1);
        foreach (var write in writes)
        {
            int x = write.X + dx, y = write.Y + dy;
            if (x < 0 || y < 0 || x >= width || y >= height || !isVoid[x, y]) return false;
        }
        return true;
    }

    private static bool OnMap(bool[,] isVoid, List<(int X, int Y)> cells)
    {
        foreach (var (x, y) in cells)
            if (x < 0 || y < 0 || x >= isVoid.GetLength(0) || y >= isVoid.GetLength(1)) return false;
        return true;
    }

    private static List<(int X, int Y)> Moved(List<(int X, int Y)> cells, int dx, int dy)
    {
        var moved = new List<(int X, int Y)>(cells.Count);
        foreach (var (x, y) in cells) moved.Add((x + dx, y + dy));
        return moved;
    }

    private static List<BanditCampWrite> MovedWrites(Shape shape, int dx, int dy)
    {
        var writes = new List<BanditCampWrite>(shape.Writes.Count + shape.JointWrites.Count);
        foreach (var write in shape.Writes) writes.Add(new BanditCampWrite(write.X + dx, write.Y + dy, write.Terrain));
        foreach (var write in shape.JointWrites) writes.Add(new BanditCampWrite(write.X + dx, write.Y + dy, write.Terrain));
        return writes;
    }
}
