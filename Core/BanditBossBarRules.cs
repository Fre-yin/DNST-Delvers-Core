using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditBossBarRules
{
    internal static readonly string[] RoleOrder = { "blade", "guard", "archer", "healer" };
    internal const int Segments = 4;
    internal const float BarWidth = 500f;
    internal const float FillInset = 6f;
    internal const float Gap = 8f;
    internal const float IconWidth = 32f;
    internal const int RowsPerSegment = 2;
    internal const string NameKey = "TEXTKEY_DelversCore_ForestBandits_NAME";

    internal static readonly UniqueCandidateTranslations Name = new(
        "Forest Bandits", "숲 도적단", "Bandits des bois", "Waldbanditen", "Лесные бандиты",
        "森林强盗团", "森林強盜團", "森の盗賊団", "Bandidos del bosque", "Bandidos da floresta");

    internal static int SlotOf(string role) => Array.IndexOf(RoleOrder, role);

    internal static int[] PresentSlots(bool[] filled)
    {
        var slots = new List<int>();
        for (var i = 0; filled != null && i < Math.Min(filled.Length, Segments); i++) if (filled[i]) slots.Add(i);
        return slots.ToArray();
    }

    private static int Count(int count) => Math.Clamp(count, 1, Segments);

    internal static float SegmentWidth(int count, float width = BarWidth) => (width - Gap * (Count(count) - 1)) / Count(count);

    internal static float SegmentCenter(int index, int count, float width = BarWidth)
        => -width / 2f + SegmentWidth(count, width) / 2f + index * (SegmentWidth(count, width) + Gap);

    internal static float SegmentLeft(int index, int count, float width = BarWidth) => SegmentCenter(index, count, width) - SegmentWidth(count, width) / 2f;

    internal static int IconsPerRow(int count, float width = BarWidth) => Math.Max(1, (int)Math.Floor(SegmentWidth(count, width) / IconWidth));

    internal const string WidthKey = "bandits.bossbar.width";
    internal const float MinWidth = 200f;

    internal static float Width(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, MinWidth, BarWidth) : BarWidth;

    internal static float BarFill(float value, float max, bool dead)
        => dead || float.IsNaN(max) || !(max > 0f) || float.IsNaN(value) ? 0f : Math.Clamp(Math.Max(0f, value) / max, 0f, 1f);

    internal static string ColourText(float r, float g, float b, float a)
    {
        static int Byte(float v) => (int)Math.Round(Math.Clamp(float.IsNaN(v) ? 0f : v, 0f, 1f) * 255f);
        return Byte(r).ToString("X2") + Byte(g).ToString("X2") + Byte(b).ToString("X2") + Byte(a).ToString("X2");
    }

    internal const string HugeRing = "SelectionMarker_Huge";
    internal const float NormalLowerY = -0.359375f;

    internal const float ShieldAlpha = 0.85f;

    internal const string ShieldKey = "bandits.bossbar.shield";

    internal static float ShieldOpacity(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 0.0, 1.0) : ShieldAlpha;

    internal const string DropKey = "bandits.bossbar.drop";
    internal const float DropDefault = 16f;
    internal const float MaxDrop = 200f;

    internal static float Drop(double? setting)
        => setting is double v && !double.IsNaN(v) ? (float)Math.Clamp(v, 0.0, MaxDrop) : DropDefault;
    internal const float LabelGap = 0.15f;

    internal static float LabelCenterY(float barTop, float labelHeight) => barTop + labelHeight * (0.5f + LabelGap);

    internal static float HeadWidth(float headWidth, float bodyWidth, int count, float width = BarWidth)
        => bodyWidth > 0f ? headWidth * SegmentWidth(count, width) / bodyWidth : SegmentWidth(count, width);

    internal const float LabelScale = 0.45f;

    internal static float LabelWidth(int count, float width = BarWidth) => SegmentWidth(count, width) / LabelScale;

    internal static float Fill(float head, float body, float maxHead, float maxBody, bool dead)
    {
        var max = maxHead + maxBody;
        if (dead || float.IsNaN(max) || !(max > 0f) || float.IsNaN(head) || float.IsNaN(body)) return 0f;
        return Math.Clamp((Math.Max(0f, head) + Math.Max(0f, body)) / max, 0f, 1f);
    }

    internal static (int First, int Second, int Left) Rows(int count, int segments, float width = BarWidth)
    {
        var n = Math.Max(0, count);
        var perRow = IconsPerRow(segments, width);
        var first = Math.Min(n, perRow);
        var second = Math.Min(n - first, perRow);
        return (first, second, n - first - second);
    }

    // The game's boss bar ends only when no bandit of the party is left alive.
    internal static bool KeepsOpen(bool active, int alive) => active && alive > 0;

    internal static string OnStart(bool active, bool bandit, int alive, bool newMember = false, bool rebuiltThisTick = false)
        => !active ? "run" : !bandit ? "other-boss" : alive > 0 ? (newMember && !rebuiltThisTick ? "rebuild" : "skip") : "stale";

    internal static T[] KeepSlots<T>(T[] kept, T[] present) where T : class
    {
        var slots = new T[Segments];
        for (var i = 0; i < Segments; i++)
            slots[i] = (kept != null && i < kept.Length ? kept[i] : null) ?? (present != null && i < present.Length ? present[i] : null);
        return slots;
    }

    internal static bool ViewOn(double? setting) => setting is not double v || double.IsNaN(v) || v != 0.0;

    internal static string Line(string at, string detail) => "CORE_BANDIT_BOSSBAR at=" + at + (string.IsNullOrEmpty(detail) ? "" : " " + detail);

    internal static string SegmentLine(int index, string role, string unit, string reason)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_BOSSBAR at=segment index={0} role={1} unit={2} reason={3}", index, role ?? "-", unit ?? "-", reason);
}
