using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampFurnishRules
{
    internal const string WagonKey = "BUILDING_SupportWagonHard";

    internal static readonly (string Key, int Amount)[] WagonLoot =
    {
        ("ITEM_Textile", 6),
        ("ITEM_ThickTextile", 3),
        ("ITEM_Leather", 4),
        ("ITEM_RedCrystalOre", 3),
        ("ITEM_ImperialCoin", 3),
        (LifebloomBookRules.ItemKey, 1),
    };

    internal static bool IsWagon(string key) => key == WagonKey;

    internal static (int X, int Y) FirstOpenCell(BanditCampRoom room)
    {
        int minX = int.MaxValue, minY = int.MaxValue;
        for (var x = 0; x < room.Width; x++)
            for (var y = 0; y < room.Height; y++)
                if (BanditCampLayout.IsOpen(room.Cells[x, y]))
                {
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                }
        return minX == int.MaxValue ? (0, 0) : (minX, minY);
    }

    internal static (int X, int Y) Origin(BanditCampRoom room, int areaMinX, int areaMinY)
    {
        var (firstX, firstY) = FirstOpenCell(room);
        return (areaMinX - firstX, areaMinY - firstY);
    }

    internal static string SpawnedLine(string campId, int units, int buildings, int items, int features, int skipped, bool wagon, int forced = 0,
        int doubled = 0)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_BANDITS_CAMP_SPAWNED camp={0} units={1} buildings={2} items={3} features={4} skipped={5} wagon={6} forced={7} doubled={8}",
            BanditCampRules.LogId(campId), units, buildings, items, features, skipped, wagon ? "yes" : "no", forced, doubled);

    internal static string FloorsLine(string campId, int floors, int decos, int skipped)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDITS_CAMP_FLOORS camp={0} floors={1} decos={2} skipped={3}",
            BanditCampRules.LogId(campId), floors, decos, skipped);

    internal static string WagonLine(string wagon, int kinds, int dropped)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDITS_CAMP_WAGON wagon={0} kinds={1} dropped={2}", wagon, kinds, dropped);
}
