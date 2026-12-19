using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class KitDropRules
{
    internal const double BossShareMin = 0.75;
    internal const double BossShareMax = 0.95;
    internal const double BanditShareMin = 0.23;
    internal const double BanditShareMax = 0.34;

    internal static double DropDurability(double max, double roll, bool boss)
    {
        if (max <= 0.0) return 0.0;
        var (min, top) = boss ? (BossShareMin, BossShareMax) : (BanditShareMin, BanditShareMax);
        return Math.Round(max * (min + (top - min) * Math.Clamp(roll, 0.0, 1.0)));
    }

    internal const int DropRadius = 3;

    internal static int MatchDrop(IReadOnlyList<(string Key, int X, int Y)> pending, string key, int x, int y)
    {
        var best = -1;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < pending.Count; i++)
        {
            if (pending[i].Key != key) continue;
            var distance = Math.Max(Math.Abs(pending[i].X - x), Math.Abs(pending[i].Y - y));
            if (distance > DropRadius || distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }
        return best;
    }

    internal static string DropLine(string key, int x, int y, double before, double max, double after)
        => string.Format(CultureInfo.InvariantCulture, "CORE_KIT_DROPPED key={0} at={1},{2} durability={3:0.#}->{4:0.#} max={5:0.#}",
            key, x, y, before, after, max);

    internal static string UnmatchedLine(string key, int x, int y, int pending)
        => string.Format(CultureInfo.InvariantCulture, "CORE_KIT_SPAWN_UNMATCHED key={0} at={1},{2} pending={3}", key, x, y, pending);
}
