namespace DungeonSettlersDelvers.Core;

// The bandit camp of a room file, read by BanditCampFile and turned into map
// cells by BanditCampLayout. Plain data without the game, shared by the camp's rules. Cells[x, y]: x = 0 the left column,
// y = 0 the bottom row, as in the file.
internal enum BanditCampCell { Void, Dirt, Grass, HighGrass, Water }

internal sealed class BanditCampBuilding
{
    internal BanditCampBuilding(string key, int x, int y, int rotation, string faction, bool flipX = false)
    {
        Key = key;
        X = x;
        Y = y;
        Rotation = rotation;
        Faction = faction;
        FlipX = flipX;
    }

    internal string Key { get; }
    internal int X { get; }
    internal int Y { get; }
    internal int Rotation { get; }
    internal string Faction { get; }
    internal bool FlipX { get; }
}

internal sealed class BanditCampItem
{
    internal BanditCampItem(string key, int x, int y, int count)
    {
        Key = key;
        X = x;
        Y = y;
        Count = count;
    }

    internal string Key { get; }
    internal int X { get; }
    internal int Y { get; }
    internal int Count { get; }
}

internal sealed class BanditCampSpawn
{
    internal BanditCampSpawn(string name, string kind, int x, int y)
    {
        Name = name;
        Kind = kind;
        X = x;
        Y = y;
    }

    internal string Name { get; }
    internal string Kind { get; }
    internal int X { get; }
    internal int Y { get; }
}

internal sealed class BanditCampFloor
{
    internal BanditCampFloor(string key, int x, int y)
    {
        Key = key;
        X = x;
        Y = y;
    }

    internal string Key { get; }
    internal int X { get; }
    internal int Y { get; }
}

internal sealed class BanditCampFeature
{
    internal BanditCampFeature(string kind, int x, int y)
    {
        Kind = kind;
        X = x;
        Y = y;
    }

    internal string Kind { get; }
    internal int X { get; }
    internal int Y { get; }
}

internal sealed class BanditCampRoom
{
    internal BanditCampRoom(string name, BanditCampCell[,] cells, IReadOnlyList<BanditCampBuilding> buildings, IReadOnlyList<BanditCampItem> items,
        IReadOnlyList<BanditCampSpawn> spawns, IReadOnlyList<BanditCampFeature> features, int partyStartX, int partyStartY,
        IReadOnlyList<BanditCampFloor> floors = null, IReadOnlyList<BanditCampFloor> floorDecos = null)
    {
        Floors = floors ?? Array.Empty<BanditCampFloor>();
        FloorDecos = floorDecos ?? Array.Empty<BanditCampFloor>();
        Name = name;
        Cells = cells;
        Buildings = buildings;
        Items = items;
        Spawns = spawns;
        Features = features;
        PartyStartX = partyStartX;
        PartyStartY = partyStartY;
    }

    internal string Name { get; }
    internal BanditCampCell[,] Cells { get; }
    internal int Width => Cells.GetLength(0);
    internal int Height => Cells.GetLength(1);
    internal IReadOnlyList<BanditCampBuilding> Buildings { get; }
    internal IReadOnlyList<BanditCampItem> Items { get; }
    internal IReadOnlyList<BanditCampSpawn> Spawns { get; }
    internal IReadOnlyList<BanditCampFeature> Features { get; }
    internal IReadOnlyList<BanditCampFloor> Floors { get; }
    internal IReadOnlyList<BanditCampFloor> FloorDecos { get; }
    internal int PartyStartX { get; }
    internal int PartyStartY { get; }
}
