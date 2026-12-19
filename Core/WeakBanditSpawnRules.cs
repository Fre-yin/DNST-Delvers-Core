using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class WeakBanditSpawnRules
{
    internal const string PercentKey = "bandits.weak.percent";
    internal const double DefaultPercent = 10.0;
    internal const int Region = 0;
    // The game's RoomType.Combat (DungeonRoomTable RoomType 2, the Combat_Middle rooms).
    internal const int CombatRoomType = 2;

    // Only a plain combat room takes a weak group; HardCombat (3), Boss (4) and the others keep the game's roll. The game hands the
    // room's type to GetRandomSpawnGroupData from its own room data, so the decision waits for that call.
    internal static bool Replaceable(int roomType) => roomType == CombatRoomType;
    internal const string GroupKey = "SPAWN_DelversCore_WeakBandits";

    internal const string PatrolPercentKey = "bandits.patrol.percent";
    internal const double DefaultPatrolPercent = 25.0;
    internal const int PatrolRoomType = 98;
    internal const string PatrolRoom = "patrol";
    private const uint RoomSalt = 0x5745414Bu;
    private const uint GroupSalt = 0x47524F55u;
    private const uint VariantSalt = 0x56415249u;

    internal static double Percent(double? setting)
        => setting is double v && !double.IsNaN(v) ? Math.Clamp(v, 0.0, 100.0) : DefaultPercent;

    internal static double PatrolPercent(double? setting)
        => setting is double v && !double.IsNaN(v) ? Math.Clamp(v, 0.0, 100.0) : DefaultPatrolPercent;

    // The game asks for a patrol by phase (from 1), the floor's index plus one.
    internal static int PatrolLevelOf(int region, int phase) => LevelOf(region, phase - 1);

    internal static bool PatrolHit(double roll, double percent) => roll * 100.0 < percent;

    internal static int LevelOf(int region, int floor) => region == Region && floor >= 0 && floor < WeakBanditRules.Levels ? floor + 1 : 0;

    internal static int SizeOf(int level) => level <= 1 ? 2 : 3;

    internal static bool Hit(int seed, int region, int floor, string roomId, double percent)
        => percent > 0.0 && Hash(seed, region, floor, roomId, RoomSalt) % 10000u < (uint)Math.Round(percent * 100.0);

    internal static List<string> GroupOf(int seed, int region, int floor, string roomId, int level, IReadOnlyList<string> classes, bool pairs = false)
    {
        var pool = new List<string>(classes);
        var picked = new List<string>();
        var h = Hash(seed, region, floor, roomId, GroupSalt);
        for (var i = 0; i < SizeOf(level) && pool.Count > 0; i++)
        {
            var index = pairs && picked.Count > 0 ? WeightedIndex(pool, picked, h) : (int)(h % (uint)pool.Count);
            picked.Add(pool[index]);
            pool.RemoveAt(index);
            h = Mix(h + 0x9E3779B9u);
        }
        return picked;
    }

    private static int WeightedIndex(List<string> pool, List<string> picked, uint h)
    {
        var total = 0;
        foreach (var candidate in pool) total += BanditComboRules.PickWeight(candidate, picked);
        var left = (int)(h % (uint)total);
        for (var i = 0; i < pool.Count; i++)
        {
            left -= BanditComboRules.PickWeight(pool[i], picked);
            if (left < 0) return i;
        }
        return pool.Count - 1;
    }

    internal static string[] KeysOf(int level, IEnumerable<string> classes, uint variants = 0)
    {
        var keys = new List<string>();
        foreach (var suffix in classes)
        {
            var c = Array.Find(WeakBanditRules.Classes, k => k.Suffix == suffix);
            var d = variants != 0 && c != null ? WeakBanditRules.Find(level, WeakBanditRules.VariantOf(c, WeakBanditRules.VariantNumber(c, variants >> 1)).Suffix) : WeakBanditRules.Find(level, suffix);
            if (d != null) keys.Add(d.Key);
            variants = variants == 0 ? 0 : Mix(variants + 0x9E3779B9u) | 1u;
        }
        return keys.ToArray();
    }

    internal static uint VariantHash(int seed, int region, int floor, string roomId) => Hash(seed, region, floor, roomId, VariantSalt) | 1u;

    internal static IReadOnlyList<string> ClassesOf() => Array.ConvertAll(WeakBanditRules.Classes, c => c.Suffix);

    private static uint Hash(int seed, int region, int floor, string roomId, uint salt)
    {
        unchecked
        {
            var h = 2166136261u ^ salt;
            foreach (var ch in roomId ?? "")
            {
                h ^= ch;
                h *= 16777619u;
            }
            h ^= (uint)seed * 0x9E3779B1u ^ (uint)region * 0x85EBCA77u ^ (uint)floor * 0xC2B2AE3Du;
            return Mix(h);
        }
    }

    private static uint Mix(uint h)
    {
        unchecked
        {
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return h;
        }
    }

    internal static string PatrolLine(int region, int phase, string[] keys)
        => string.Format(CultureInfo.InvariantCulture, "CORE_WEAKBANDIT_PATROL region={0} phase={1} units={2}", region, phase, string.Join(",", keys));

    internal static string RoomLine(int seed, int region, int floor, string roomId, string[] keys)
        => string.Format(CultureInfo.InvariantCulture, "CORE_WEAKBANDIT_ROOM seed={0} region={1} floor={2} room={3} units={4}",
            seed, region, floor, roomId ?? "-", string.Join(",", keys));

    internal static string FloorLine(int seed, int region, int floor, int rooms, int replaced, double percent)
        => string.Format(CultureInfo.InvariantCulture, "CORE_WEAKBANDIT_FLOOR seed={0} region={1} floor={2} rooms={3} replaced={4} percent={5:0.#}",
            seed, region, floor, rooms, replaced, percent);
}
