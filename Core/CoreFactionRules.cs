namespace DungeonSettlersDelvers.Core;

internal static class CoreFactionRules
{
    internal static bool IsBandit(bool banditKey, bool ownerIsBandit) => banditKey || ownerIsBandit;

    internal static string BloomStep(int stateBefore, int cooldownBefore, bool moved, int stateAfter)
        => stateBefore != 0 ? "keep"
            : moved && stateAfter == 2 ? "found"
            : !moved && cooldownBefore <= 0 && stateAfter == -1 ? "none"
            : "keep";

    internal static string BloomLine(string bloom, string step, string target, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_BANDIT_BLOOM_TARGET bloom={0} step={1} target={2} tick={3}",
            bloom ?? "-", step, target ?? "-", tick);

    internal static string SideText(bool bandit) => bandit ? "bandit" : "player";
}
