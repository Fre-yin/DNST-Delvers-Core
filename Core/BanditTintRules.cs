using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditTintRules
{
    internal const string HueKey = "bandits.tint.hue";
    internal const string PlantKey = "bandits.tint.plant";
    internal const double DefaultHue = 28.9;
    internal const double GreenHueMin = 55.0;
    internal const double GreenHueMax = 170.0;
    internal const double MinSaturation = 0.15;
    internal const double PlantHueShare = 0.5;
    internal const double PlantDarken = 0.35;

    internal const string SeedBuilding = "BUILDING_StrangeSeed";
    internal const string SprayerBuilding = "BUILDING_MucusSprayer";
    internal const string SolarBuilding = "BUILDING_SolarBloom";
    internal const string SunHeartBuilding = "BUILDING_SunHeartBloom";
    internal const int EvolvingVfx = GameVfxIds.StrangeSeedEvolving;
    internal const int AreaVfx = GameVfxIds.StrangeSeedArea;
    internal const int SprayVfx = GameVfxIds.MucusSprayerAttack;
    internal const int HitVfx = GameVfxIds.MucusSprayerHit;
    internal const double HitSeconds = 1.0;
    internal const int PendingCap = 256;
    // New copies per frame, so a burst of new sprites spreads over a few frames.
    internal const int CopiesPerFrame = 8;
    internal const int LogCap = 400;
    internal const int SummonLogCap = 200;
    internal const int SkillLogCap = 400;

    // The plants: only their green turns and they get a health bar (BanditBar). The glacier turns whole with
    // stronger colours (GlacierPixel), every other building a bandit summons like a skill effect (SkillPixel).
    internal static bool IsPlant(string key) => key == SeedBuilding || key == SprayerBuilding || key == SolarBuilding || key == SunHeartBuilding;

    internal const double WaterHueMin = 170.0;
    internal const double WaterHueMax = 270.0;

    internal static (byte R, byte G, byte B, byte A) SummonPixel(byte r, byte g, byte b, byte a, double hue)
    {
        if (a == 0) return (r, g, b, a);
        ToHsv(r / 255.0, g / 255.0, b / 255.0, out var h, out var s, out var v);
        if (s < MinSaturation || h < WaterHueMin || h > WaterHueMax) return (r, g, b, a);
        FromHsv(hue, s, v, out var nr, out var ng, out var nb);
        return (ToByte(nr), ToByte(ng), ToByte(nb), a);
    }

    internal static (byte R, byte G, byte B, byte A) SkillPixel(byte r, byte g, byte b, byte a, double hue)
    {
        if (a == 0) return (r, g, b, a);
        ToHsv(r / 255.0, g / 255.0, b / 255.0, out _, out var s, out var v);
        if (s < MinSaturation) return (r, g, b, a);
        FromHsv(hue, s, v, out var nr, out var ng, out var nb);
        return (ToByte(nr), ToByte(ng), ToByte(nb), a);
    }

    // The five parts of a glacier (middle, up, down, left, right). Its ice is paler than the toad's skin, so the hue alone looks like sand:
    // GlacierPixel makes the colours stronger and gives the white a warm touch. Only the outline, darker than GlacierDark, stays.
    internal static bool IsGlacier(string key) => key != null && key.StartsWith("BUILDING_Glacier", StringComparison.Ordinal);

    internal const double GlacierStrength = 1.5;
    internal const double GlacierWarmth = 0.12;
    internal const double GlacierDark = 0.2;

    internal static (byte R, byte G, byte B, byte A) GlacierPixel(byte r, byte g, byte b, byte a, double hue)
    {
        if (a == 0) return (r, g, b, a);
        ToHsv(r / 255.0, g / 255.0, b / 255.0, out _, out var s, out var v);
        if (v < GlacierDark) return (r, g, b, a);
        FromHsv(hue, Math.Min(1.0, GlacierWarmth + s * GlacierStrength), v, out var nr, out var ng, out var nb);
        return (ToByte(nr), ToByte(ng), ToByte(nb), a);
    }

    // From the glacier's warning to its landing pass 0.7 s; the seconds of the game clock the buildings are looked at every frame.
    internal const float ExpectSeconds = 2f;

    internal static bool Expected(float now, float from) => now >= from && now - from <= ExpectSeconds;

    internal static bool IsBuildingVfx(int id) => id == EvolvingVfx || id == AreaVfx || id == SprayVfx;

    internal static double? Hue(double? setting)
    {
        if (setting is not double v || double.IsNaN(v)) return DefaultHue;
        if (v < 0.0) return null;
        return v % 360.0;
    }

    internal static double Plant(double? setting)
        => setting is double v && !double.IsNaN(v) ? Math.Clamp(v, 0.0, 1.0) : 0.0;

    // The effects Core waits on an owner for. StrangeSeedEvolving (121) gets no owner from the game (SkillFX_MucusSprayer.
    // OnSpawnFX), so it stays as it is.
    internal static bool Watches(int id) => id == AreaVfx || id == SprayVfx || id == HitVfx;

    internal static bool HitRecent(double secondsSince) => secondsSince >= 0.0 && secondsSince <= HitSeconds;

    internal static string OwnerKind(int id, bool ownerIsBanditBuilding, bool ownerJustHitByCoreSprayer) => id switch
    {
        AreaVfx when ownerIsBanditBuilding => "area",
        SprayVfx when ownerIsBanditBuilding => "spray",
        HitVfx when ownerJustHitByCoreSprayer && !ownerIsBanditBuilding => "hit",
        _ => null
    };

    internal static bool BuildingPartKept(string path)
        => path != null && (path == "Sprite" || path.StartsWith("Sprite/Area/", StringComparison.Ordinal));

    internal static (byte R, byte G, byte B, byte A) Pixel(byte r, byte g, byte b, byte a, double hue, double plant)
    {
        if (a == 0) return (r, g, b, a);
        ToHsv(r / 255.0, g / 255.0, b / 255.0, out var h, out var s, out var v);
        if (s < MinSaturation)
        {
            if (plant <= 0.0) return (r, g, b, a);
            v *= 1.0 - PlantDarken * plant;
        }
        else if (h >= GreenHueMin && h <= GreenHueMax) h = hue;
        else
        {
            if (plant <= 0.0) return (r, g, b, a);
            var toRed = h > 180.0 ? 360.0 - h : -h;
            h = (h + toRed * PlantHueShare * plant + 360.0) % 360.0;
            v *= 1.0 - PlantDarken * plant;
        }
        FromHsv(h, s, v, out var nr, out var ng, out var nb);
        return (ToByte(nr), ToByte(ng), ToByte(nb), a);
    }

    internal static void ToHsv(double r, double g, double b, out double h, out double s, out double v)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var d = max - min;
        v = max;
        s = max <= 0.0 ? 0.0 : d / max;
        if (d <= 0.0) h = 0.0;
        else if (max == r) h = 60.0 * (((g - b) / d) % 6.0);
        else if (max == g) h = 60.0 * ((b - r) / d + 2.0);
        else h = 60.0 * ((r - g) / d + 4.0);
        if (h < 0.0) h += 360.0;
    }

    internal static void FromHsv(double h, double s, double v, out double r, out double g, out double b)
    {
        var c = v * s;
        var x = c * (1.0 - Math.Abs(h / 60.0 % 2.0 - 1.0));
        var m = v - c;
        (r, g, b) = (h % 360.0) switch
        {
            < 60.0 => (c, x, 0.0),
            < 120.0 => (x, c, 0.0),
            < 180.0 => (0.0, c, x),
            < 240.0 => (0.0, x, c),
            < 300.0 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };
        r += m;
        g += m;
        b += m;
    }

    internal static byte ToByte(double v) => (byte)Math.Clamp(Math.Round(v * 255.0), 0.0, 255.0);

    internal static string Line(string at, string owner, int renderers, int tracked, string fx = null)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT at={0} owner={1} renderers={2} tracked={3}{4}",
            at, owner ?? "-", renderers, tracked, fx == null ? "" : " fx=" + fx);

    internal const int OwnerLogCap = 60;

    internal static string OwnerLine(int id, string owner, string key, bool byOwner, string underBuilding, string parent, string at)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT_OWNER id={0} owner={1} key={2} byOwner={3} under={4} parent={5} result={6}",
            id, owner ?? "-", key ?? "-", byOwner ? 1 : 0, underBuilding ?? "-", parent ?? "-", at ?? "none");

    internal static string SourceLine(int id, string fx, string building, bool bandit)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT_SOURCE id={0} fx={1} building={2} bandit={3}", id, fx ?? "-", building ?? "-", bandit ? 1 : 0);

    internal static string SkillLine(int id, string fx, string caster, string key)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT_SKILL id={0} fx={1} caster={2} key={3}", id, fx ?? "-", caster ?? "-", key ?? "-");

    internal static string CopyLine(string sprite, int width, int height, int cached)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT_COPY sprite={0} size={1}x{2} cached={3}", sprite ?? "-", width, height, cached);
}
