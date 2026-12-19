namespace DungeonSettlersDelvers.Core;

internal static class ApocalypseRules
{
    private static bool woundsOption;
    private static bool noPauseOption;
    private static bool instantCombatOption;
    private static bool enemyAbilitiesOption;
    private static bool banditsOption;
    private static bool weakBanditsOption;
    private static bool? banditsTest;

    internal static bool Wounds => Effective(false).Wounds;

    internal static bool NoPause => Effective(ApocalypseDifficulty.ActiveCombat && CoreSettings.ApocalypseNoPause).NoPause;

    internal static bool InstantCombat => Effective(false).InstantCombat;

    internal static bool EnemyAbilities => Effective(false).EnemyAbilities;

    internal static bool Bandits => ApocalypseOptionRules.Bandits(ApocalypseDifficulty.ActiveCombat, banditsTest, banditsOption);

    internal static bool WeakBandits => ApocalypseOptionRules.WeakBandits(ApocalypseDifficulty.ActiveCombat, Bandits, weakBanditsOption);

    internal static void SetBanditsTest(bool? on)
    {
        banditsTest = on;
        DelversHost.Info("CORE_TEST_BANDITS override=" + (on.HasValue ? (on.Value ? "on" : "off") : "cleared")
            + " effective=" + (Bandits ? "true" : "false"));
    }

    private static (bool Wounds, bool NoPause, bool InstantCombat, bool EnemyAbilities) Effective(bool apocalypseNoPause)
        => ApocalypseOptionRules.Effective(ApocalypseDifficulty.ActiveCombat, apocalypseNoPause,
            woundsOption, noPauseOption, instantCombatOption, enemyAbilitiesOption);

    internal static void ResetLifecycle()
    {
        woundsOption = noPauseOption = instantCombatOption = enemyAbilitiesOption = banditsOption = weakBanditsOption = false;
        banditsTest = null;
    }

    internal static void Apply(bool report, (int Combat, int Management)? game = null)
    {
        woundsOption = CoreSettings.Option(ApocalypseOptionRules.Wounds);
        noPauseOption = CoreSettings.Option(ApocalypseOptionRules.NoPause);
        instantCombatOption = CoreSettings.Option(ApocalypseOptionRules.InstantCombat);
        enemyAbilitiesOption = CoreSettings.Option(ApocalypseOptionRules.EnemyAbilities);
        banditsOption = CoreSettings.Option(ApocalypseOptionRules.ForestBandits);
        weakBanditsOption = CoreSettings.Option(ApocalypseOptionRules.SmallerBandits);
        if (report)
            DelversHost.Info("CORE_OPTIONS_APPLIED campaign=" + (ApocalypseDifficulty.ActiveCombat ? "apocalypse" : "normal")
                + " wounds=" + Flag(Wounds) + " noPause=" + Flag(NoPause) + " instantCombat=" + Flag(InstantCombat)
                + " enemyAbilities=" + Flag(EnemyAbilities) + " bandits=" + Flag(Bandits) + " weakBandits=" + Flag(WeakBandits)
                + " gameCombat=" + GameDifficulty(game, true) + " gameManagement=" + GameDifficulty(game, false));

        static string Flag(bool value) => value ? "true" : "false";

        static string GameDifficulty((int Combat, int Management)? game, bool combat)
        {
            if (game is { } known) return (combat ? known.Combat : known.Management).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var setting = CoreGame.Flow?._campaignSetting?.CampaignStartSetting;
            if (setting == null) return "-";
            return (combat ? (int)setting.GetCombatDifficulty() : (int)setting.GetManagementDifficulty()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
