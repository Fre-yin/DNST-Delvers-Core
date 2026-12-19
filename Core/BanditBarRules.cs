using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditBarRules
{
    internal const string ShowKey = "bandits.buildingbar";
    internal const string ClipProperty = "_ClipUvRight";
    // World units between the building's sprite top and the bar.
    internal const float TopOffset = 0.15f;
    internal const int LogCap = 200;

    internal static bool Show(double? setting) => setting is not double v || double.IsNaN(v) || v != 0.0;

    internal static float? Clip(float value, float max)
    {
        if (float.IsNaN(value) || float.IsNaN(max) || !(max > 0f)) return null;
        return Math.Clamp(1f - value / max, 0f, 1f);
    }

    internal static string Line(string what, string building, float value, float max, string source = null)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_BUILDING_BAR at={0} building={1} durability={2:0.#}/{3:0.#}{4}",
            what, building, value, max, source == null ? "" : " source=" + source);
}
