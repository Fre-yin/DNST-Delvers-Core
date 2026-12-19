using HarmonyLib;

namespace DungeonSettlersDelvers.Core;

internal static class ApocalypseAmbush
{
    private static readonly string[] Keys = { "AFFECTER_Unawared", "AFFECTER_Surprised" };
    private static bool? logged;

    internal static bool BonusOff { get; private set; }

    internal static void ResetLifecycle()
    {
        BonusOff = false;
        logged = null;
    }

    internal static void Sync()
    {
        var sheet = DataSheetManager.Instance?._affecter;
        if (sheet == null) return;
        var off = ApocalypseRules.InstantCombat;
        var native = float.NaN;
        foreach (var key in Keys)
        {
            // Always write, also the native value: that clears an earlier campaign's 0.
            if (!sheet.TryGetBaseAdjustStat(key, StatType.DamageTakenBonus, out var value)) continue;
            Write(sheet, key, off ? 0f : value);
            native = value;
        }
        BonusOff = off;
        if (logged == off) return;
        logged = off;
        DelversHost.Info(FormattableString.Invariant(
            $"CORE_APOCALYPSE_AMBUSH bonus={(off ? "off" : "native")} DamageTakenBonus={(off ? 0f : native):0.#} native={native:0.#}"));
    }

    internal static void Audit()
    {
        var sheet = DataSheetManager.Instance?._affecter ?? throw new InvalidOperationException("affecter sheet missing");
        const string key = "AFFECTER_Unawared";
        if (!sheet.TryGetBaseAdjustStat(key, StatType.DamageTakenBonus, out var native) || !(native > 0f))
            throw new InvalidOperationException("no native DamageTakenBonus on " + key);
        try
        {
            Write(sheet, key, 0f);
            var zero = Read(sheet, key);
            if (zero != 0f) throw new InvalidOperationException($"override 0 reads back {zero}");
            Write(sheet, key, native);
            var back = Read(sheet, key);
            if (back != native) throw new InvalidOperationException($"override {native} reads back {back}");
        }
        finally { Sync(); }
    }

    private static void Write(AffecterSheet sheet, string key, float value)
        => sheet.ApplyRuntimeAdjustStatOverride(new AffecterStatOverride(key, StatType.DamageTakenBonus, value, false));

    private static float Read(AffecterSheet sheet, string key)
    {
        var stats = sheet._affecterTable[key]?.AdjustStats ?? throw new InvalidOperationException("no stats on " + key);
        return stats.TryGetValue(StatType.DamageTakenBonus, out var value) ? value : float.NaN;
    }
}

// Every native restore of the per-campaign overrides: ApplyRuntimeAdjustStatOverrides calls it first, an invalid balance
// snapshot calls it alone. ApplyRuntimeAdjustStatOverrides and CampaignBalanceRuntime.ApplySnapshot themselves are not hooked:
// both take game structs, and passing those through the Il2CppInterop trampoline can crash.
[HarmonyPatch(typeof(AffecterSheet), nameof(AffecterSheet.RestoreRuntimeAdjustStatOverrides))]
internal static class ApocalypseAmbushRestorePatch
{
    private static void Postfix() => ApocalypseHooks.Run("ambush-restore", ApocalypseAmbush.Sync);
}
