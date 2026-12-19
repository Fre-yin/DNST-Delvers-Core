namespace DungeonSettlersDelvers.Core;

internal static class BanditChainRules
{
    internal const string GameKey = "SKILL_ChainGrap";
    internal const string SkillKey = "SKILL_DelversCoreBanditChainGrap";
    internal const string IconFile = "Banditen_Kettenzug_32x32.png";

    internal const string RangeKey = "bandits.chain.range";
    internal const int RangeDefault = 7;

    internal static int Range(double? setting) => (int)Math.Clamp(Math.Round(setting ?? RangeDefault), 1.0, 10.0);

    internal static string NameKey(string skill) => "TEXTKEY_" + skill + "_NAME";
    internal static string DescKey(string skill) => "TEXTKEY_" + skill + "_DESC";

    // A guard saved before the copy carries the game's key in its skills: after loading it gets the bandits' key. Only for
    // Core's own units whose kit holds the bandits' key (never the boss).
    internal static bool Migrates(bool coreUnit, bool kitHasCopy, bool hasGameKey, bool hasCopy)
        => coreUnit && kitHasCopy && hasGameKey && !hasCopy;

    internal static string PullSkip(bool hasSkill, bool hasData, bool free, int distance, int minDistance, bool inRange, bool peels)
    {
        if (!hasSkill || !hasData) return "nodata";
        if (!free) return "cooldown";
        if (distance < minDistance) return "close";
        if (!inRange) return "range";
        return peels ? null : "nopeel";
    }

    internal static string PullSkipLine(string unit, string reason, long tick)
        => "CORE_AI_BANDIT_PULL_SKIP unit=" + unit + " reason=" + reason + " tick=" + tick.ToString(System.Globalization.CultureInfo.InvariantCulture);

    internal static string MigrateLine(string unit, string key)
        => "CORE_BANDIT_CHAIN_MIGRATED unit=" + unit + " key=" + key + " from=" + GameKey + " to=" + SkillKey;
}
