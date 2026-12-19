using HarmonyLib;

namespace DungeonSettlersDelvers.Core;

internal static class ApocalypseTooltip
{
    private const string ResourceSectionKey = "TEXTKEY_CreateCampaign_DifficultyTooltip_ResourceSection";
    private const string MonsterSectionKey = "TEXTKEY_CreateCampaign_DifficultyTooltip_MonsterDifficulty";
    private const string PlayerSectionKey = "TEXTKEY_CreateCampaign_DifficultyTooltip_PlayerDifficulty";

    internal static void Apply(Tooltip_Difficulty tooltip, bool combat, int difficulty)
    {
        if (tooltip == null || !ApocalypseDifficulty.Shows(combat, difficulty) || !CampaignScreenOpen()) return;
        UniqueCandidateLocalization.EnsureCurrent();
        if (tooltip._titleText != null) tooltip._titleText.text = MenuText.Pick(ApocalypseText.TitleColoured);
        if (tooltip._desText != null)
            tooltip._desText.text = MenuText.Pick(combat ? ApocalypseText.CombatDescription : ApocalypseText.ManagementDescription);
        if (!combat)
        {
            if (tooltip._resourceSection == null) return;
            var resources = Tooltip_Difficulty.GetManagementResourceRows((ManagementDifficulty)difficulty);
            if (resources == null) return;
            AddRow(resources, ApocalypseText.TooltipMerchantGoods, ApocalypseText.TooltipFewer);
            EnsureRows(tooltip._resourceSection, resources.Count, "resource");
            tooltip._resourceSection.SetUI(ResourceSectionKey, resources);
            return;
        }
        var level = (CombatDifficulty)difficulty;
        if (tooltip._monsterSection != null)
        {
            var monster = CombatRows(Tooltip_Difficulty.GetMonsterDifficultyAffecterKey(level), true);
            AddRow(monster, ApocalypseText.TooltipEnemiesAttack, ApocalypseText.TooltipAtOnce);
            AddRow(monster, ApocalypseText.TooltipAmbush, ApocalypseText.TooltipRemoved);
            AddRow(monster, WoundText.TooltipWounds, WoundText.TooltipBleedOn);
            EnsureRows(tooltip._monsterSection, monster.Count, "monster");
            tooltip._monsterSection.SetUI(MonsterSectionKey, monster);
        }
        if (tooltip._playerSection != null && CoreSettings.ApocalypseNoPause)
        {
            var player = CombatRows(Tooltip_Difficulty.GetPlayerDifficultyAffecterKey(level), false);
            AddRow(player, ApocalypseText.TooltipPauseKey, ApocalypseText.TooltipSlowMotion);
            EnsureRows(tooltip._playerSection, player.Count, "player");
            tooltip._playerSection.SetUI(PlayerSectionKey, player);
        }
    }

    private static void EnsureRows(DifficultyTooltipSection section, int needed, string name)
    {
        var rows = section?._rows;
        if (rows == null || rows.Count == 0 || rows.Count >= needed) return;
        var before = rows.Count;
        while (rows.Count < needed)
        {
            var last = rows[rows.Count - 1];
            var clone = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent);
            clone.name = last.gameObject.name + "_DelversCore" + rows.Count;
            clone.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
            var row = clone.GetComponent<TooltipValueRow>();
            if (row == null)
            {
                UnityEngine.Object.Destroy(clone);
                break;
            }
            rows.Add(row);
        }
        DelversHost.Info("CORE_APOCALYPSE_TOOLTIP_ROWS section=" + name + " before=" + before + " after=" + rows.Count);
    }

    private static Il2CppSystem.Collections.Generic.List<DifficultyTooltipRow> CombatRows(string affecterKey, bool invert)
        => (string.IsNullOrEmpty(affecterKey) ? null : Tooltip_Difficulty.GetCombatAffecterRows(affecterKey, invert))
            ?? new Il2CppSystem.Collections.Generic.List<DifficultyTooltipRow>();

    private static bool CampaignScreenOpen()
    {
        var panel = UnityEngine.Object.FindObjectOfType<SubUI_CampaignSetting>();
        return panel != null && panel.isActiveAndEnabled;
    }

    private static void AddRow(Il2CppSystem.Collections.Generic.List<DifficultyTooltipRow> rows,
        UniqueCandidateTranslations label, UniqueCandidateTranslations value)
        => DelversNativeList.AddValue(rows, new DifficultyTooltipRow
        {
            Label = MenuText.Pick(label),
            Value = MenuText.Pick(value),
            ValueColor = TextColor.Negative
        });
}

[HarmonyPatch(typeof(Tooltip_Difficulty), nameof(Tooltip_Difficulty.ShowCombatDifficulty))]
internal static class ApocalypseCombatTooltipPatch
{
    // After the body: Show has set the title before and the body ends with the description.
    private static void Postfix(Tooltip_Difficulty __instance, CombatDifficulty difficulty)
        => ApocalypseHooks.Run("combat-tooltip", () => ApocalypseTooltip.Apply(__instance, true, (int)difficulty));
}

[HarmonyPatch(typeof(Tooltip_Difficulty), nameof(Tooltip_Difficulty.ShowManagementDifficulty))]
internal static class ApocalypseManagementTooltipPatch
{
    private static void Postfix(Tooltip_Difficulty __instance, ManagementDifficulty difficulty)
        => ApocalypseHooks.Run("management-tooltip", () => ApocalypseTooltip.Apply(__instance, false, (int)difficulty));
}
