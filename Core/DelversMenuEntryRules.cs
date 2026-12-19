namespace DungeonSettlersDelvers.Core;

internal static class DelversMenuEntryRules
{
    internal const string TabName = "Btn_Delvers";
    internal const string Caption = "Delvers";
    internal const float LockedAlpha = 0.5f;
    internal const int HintSizePercent = 65;

    internal static bool Usable(bool campaignStarted) => !campaignStarted;

    internal static string Label(bool usable, string hint)
        => usable || string.IsNullOrEmpty(hint) ? Caption : Caption + "\n<size=" + HintSizePercent + "%>" + hint + "</size>";
}
