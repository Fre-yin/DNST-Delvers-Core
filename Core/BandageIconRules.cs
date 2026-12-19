using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BandageIconRules
{
    internal const string BaseIcon = "ITEM_Bandage";

    internal static readonly string[] OwnIconFiles =
        { "Verband_leicht_16x16.png", "Verband_schwer_16x16.png", "Verband_Kraeuter_16x16.png", "Verband_Salbe_16x16.png" };

    internal static string OwnIconFile(string itemKey) => itemKey switch
    {
        BandageText.LightItemKey => OwnIconFiles[0],
        BandageText.HeavyItemKey => OwnIconFiles[1],
        BandageText.HerbalItemKey => OwnIconFiles[2],
        BandageText.SalveItemKey => OwnIconFiles[3],
        _ => null
    };

    internal static string IconsLine(int loaded, IReadOnlyCollection<string> missing)
        => $"CORE_BANDAGE_ICONS loaded={loaded} missing={(missing == null || missing.Count == 0 ? "-" : string.Join(",", missing))} fallback={(missing == null || missing.Count == 0 ? "none" : "placeholder")}";

    internal static string ProbeLine(string key, bool found, int width, int height, int textureWidth, int textureHeight,
        float pixelsPerUnit, bool readable, bool packed, string filter)
        => found
            ? string.Format(CultureInfo.InvariantCulture,
                "CORE_BANDAGE_ICON_PROBE key={0} rect={1}x{2} texture={3}x{4} atlas={5} ppu={6:0.##} readable={7} packed={8} filter={9}",
                key, width, height, textureWidth, textureHeight, textureWidth != width || textureHeight != height ? 1 : 0,
                pixelsPerUnit, readable ? 1 : 0, packed ? 1 : 0, filter)
            : "CORE_BANDAGE_ICON_PROBE key=" + key + " found=0";
}
