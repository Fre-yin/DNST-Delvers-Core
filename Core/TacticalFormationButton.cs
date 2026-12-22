using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if BEPINEX
using TooltipFeedback = global::Refactor.UI.Util.TooltipFeedback;
#else
using TooltipFeedback = Il2CppRefactor.UI.Util.TooltipFeedback;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationButton
{
    private const string ObjectName = "Btn_DelversFormation";

    private static readonly Dictionary<IntPtr, GameObject> buttons = new();
    private static readonly Dictionary<IntPtr, Image> icons = new();
    private static readonly Dictionary<IntPtr, TooltipFeedback> tooltips = new();
    private static readonly Dictionary<IntPtr, (GameObject Box, TMP_Text Label)> keyBoxes = new();
    private static readonly Dictionary<IntPtr, EntitySummaryOptionUI> rows = new();
    private static bool? titleState;
    private static readonly List<UnitEntity> selection = new();
    private static readonly HashSet<string> reported = new(StringComparer.Ordinal);

    internal static void ResetLifecycle()
    {
        buttons.Clear();
        icons.Clear();
        tooltips.Clear();
        keyBoxes.Clear();
        rows.Clear();
        selection.Clear();
        titleState = null;
    }

    internal static void Hide(EntitySummaryOptionUI row)
    {
        var button = Find(row, false);
        if (button != null && button.activeSelf) button.SetActive(false);
    }

    internal static void Show(EntitySummaryOptionUI row, IEnumerable<UnitEntity> units)
    {
        if (!CoreSettings.TacticalEnabled)
        {
            Hide(row);
            return;
        }
        selection.Clear();
        foreach (var unit in units)
            if (unit != null && unit.Faction == FactionType.Player && !unit.IsDead) selection.Add(unit);
        if (selection.Count == 0) return;
        var button = Find(row, true);
        if (button == null) return;
        button.transform.SetAsLastSibling();
        if (!button.activeSelf) button.SetActive(true);
        ShowState(row);
    }

    private static void ShowState(EntitySummaryOptionUI row)
    {
        if (icons.TryGetValue(row.Pointer, out var icon)) ShowState(icon);
        else ShowStateInTitle(TacticalFormation.AllOn(selection));
    }

    private static void ShowState(Image icon)
    {
        if (icon == null) return;
        var on = TacticalFormation.AllOn(selection);
        var sprite = on ? CoreAssets.FormationButtonOn : CoreAssets.FormationButtonOff;
        if (sprite != null) icon.sprite = sprite;
        ShowStateInTitle(on);
    }

    private static void ShowStateInTitle(bool on)
    {
        titleState = on;
        try
        {
            UniqueCandidateLocalization.EnsureCurrent();
            var table = DataSheetManager.Instance?._text?._textTable;
            if (table == null || !table.ContainsKey(TacticalFormationText.NameKey)) return;
            table[TacticalFormationText.NameKey] = TacticalFormationText.TitleWithState(
                MenuText.Pick(TacticalFormationText.Name), MenuText.Pick(on ? TacticalFormationText.StateOn : TacticalFormationText.StateOff), on);
        }
        catch (Exception ex) { ReportOnce("CORE_TACTICAL_TITLE_STATE_FAILED: " + ex.Message); }
    }

    internal static void TitleStateAgain()
    {
        if (titleState is { } on) ShowStateInTitle(on);
    }

    internal static void RefreshAll()
    {
        foreach (var icon in icons.Values) ShowState(icon);
        if (icons.Count == 0 && selection.Count > 0) ShowStateInTitle(TacticalFormation.AllOn(selection));
        foreach (var tooltip in tooltips.Values)
            if (tooltip != null) tooltip.SetTooltipKeyAndRefresh(TacticalFormationText.TooltipKey);
    }

    private static GameObject Find(EntitySummaryOptionUI row, bool create)
    {
        if (row == null) return null;
        if (buttons.TryGetValue(row.Pointer, out var known) && known != null) return known;
        if (!create) return null;
        var made = Make(row, out var icon, out var keyBox, out var keyText);
        if (made == null) return null;
        buttons[row.Pointer] = made;
        rows[row.Pointer] = row;
        if (icon != null) icons[row.Pointer] = icon;
        if (keyBox != null) keyBoxes[row.Pointer] = (keyBox, keyText);
        var tooltip = made.GetComponentInChildren<TooltipFeedback>(true);
        if (tooltip != null) tooltips[row.Pointer] = tooltip;
        return made;
    }

    private static GameObject Make(EntitySummaryOptionUI row, out Image icon, out GameObject keyBoxShown, out TMP_Text keyText)
    {
        icon = null;
        keyBoxShown = null;
        keyText = null;
        var source = row._btns != null && row._btns.Length > 0 ? row._btns[0] : null;
        if (source == null)
        {
            ReportOnce("CORE_TACTICAL_BUTTON_UNAVAILABLE reason=no button in the option row");
            return null;
        }
        var iconPath = PathBelow(source.transform, source._targetImage != null ? source._targetImage.transform : null);
        var keyPath = PathBelow(source.transform, source._txtCase != null ? source._txtCase.transform : null);
        var labelPath = PathBelow(source.transform, source._txt != null ? source._txt.transform : null);
        var copy = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent, false);
        copy.name = ObjectName;
        // The game's toggle would switch the copy on and off and change its sprites on hover.
        var toggle = copy.GetComponent<ToggleButton>();
        if (toggle != null) UnityEngine.Object.DestroyImmediate(toggle);
        var button = copy.GetComponent<Button>();
        if (button == null) button = copy.AddComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        var shown = iconPath == null ? copy.GetComponent<Image>() : copy.transform.Find(iconPath)?.GetComponent<Image>();
        icon = shown;
        button.onClick.AddListener((Action)(() => OnSwitch(row)));
        var trigger = copy.GetComponent<EventTrigger>() ?? copy.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener((Action<BaseEventData>)(data =>
        {
            if (data?.TryCast<PointerEventData>()?.button == PointerEventData.InputButton.Right) OnOpen();
        }));
        trigger.triggers.Add(entry);
        if (shown == null || CoreAssets.FormationButtonOff == null || CoreAssets.FormationButtonOn == null) ReportOnce("CORE_TACTICAL_BUTTON_ICON_MISSING");
        var tooltip = copy.GetComponentInChildren<TooltipFeedback>(true);
        if (tooltip != null) tooltip.SetTooltipKey(TacticalFormationText.TooltipKey);
        else ReportOnce("CORE_TACTICAL_BUTTON_NO_TOOLTIP");
        var keyBox = string.IsNullOrEmpty(keyPath) ? null : copy.transform.Find(keyPath);
        var keyLabel = labelPath == null ? null : (labelPath.Length == 0 ? copy.transform : copy.transform.Find(labelPath))?.GetComponent<TMP_Text>();
        foreach (var label in copy.GetComponentsInChildren<TMP_Text>(true))
            if (label != keyLabel) label.gameObject.SetActive(false);
        if (keyBox != null && keyLabel == null) keyBox.gameObject.SetActive(false);
        else if (keyBox != null)
        {
            keyBoxShown = keyBox.gameObject;
            keyText = keyLabel;
        }
        ShowKey(keyBoxShown, keyText);
        DelversHost.Info($"CORE_TACTICAL_BUTTON_MADE icon={(shown != null && CoreAssets.FormationButtonOn != null ? "own" : "missing")} tooltip={(tooltip != null ? 1 : 0)} key={(keyBoxShown != null ? TacticalFormationKeyRules.Label(TacticalFormationKey.Current) : keyBox != null ? "hidden" : "-")}");
        return copy;
    }

    // The key box shows the formation's key while no binding of the game takes it.
    private static void ShowKey(GameObject keyBox, TMP_Text label)
    {
        if (label != null) label.text = TacticalFormationKeyRules.Label(TacticalFormationKey.Current);
        if (keyBox != null && keyBox.activeSelf != TacticalFormationKey.KeyFree) keyBox.SetActive(TacticalFormationKey.KeyFree);
    }

    internal static void ShowKeyAll()
    {
        foreach (var (box, label) in keyBoxes.Values) ShowKey(box, label);
    }

    private static EntitySummaryOptionUI ShownRow()
    {
        if (selection.Count == 0) return null;
        foreach (var pair in buttons)
            if (pair.Value != null && pair.Value.activeInHierarchy && rows.TryGetValue(pair.Key, out var row)) return row;
        return null;
    }

    internal static bool Shown => ShownRow() != null;

    // The key: as a left click on the shown button. The members switched, 0 when none.
    internal static int SwitchByKey()
    {
        var row = ShownRow();
        if (row == null) return 0;
        OnSwitch(row);
        return selection.Count;
    }

    internal static int OpenByKey()
    {
        if (ShownRow() == null) return 0;
        OnOpen();
        return TacticalFormationWindow.IsOpen ? TacticalFormation.Group(selection).Count : 0;
    }

    internal static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener((Action<BaseEventData>)(_ =>
        {
            try { action(); }
            catch (Exception ex) { ReportOnce("CORE_TACTICAL_UI_FAILED event=" + type + ": " + ex.Message); }
        }));
        trigger.triggers.Add(entry);
    }

    // Left click: the selection's formation the other way round, as the game's own options switch.
    private static void OnSwitch(EntitySummaryOptionUI row)
    {
        try
        {
            if (!TacticalFormation.Switch(selection, !TacticalFormation.AllOn(selection))) return;
            ShowState(row);
            if (row != null && tooltips.TryGetValue(row.Pointer, out var tooltip) && tooltip != null) tooltip.SetTooltipKeyAndRefresh(TacticalFormationText.TooltipKey);
        }
        catch (Exception ex) { ReportOnce("CORE_TACTICAL_SWITCH_FAILED: " + ex.Message); }
    }

    private static void OnOpen()
    {
        try { TacticalFormationWindow.Open(TacticalFormation.Group(selection)); }
        catch (Exception ex) { ReportOnce("CORE_TACTICAL_OPEN_FAILED: " + ex.Message); }
    }

    private static string PathBelow(Transform root, Transform child)
    {
        if (child == null) return null;
        var parts = new List<string>();
        for (var at = child; at != null; at = at.parent)
        {
            if (at == root) return string.Join("/", Enumerable.Reverse(parts));
            parts.Add(at.name);
        }
        return null;
    }

    internal static void ReportOnce(string line)
    {
        if (reported.Add(line)) DelversHost.Warning(line);
    }
}

[HarmonyPatch(typeof(EntitySummaryOptionUI), nameof(EntitySummaryOptionUI.InitToggles))]
internal static class TacticalFormationRowPatch
{
    private static void Postfix(EntitySummaryOptionUI __instance)
    {
        try { TacticalFormationButton.Hide(__instance); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_BUTTON_FAILED stage=row: " + ex.Message); }
    }
}

[HarmonyPatch(typeof(EntitySummaryUIView), nameof(EntitySummaryUIView.InitPlayerUnitUI))]
internal static class TacticalFormationPlayerUnitPatch
{
    private static void Postfix(EntitySummaryUIView __instance, UnitEntity unit)
    {
        try { TacticalFormationButton.Show(__instance._optionUI, new[] { unit }); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_BUTTON_FAILED stage=unit: " + ex.Message); }
    }
}

[HarmonyPatch(typeof(EntitySummaryUIView), nameof(EntitySummaryUIView.InitMultipleEntityUI))]
internal static class TacticalFormationSelectionPatch
{
    // The game's parameter is called entites.
    private static void Postfix(EntitySummaryUIView __instance, Il2CppSystem.Collections.Generic.List<IEntity> entites)
    {
        try
        {
            var units = new List<UnitEntity>();
            for (var i = 0; entites != null && i < entites.Count; i++)
            {
                var unit = entites[i]?.TryCast<UnitEntity>();
                if (unit != null) units.Add(unit);
            }
            TacticalFormationButton.Show(__instance._optionUI, units);
        }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_BUTTON_FAILED stage=selection: " + ex.Message); }
    }
}

// After the game parses a language Core's rows are written anew (DelversLanguageRegistrationPatch, the plain title among them); this
// postfix runs after that one and puts the state back into the tooltip's title.
[HarmonyPatch(typeof(TextSheet), nameof(TextSheet.ParseMatchingLanguage))]
[HarmonyPriority(Priority.Low)]
internal static class TacticalFormationTitleStatePatch
{
    private static void Postfix()
    {
        try { TacticalFormationButton.TitleStateAgain(); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_TITLE_STATE_FAILED: " + ex.Message); }
    }
}