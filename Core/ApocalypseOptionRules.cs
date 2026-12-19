namespace DungeonSettlersDelvers.Core;

internal static class ApocalypseOptionRules
{
    internal const string Wounds = "wounds";
    internal const string NoPause = "no-pause";
    internal const string InstantCombat = "instant-combat";
    internal const string EnemyAbilities = "enemy-abilities";
    internal const string ForestBandits = "bandits";
    internal const string SmallerBandits = "weak-bandits";

    internal static readonly string[] Names = { Wounds, NoPause, InstantCombat, EnemyAbilities, ForestBandits, SmallerBandits };

    internal static bool IsOption(string name) => name != null && Array.IndexOf(Names, name) >= 0;

    internal static bool Bandits(bool apocalypseCombat, bool? testOverride, bool option = false)
        => testOverride ?? (apocalypseCombat || option);

    internal static bool WeakBandits(bool apocalypseCombat, bool bandits, bool option)
        => bandits && (apocalypseCombat || option);

    internal static (bool Wounds, bool NoPause, bool InstantCombat, bool EnemyAbilities) Effective(bool apocalypseCombat,
        bool apocalypseNoPause, bool wounds, bool noPause, bool instantCombat, bool enemyAbilities)
        => apocalypseCombat
            ? (true, apocalypseNoPause, true, true)
            : (wounds, noPause, instantCombat, enemyAbilities);
}
