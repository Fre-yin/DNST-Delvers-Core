using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiAreaProbeRules
{
    internal const int AreaCap = 300;
    internal const int SeenCap = 64;
    internal const long RepeatTicks = 180;

    internal static bool Repeat(long lastTick, long tick) => lastTick >= 0 && tick >= lastTick && tick - lastTick < RepeatTicks;

    internal static bool IsArea(string vfxName)
        => !string.IsNullOrEmpty(vfxName) && vfxName.EndsWith("Area", StringComparison.Ordinal);

    internal static (int X, int Y) CellOf(float worldX, float worldY, int refCellX, int refCellY, float refWorldX, float refWorldY)
        => (refCellX + (int)Math.Round(worldX - refWorldX, MidpointRounding.AwayFromZero),
            refCellY + (int)Math.Round(worldY - refWorldY, MidpointRounding.AwayFromZero));

    internal static bool Inside(float unitX, float unitY, float areaX, float areaY)
        => Math.Abs(unitX - areaX) < 0.5f && Math.Abs(unitY - areaY) < 0.5f;

    internal static string CreateLine(string fx, string vfx, int id, float x, float y, string cell, string inside, long tick, int skipped = 0)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_AREA_FX_PROBE kind=create fx={0} vfx={1} id={2} at={3:0.00},{4:0.00} cell={5} inside={6} tick={7}",
            fx, vfx, id, x, y, cell ?? "-", string.IsNullOrEmpty(inside) ? "-" : inside, tick)
            + (skipped > 0 ? " skipped=" + skipped.ToString(CultureInfo.InvariantCulture) : "");

    internal static string DurationLine(string fx, string vfx, float duration, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_AREA_FX_PROBE kind=duration fx={0} vfx={1} duration={2:0.00} tick={3}",
            fx, vfx, duration, tick);

    internal static string SeenLine(string vfx, int id, float x, float y, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_VFX_SEEN vfx={0} id={1} at={2:0.00},{3:0.00} tick={4}", vfx, id, x, y, tick);

    internal static string Short(string guid) => string.IsNullOrEmpty(guid) ? "-" : guid.Length > 8 ? guid.Substring(0, 8) : guid;
}
