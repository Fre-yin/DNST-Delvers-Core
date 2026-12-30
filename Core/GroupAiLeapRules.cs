namespace DungeonSettlersDelvers.Core;

// The skills that carry their user to another cell and where it lands, without the game. The group AI uses none that lands in an area of
// another member that is announced or still runs.
internal static class GroupAiLeapRules
{
    // At an enemy: the user lands on the last cell before it.
    private static readonly HashSet<string> toFoe = new(StringComparer.Ordinal) { "SKILL_StunCharge", "SKILL_ChargeAttack" };
    // At a cell: the user lands on it.
    private static readonly HashSet<string> toCell = new(StringComparer.Ordinal) { "SKILL_QuickDash", "SKILL_EmergencyEscape", "SKILL_ChargingWhirlwind" };

    internal static bool Leaps(string skill) => skill != null && (toFoe.Contains(skill) || toCell.Contains(skill));

    // The cell the user lands on, null for a skill that leaves it where it is. With the cell before the enemy blocked the game takes the
    // enemy's own.
    internal static (int X, int Y)? Landing(string skill, (int X, int Y) from, (int X, int Y) target, Func<(int X, int Y), bool> blocked)
    {
        if (!Leaps(skill)) return null;
        if (toCell.Contains(skill) || from == target) return target;
        var before = CellBefore(from, target);
        return blocked(before) ? target : before;
    }

    // The last cell before the target on the line the game draws between two cells.
    internal static (int X, int Y) CellBefore((int X, int Y) from, (int X, int Y) target)
    {
        var wide = Math.Abs(target.X - from.X);
        var high = Math.Abs(target.Y - from.Y);
        var error = (wide - high) * 2;
        var (at, before) = (from, from);
        while (at != target)
        {
            before = at;
            var rest = error;
            if (error >= -high)
            {
                rest -= high * 2;
                at.X += Math.Sign(target.X - from.X);
            }
            if (error <= wide)
            {
                rest += wide * 2;
                at.Y += Math.Sign(target.Y - from.Y);
            }
            error = rest;
        }
        return before;
    }
}
