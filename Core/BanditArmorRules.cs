namespace DungeonSettlersDelvers.Core;

internal static class BanditArmorRules
{
    internal const string HealthFactorKey = "bandits.health.factor";
    internal const double MaxFactor = 20.0;
    internal const double MaxResistance = 1000.0;
    internal const double DefaultHealthFactor = 2.0;
    internal const double DefaultResistance = 50.0;

    internal static double HealthFactor(double? setting)
        => setting is double v && !double.IsNaN(v) && v > 0 ? Math.Min(v, MaxFactor) : DefaultHealthFactor;

    internal static float ScaledHealth(float health, double factor) => (float)Math.Round(health * factor);

    internal static string Prefix(string party) => string.IsNullOrEmpty(party) ? "bandits" : party;

    internal static string Key(string party, string role, string kind)
        => role == null ? Prefix(party) + ".armor." + kind : Prefix(party) + ".armor." + role + "." + kind;

    internal static double Resistance(double? roleSetting, double? partySetting)
    {
        var v = roleSetting is double r && !double.IsNaN(r) ? r : partySetting is double p && !double.IsNaN(p) ? p : DefaultResistance;
        return Math.Clamp(v, 0.0, MaxResistance);
    }

    internal static float RowResistance(float template, double? roleSetting, double? partySetting)
        => (float)Math.Clamp(template + Resistance(roleSetting, partySetting), 0.0, MaxResistance);

    // The damage share left after a resistance (the game's formula, without a floor: a resistance below 0, e.g. from Zoltraak's
    // break of up to 30 stacks, raises the damage).
    internal static double DamageTaken(double resistance) => 100.0 / (100.0 + resistance);

    // The same with the target's bonus to damage taken in percent, below 0 for a reduction, which the game stops at 99.
    internal static double DamageTaken(double resistance, double bonus) => DamageTaken(resistance) * (1.0 + Math.Max(-99.0, bonus) / 100.0);
}
