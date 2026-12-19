using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditAreaRules
{
    internal const string IgnoresDownedKey = "bandits.areaignoresdowned";

    internal const double ProvisionalFactor = 1.0;

    internal static readonly Dictionary<string, double> Factors = new(StringComparer.Ordinal)
    {
        ["SKILL_Slay"] = 4.5,
        ["SKILL_DeadlyFear"] = 0.3,
        ["SKILL_DestructiveSplit"] = 3.2,
        ["SKILL_BasicGreatswordAttack"] = 1.0,
        ["SKILL_Hammering"] = 2.6,
        ["SKILL_WildFlurry"] = 3.2,
        ["SKILL_StunCharge"] = 2.0,
        ["SKILL_BasicClubAttack"] = 0.8,
        [BanditChainRules.SkillKey] = 1.0,
        ["SKILL_SnipingShot"] = 1.7,
        ["SKILL_AnkleBreak"] = 1.8,
        ["SKILL_ArrowRain"] = 2.4,
        ["SKILL_BasicBowAttack"] = 1.0,
        ["SKILL_ClingingVines"] = 1.5,
        ["SKILL_BasicMagicMissile"] = 1.0
    };

    internal static double Factor(string skill) => skill != null && Factors.TryGetValue(skill, out var f) ? f : ProvisionalFactor;

    internal static double AreaValue(string skill, int standing) => Factor(skill) * Math.Max(0, standing);

    internal static double SingleValue(string skill) => Factor(skill);

    internal static string Pick(double area, double alternative) => area >= alternative ? "area" : "alt";

    internal static string ValueLine(string unit, string skill, int standing, int downed, double value, string alt, double altValue, string pick, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_AREA_VALUE unit={0} skill={1} standing={2} downed={3} value={4:0.##} alt={5} altValue={6:0.##} pick={7} tick={8}",
            unit, skill, standing, downed, value, alt ?? "-", altValue, pick, tick);

    internal static string SkillValuesLine(string skill, string floatValues, string comment, string areaType, int radius, int range)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_SKILL_VALUES skill={0} values={1} comment=\"{2}\" area={3} radius={4} range={5}",
            skill, floatValues ?? "-", (comment ?? "-").Replace('"', '\''), areaType ?? "-", radius, range);
}
