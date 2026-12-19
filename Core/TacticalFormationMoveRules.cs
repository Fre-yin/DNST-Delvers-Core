namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationMoveRules
{
    private const int AsideRadius = 3;
    internal const int GridReach = 4;

    internal static bool HandEnds(bool fightBefore, bool fightNow) => fightBefore && !fightNow;

    // How far the clicked cell may lie from the cell the game gave the leader and still be the anchor (Chebyshev).
    internal const int ClickReach = 1;

    internal static (int X, int Y) Anchor((int X, int Y)? leaderCell, (int X, int Y) resolved, Func<int, int, bool> free, Func<int, int, bool> figure)
        => leaderCell is not { } cell
           || (free(resolved.X, resolved.Y) && (figure == null || !figure(resolved.X, resolved.Y))
               && GroupAiRules.Distance(cell.X, cell.Y, resolved.X, resolved.Y) <= ClickReach)
            ? resolved : cell;

    internal static bool OutsideGrid((int X, int Y) middle, (int X, int Y) cell)
        => Math.Max(Math.Abs(cell.X - middle.X), Math.Abs(cell.Y - middle.Y)) > GridReach;

    internal readonly struct Unit
    {
        internal Unit(Guid id, (int X, int Y) at, bool on)
        {
            Id = id;
            At = at;
            On = on;
        }

        internal Guid Id { get; }
        internal (int X, int Y) At { get; }
        internal bool On { get; }
    }

    internal sealed class Result
    {
        internal Dictionary<Guid, (int X, int Y)> Cells { get; } = new();
        internal HashSet<Guid> Placed { get; } = new();
        internal List<string> Lines { get; } = new();
        internal TacticalFormationRules.Facing Facing { get; init; }
        internal (int X, int Y) Click { get; init; }
        internal bool WithLeader { get; init; }
        internal Func<int, int, bool> Free { get; init; }
    }

    internal static Result Plan(Guid leader, (int X, int Y) leaderAt, (int X, int Y) click, IReadOnlyList<TacticalFormationRules.Slot> slots,
        IReadOnlyList<Unit> units, Func<int, int, bool> free, Func<int, int, bool> figure = null)
    {
        if (slots == null || units == null || free == null) return null;
        var placed = new HashSet<Guid>();
        foreach (var slot in slots) placed.Add(slot.Unit);
        var leaderSelected = false;
        var members = new List<Unit>();
        foreach (var unit in units)
        {
            if (unit.Id == leader) leaderSelected = true;
            else if (unit.On && placed.Contains(unit.Id)) members.Add(unit);
        }
        if (members.Count == 0) return null;
        var start = leaderSelected ? leaderAt : Middle(members);
        var facing = TacticalFormationRules.FacingOf(click.X - start.X, click.Y - start.Y);
        if (facing == null) return null;
        var memberSlots = new List<TacticalFormationRules.Slot>();
        foreach (var slot in slots)
            if (members.Exists(member => member.Id == slot.Unit)) memberSlots.Add(slot);
        var cells = TacticalFormationRules.Place(click.X, click.Y, facing.Value, memberSlots, free, figure);
        var result = new Result { Facing = facing.Value, Click = click, WithLeader = leaderSelected, Free = free };
        if (leaderSelected)
        {
            result.Cells[leader] = click;
            result.Lines.Add(Line(leader, click, "leader", facing.Value, click));
        }
        for (var i = 0; i < memberSlots.Count; i++)
        {
            if (cells[i] is not { } cell) continue;
            result.Cells[memberSlots[i].Unit] = cell;
            result.Placed.Add(memberSlots[i].Unit);
            result.Lines.Add(Line(memberSlots[i].Unit, cell, "place", facing.Value, click));
        }
        return result;
    }

    // A unit the plan leaves alone keeps the game's cell, unless that cell is the click or a planned cell: then the nearest free
    // cell beside it that nothing of the plan or of the units done before takes. null keeps the game's cell.
    internal static (int X, int Y)? AsideFor(Result plan, Guid unit, (int X, int Y) gameCell, HashSet<(int, int)> takenBefore)
    {
        if (plan == null || plan.Cells.ContainsKey(unit)) return null;
        var taken = new HashSet<(int, int)>(takenBefore ?? new HashSet<(int, int)>()) { plan.Click };
        foreach (var cell in plan.Cells.Values) taken.Add(cell);
        if (!taken.Contains(gameCell)) return null;
        var aside = Aside(gameCell, taken, plan.Free);
        if (aside != null) plan.Lines.Add(Line(unit, aside.Value, "aside", plan.Facing, plan.Click));
        return aside;
    }

    private static (int X, int Y) Middle(List<Unit> units)
    {
        int x = 0, y = 0;
        foreach (var unit in units)
        {
            x += unit.At.X;
            y += unit.At.Y;
        }
        return ((int)Math.Round(x / (double)units.Count), (int)Math.Round(y / (double)units.Count));
    }

    // The nearest open cell beside the game's cell that no other unit of the order takes; null for none.
    private static (int X, int Y)? Aside((int X, int Y) centre, HashSet<(int, int)> taken, Func<int, int, bool> open)
    {
        for (var r = 1; r <= AsideRadius; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    var cell = (centre.X + dx, centre.Y + dy);
                    if (!taken.Contains(cell) && open(cell.Item1, cell.Item2)) return cell;
                }
        return null;
    }

    internal static string Line(Guid unit, (int X, int Y) to, string kind, TacticalFormationRules.Facing facing, (int X, int Y) click)
        => $"CORE_TACTICAL_MOVE unit={unit:D} to={to.X},{to.Y} kind={kind} facing={facing.ToString().ToLowerInvariant()} click={click.X},{click.Y}";
}
