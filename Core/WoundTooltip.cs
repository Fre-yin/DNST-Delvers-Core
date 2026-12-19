namespace DungeonSettlersDelvers.Core;

internal static class WoundTooltip
{
    private static Tooltip_Status open;
    private static string baseText;
    private static bool baseActive;

    internal static void Opened(Tooltip_Status tooltip, string text, bool active)
    {
        open = tooltip;
        baseText = text ?? "";
        baseActive = active;
    }

    internal static void Forget(Tooltip_Status tooltip)
    {
        if (open != null && tooltip != null && open.Pointer == tooltip.Pointer) ResetLifecycle();
    }

    internal static void ResetLifecycle()
    {
        open = null;
        baseText = null;
    }

    internal static void Refresh()
    {
        if (open == null) return;
        try
        {
            var text = open._descText;
            if (text == null || !open.gameObject.activeInHierarchy)
            {
                ResetLifecycle();
                return;
            }
            var line = Wounds.StatusLine(WoundBars.PanelUnit);
            var shown = line == null ? baseText : string.IsNullOrEmpty(baseText) ? line : baseText + "\n\n" + line;
            if (text.text != shown) text.text = shown;
            text.gameObject.SetActive(line != null || baseActive);
        }
        catch (Exception) { ResetLifecycle(); }
    }
}
