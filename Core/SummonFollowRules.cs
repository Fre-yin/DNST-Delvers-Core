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

    internal static string Line(string summon, string owner, string target, bool core)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_FOLLOW summon={0} owner={1} target={2} owner-kind={3}",
            summon ?? "-", owner ?? "-", target ?? "-", core ? "core" : "party");
}
