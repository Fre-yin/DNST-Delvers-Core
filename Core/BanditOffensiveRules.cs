using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditOffensiveRules
{
    internal const string IdleKey = "bandits.chain.offensive.idle";
    internal const string CooldownKey = "bandits.chain.offensive.cooldown";
    internal const string FocusKey = "bandits.chain.offensive.focus";
    internal const double IdleDefault = 6.0;
    internal const double CooldownDefault = 20.0;
    internal const double FocusDefault = 4.0;
    internal const double DamageWindowSeconds = 6.0;

    internal const string RootKey = "AFFECTER_Rooting";

    internal static double Seconds(double? setting, double fallback, double max)
        => setting is double v && !double.IsNaN(v) ? Math.Clamp(v, 0.0, max) : fallback;

    // The game's ItemSubType of a weapon: Equipment_Bow 107, _FireStaff 108, _WaterStaff 109, _NatureStaff 110, _Sword 101,
    // _Greatsword 102, _Spear 106. Null for every other weapon (a staff without an element, dagger, blunt, axes).
    internal static string ClassOf(int itemSubType) => itemSubType switch
    {
        107 => "bow",
        108 => "fire",
        109 => "water",
        110 => "nature",
        101 => "sword",
        102 => "greatsword",
        106 => "spear",
        _ => null
    };

    internal static int TierOf(string cls) => cls switch
    {
        "bow" or "fire" or "water" or "nature" => 1,
        "sword" or "greatsword" or "spear" => 2,
        _ => 0
    };

    internal static double Idle(double sinceHit, double sinceFightStart) => Math.Min(sinceHit, sinceFightStart);

    internal static bool May(double idleSeconds, double idleNeeded, double sinceLast, double lockSeconds, bool taunted)
        => !taunted && idleSeconds >= idleNeeded && sinceLast >= lockSeconds;

    internal static string Pick(IReadOnlyList<(string Guid, float Damage, int Distance)> candidates)
    {
        string best = null;
        var bestDamage = -1f;
        var bestDistance = int.MaxValue;
        foreach (var c in candidates)
        {
            if (c.Damage > bestDamage || (c.Damage == bestDamage && c.Distance < bestDistance))
            {
                best = c.Guid;
                bestDamage = c.Damage;
                bestDistance = c.Distance;
            }
        }
        return best;
    }

    internal enum Step { WaitRoot, Stun, Hammer, Done }

    internal static Step After(Step step) => step switch
    {
        Step.WaitRoot => Step.Stun,
        Step.Stun => Step.Hammer,
        _ => Step.Done
    };

    internal static string PullLine(string unit, string target, string cls, double idle, float damage, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_PULL unit={0} reason=offensive target={1} class={2} tier={3} idle={4:0.0} damage={5:0} tick={6}",
            unit, target, cls, TierOf(cls), idle, damage, tick);

    internal static string FocusLine(string unit, string target, double until, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_FOCUS unit={0} target={1} by=offensive-pull until={2:0.0} tick={3}", unit, target, until, tick);
}
