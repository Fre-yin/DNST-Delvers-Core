using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class SummonFollowRules
{
    internal const int LogCap = 40;

    internal enum ForcedStep { None, Set, Clear, Order }

    internal static ForcedStep Forced(string forced, string mine, string to)
    {
        if (forced != null && !string.Equals(forced, mine, StringComparison.OrdinalIgnoreCase)) return ForcedStep.Order;
        if (to == null) return forced != null ? ForcedStep.Clear : ForcedStep.None;
        return string.Equals(forced, to, StringComparison.OrdinalIgnoreCase) ? ForcedStep.None : ForcedStep.Set;
    }

    internal static bool Follows(bool ownerIsCore, bool ownerIsParty, bool optionOn, bool targetUsable)
        => targetUsable && (ownerIsCore || (ownerIsParty && optionOn));

    // How long the target the group AI named last for a bandit mage holds: while the mage fights and the target lives, is hostile and
    // is not out of the fight (a building has no such state).
    internal static bool Keeps(bool ownerFights, bool targetUsable, bool targetInFight) => ownerFights && targetUsable && targetInFight;

    // Whether a summon stays off the walk to the cell of its mage's Tidal Mark (SKILL_TidalMark sends every summon of the caster there).
    // While such a walk runs the game's tree AI_Summon decides no strike, and a mark at the edge of the skill's reach leads the summon out
    // of its leash (AFFECTER_SummonedCreature), which calls it back. A bandit's summon has its mage's target instead. The walk back to
    // the mage names a unit (toUnit) and stays the game's, as does every walk of a party's summon.
    internal static bool SkipsMarkWalk(bool ownerIsCoreMage, bool ownerFights, bool ownerHasTarget, bool toUnit)
        => ownerIsCoreMage && ownerFights && ownerHasTarget && !toUnit;

    internal static string MarkWalkLine(string summon, string owner, string target, int x, int y)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_MARK_WALK summon={0} owner={1} target={2} cell={3},{4} result=skipped",
            summon ?? "-", owner ?? "-", target ?? "-", x, y);

    internal static string From(bool forced, bool chosen) => forced ? "forced" : chosen ? "chosen" : "combat";

    internal static string Line(string summon, string owner, string target, bool core, string from)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_FOLLOW summon={0} owner={1} target={2} owner-kind={3} from={4}",
            summon ?? "-", owner ?? "-", target ?? "-", core ? "core" : "party", from ?? "-");
}
