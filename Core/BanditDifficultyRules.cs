using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditDifficultyRules
{
    internal const string KeyPrefix = CoreSaveEffects.Prefix + "BanditDifficulty";

    // The game's row the Core rows are made from (type, categories, sign and stacks as the game's difficulty rows).
    internal const string Template = "AFFECTER_MonsterDifficultyNormal";

    internal const string AttackStat = "PhysicalAttackPowerPerModifier";
    internal const string MagicStat = "MagicAttackPowerPerModifier";
    internal const string HealthStat = "MaxHealthTotalPerModifier";

    internal const int Downfall = 4;

    internal const string CritStat = "CriticalChance";
    internal const string CritDamageStat = "CriticalDamageBonus";
    internal const string DodgeStat = "DodgeChance";

    // Attack and magic share one modifier, as in the game's rows; Extra: the party's Downfall values on Downfall's row.
    internal sealed class Row
    {
        internal readonly int Level;
        internal readonly string Name;
        internal readonly float Attack;
        internal readonly float Health;
        internal readonly (string Stat, float Value)[] Extra;

        internal Row(int level, string name, float attack, float health, params (string Stat, float Value)[] extra)
        {
            Level = level;
            Name = name;
            Attack = attack;
            Health = health;
            Extra = extra;
        }

        internal string Key => KeyPrefix + Name;
    }

    internal static readonly Row[] Table =
    {
        new(0, "Easy", -96f, -33f),
        new(1, "Normal", -89f, -33f),
        new(2, "Hard", -73f, -33f),
        new(3, "VeryHard", -67f, -17f),
        new(Downfall, "Downfall", -60f, 0f, (CritStat, 10f), (CritDamageStat, 50f), (DodgeStat, 10f))
    };

    internal static Row RowOf(int level)
    {
        var wanted = Math.Min(level, Downfall);
        foreach (var row in Table)
            if (row.Level == wanted) return row;
        return null;
    }

    internal static bool IsKey(string key) => key != null && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    // The game's monster difficulty row of a combat difficulty, null on Hard (the game gives none there).
    internal static string GameKeyOf(int level) => GroupAiHealerSeedRules.MonsterDifficultyKey(level);

    internal static string[] StatsOf(Row row)
    {
        var stats = new List<string>();
        if (row.Attack != 0f)
        {
            stats.Add(Stat(AttackStat, row.Attack));
            stats.Add(Stat(MagicStat, row.Attack));
        }
        if (row.Health != 0f) stats.Add(Stat(HealthStat, row.Health));
        foreach (var (stat, value) in row.Extra)
            if (value != 0f) stats.Add(Stat(stat, value));
        return stats.ToArray();
    }

    private static string Stat(string name, float value) => name + "_" + value.ToString("0.##", CultureInfo.InvariantCulture);

    internal const float HealthTouch = -0.01f;

    // What the game makes of the touch: the health after it, never above the maximum.
    internal static float AfterTouch(float health, float max) => Math.Min(health + HealthTouch, max);

    internal static float HealthAfter(float health, float max, float totalPercent, float removedPercent, float addedPercent)
    {
        var divisor = 100f + totalPercent;
        if (!(max > 0f) || divisor <= 1f) return health;
        var maxAfter = max * (divisor - removedPercent + addedPercent) / divisor;
        return Math.Max(0f, health / max * maxAfter);
    }

    internal const int LogCap = 60;

    internal static string SwapLine(string unit, string reason, int level, string removed, string given, string map)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_DIFFICULTY unit={0} reason={1} level={2} removed={3} given={4} map={5}",
            unit ?? "-", reason, level, removed ?? "-", given ?? "-", map ?? "-");

    internal static string HealthLine(string unit, string reason, float head, float maxHead, float headTo, float body, float maxBody, float bodyTo)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_DIFFICULTY_HEALTH unit={0} reason={1} head={2:0.#}/{3:0.#}->{4:0.#} body={5:0.#}/{6:0.#}->{7:0.#}",
            unit ?? "-", reason, head, maxHead, headTo, body, maxBody, bodyTo);

    internal static string RestoreLine(int units, int given, int kept, int level)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_DIFFICULTY_RESTORED units={0} given={1} keptGame={2} level={3}",
            units, given, kept, level);

    internal static string RegisteredLine(string key, string stats, bool ok)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_DIFFICULTY_REGISTERED key={0} stats={1} ok={2}", key, stats, ok ? 1 : 0);
}
