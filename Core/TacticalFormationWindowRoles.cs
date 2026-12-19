using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonSettlersDelvers.Core;

internal static partial class TacticalFormationWindow
{
    private const float RoleChoiceWidth = 180f, RoleStripe = 4f, RoleCheck = 16f;
    private static GameObject rolePicker;

    private static void ClearRoles() => rolePicker = null;

    private static void AddRoleField(GameObject entry, Row row, int index)
    {
        var field = Layout<VerticalLayoutGroup>(entry.transform, "Role_" + index, 0f, new RectOffset(0, 0, RoleBlockTop, 0));
        field.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
        field.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        Fixed(field, RoleColumn, EntryHeight - 4f);
        var rect = field.GetComponent<RectTransform>();
        row.Role = field;
        row.RoleIcon = AddRoleBlock(field.transform, out var name);
        row.RoleName = name;
        DelversMenuWindow.EnsureButton(field).onClick.AddListener((Action)(() => OpenRolePicker(index, rect)));
    }

    internal static bool SetRole(Guid unit, TacticalRole role)
    {
        if (grid == null || !grid.SetRole(unit, role)) return false;
        DelversHost.Info($"CORE_TACTICAL_ROLE unit={unit:D} role={(TacticalRoles.Word(role) ?? "neutral")} set={page + 1}");
        CloseRolePicker();
        Refresh();
        return true;
    }

    private static void OpenRolePicker(int index, RectTransform field)
    {
        ClosePicker();
        CloseAdder();
        CloseRolePicker();
        if (grid == null || field == null || RowUnit(index) is not { } unit || !grid.Members.Contains(unit)) return;
        pickerBlocker = new GameObject("RoleBlocker", Il2CppType.Of<RectTransform>());
        pickerBlocker.transform.SetParent(root.transform, false);
        var blockerRect = pickerBlocker.GetComponent<RectTransform>();
        blockerRect.anchorMin = Vector2.zero;
        blockerRect.anchorMax = Vector2.one;
        blockerRect.offsetMin = blockerRect.offsetMax = Vector2.zero;
        pickerBlocker.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
        DelversMenuWindow.EnsureButton(pickerBlocker).onClick.AddListener((Action)CloseRolePicker);

        rolePicker = new GameObject("RolePicker", Il2CppType.Of<RectTransform>());
        rolePicker.transform.SetParent(root.transform, false);
        var layout = rolePicker.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = rolePicker.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var rect = rolePicker.GetComponent<RectTransform>();
        rect.pivot = new Vector2(0f, 1f);
        rect.position = field.position;
        rect.anchoredPosition += new Vector2(-RoleColumn * 0.5f, -(EntryHeight - 4f) * 0.5f) * ScaleLikeWindow(rect);
        foreach (var role in TacticalRoles.All)
        {
            var chosen = role;
            RoleLine(chosen, MenuText.Pick(TacticalFormationText.RoleName(chosen)), grid.RoleOf(unit) == chosen, () =>
            {
                if (!SetRole(unit, chosen)) CloseRolePicker();
            });
        }
        AddChoiceEnd(rolePicker.transform, RoleChoiceWidth);
        rolePicker.transform.SetAsLastSibling();
        KeepInside(rolePicker.GetComponent<RectTransform>(), field, true);
    }

    private static void RoleLine(TacticalRole role, string name, bool current, Action pick)
    {
        var icon = CoreAssets.RoleIcon(role);
        GameObject line;
        if (uiParts?.DropdownRow != null) line = DelversMenuWindow.Clone(uiParts.DropdownRow, rolePicker.transform, "Role");
        else
        {
            line = new GameObject("Role", Il2CppType.Of<RectTransform>());
            line.transform.SetParent(rolePicker.transform, false);
            line.AddComponent<Image>().color = CastColor;
        }
        Fixed(line, RoleChoiceWidth, ChoiceHeight);
        var picture = Picture(line.transform, "Icon", icon, ChoiceIcon);
        var pictureRect = picture.GetComponent<RectTransform>();
        pictureRect.anchorMin = pictureRect.anchorMax = new Vector2(0f, 0.5f);
        pictureRect.pivot = new Vector2(0f, 0.5f);
        pictureRect.anchoredPosition = new Vector2(6f + RoleStripe, 0f);
        var text = line.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.enableWordWrapping = false;
            text.margin = new Vector4(ChoiceIcon + 12f + RoleStripe, 0f, RoleCheck + 12f, 0f);
            text.alignment = TextAlignmentOptions.Left;
            text.color = current ? FrontColor : Beige;
            DelversMenuWindow.SetText(text, name);
        }
        var stripe = new GameObject("Stripe", Il2CppType.Of<RectTransform>());
        stripe.transform.SetParent(line.transform, false);
        (stripe.GetComponent<LayoutElement>() ?? stripe.AddComponent<LayoutElement>()).ignoreLayout = true;
        var stripeImage = stripe.AddComponent<Image>();
        stripeImage.color = RoleColour(role);
        stripeImage.raycastTarget = false;
        var stripeRect = stripe.GetComponent<RectTransform>();
        stripeRect.anchorMin = Vector2.zero;
        stripeRect.anchorMax = new Vector2(0f, 1f);
        stripeRect.pivot = new Vector2(0f, 0.5f);
        stripeRect.anchoredPosition = new Vector2(ChoiceSide, 0f);
        stripeRect.sizeDelta = new Vector2(RoleStripe, 0f);
        if (current && uiParts?.CheckOn != null)
        {
            var check = Picture(line.transform, "Check", uiParts.CheckOn, RoleCheck);
            var checkRect = check.GetComponent<RectTransform>();
            checkRect.anchorMin = checkRect.anchorMax = new Vector2(1f, 0.5f);
            checkRect.pivot = new Vector2(1f, 0.5f);
            checkRect.anchoredPosition = new Vector2(-8f, 0f);
        }
        DelversMenuWindow.EnsureButton(line).onClick.AddListener(pick);
        line.SetActive(true);
    }

    private static void CloseRolePicker()
    {
        foreach (var open in new[] { rolePicker, pickerBlocker })
        {
            if (open == null) continue;
            open.SetActive(false);
            UnityEngine.Object.Destroy(open);
        }
        rolePicker = pickerBlocker = null;
    }
}
