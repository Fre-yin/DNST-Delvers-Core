using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class EnemySkillTestRules
{
    internal static bool TryParseTarget(string target, out Guid unit, out (int X, int Y)? cell)
    {
        unit = Guid.Empty;
        cell = null;
        if (string.IsNullOrWhiteSpace(target)) return true;
        if (Guid.TryParse(target.Trim(), out unit)) return unit != Guid.Empty;
        var parts = target.Split(',');
        if (parts.Length == 2 && int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var x)
            && int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var y))
        {
            cell = (x, y);
            return true;
        }
        return false;
    }

    internal enum Aim
    {
        None,
        Self,
        Unit,
        Cell
    }

    internal static Aim AimOf(bool skillOnSelf, Guid unit, (int X, int Y)? cell)
        => skillOnSelf ? Aim.Self : unit != Guid.Empty ? Aim.Unit : cell != null ? Aim.Cell : Aim.None;

    internal static bool HasTarget(Aim aim, bool skillOnCell, string skill, bool gridFound, bool unitFound) => aim switch
    {
        Aim.Self => true,
        Aim.Unit => unitFound,
        Aim.Cell => skillOnCell ? gridFound && (!AimsAtUnit(skill) || unitFound) : unitFound,
        _ => false
    };

    internal static bool ForcedOnCell(Aim aim, bool skillOnCell, bool onUnit, bool forced)
        => aim != Aim.Self && !onUnit && skillOnCell && forced;

    internal enum SelectorKind
    {
        Self,
        Cell,
        Unit
    }

    // The selector handed to the game: the user itself, the cell for a skill on cells, else the unit (a charge aimed at the
    // unit on the cell, onUnit, takes the unit).
    internal static SelectorKind SelectorFor(Aim aim, bool skillOnCell, bool onUnit)
        => aim == Aim.Self ? SelectorKind.Self : skillOnCell && !onUnit ? SelectorKind.Cell : SelectorKind.Unit;

    internal static string Outcome(bool hasSkill, bool onCooldown, bool hasTarget, bool inRange, bool forcedOnCell = false, bool unitTarget = false)
        => !hasSkill ? "noskill" : onCooldown ? "cooldown" : !hasTarget ? "notarget" : !inRange ? (unitTarget ? "approach" : "range")
            : forcedOnCell ? "forced" : "cast";

    internal static bool Casts(string outcome) => outcome == "cast" || outcome == "approach";

    private static readonly HashSet<string> unitAimed = new(StringComparer.Ordinal)
    {
        "SKILL_ElderGlothCharge", "SKILL_MetalCharge", "SKILL_StoneCharge",
    };

    internal static bool AimsAtUnit(string skill) => skill != null && unitAimed.Contains(skill);

    internal static bool InRange(int fromX, int fromY, int toX, int toY, int range)
        => Math.Max(Math.Abs(fromX - toX), Math.Abs(fromY - toY)) <= range;

    internal static string Line(string unit, string skill, string target, string result)
        => "CORE_TEST_ENEMY_SKILL unit=" + (string.IsNullOrEmpty(unit) ? "-" : unit) + " skill=" + (string.IsNullOrEmpty(skill) ? "-" : skill)
            + " target=" + (string.IsNullOrWhiteSpace(target) ? "-" : target.Trim()) + " result=" + result;
}
