namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationRules
{
    internal const int GridSize = 9;
    internal const int MaxOffset = GridSize / 2;

    internal const float TurnSeconds = 0.5f;
    internal const double IgnoredTurnDegrees = 45.0;

    // A blocked place falls back to a free cell within this many cells of it (step 1 of Place).
    internal const int FallbackRadius = 2;
    internal const int LeaderSearchRadius = 4;

    // The eight directions on the map, clockwise from north. The game's logical cells grow to the north and the east.
    internal enum Facing
    {
        North = 0,
        NorthEast = 1,
        East = 2,
        SouthEast = 3,
        South = 4,
        SouthWest = 5,
        West = 6,
        NorthWest = 7
    }

    internal readonly struct Slot
    {
        internal Slot(Guid unit, int x, int y)
        {
            Unit = unit;
            X = Math.Clamp(x, -MaxOffset, MaxOffset);
            Y = Math.Clamp(y, -MaxOffset, MaxOffset);
        }

        internal Guid Unit { get; }
        internal int X { get; }
        internal int Y { get; }
    }

    internal static (int X, int Y) Step(Facing facing) => facing switch
    {
        Facing.North => (0, 1),
        Facing.NorthEast => (1, 1),
        Facing.East => (1, 0),
        Facing.SouthEast => (1, -1),
        Facing.South => (0, -1),
        Facing.SouthWest => (-1, -1),
        Facing.West => (-1, 0),
        _ => (-1, 1)
    };

    internal static double AngleOf(int dx, int dy)
    {
        var degrees = Math.Atan2(dx, dy) * 180.0 / Math.PI;
        return degrees < 0 ? degrees + 360.0 : degrees;
    }

    internal static Facing? FacingOf(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return null;
        return (Facing)((int)Math.Floor(AngleOf(dx, dy) / 45.0 + 0.5) % 8);
    }

    internal static double TurnDegrees(Facing facing, int dx, int dy)
    {
        var difference = Math.Abs(AngleOf(dx, dy) - (int)facing * 45.0) % 360.0;
        return difference > 180.0 ? 360.0 - difference : difference;
    }

    internal readonly struct Turn
    {
        internal Turn(Facing facing, Facing? candidate = null, float since = 0f)
        {
            Facing = facing;
            Candidate = candidate;
            Since = since;
        }

        internal Facing Facing { get; }
        internal Facing? Candidate { get; }
        internal float Since { get; }
    }

    internal static Turn Next(Turn turn, int dx, int dy, float now)
    {
        if ((dx == 0 && dy == 0) || TurnDegrees(turn.Facing, dx, dy) < IgnoredTurnDegrees) return new Turn(turn.Facing);
        var candidate = FacingOf(dx, dy).Value;
        if (turn.Candidate != candidate) return new Turn(turn.Facing, candidate, now);
        return now - turn.Since >= TurnSeconds ? new Turn(candidate) : turn;
    }

    internal static Facing? StopFacing(IReadOnlyList<(int X, int Y)> trail, Func<int, int, bool> terrainFree)
        => StopFacing(trail, terrainFree, out _);

    internal static Facing? StopFacing(IReadOnlyList<(int X, int Y)> trail, Func<int, int, bool> terrainFree, out (int X, int Y) from)
    {
        from = default;
        if (trail == null || trail.Count < 2) return null;
        var stop = trail[trail.Count - 1];
        if (stop == trail[0]) return null;
        for (var i = 0; i < trail.Count - 1; i++)
        {
            from = trail[i];
            if (from == stop || !LineFree(from, stop, terrainFree)) continue;
            return FacingOf(stop.X - from.X, stop.Y - from.Y);
        }
        from = trail[trail.Count - 2];
        return FacingOf(stop.X - from.X, stop.Y - from.Y);
    }

    internal static bool LineFree((int X, int Y) from, (int X, int Y) to, Func<int, int, bool> terrainFree)
    {
        foreach (var cell in LineCells(from, to))
            if (cell != from && cell != to && !terrainFree(cell.X, cell.Y)) return false;
        return true;
    }

    internal static List<(int X, int Y)> LineCells((int X, int Y) from, (int X, int Y) to)
    {
        var cells = new List<(int X, int Y)> { from };
        int dx = to.X - from.X, dy = to.Y - from.Y;
        int nx = Math.Abs(dx), ny = Math.Abs(dy), sx = Math.Sign(dx), sy = Math.Sign(dy);
        int x = from.X, y = from.Y;
        for (int ix = 0, iy = 0; ix < nx || iy < ny;)
        {
            var decision = (1 + 2 * ix) * ny - (1 + 2 * iy) * nx;
            if (decision == 0)
            {
                cells.Add((x + sx, y));
                cells.Add((x, y + sy));
                x += sx;
                y += sy;
                ix++;
                iy++;
            }
            else if (decision < 0)
            {
                x += sx;
                ix++;
            }
            else
            {
                y += sy;
                iy++;
            }
            cells.Add((x, y));
        }
        return cells;
    }

    internal static (int X, int Y) Rotate(int x, int y, Facing facing)
    {
        var radius = Math.Max(Math.Abs(x), Math.Abs(y));
        if (radius == 0) return (0, 0);
        var length = 8 * radius;
        var index = (RingIndex(x, y, radius) + (int)facing * radius) % length;
        return RingCell(index, radius);
    }

    internal static (int X, int Y) CellOf(int leaderX, int leaderY, int offsetX, int offsetY, Facing facing)
    {
        var (x, y) = Rotate(offsetX, offsetY, facing);
        return (leaderX + x, leaderY + y);
    }

    private static int RingIndex(int x, int y, int r)
    {
        if (y == r && x < r) return x + r;
        if (x == r && y > -r) return 2 * r + (r - y);
        if (y == -r && x > -r) return 4 * r + (r - x);
        return 6 * r + (y + r);
    }

    private static (int X, int Y) RingCell(int index, int r)
    {
        if (index < 2 * r) return (index - r, r);
        if (index < 4 * r) return (r, r - (index - 2 * r));
        if (index < 6 * r) return (r - (index - 4 * r), -r);
        return (-r, (index - 6 * r) - r);
    }

    internal static (int X, int Y)?[] Place(int leaderX, int leaderY, Facing facing, IReadOnlyList<Slot> slots, Func<int, int, bool> free,
        Func<int, int, bool> figure = null)
    {
        var result = new (int X, int Y)?[slots.Count];
        var taken = new HashSet<(int, int)> { (leaderX, leaderY) };
        bool Open((int X, int Y) cell) => !taken.Contains(cell) && free(cell.X, cell.Y) && (figure == null || !figure(cell.X, cell.Y));
        for (var i = 0; i < slots.Count; i++)
        {
            var cell = CellOf(leaderX, leaderY, slots[i].X, slots[i].Y, facing);
            if (!Open(cell)) continue;
            result[i] = cell;
            taken.Add(cell);
        }
        for (var i = 0; i < slots.Count; i++)
        {
            if (result[i] != null) continue;
            var place = CellOf(leaderX, leaderY, slots[i].X, slots[i].Y, facing);
            var terrain = figure != null && !taken.Contains(place) && !free(place.X, place.Y) && !figure(place.X, place.Y);
            var cell = Fallback(leaderX, leaderY, facing, slots[i], Open, terrain);
            if (cell == null) continue;
            result[i] = cell;
            taken.Add(cell.Value);
        }
        return result;
    }

    private static (int X, int Y)? Fallback(int leaderX, int leaderY, Facing facing, Slot slot, Func<(int X, int Y), bool> open, bool terrain)
    {
        var place = CellOf(leaderX, leaderY, slot.X, slot.Y, facing);
        var mirrored = CellOf(leaderX, leaderY, -slot.X, slot.Y, facing);
        if (terrain && mirrored != place && open(mirrored)) return mirrored;
        var side = Side(facing, place.X - leaderX, place.Y - leaderY);
        var near = Nearest(place, FallbackRadius, open, cell => side == 0 || Side(facing, cell.X - leaderX, cell.Y - leaderY) == side);
        if (near != null) return near;
        if (!terrain && open(mirrored)) return mirrored;
        return Nearest((leaderX, leaderY), LeaderSearchRadius, open, null, place);
    }

    private static (int X, int Y)? Nearest((int X, int Y) centre, int radius, Func<(int X, int Y), bool> open,
        Func<(int X, int Y), bool> preferred, (int X, int Y)? towards = null)
    {
        (int X, int Y)? best = null;
        var bestKey = (Preferred: false, Distance: 0, Towards: 0, Order: 0);
        var order = 0;
        for (var r = 1; r <= radius; r++)
            for (var index = 0; index < 8 * r; index++)
            {
                var (dx, dy) = RingCell(index, r);
                var cell = (X: centre.X + dx, Y: centre.Y + dy);
                order++;
                if (!open(cell)) continue;
                var key = (Preferred: preferred == null || preferred(cell), Distance: dx * dx + dy * dy,
                    Towards: towards is { } t ? Square(cell.X - t.X) + Square(cell.Y - t.Y) : 0, Order: order);
                if (best == null || Better(key, bestKey))
                {
                    best = cell;
                    bestKey = key;
                }
            }
        return best;
    }

    private static bool Better((bool Preferred, int Distance, int Towards, int Order) a, (bool Preferred, int Distance, int Towards, int Order) b)
    {
        if (a.Preferred != b.Preferred) return a.Preferred;
        if (a.Distance != b.Distance) return a.Distance < b.Distance;
        if (a.Towards != b.Towards) return a.Towards < b.Towards;
        return a.Order < b.Order;
    }

    private static int Square(int value) => value * value;

    internal static int Side(Facing facing, int dx, int dy)
    {
        var (fx, fy) = Step(facing);
        return Math.Sign(fx * dy - fy * dx);
    }

    internal static List<(int X, int Y)> DefaultOffsets(int count)
    {
        var offsets = new List<(int X, int Y)>(count);
        var right = GridSize - 1 - DefaultLeaderColumn;
        for (var row = 1; row <= GridSize - 1 - DefaultLeaderRow && offsets.Count < count; row++)
            for (var spread = 0; spread <= Math.Max(DefaultLeaderColumn, right) && offsets.Count < count; spread++)
            {
                if (spread <= DefaultLeaderColumn) offsets.Add((-spread, -row));
                if (spread > 0 && spread <= right && offsets.Count < count) offsets.Add((spread, -row));
            }
        return offsets;
    }

    // The leader's cell in the window: the middle of the grid, so places fit in front, beside and behind.
    internal const int DefaultLeaderColumn = GridSize / 2;
    internal const int DefaultLeaderRow = GridSize / 2;
}

internal enum TacticalRole
{
    Neutral,
    Tank,
    Damage,
    Support
}

internal static class TacticalRoles
{
    internal static readonly TacticalRole[] All = { TacticalRole.Tank, TacticalRole.Damage, TacticalRole.Support, TacticalRole.Neutral };

    internal static string Word(TacticalRole role) => role switch
    {
        TacticalRole.Tank => "tank",
        TacticalRole.Damage => "damage",
        TacticalRole.Support => "support",
        _ => null
    };

    internal static TacticalRole Parse(string word) => word switch
    {
        "tank" => TacticalRole.Tank,
        "damage" => TacticalRole.Damage,
        "support" => TacticalRole.Support,
        _ => TacticalRole.Neutral
    };
}
