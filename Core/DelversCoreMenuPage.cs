namespace DungeonSettlersDelvers.Core;

internal static class DelversCoreMenuPage
{
    internal const string PackId = "delvers-core";
    internal const string Title = "Delvers Core";

    internal static IEnumerable<IReadOnlyDictionary<string, object>> Rows()
    {
        yield return DelversMenuRows.Section(Title);
        yield return DelversMenuRows.Text(() =>
            $"Version {CoreVersion} | API {DelversCoreRuntime.ApiVersion} | {DelversCoreRuntime.LoaderProfile}");
        yield return DelversMenuRows.Text(() => MenuText.Pick(DelversMenuText.VerifiedGame) + GameVersion, muted: true);
        if (!GameVersionGate.Verified) yield return DelversMenuRows.Text(() => MenuText.Pick(GameVersionText.MenuLine), warning: true);
        yield return DelversMenuRows.Text(() =>
            MenuText.Pick(DelversCoreRuntime.IsSaveAllowed ? DelversMenuText.SaveAllowed : DelversMenuText.SaveBlocked));
        yield return DelversMenuRows.Section(MenuText.Pick(DelversMenuText.Founders));
        yield return DelversMenuRows.Text(() => MenuText.Pick(DelversMenuText.FoundersHint), muted: true);
        yield return DelversMenuRows.Toggles(NativeFounders.All.Select(FounderToggle).ToList());
        yield return DelversMenuRows.Section(MenuText.Pick(ApocalypseText.MenuSection));
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.Title),
            () => CoreSettings.ApocalypseAvailable, CoreSettings.SetApocalypseAvailable);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.NoPause),
            () => CoreSettings.ApocalypseNoPause, CoreSettings.SetApocalypseNoPause);
        yield return DelversMenuRows.Section(MenuText.Pick(ApocalypseText.RulesSection));
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.RulesWounds),
            () => CoreSettings.Option(ApocalypseOptionRules.Wounds), SetWoundsOption);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.RulesNoPause),
            () => CoreSettings.Option(ApocalypseOptionRules.NoPause), SetNoPauseOption);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.RulesInstantCombat),
            () => CoreSettings.Option(ApocalypseOptionRules.InstantCombat), SetInstantCombatOption);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.RulesEnemyAbilities),
            () => CoreSettings.Option(ApocalypseOptionRules.EnemyAbilities), SetEnemyAbilitiesOption);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(BanditBossBarRules.Name),
            () => CoreSettings.Option(ApocalypseOptionRules.ForestBandits), SetBanditsOption);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ApocalypseText.RulesWeakBandits),
            () => CoreSettings.Option(ApocalypseOptionRules.SmallerBandits), SetWeakBanditsOption);
        yield return DelversMenuRows.Section(MenuText.Pick(QolText.Section));
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(QolText.ShieldBand), () => CoreSettings.ShieldBandShown, CoreSettings.SetShieldBandShown);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(QolText.Tactical), () => CoreSettings.TacticalEnabled, CoreSettings.SetTacticalEnabled);
        yield return DelversMenuRows.Button(MenuText.Pick(QolText.Key), TacticalFormationKeyChoice.Caption, TacticalFormationKeyChoice.Begin,
            () => CoreSettings.TacticalEnabled);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(QolText.SummonFollow), () => CoreSettings.SummonsFollowTarget, CoreSettings.SetSummonsFollowTarget);
        yield return DelversMenuRows.Section(MenuText.Pick(FirstHintText.MenuSection));
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(FirstHintText.MenuToggle),
            () => CoreSettings.HintsEnabled, CoreSettings.SetHintsEnabled);
        yield return DelversMenuRows.Text(() => MenuText.Pick(FirstHintText.MenuHint), muted: true);
        yield return DelversMenuRows.Section(MenuText.Pick(ReviveText.MenuSection));
        yield return DelversMenuRows.Text(() => MenuText.Pick(ReviveText.MenuScrollHint), muted: true);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ReviveText.MenuScroll),
            () => CoreSettings.ReviveScrollOffered, CoreSettings.SetReviveScrollOffered);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(ReviveText.MenuBurialWarning),
            () => CoreSettings.BurialWarning, CoreSettings.SetBurialWarning);
        yield return DelversMenuRows.Section(MenuText.Pick(GroupAiText.MenuSection));
        yield return DelversMenuRows.Text(() => MenuText.Pick(GroupAiText.MenuHint), muted: true);
        yield return DelversMenuRows.Text(() => MenuText.Pick(GroupAiText.MenuLocked), visible: GroupAiLocked, warning: true);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(GroupAiText.MenuEnabled),
            () => CoreSettings.GroupAiEnabled, CoreSettings.SetGroupAiEnabled, enabled: GroupAiOpen);
        yield return DelversMenuRows.Toggle(() => MenuText.Pick(GroupAiText.MenuBandagesFromBag),
            () => CoreSettings.GroupAiBandagesFromBag, CoreSettings.SetGroupAiBandagesFromBag, enabled: GroupAiOpen);
        yield return DelversMenuRows.Section(MenuText.Pick(DelversMenuText.Mods));
        yield return DelversMenuRows.Text(() =>
        {
            var others = DelversCoreRuntime.MenuPages.Snapshot()
                .Where(page => page.PackId != PackId).Select(page => page.Title).ToList();
            return others.Count == 0 ? MenuText.Pick(DelversMenuText.NoOtherMods) : string.Join(", ", others);
        });
    }

    private static bool GroupAiLocked() => GroupAiSettings.Locked;
    private static bool GroupAiOpen() => !GroupAiSettings.Locked;

    private static void SetWoundsOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.Wounds, on);
    private static void SetBanditsOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.ForestBandits, on);
    private static void SetWeakBanditsOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.SmallerBandits, on);
    private static void SetNoPauseOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.NoPause, on);
    private static void SetInstantCombatOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.InstantCombat, on);
    private static void SetEnemyAbilitiesOption(bool on) => CoreSettings.SetOption(ApocalypseOptionRules.EnemyAbilities, on);

    private static IReadOnlyDictionary<string, object> FounderToggle(NativeFounders.Entry entry)
        => DelversMenuRows.Toggle(() => FounderName(entry),
            () => CoreSettings.IsFounderEnabled(entry), enabled => CoreSettings.SetFounderEnabled(entry, enabled));

    private static string FounderName(NativeFounders.Entry entry)
    {
        try
        {
            var table = DataSheetManager.Instance?._text?._textTable;
            if (table != null && table.TryGetValue(entry.NameTextKey, out var name) && !string.IsNullOrWhiteSpace(name))
                return name;
        }
        catch {  }
        return entry.Name;
    }

    private static string CoreVersion
    {
        get
        {
            var version = typeof(DelversCoreRuntime).Assembly.GetName().Version;
            return version == null ? "?" : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    private static string GameVersion
    {
        get
        {
            var builds = GameVersionGate.Supported;
            var cut = builds.IndexOf(" /", StringComparison.Ordinal);
            return cut > 0 ? builds.Substring(0, cut) : builds;
        }
    }
}
