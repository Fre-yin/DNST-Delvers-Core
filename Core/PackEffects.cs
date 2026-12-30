using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
#if BEPINEX
using DamageExecutionData = global::Refactor.Combat.DamageExecutionData;
using DamageSimulator = global::Refactor.Combat.ExecutionProcess.DamageSimulator;
using GameResourceLoader = global::Refactor.Addressable.GameResourceLoader;
#else
using DamageExecutionData = Il2CppRefactor.Combat.DamageExecutionData;
using DamageSimulator = Il2CppRefactor.Combat.ExecutionProcess.DamageSimulator;
using GameResourceLoader = Il2CppRefactor.Addressable.GameResourceLoader;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    internal static readonly PackEffectRegistry PackEffects = CoreRegistries.Track(new PackEffectRegistry());

    // Adds an effect to the game's effect table. Give it to a unit with the game's own step Execution.AddAffecter. Register while the
    // mod starts: the game reads its tables once. Since API 1.20.0.
    public static IDisposable RegisterEffect(string packId, DelversEffect effect)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            var lease = PackEffects.Register(packId, effect);
            PackEffectTables.Changed();
            return lease;
        }
    }
}

// The mods' effects in the game: rows, texts, icons, and what they do to damage.
internal static class PackEffectTables
{
    // A game effect without a class of its own behind it; its values are not taken over.
    private const string Template = "AFFECTER_IronWall";

    private static readonly Dictionary<string, Sprite> icons = new(StringComparer.Ordinal);
    // The effects that change damage, read once per registration: the game asks for every strike.
    private static (string Key, float Factor)[] guards;
    // The same for healing spells.
    private static (string Key, float Factor)[] blessings;

    internal static void Changed() => guards = blessings = null;

    internal static void AddRows(AffecterSheet sheet)
    {
        if (sheet?._affecterTable == null) return;
        foreach (var entry in DelversCoreRuntime.PackEffects.Snapshot())
        {
            var effect = entry.Effect;
            try
            {
                if (UnknownStat(effect) is { } unknown)
                {
                    DelversHost.Warning($"CORE_PACK_EFFECT_REFUSED key={effect.Key} pack={entry.Pack} reason=stat-unknown stat={unknown}");
                    continue;
                }
                var (ok, row) = CoreAffecterRows.Add(sheet, effect.Key, Template, "effect of " + entry.Pack, null, false, effect.MaxStack, effect.HasDuration,
                    Array.Empty<string>(), effect.Positive, !effect.Hidden);
                if (!ok) DelversHost.Warning($"CORE_PACK_EFFECT_REFUSED key={effect.Key} pack={entry.Pack} reason=template-missing");
                if (row == null) continue;
                row.FloatValues = new Il2CppStructArray<float>(effect.Values);
                if (effect.StatsPerStack.Count > 0)
                {
                    var texts = new List<string>();
                    foreach (var stat in effect.StatsPerStack)
                    {
                        row.AdjustStatsPerStack[Enum.Parse<StatType>(stat.Key)] = stat.Value;
                        texts.Add(PackEffectRules.StatText(stat.Key, stat.Value));
                    }
                    row.AdjustStatsPerStackData = new Il2CppStringArray(texts.ToArray());
                }
                DelversHost.Info($"CORE_PACK_EFFECT_ADDED key={effect.Key} pack={entry.Pack}");
            }
            catch (Exception ex) { DelversHost.Error($"CORE_PACK_EFFECT_FAILED key={effect.Key} pack={entry.Pack}: {ex}"); }
        }
    }

    // A stat the game does not have, asked before the row stands in the table; null when all are known.
    private static string UnknownStat(DelversEffect effect)
    {
        foreach (var stat in effect.StatsPerStack.Keys) if (!Enum.TryParse<StatType>(stat, out _)) return stat;
        return null;
    }

    internal static void AddTexts(TextSheet sheet, LanguageType language)
    {
        if (sheet?._tableData == null || sheet._textTable == null) return;
        foreach (var entry in DelversCoreRuntime.PackEffects.Snapshot())
        {
            try
            {
                TreeSkillTables.AddText(sheet, language, PackEffectRules.NameKey(entry.Effect.Key), entry.Effect.Names);
                TreeSkillTables.AddText(sheet, language, PackEffectRules.DescriptionKey(entry.Effect.Key), entry.Effect.Descriptions);
            }
            catch (Exception ex) { DelversHost.Error($"CORE_PACK_EFFECT_TEXT_FAILED key={entry.Effect.Key} pack={entry.Pack}: {ex}"); }
        }
    }

    // The effect's own icon; else the key of the game's icon to show instead goes into key. The effect bar asks often, so every other
    // key leaves at the first comparison.
    internal static bool TryIcon(ref string key, out Sprite icon)
    {
        icon = null;
        if (key == null || !key.StartsWith(CoreSavePackKeys.AffecterPrefix, StringComparison.Ordinal)
            || !DelversCoreRuntime.PackEffects.TryGet(key, out var entry)) return false;
        if (!icons.TryGetValue(key, out icon))
        {
            try { icon = string.IsNullOrEmpty(entry.Effect.IconFile) ? null : CoreAssets.PackIcon(entry.Effect.IconFile, effect: true); }
            catch (Exception ex) { DelversHost.Error($"CORE_PACK_EFFECT_ICON_FAILED key={key}: {ex}"); }
            icons[key] = icon;
        }
        if (icon) return true;
        key = string.IsNullOrEmpty(entry.Effect.IconFallback) ? Template : entry.Effect.IconFallback;
        return false;
    }

    // Whether any mod's effect changes the damage taken at all.
    internal static bool ChangesDamage => With(effect => effect.DamageTakenFactor).Length > 0;

    internal static float DamageTaken(IEntity target, float damage)
    {
        guards ??= With(effect => effect.DamageTakenFactor);
        return damage > 0f ? PackEffectRules.Under(damage, FactorsOn(target, guards)) : damage;
    }

    // How much stronger a healing spell works on the unit.
    internal static float HealTaken(IEntity target)
    {
        blessings ??= With(effect => effect.HealTakenFactor);
        return PackEffectRules.Under(1f, FactorsOn(target, blessings));
    }

    private static (string Key, float Factor)[] With(Func<DelversEffect, float> factor)
    {
        var changing = new List<(string Key, float Factor)>();
        foreach (var entry in DelversCoreRuntime.PackEffects.Snapshot())
            if (factor(entry.Effect) != 1f) changing.Add((entry.Effect.Key, factor(entry.Effect)));
        return changing.ToArray();
    }

    private static List<float> FactorsOn(IEntity target, (string Key, float Factor)[] effects)
    {
        var factors = new List<float>();
        var affecters = effects.Length == 0 || target == null ? null : CoreGame.Component<AffecterComponent>(target);
        if (affecters == null) return factors;
        foreach (var (key, factor) in effects) if (affecters.Has(key)) factors.Add(factor);
        return factors;
    }
}

[HarmonyPatch(typeof(AffecterSheet), nameof(AffecterSheet.Parse))]
internal static class PackEffectRowPatch
{
    private static void Postfix(AffecterSheet __instance)
    {
        try { PackEffectTables.AddRows(__instance); }
        catch (Exception ex) { DelversHost.Error("CORE_PACK_EFFECT_ROWS_FAILED: " + ex); }
    }
}

[HarmonyPatch(typeof(TextSheet), nameof(TextSheet.ParseMatchingLanguage))]
internal static class PackEffectTextPatch
{
    private static void Postfix(TextSheet __instance, LanguageType type)
    {
        try { PackEffectTables.AddTexts(__instance, type); }
        catch (Exception ex) { DelversHost.Error("CORE_PACK_EFFECT_TEXTS_FAILED: " + ex); }
    }
}

[HarmonyPatch(typeof(GameResourceLoader), nameof(GameResourceLoader.LoadAffecterIcon))]
internal static class PackEffectIconPatch
{
    private static bool Prefix(ref string key, ref Sprite __result)
    {
        if (!PackEffectTables.TryIcon(ref key, out var icon)) return true;
        __result = icon;
        return false;
    }
}

[HarmonyPatch(typeof(GameResourceLoader), nameof(GameResourceLoader.LoadAffecterIconWithSkill))]
internal static class PackEffectIconWithSkillPatch
{
    private static bool Prefix(ref string key, ref Sprite __result)
    {
        if (!PackEffectTables.TryIcon(ref key, out var icon)) return true;
        __result = icon;
        return false;
    }
}

// After the game reckoned a strike in full, resistances, block and every bonus included, and before it takes from shields and health.
// PackEffectDamageInstall puts it on once the game's combat data is loaded, because the class reads that data when it is first used.
internal static class PackEffectDamagePatch
{
    private static bool failed;

    private static void Postfix(DamageExecutionData data, ref float __result)
    {
        try { __result = PackEffectTables.DamageTaken(data?.Target, __result); }
        catch (Exception ex)
        {
            if (failed) return;
            failed = true;
            DelversHost.Error("CORE_PACK_EFFECT_DAMAGE_FAILED: " + ex);
        }
    }
}

internal static class PackEffectDamageInstall
{
    private const string Name = "pack-effect-damage";
    private static readonly LatePatchGate gate = new();

    internal static void ResetLifecycle() => gate.Reset();

    internal static void TryInstall(string at)
    {
        if (!PackEffectTables.ChangesDamage || gate.State != LatePatchState.Waiting || !gate.ShouldTry(FalconCritInstall.CombatDataReady())) return;
        gate.Record(Install());
        DelversHost.Info(LatePatchGate.Line(Name, at, gate.State));
    }

    private static bool Install()
    {
        try
        {
            var owner = DelversCoreRuntime.HarmonyOwner;
            if (owner == null) return false;
            new Harmony(owner).Patch(AccessTools.Method(typeof(DamageSimulator), "CalculateValue"),
                postfix: new HarmonyMethod(AccessTools.Method(typeof(PackEffectDamagePatch), "Postfix")));
            return true;
        }
        catch (Exception ex)
        {
            DelversHost.Error("CORE_PATCH_LATE_FAILED name=" + Name + " error=" + ex);
            return false;
        }
    }
}
