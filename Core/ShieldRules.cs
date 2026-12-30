using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class ShieldRules
{
    internal const int HoneyWidth = 24;
    internal const int HoneyHeight = 14;
    internal const double HoneyEdge = 1.4;
    internal const double HoneyRim = 2.8;

    internal static int HoneyKind(int x, int y)
    {
        var px = ((x % HoneyWidth) + HoneyWidth) % HoneyWidth + 0.5;
        var py = ((y % HoneyHeight) + HoneyHeight) % HoneyHeight + 0.5;
        double w = HoneyWidth, h = HoneyHeight;
        double nearest = double.MaxValue, second = double.MaxValue;
        foreach (var (cx, cy) in new[] { (0d, 0d), (w, 0d), (0d, h), (w, h), (w / 2, h / 2), (w / 2, -h / 2), (w / 2, 1.5 * h), (-w / 2, h / 2), (1.5 * w, h / 2) })
        {
            var d = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
            if (d < nearest) (nearest, second) = (d, nearest);
            else if (d < second) second = d;
        }
        var gap = second - nearest;
        return gap < HoneyEdge ? 1 : gap < HoneyRim ? 2 : 0;
    }

    internal static readonly byte[][] HoneyColours = { new byte[] { 140, 140, 150, 110 }, new byte[] { 222, 214, 180, 255 }, new byte[] { 55, 55, 60, 190 } };

    internal const string ShieldCellKey = "bandits.bossbar.shield.cell";
    internal const float ShieldCellDefault = 12f;
    internal const float ShieldCellMin = 8f;
    internal const float ShieldCellMax = 96f;

    internal static (float CentreY, float Height) ShieldBand(float bottom, float top, float cell)
    {
        if (top < bottom) (bottom, top) = (top, bottom);
        return ((top + bottom) / 2f, Math.Max(top - bottom, cell));
    }

    internal static int TileRows(float bandHeight, float cell)
        => bandHeight > 0f && cell > 0f ? Math.Max(1, (int)Math.Round(bandHeight / cell, MidpointRounding.AwayFromZero)) : 1;

    internal const float ShieldBorder = 1f;
    internal const string ShieldGapKey = "bandits.bossbar.shield.gap";

    internal static (float Left, float Right) ShieldEdges(float bodyLeft, float bodyRight, bool hasHead, float headLeft, float headRight)
        => hasHead ? (Math.Min(bodyLeft, headLeft), Math.Max(bodyRight, headRight)) : (bodyLeft, bodyRight);

    internal const float ShieldCapShare = 2f;
    internal static readonly int ShieldLayerCount = (int)Math.Ceiling(ShieldCapShare);

    internal static readonly int[] ShieldColourDefaults = { 0xFFFFFF, 0x8FD3FF };

    internal static string ShieldColourKey(int layer) => "ui.shield.colour." + (layer + 1).ToString(CultureInfo.InvariantCulture);

    internal const string BloodColourKey = "ui.shield.colour.blood";
    internal const int BloodColourDefault = 0xF04848;

    internal static (float BloodWidth, float OtherOffset, float OtherWidth, int OtherLayer) BloodSections(float fullWidth, float otherShare,
        float bloodShare)
    {
        var full = float.IsNaN(fullWidth) ? 0f : Math.Max(0f, fullWidth);
        var blood = float.IsNaN(bloodShare) ? 0f : Math.Max(0f, bloodShare);
        var others = float.IsNaN(otherShare) ? 0f : Math.Max(0f, otherShare);
        var scale = blood + others > 1f ? 1f / (blood + others) : 1f;
        var bloodWidth = full * blood * scale;
        return (bloodWidth, bloodWidth, full * others * scale, others > 1f ? 1 : others > 0f ? 0 : -1);
    }

    internal static int ShieldColourDefault(int layer) => ShieldColourDefaults[Math.Clamp(layer, 0, ShieldColourDefaults.Length - 1)];

    internal static (int Below, int Layer, float Part) ShieldLayers(float share, int layers)
    {
        if (layers <= 0 || float.IsNaN(share) || share <= 0f) return (-1, -1, 0f);
        if (share >= layers) return (layers - 2, layers - 1, 1f);
        var whole = (int)Math.Floor(share);
        var part = share - whole;
        if (part <= 1e-6f) return (whole - 2, whole - 1, 1f);
        return (whole - 1, whole, part);
    }

    internal static (float R, float G, float B) ShieldColour(double? setting, int fallback)
    {
        var rgb = setting is double v && !double.IsNaN(v) && v >= 0 && v <= 0xFFFFFF && v == Math.Floor(v) ? (int)v : fallback;
        return (((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }

    internal static float ShieldShare(float barrier, float maxTotal, bool dead)
        => dead || float.IsNaN(maxTotal) || maxTotal <= 0f || float.IsNaN(barrier) || barrier <= 0f ? 0f : barrier / maxTotal;

    internal const string PartyShieldKey = "ui.shield.opacity";
    internal const float PartyShieldAlpha = 0.55f;
    internal const string PartyFillKey = "ui.shield.fill";
    internal const float PartyFillAlpha = 0.1f;
    internal const string PartyBoostKey = "ui.shield.boost";
    internal const float PartyBoostDefault = 1.3f;

    internal static float LayerOpacity(float alpha, int layer, double? boost)
    {
        var factor = boost is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 1.0, 2.0) : PartyBoostDefault;
        return layer <= 0 || float.IsNaN(alpha) ? alpha : Math.Min(1f, alpha * factor);
    }

    internal static float PartyShieldOpacity(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 0.0, 1.0) : PartyShieldAlpha;

    internal static float PartyFillOpacity(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 0.0, 1.0) : PartyFillAlpha;

    internal static byte CellAlpha(float fill, float lines)
        => lines <= 0f || float.IsNaN(lines) || float.IsNaN(fill) ? (byte)0 : (byte)Math.Round(255f * Math.Clamp(fill / lines, 0f, 1f));

    internal static float WaveFactor(float x, float t, float wavelength, float period, float trough)
    {
        if (float.IsNaN(x) || float.IsNaN(t) || wavelength <= 0f || period <= 0f || float.IsNaN(trough)) return 1f;
        var low = Math.Clamp(trough, 0f, 1f);
        var phase = 2.0 * Math.PI * (x / wavelength - t / period);
        return (float)(low + (1.0 - low) * (0.5 + 0.5 * Math.Cos(phase)));
    }

    internal const string PartyWaveKey = "ui.shield.wave";
    internal const string BossWaveKey = "bandits.bossbar.shield.wave";
    internal const float PartyWaveTrough = 0.55f;
    internal const float PartyWaveLength = 60f;
    internal const float BossWaveTrough = 0.35f;
    internal const float BossWaveLength = 48f;
    internal const float WavePeriod = 1.6f;
    // Width of one strip of the band whose opacity follows the wave (UI units).
    internal const float WaveStripWidth = 4f;

    internal const int WaveFailureLimit = 3;

    internal static bool Overlaps(float aMinX, float aMinY, float aMaxX, float aMaxY, float bMinX, float bMinY, float bMaxX, float bMaxY)
        => aMinX < bMaxX && bMinX < aMaxX && aMinY < bMaxY && bMinY < aMaxY;

    internal static bool Apart(float dx, float dy) => Math.Abs(dx) > 0.01f || Math.Abs(dy) > 0.01f;

    internal static (bool On, float Trough, float Length, float Period) WaveSettings(bool boss, double? on, double? trough, double? length, double? period)
        => (BanditBossBarRules.ViewOn(on),
            trough is double tr && !double.IsNaN(tr) ? (float)Math.Clamp(tr, 0.0, 1.0) : boss ? BossWaveTrough : PartyWaveTrough,
            length is double l && !double.IsNaN(l) ? (float)Math.Clamp(l, 16.0, 240.0) : boss ? BossWaveLength : PartyWaveLength,
            period is double pe && !double.IsNaN(pe) ? (float)Math.Clamp(pe, 0.5, 6.0) : WavePeriod);

    internal static int WaveStrips(float fullWidth)
        => fullWidth > 0f && !float.IsNaN(fullWidth) ? Math.Max(1, (int)Math.Ceiling(fullWidth / WaveStripWidth)) : 1;

    internal static (float Offset, float Remain) LowerSpan(float fullWidth, float upperPart)
    {
        var upper = ShieldWidth(fullWidth, upperPart);
        return (upper, Math.Max(0f, (float.IsNaN(fullWidth) ? 0f : fullWidth) - upper));
    }

    internal const string DividerKey = "ui.shield.divider";

    internal static bool ShieldShown(float width) => !float.IsNaN(width) && width > 2f * ShieldBorder;

    internal const string HoneycombKey = "ui.shield.honeycomb";
    internal const string PreviewKey = "ui.shield.preview";

    internal static float? ShieldPreview(double? setting, bool testCampaign)
        => testCampaign && setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 0.0, ShieldLayerCount) : null;

    internal static float ShieldCell(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, ShieldCellMin, ShieldCellMax) : ShieldCellDefault;

    internal static float TileMultiplier(float spriteHeight, float spritePpu, float referencePpu, float bandHeight, float rows)
        => spriteHeight > 0f && spritePpu > 0f && referencePpu > 0f && bandHeight > 0f && rows > 0f
            ? spriteHeight * referencePpu * rows / (spritePpu * bandHeight) : 1f;

    internal static float ShieldWidth(float fullWidth, float share)
        => fullWidth > 0f && !float.IsNaN(share) ? fullWidth * Math.Clamp(share, 0f, 1f) : 0f;
}
