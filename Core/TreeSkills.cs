using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CarrierSkill = global::Refactor.Combat.SkillRelated.SKILL_Hammering;
using CombatFX_Base = global::Refactor.FX.CombatFX_Base;
using ExecutionContext = global::Refactor.Combat.ExecutionContext;
using ExecutionDataList = Il2CppSystem.Collections.Generic.List<global::Refactor.Combat.IExecutionData>;
using ExecutionDataRoutine = Il2CppSystem.Collections.Generic.IEnumerator<global::Refactor.Combat.IExecutionData>;
using ExecutionDataSequence = Il2CppSystem.Collections.Generic.IEnumerable<global::Refactor.Combat.IExecutionData>;
using IExecutionData = global::Refactor.Combat.IExecutionData;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CarrierSkill = Il2CppRefactor.Combat.SkillRelated.SKILL_Hammering;
using CombatFX_Base = Il2CppRefactor.FX.CombatFX_Base;
using ExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using ExecutionDataList = Il2CppSystem.Collections.Generic.List<Il2CppRefactor.Combat.IExecutionData>;
using ExecutionDataRoutine = Il2CppSystem.Collections.Generic.IEnumerator<Il2CppRefactor.Combat.IExecutionData>;
using ExecutionDataSequence = Il2CppSystem.Collections.Generic.IEnumerable<Il2CppRefactor.Combat.IExecutionData>;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
#endif

namespace DungeonSettlersDelvers.Core;

// One use of a registered tree skill, for its effect.
public sealed class DelversSkillCast
{
    internal DelversSkillCast(IEntity user, IEntity target, IInMapDataSupplier map, float[] values)
    {
        User = user;
        Target = target;
        Map = map;
        Values = values;
    }

    public IEntity User { get; }
    // The unit the skill was aimed at; null when it was aimed at a cell.
    public IEntity Target { get; }
    public IInMapDataSupplier Map { get; }
    // The numbers the skill was registered with.
    public float[] Values { get; }
}

// What a use of the skill does, as the game's own execution steps in their order. Each step is asked for when its turn comes, so
// an effect written with yield sees the state of that moment: after a delay it finds who stands there now, and after a strike the
// report of RegisterSkillHits has already run. A use that is broken off asks for no further step. Only when the game cannot take
// the steps one by one are all of them built at the start; the log then names DELVERS_CHANNEL_ROUTINE.
public delegate IEnumerable<IExecutionData> DelversSkillEffect(DelversSkillCast cast);

public static partial class DelversCoreRuntime
{
    internal static readonly TreeSkillRegistry TreeSkills = CoreRegistries.Track(new TreeSkillRegistry());

    // Puts a skill into one of the game's skill trees. Core adds its row, place, texts and icon to the game's tables, runs the
    // effect and keeps the learned skill in the save (CoreSaveTreeSkills). Register while the mod starts: the game reads its tables
    // once. Disposing the lease ends the registration; what the game already read stays until it closes, because a running campaign
    // may hold the skill. Since API 1.16.0.
    public static IDisposable RegisterTreeSkill(string packId, DelversTreeSkill skill, DelversSkillEffect effect = null)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            var lease = TreeSkills.Register(packId, skill, effect);
            TreeSkillTables.NoteRegistration(packId, skill.Key);
            return lease;
        }
    }
}

// The registered tree skills in the game's tables. The game builds a skill's class and its effect's class from the key, so both are
// asked for by the key of the game skill that stands in. A skill with an effect of its own runs in one plain melee class of the
// game whose routine is replaced for registered keys; every other key passes at once.
internal static class TreeSkillTables
{
    // The skills that could not get their row or place: they stay out of the game, and saving treats them like a missing mod's.
    private static readonly HashSet<string> refused = new(StringComparer.Ordinal);
    // The skills whose row Core put into the game's table.
    private static readonly HashSet<string> rows = new(StringComparer.Ordinal);
    private static bool tablesRead;
    private static readonly Dictionary<string, Sprite> icons = new(StringComparer.Ordinal);

    internal static bool IsRefused(string key) => refused.Contains(key);

    internal static bool TryGet(string key, out TreeSkillRegistry.Entry entry)
    {
        entry = null;
        return key != null && key.StartsWith(CoreSavePackKeys.SkillPrefix, StringComparison.Ordinal) && !IsRefused(key)
            && DelversCoreRuntime.TreeSkills.TryGet(key, out entry);
    }

    // The game reads its tables once, so a skill registered after that is in none of them.
    internal static void NoteRegistration(string pack, string key)
    {
        if (tablesRead && !rows.Contains(key)) Refuse(pack, key, "registered-too-late");
    }

    private static void Refuse(string pack, string key, string reason)
    {
        refused.Add(key);
        DelversHost.Warning($"CORE_TREE_SKILL_REFUSED key={key} pack={pack} reason={reason}");
    }

    // One skill after the other: what goes wrong with one never reaches the next.
    private static void ForEach(string step, Action<TreeSkillRegistry.Entry> action)
    {
        foreach (var entry in DelversCoreRuntime.TreeSkills.Snapshot())
        {
            if (IsRefused(entry.Skill.Key)) continue;
            try { action(entry); }
            catch (Exception ex)
            {
                DelversHost.Error($"CORE_TREE_SKILL_{step}_FAILED key={entry.Skill.Key} pack={entry.Pack}: {ex}");
                Refuse(entry.Pack, entry.Skill.Key, step.ToLowerInvariant() + "-failed");
            }
        }
    }

    internal static void AddRows(SkillSheet sheet)
    {
        var table = sheet?._skillTable;
        if (table == null) return;
        tablesRead = true;
        ForEach("ROW", entry => AddRow(table, entry));
        for (var before = -1; before != refused.Count;)
        {
            before = refused.Count;
            ForEach("PREREQUISITE", entry =>
            {
                var needed = entry.Skill.Prerequisite;
                if (TreeSkillRules.IsFree(needed) || !IsRefused(needed) && table.ContainsKey(needed)) return;
                table.Remove(entry.Skill.Key);
                rows.Remove(entry.Skill.Key);
                Refuse(entry.Pack, entry.Skill.Key, "prerequisite-missing prerequisite=" + needed);
            });
        }
    }

    private static void AddRow(Il2CppSystem.Collections.Generic.Dictionary<string, SkillTableData> table, TreeSkillRegistry.Entry entry)
    {
        var skill = entry.Skill;
        if (table.ContainsKey(skill.Key))
        {
            if (!rows.Contains(skill.Key)) Refuse(entry.Pack, skill.Key, "key-taken");
            return;
        }
        var problem = !table.TryGetValue(skill.Template, out var template) || template == null ? "template-missing"
            : template.SkillType != (skill.Passive ? SkillType.Passive : SkillType.Active) ? "template-type type=" + template.SkillType
            : Skill_Base.FindPublisherType(ClassKey(entry)) == null ? "class-missing class=" + ClassKey(entry) : null;
        if (problem != null)
        {
            Refuse(entry.Pack, skill.Key, problem + " template=" + skill.Template);
            return;
        }
        table.Add(skill.Key, Row(skill, template));
        rows.Add(skill.Key);
    }

    private static SkillTableData Row(DelversTreeSkill skill, SkillTableData t) => new()
    {
        Key = skill.Key,
        DevComment_SkillName = skill.Key,
        DevComment_SkillFloatValues = "",
        SkillType = skill.Passive ? SkillType.Passive : SkillType.Active,
        IsBasicAttackSkill = skill.BasicAttack,
        FloatValues = skill.Values,
        DamageType = t.DamageType,
        HitType = t.HitType,
        TargetType = t.TargetType,
        AffectTarget = t.AffectTarget,
        Range = skill.Range > 0 ? skill.Range : t.Range,
        AreaType = t.AreaType,
        AreaRadius = t.AreaRadius,
        AllowTargetOutside = t.AllowTargetOutside,
        AllowOvercomeWall = t.AllowOvercomeWall,
        IsDelayAdjustedByAttackSpeed = t.IsDelayAdjustedByAttackSpeed,
        StartDelay = skill.StartDelay ?? t.StartDelay,
        EndDelay = skill.EndDelay ?? t.EndDelay,
        Cooldown = skill.Cooldown,
        Duration = t.Duration,
        EnergyCost = skill.Energy,
        DurabilityCost = skill.DurabilityCost,
        ProperDurabilityEquip = skill.DurabilityCost == 0 ? EquipmentType.None
            : skill.DurabilitySlot == TreeSkillRules.ShieldHand ? EquipmentType.Secondary : EquipmentType.Primary,
        RequiredEquipment = string.IsNullOrEmpty(skill.RequiredEquipment) ? TreeSkillRules.None : skill.RequiredEquipment,
        AmmoType = t.AmmoType,
        AmmoAmount = t.AmmoAmount,
        CreatureKey = t.CreatureKey,
        CreatureAmount = t.CreatureAmount,
        RequiredSkillPoint = skill.Points,
        RequiredLevel = skill.Level,
        PrerequisiteSkills = new[] { string.IsNullOrEmpty(skill.Prerequisite) ? TreeSkillRules.None : skill.Prerequisite },
        Categories = t.Categories
    };

    internal static void AddPlaces(SkillTreeSheet sheet)
    {
        if (sheet?._skillTree == null || sheet._skillToTree == null) return;
        ForEach("PLACE", entry =>
        {
            var skill = entry.Skill;
            if (skill.BasicAttack) return;
            var index = TreeSkillRules.IndexOf(skill.Row, skill.Column);
            var problem = !sheet._skillTree.TryGetValue(skill.Tree, out var places) || places == null || index >= places.Count ? "tree-missing"
                : !rows.Contains(skill.Key) ? "row-missing"
                : !TreeSkillRules.CanTake(places[index], skill.Key) ? "place-taken by=" + places[index] : null;
            if (problem != null)
            {
                Refuse(entry.Pack, skill.Key, $"{problem} tree={skill.Tree} row={skill.Row} column={skill.Column}");
                return;
            }
            sheet._skillToTree[skill.Key] = skill.Tree;
            places[index] = skill.Key;
            DelversHost.Info($"CORE_TREE_SKILL_ADDED key={skill.Key} pack={entry.Pack} tree={skill.Tree} row={skill.Row} column={skill.Column} points={skill.Points}");
        });
    }

    internal static void AddTexts(TextSheet sheet, LanguageType language)
    {
        if (sheet?._tableData == null || sheet._textTable == null) return;
        foreach (var entry in DelversCoreRuntime.TreeSkills.Snapshot())
        {
            try
            {
                AddText(sheet, language, TreeSkillRules.NameKey(entry.Skill.Key), entry.Skill.Names);
                AddText(sheet, language, TreeSkillRules.DescriptionKey(entry.Skill.Key), entry.Skill.Descriptions);
            }
            catch (Exception ex) { DelversHost.Error($"CORE_TREE_SKILL_TEXT_FAILED key={entry.Skill.Key} pack={entry.Pack}: {ex}"); }
        }
    }

    internal static void AddText(TextSheet sheet, LanguageType language, string key, IReadOnlyDictionary<string, string> texts)
    {
        if (!sheet._tableData.TryGetValue(key, out var row) || row == null)
        {
            row = TextRow(key, texts);
            sheet._tableData.Add(key, row);
        }
        sheet._textTable[key] = TextKeyLanguageTool.GetPreferredText(TextKeyLanguageTool.GetTextByLanguage(row, language), row.English);
    }

    private static TextKeyTableData TextRow(string key, IReadOnlyDictionary<string, string> texts)
    {
        string In(string language) => CoreTextLayout.KeepUnits(TreeSkillRules.TextOf(texts, language));
        return new TextKeyTableData
        {
            Key = key,
            English = In("en"),
            Korean = In("ko"),
            French = In("fr"),
            German = In("de"),
            Russian = In("ru"),
            ChineseSimplified = In("zh-Hans"),
            ChineseTraditional = In("zh-Hant"),
            Japanese = In("ja"),
            Spanish = In("es"),
            PortugueseBrazil = In("pt-BR")
        };
    }

    internal static Skill_Base CreateSkill(TreeSkillRegistry.Entry entry)
    {
        var data = DataSheetManager.Instance?.GetSkillData(entry.Skill.Key);
        var skill = data == null ? null : Skill_Base.Create(ClassKey(entry));
        if (skill == null) return null;
        skill._Key_k__BackingField = entry.Skill.Key;
        skill._Data_k__BackingField = data;
        return skill;
    }

    private const string CarrierKey = "SKILL_Hammering";

    // The game skill whose class the skill runs in.
    private static string ClassKey(TreeSkillRegistry.Entry entry) => entry.Effect == null ? entry.Skill.Template : CarrierKey;

    internal static ExecutionDataRoutine Routine(TreeSkillRegistry.Entry entry, IInMapDataSupplier map, ExecutionContext context)
    {
        var steps = new ExecutionDataList();
        try
        {
            var cast = new DelversSkillCast(context?.User, context?.TargetEntity, map, (float[])entry.Skill.Values.Clone());
            if (DelversChannelRoutine.TryCreate(Steps(entry, cast), out var lazy)) return lazy;
            foreach (var step in Steps(entry, cast)) steps.Add(step);
        }
        catch (Exception ex) { EffectFailed(entry, ex); }
        return steps.Cast<ExecutionDataSequence>().GetEnumerator();
    }

    // The effect's steps, each asked for when it is wanted. An effect that fails ends the use without the missing steps; the
    // stand-in's own effect never runs for it.
    private static IEnumerable<IExecutionData> Steps(TreeSkillRegistry.Entry entry, DelversSkillCast cast)
    {
        IEnumerator<IExecutionData> made = null;
        try
        {
            while (true)
            {
                IExecutionData step;
                try
                {
                    made ??= ((DelversSkillEffect)entry.Effect)(cast)?.GetEnumerator();
                    if (made == null || !made.MoveNext()) break;
                    step = made.Current;
                }
                catch (Exception ex)
                {
                    EffectFailed(entry, ex);
                    break;
                }
                if (step != null) yield return step;
            }
        }
        finally { made?.Dispose(); }
    }

    private static void EffectFailed(TreeSkillRegistry.Entry entry, Exception ex)
        => DelversHost.Error($"CORE_TREE_SKILL_EFFECT_FAILED key={entry.Skill.Key} pack={entry.Pack}: {ex}");

    internal static Sprite Icon(DelversTreeSkill skill)
    {
        if (icons.TryGetValue(skill.Key, out var icon)) return icon;
        try { icon = string.IsNullOrEmpty(skill.IconFile) ? null : CoreAssets.PackIcon(skill.IconFile); }
        catch (Exception ex) { DelversHost.Error($"CORE_TREE_SKILL_ICON_FAILED key={skill.Key}: {ex}"); }
        icons[skill.Key] = icon;
        return icon;
    }
}

[HarmonyPatch(typeof(SkillSheet), nameof(SkillSheet.Parse))]
internal static class TreeSkillRowPatch
{
    private static void Postfix(SkillSheet __instance)
    {
        try { TreeSkillTables.AddRows(__instance); }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_ROWS_FAILED: " + ex); }
    }
}

[HarmonyPatch(typeof(SkillTreeSheet), nameof(SkillTreeSheet.Parse))]
internal static class TreeSkillPlacePatch
{
    private static void Postfix(SkillTreeSheet __instance)
    {
        try { TreeSkillTables.AddPlaces(__instance); }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_PLACES_FAILED: " + ex); }
    }
}

[HarmonyPatch(typeof(TextSheet), nameof(TextSheet.ParseMatchingLanguage))]
internal static class TreeSkillTextPatch
{
    private static void Postfix(TextSheet __instance, LanguageType type)
    {
        try { TreeSkillTables.AddTexts(__instance, type); }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_TEXTS_FAILED: " + ex); }
    }
}

[HarmonyPatch(typeof(Skill_Base), nameof(Skill_Base.Create))]
internal static class TreeSkillCreatePatch
{
    private static bool Prefix(string key, ref Skill_Base __result)
    {
        if (!TreeSkillTables.TryGet(key, out var entry)) return true;
        try { __result = TreeSkillTables.CreateSkill(entry); }
        catch (Exception ex)
        {
            DelversHost.Error("CORE_TREE_SKILL_CREATE_FAILED key=" + key + ": " + ex);
            __result = null;
        }
        return false;
    }
}

[HarmonyPatch(typeof(CarrierSkill), nameof(CarrierSkill.SkillRoutine))]
internal static class TreeSkillRoutinePatch
{
    private static bool Prefix(ActiveSkill_Base __instance, IInMapDataSupplier inMapData, ExecutionContext context, ref ExecutionDataRoutine __result)
    {
        if (!TreeSkillTables.TryGet(__instance?.Key, out var entry) || entry.Effect == null) return true;
        __result = TreeSkillTables.Routine(entry, inMapData, context);
        return false;
    }
}

[HarmonyPatch(typeof(CombatFX_Base), nameof(CombatFX_Base.Create))]
internal static class TreeSkillFxPatch
{
    private static void Prefix(ref string key)
    {
        if (TreeSkillTables.TryGet(key, out var entry)) key = TreeSkillRules.VisualOf(entry.Skill);
    }
}

[HarmonyPatch(typeof(CombatFX_Base), nameof(CombatFX_Base.CreateSkillFX))]
internal static class TreeSkillUseFxPatch
{
    private static void Prefix(ref string key)
    {
        if (TreeSkillTables.TryGet(key, out var entry)) key = TreeSkillRules.VisualOf(entry.Skill);
    }
}

[HarmonyPatch(typeof(ResourceLoader), "LoadSkillIcon")]
internal static class TreeSkillIconPatch
{
    private static bool Prefix(ref string key, ref Sprite __result)
    {
        if (!TreeSkillTables.TryGet(key, out var entry)) return true;
        var icon = TreeSkillTables.Icon(entry.Skill);
        if (icon)
        {
            __result = icon;
            return false;
        }
        key = entry.Skill.Template;
        return true;
    }
}

// The game asks a skill's class whether it starts on automatic use. A definition that says no is switched off right after the skill
// was added; from then on the switch is the player's.
[HarmonyPatch(typeof(SkillComponent), nameof(SkillComponent.AddSkill))]
internal static class TreeSkillAutoUsePatch
{
    private static void Prefix(SkillComponent __instance, string key, out bool __state)
    {
        __state = false;
        if (!TreeSkillTables.TryGet(key, out var entry) || entry.Skill.AutoUse || entry.Skill.Passive) return;
        try { __state = !__instance._autoUse.ContainsKey(key); }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_AUTO_FAILED key=" + key + ": " + ex); }
    }

    private static void Postfix(SkillComponent __instance, string key, bool __state)
    {
        if (!__state) return;
        try
        {
            if (__instance._autoUse.ContainsKey(key)) __instance._autoUse[key] = false;
        }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_AUTO_FAILED key=" + key + ": " + ex); }
    }
}

// The price is only known here: the character's aptitude changes it, and it may change again later.
[HarmonyPatch(typeof(UnitSkillContainer), nameof(UnitSkillContainer.LearnSkill))]
internal static class TreeSkillLearnPatch
{
    private static void Postfix(Il2CppSystem.Guid guid, string skill, int requiredSkillPointCost)
    {
        if (!TreeSkillTables.TryGet(skill, out var entry)) return;
        try
        {
            CoreSaveStore.NoteTreeSkill(Guid.Parse(guid.ToString()), skill, entry.Skill.Tree, requiredSkillPointCost);
            DelversHost.Info($"CORE_TREE_SKILL_LEARNED unit={guid.ToString()} key={skill} price={requiredSkillPointCost}");
        }
        catch (Exception ex) { DelversHost.Error("CORE_TREE_SKILL_NOTE_FAILED key=" + skill + ": " + ex); }
    }
}
