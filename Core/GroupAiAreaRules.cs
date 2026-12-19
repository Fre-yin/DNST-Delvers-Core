using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiAreaRules
{
    internal enum Shape { Cell, Square, Manhattan, Circle, Chain }

    internal sealed class Area
    {
        internal string Flag;
        internal string Source;
        internal int Vfx;
        internal Shape Shape;
        internal int Radius;
        internal bool Lane;
        internal bool LowHealthOnly;
        internal bool Dodge;
        internal bool CenterOnUser;
        internal int ShiftY;
        internal float FirstHit;
        internal float LastHit;
        internal bool Repeats;
        internal float HoldSeconds => LastHit + HoldMargin;
        internal int WavesIndex = -1;
        internal float WaveEvery;
    }

    internal static readonly Area[] Areas =
    {
        new() { Flag = "F1", Source = "SKILL_ElderGlothCharge", Vfx = GameVfxIds.ElderGlothChargeArea, Shape = Shape.Square, Radius = 1, Lane = true, Dodge = true, FirstHit = 1.5f, LastHit = 3.0f, Repeats = true },
        new() { Flag = "F2", Source = "SKILL_EarthCrash", Vfx = GameVfxIds.EarthCrashArea, Shape = Shape.Manhattan, Radius = 3, CenterOnUser = true, ShiftY = 1, Dodge = false, FirstHit = 2.5f, LastHit = 3.3f, Repeats = true },
        new() { Flag = "F3", Source = "SKILL_StoneStomp", Vfx = GameVfxIds.StoneStompArea, Shape = Shape.Square, Radius = 1, CenterOnUser = true, Dodge = false, FirstHit = 0.62f, LastHit = 0.62f },
        new() { Flag = "F4", Source = "SKILL_MetalCharge", Vfx = GameVfxIds.MetalChargeArea, Shape = Shape.Cell, Radius = 0, Lane = true, Dodge = true, FirstHit = 2.75f, LastHit = 4.5f, Repeats = true },
        new() { Flag = "F5", Source = "SKILL_AcidSpread", Vfx = GameVfxIds.AcidSpreadArea, Shape = Shape.Square, Radius = 7, Dodge = false },
        new() { Flag = "F6", Source = "SKILL_BloodRain", Vfx = GameVfxIds.BloodRainArea, Shape = Shape.Square, Radius = 2, Dodge = false },
        new() { Flag = "F7", Source = "SKILL_PhantomChain", Vfx = GameVfxIds.PhantomChainArea, Shape = Shape.Chain, Radius = 5, CenterOnUser = true, ShiftY = 1, Dodge = true, FirstHit = 1.21f, LastHit = 5.8f, Repeats = true },
        new() { Flag = "F8", Source = "SKILL_ArrowRain", Vfx = GameVfxIds.ArrowRainArea, Shape = Shape.Manhattan, Radius = 2, LowHealthOnly = true, Dodge = true, FirstHit = 1.42f, LastHit = 3.92f, Repeats = true, WavesIndex = 1, WaveEvery = 0.5f },
        new() { Flag = "F9", Source = "AFFECTER_ExplosiveCorpse", Vfx = GameVfxIds.ExplosiveCorpseArea, Shape = Shape.Square, Radius = 1, Dodge = true, FirstHit = 1.5f, LastHit = 1.5f },
        new() { Flag = "F9", Source = "AFFECTER_SporeExplosive", Vfx = GameVfxIds.ExplosiveCorpseArea, Shape = Shape.Square, Radius = 1, Dodge = true, FirstHit = 1.5f, LastHit = 1.5f },
    };
    internal const int MaxDodgeAgain = 3;

    internal static List<(int X, int Y)> Approach(int fromX, int fromY, int toX, int toY, int range)
    {
        var cells = new List<(int X, int Y)>();
        if (range <= 0) return cells;
        var reach = range + 1;
        int x = fromX, y = fromY;
        while (Math.Max(Math.Abs(x - toX), Math.Abs(y - toY)) > reach)
        {
            x += Math.Sign(toX - x);
            y += Math.Sign(toY - y);
            cells.Add((x, y));
        }
        return cells;
    }

    internal static bool ApproachEntersZone(int fromX, int fromY, int toX, int toY, int range, Func<int, int, bool> inZone)
        => Approach(fromX, fromY, toX, toY, range).Any(c => inZone(c.X, c.Y));

    internal static bool HoldApplies(bool skipped, float now, float until, bool approachEnters)
        => skipped && now < until && approachEnters;

    internal static string HoldLine(string unit, string skill, string target, float until)
        => "CORE_AI_ZONE_HOLD unit=" + unit + " skill=" + skill + " target=" + target + " until="
            + until.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    internal static string LockLine(string unit, string skill, string from, string to, string result)
        => "CORE_AI_ZONE_LOCK unit=" + unit + " skill=" + skill + " target=" + from + " to=" + to + " result=" + result;

    internal static bool DodgeAllowed(bool enemyArea, int done, bool left)
        => done == 0 || (enemyArea && left && done <= MaxDodgeAgain);

    // Below this share of the whole health (head and body) a unit also dodges the arrow rain.
    internal const double LowHealthShare = 0.5;

    internal const float LateSeconds = 0.4f;

    internal static Area BySource(string source) => Areas.FirstOrDefault(a => a.Source == source);

    internal static bool Dodges(Area area, double healthShare)
        => area != null && area.Dodge && (!area.LowHealthOnly || (!double.IsNaN(healthShare) && healthShare < LowHealthShare));

    internal static string SkipReason(Area area, double healthShare, float elapsed, float? lastHit = null)
        => area == null || !area.Dodge ? "harmless" : !Dodges(area, healthShare) ? "hp" : elapsed > (lastHit ?? area.LastHit) ? "over"
            : !area.Repeats && area.FirstHit - elapsed < LateSeconds ? "late" : null;

    internal static float LastHitFor(Area area, float[] values)
    {
        if (area == null) return 0f;
        if (area.WavesIndex < 0 || values == null || values.Length <= area.WavesIndex) return area.LastHit;
        var waves = (int)Math.Round(values[area.WavesIndex], MidpointRounding.ToEven);
        return waves < 1 ? area.FirstHit : area.FirstHit + area.WaveEvery * (waves - 1);
    }

    internal const float HoldMargin = 0.3f;

    internal static float HoldFor(Area area, float[] values) => LastHitFor(area, values) + HoldMargin;

    internal static float HoldUntil(float startedAt, float last) => startedAt + last + HoldMargin;

    // The cells of a shape around a centre (the rule's fallback; the game's own area of the skill comes first).
    internal static List<(int X, int Y)> Cells(Shape shape, int radius, int x, int y)
    {
        var cells = new List<(int X, int Y)>();
        var r = Math.Max(0, radius);
        var reach = shape == Shape.Chain ? r + 1 : r;
        for (var dy = -reach; dy <= reach; dy++)
            for (var dx = -reach; dx <= reach; dx++)
            {
                var inside = shape switch
                {
                    Shape.Cell => dx == 0 && dy == 0,
                    Shape.Square => true,
                    Shape.Manhattan => Math.Abs(dx) + Math.Abs(dy) <= r,
                    Shape.Circle => dx * dx + dy * dy <= r * r,
                    Shape.Chain => Math.Abs(dy) <= r && Math.Abs(dx) <= r - Math.Max(0, Math.Abs(dy) - 1),
                    _ => false
                };
                if (inside) cells.Add((x + dx, y + dy));
            }
        return cells;
    }

    internal static List<(int X, int Y)> PathCells(int fromX, int fromY, int toX, int toY)
    {
        var cells = new List<(int X, int Y)>();
        int x = fromX, y = fromY;
        while (x != toX || y != toY)
        {
            x += Math.Sign(toX - x);
            y += Math.Sign(toY - y);
            if (x != toX || y != toY) cells.Add((x, y));
        }
        return cells;
    }

    internal static List<(int X, int Y)> LaneCells(int fromX, int fromY, int toX, int toY, int range)
    {
        var cells = new List<(int X, int Y)>();
        int dx = toX - fromX, dy = toY - fromY, length = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (length == 0) return cells;
        for (var k = 1; k <= Math.Max(range, length); k++)
            cells.Add((fromX + (int)Math.Round(dx * (double)k / length, MidpointRounding.AwayFromZero),
                fromY + (int)Math.Round(dy * (double)k / length, MidpointRounding.AwayFromZero)));
        return cells;
    }

    internal static List<(int X, int Y)> Footprint(int x, int y, int width, int height)
    {
        var cells = new List<(int X, int Y)>();
        int w = Math.Max(1, width), h = Math.Max(1, height);
        for (var dy = -(h - 1); dy <= h - 1; dy++)
            for (var dx = -(w - 1); dx <= w - 1; dx++) cells.Add((x + dx, y + dy));
        return cells;
    }

    internal static int SearchRing(Area area, int baseRing) => Math.Max(baseRing, area == null ? 0 : Math.Min(7, area.Radius + 2));

    internal static bool PickCell(int x, int y, bool melee, bool hasAnchor, int ax, int ay, (int X, int Y)? laneDirection,
        Func<int, int, bool> usable, Func<int, int, bool> inZone, Func<int, int, bool> nextToEnemy, int maxRing, out int tx, out int ty)
        => Pick(x, y, melee, hasAnchor, ax, ay, laneDirection, usable, inZone, nextToEnemy, maxRing, out tx, out ty)
            || (!melee && Pick(x, y, true, false, ax, ay, laneDirection, usable, inZone, nextToEnemy, maxRing, out tx, out ty));

    private static bool Pick(int x, int y, bool melee, bool hasAnchor, int ax, int ay, (int X, int Y)? laneDirection,
        Func<int, int, bool> usable, Func<int, int, bool> inZone, Func<int, int, bool> nextToEnemy, int maxRing, out int tx, out int ty)
    {
        tx = x;
        ty = y;
        var bestScore = int.MaxValue;
        for (var ring = 1; ring <= maxRing; ring++)
            for (var dy = ring; dy >= -ring; dy--)
                for (var dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                    int cx = x + dx, cy = y + dy;
                    if (!usable(cx, cy)) continue;
                    if (PathCells(x, y, cx, cy).Any(c => inZone(c.X, c.Y))) continue;
                    if (!melee && nextToEnemy(cx, cy)) continue;
                    var score = ring * 1000 + dx * dx + dy * dy;
                    if (melee && hasAnchor && GroupAiRules.Distance(cx, cy, ax, ay) != 1) score += 1000000;
                    if (laneDirection is { } lane && (lane.X != 0 || lane.Y != 0) && dx * lane.Y - dy * lane.X == 0) score += 100000;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        tx = cx;
                        ty = cy;
                    }
                }
        return bestScore != int.MaxValue;
    }

    internal static bool BandageAllowed(bool inZone) => !inZone;

    internal static string ZoneLine(string flag, string unit, string source, string via, int cells, float until, string exec)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ZONE side=players area={0} unit={1} source={2} via={3} cells={4} until={5:0.0} exec={6}",
            flag ?? "-", unit ?? "-", source ?? "-", via ?? "-", cells, until, exec ?? "-");

    internal static string SkipLine(string unit, string flag, string reason, double healthShare)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_AUSWEICHEN_SKIP unit={0} area={1} reason={2} hp={3:0.00}", unit ?? "-", flag ?? "-", reason, healthShare);
}
