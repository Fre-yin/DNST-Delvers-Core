using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class CoreSettings
{
    private static CoreSettingsFile file;
    private static bool loadErrorReported;

    internal static bool IsFounderEnabled(NativeFounders.Entry entry)
        => entry != null && Get(FounderKey(entry), true);

    internal static void SetFounderEnabled(NativeFounders.Entry entry, bool enabled)
    {
        if (entry == null) return;
        Set(FounderKey(entry), enabled);
        DelversHost.Info($"CORE_SETTING founder={entry.PresenceId} enabled={enabled.ToString().ToLowerInvariant()}");
    }

    internal static string FounderKey(NativeFounders.Entry entry) => "founders." + entry.PresenceId + ".enabled";

    internal const string ApocalypseKey = "apocalypse.offered";

    internal static bool ApocalypseAvailable => Get(ApocalypseKey, false);

    internal static void SetApocalypseAvailable(bool available)
    {
        Set(ApocalypseKey, available);
        DelversHost.Info($"CORE_SETTING apocalypse={available.ToString().ToLowerInvariant()}");
    }

    internal const string NoPauseKey = "apocalypse.no-pause";

    internal static bool ApocalypseNoPause => Get(NoPauseKey, true);

    internal static void SetApocalypseNoPause(bool on)
    {
        Set(NoPauseKey, on);
        DelversHost.Info($"CORE_SETTING apocalypse-no-pause={on.ToString().ToLowerInvariant()}");
    }

    internal static string OptionKey(string name) => "rules." + name;

    internal static bool Option(string name) => ApocalypseOptionRules.IsOption(name) && Get(OptionKey(name), false);

    internal static bool SetOption(string name, bool on)
    {
        if (!ApocalypseOptionRules.IsOption(name)) return false;
        Set(OptionKey(name), on);
        DelversHost.Info($"CORE_OPTION name={name} value={on.ToString().ToLowerInvariant()} scope=global");
        return true;
    }

    internal const string HintsKey = "hints.enabled";

    internal static bool HintsEnabled => Get(HintsKey, true);

    internal static bool CampProbeEnabled => Get(BanditCampProbe.EnabledKey, false);

    internal static List<string> ProbeGroupsOn() => CoreProbeRules.OnGroups(Get);

    internal static bool FinishDownedAlways => Get(GroupAiRules.FinishDownedAlwaysKey, false);
    internal static bool BanditsBasicOnly => Get(GroupAiRules.BasicOnlyKey, false);
    internal static bool SpareDownedInCone => Get(BanditConeRules.SpareKey, false);
    internal static bool AreaIgnoresDowned => Get(BanditAreaRules.IgnoresDownedKey, true);

    internal static bool GroupWake => Get(GroupAiRules.GroupWakeKey, true);

    internal static bool BanditsVary => Get(BanditTraitRules.SwitchKey, true);

    internal static bool ComboCalls => Get(BanditComboRules.CallsKey, false);
    internal static double ComboGrace => BanditComboRules.Grace(Number(BanditComboRules.GraceKey));

    internal static bool LowNet => Get(GroupAiLowRules.NetKey, true);

    internal static bool SlowBarEnabled => Get(ApocalypseSlowRules.BarKey, true);

    internal static double PoolStillSeconds => WoundRules.PoolStill(Number(WoundRules.PoolStillKey));

    internal static double SlowRimStrength => ApocalypseSlowRules.RimStrength(Number(ApocalypseSlowRules.RimKey));

    internal static void SetHintsEnabled(bool on)
    {
        Set(HintsKey, on);
        DelversHost.Info($"CORE_SETTING hints={on.ToString().ToLowerInvariant()}");
    }

    internal static bool HintShown(string hint) => Get("hints.shown." + hint, false);
    internal static void MarkHintShown(string hint) => Set("hints.shown." + hint, true);
    internal static void ForgetHint(string hint) => Set("hints.shown." + hint, false);

    internal static bool GroupAiEnabled => Get(GroupAiRules.EnabledKey, false);
    internal static bool GroupAiAddsFirst => Get(GroupAiRules.AddsFirstKey, true);

    internal static bool GroupAiBandagesFromBag => Get(GroupAiBandageRules.FromBagKey, false);

    internal static void SetGroupAiEnabled(bool on)
    {
        var before = GroupAiEnabled;
        Set(GroupAiRules.EnabledKey, on);
        DelversHost.Info($"CORE_SETTING groupai={on.ToString().ToLowerInvariant()}");
        GroupAiPolicy.ResetCampaign();
        if (GroupAiNotice.Due(before, on)) GroupAiNotice.Show();
    }

    internal static void SetGroupAiBandagesFromBag(bool on)
    {
        Set(GroupAiBandageRules.FromBagKey, on);
        DelversHost.Info($"CORE_SETTING groupai-bandages-from-bag={on.ToString().ToLowerInvariant()}");
    }

    internal static bool FatalFromHeavyOnly => Get(WoundRules.FromHeavyOnlyKey, true);
    internal static bool FatalBandageCloses => Get(WoundRules.FatalBandageClosesKey, false);

    internal static bool FocusNativeHealers => Get(GroupAiRules.FocusNativeHealersKey, true);

    internal const string ReviveScrollKey = "revive.scroll.offered";

    internal static bool ReviveScrollOffered => Get(ReviveScrollKey, true);

    internal static bool ShieldBandShown => Get(QolText.ShieldBandKey, true);

    internal static void SetShieldBandShown(bool on)
    {
        Set(QolText.ShieldBandKey, on);
        DelversHost.Info($"CORE_SETTING shield-band={on.ToString().ToLowerInvariant()}");
    }

    internal static bool TacticalEnabled => Get(QolText.TacticalKey, true);

    internal static void SetTacticalEnabled(bool on)
    {
        Set(QolText.TacticalKey, on);
        DelversHost.Info($"CORE_SETTING tactical={on.ToString().ToLowerInvariant()}");
    }

    internal static void SetTacticalKey(int key) => Write(TacticalFormationKeyRules.SettingKey, () => File().Set(TacticalFormationKeyRules.SettingKey, (double)key));

    internal static bool SummonsFollowTarget => Get(QolText.SummonFollowKey, true);

    internal static void SetSummonsFollowTarget(bool on)
    {
        Set(QolText.SummonFollowKey, on);
        DelversHost.Info($"CORE_SETTING summons-follow-target={on.ToString().ToLowerInvariant()}");
    }

    internal static bool BurialWarning => Get(CorpseRules.BurialWarningKey, true);

    internal static void SetBurialWarning(bool on)
    {
        Set(CorpseRules.BurialWarningKey, on);
        DelversHost.Info($"CORE_SETTING burial-warning={on.ToString().ToLowerInvariant()}");
    }

    internal static void SetReviveScrollOffered(bool on)
    {
        Set(ReviveScrollKey, on);
        DelversHost.Info($"CORE_SETTING revive-scroll={on.ToString().ToLowerInvariant()}");
        try { ReviveScroll.ApplyMerchantSetting(); }
        catch (Exception ex) { DelversHost.Warning("CORE_REVIVE_SCROLL_SETTING_FAILED: " + ex.Message); }
    }

    internal static void ResetLifecycle()
    {
        file = null;
        loadErrorReported = false;
    }

    // The switches of other mods, each under its pack.
    private static string PackKey(string pack, string name)
    {
        PackIds.Require(pack, nameof(pack));
        if (string.IsNullOrEmpty(name) || !name.All(char.IsLetterOrDigit)) throw new ArgumentException("A switch's name uses letters and digits.", nameof(name));
        return "packs." + pack + "." + name;
    }

    internal static bool PackSwitch(string pack, string name, bool fallback) => Get(PackKey(pack, name), fallback);

    internal static void SetPackSwitch(string pack, string name, bool on) => Set(PackKey(pack, name), on);

    private static bool Get(string key, bool fallback)
    {
        try
        {
            var settings = File();
            var value = settings.Get(key, fallback);
            if (settings.LoadError != null && !loadErrorReported)
            {
                loadErrorReported = true;
                DelversHost.Warning("CORE_SETTINGS_UNREADABLE defaults=active: " + settings.LoadError);
            }
            for (var line = settings.TakeTypeWarning(); line != null; line = settings.TakeTypeWarning()) DelversHost.Warning(line);
            return value;
        }
        catch (Exception ex)
        {
            DelversHost.Warning("CORE_SETTINGS_READ_FAILED: " + ex.Message);
            return fallback;
        }
    }

    internal static double? Number(string key)
    {
        try
        {
            var settings = File();
            var value = settings.GetNumber(key);
            if (settings.LoadError != null && !loadErrorReported)
            {
                loadErrorReported = true;
                DelversHost.Warning("CORE_SETTINGS_UNREADABLE defaults=active: " + settings.LoadError);
            }
            return value;
        }
        catch (Exception ex)
        {
            DelversHost.Warning("CORE_SETTINGS_READ_FAILED: " + ex.Message);
            return null;
        }
    }

    private static void Set(string key, bool value) => Write(key, () => File().Set(key, value));

    private static void Write(string key, Action write)
    {
        try { write(); }
        catch (Exception ex)
        {
            DelversHost.Error("CORE_SETTINGS_WRITE_FAILED key=" + key + ": " + ex);
        }
    }

    internal static string FilePath
    {
        get
        {
            if (copyPath != null) return copyPath;
            var root = Application.persistentDataPath;
            var game = GameFolder();
            try
            {
                var outside = CoreSettingsCopyRules.OutsideRoot(Environment.GetEnvironmentVariable(CoreSettingsCopyRules.GameSavesVariable), root);
                var (path, id, source) = CoreSettingsCopyRules.Prepare(root, game, outside);
                var migrated = source != null;
                copyPath = path;
                copyId = id;
                DelversHost.Info(CoreSettingsCopyRules.Line(id, game, migrated, source));
            }
            catch (Exception ex)
            {
                copyPath = CoreSettingsCopyRules.CopyPath(root, game);
                copyId = CoreSettingsCopyRules.CopyId(game);
                DelversHost.Warning("CORE_SETTINGS_COPY_FAILED id=" + (copyId ?? "-") + ": " + ex.Message);
            }
            return copyPath;
        }
    }

    internal static string CopyId
    {
        get
        {
            _ = FilePath;
            return copyId;
        }
    }

    private static string copyPath, copyId;

    private static string GameFolder()
    {
        try
        {
            var data = Application.dataPath;
            return string.IsNullOrWhiteSpace(data) ? null : Path.GetDirectoryName(Path.GetFullPath(data));
        }
        catch { return null; }
    }

    private static CoreSettingsFile File()
    {
        var path = FilePath;
        if (file == null || !string.Equals(file.FilePath, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            file = new CoreSettingsFile(path);
        return file;
    }
}
