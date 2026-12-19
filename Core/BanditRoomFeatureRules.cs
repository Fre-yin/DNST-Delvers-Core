namespace DungeonSettlersDelvers.Core;

internal static class BanditRoomFeatureRules
{
    internal enum Cell { Other, Ground, Water, Wall }

    internal const int FlagOuterWallSide = 69;

    internal const int HighDecorationWater = 9;

    internal static Cell CellOf(int flag, int highDecoration)
    {
        if (highDecoration == HighDecorationWater) return Cell.Water;
        if ((flag & FlagOuterWallSide) == FlagOuterWallSide) return Cell.Wall;
        return flag == 0 ? Cell.Ground : Cell.Other;
    }

    internal const string WaterfallSheet = "Wasserfall_Sheet_384x80.png";
    internal const string BridgeUnderFile = "Bruecke_unter_Figuren_64x32.png";
    internal const string BridgeOverFile = "Bruecke_ueber_Figuren_64x32.png";

    // The waterfall: 8 frames of 48x80 side by side, 100 ms each, in a loop; one frame covers 3 x 5 cells of 16 px.
    internal const int WaterfallFrames = 8;
    internal const int WaterfallFrameWidth = 48;
    internal const int WaterfallFrameHeight = 80;
    internal const int WaterfallFrameMs = 100;
    internal const int WaterfallCells = 3;
    internal const int WaterfallRowsAbove = 4;

    internal static bool LogLineAllowed(ref int count, ref int scope, int seed, int max)
    {
        if (seed != scope)
        {
            scope = seed;
            count = 0;
        }
        return count++ < max;
    }

    // The bridge: 64x32 over a row of four cells, bank, water, water, bank.
    internal const int BridgeWidth = 64;
    internal const int BridgeHeight = 32;
    internal const int BridgeCells = 4;

    internal static (int X, int Y)[] BridgeWaterCells(int x, int y) => new[] { (x + 1, y), (x + 2, y) };

    internal static void GroundUnderBridges(BanditCampCell[,] cells, IEnumerable<BanditCampFeature> features, int offsetX)
    {
        foreach (var feature in features)
        {
            if (feature.Kind != BridgeKind) continue;
            foreach (var (x, y) in BridgeWaterCells(feature.X, feature.Y))
            {
                var cx = offsetX + x;
                if (cx < 0 || y < 0 || cx >= cells.GetLength(0) || y >= cells.GetLength(1)) continue;
                if (cells[cx, y] == BanditCampCell.Water) cells[cx, y] = BanditCampCell.Dirt;
            }
        }
    }

    internal static float LowestRow(int rowsAbove, int imageRows) => rowsAbove > 0 ? rowsAbove + 1 - imageRows : (1 - imageRows) / 2f;

    internal const string GroundTilemapName = "Ground";

    internal static bool PaintsWater(string tilemapName)
        => tilemapName != null && (tilemapName.IndexOf(GroundTilemapName, StringComparison.OrdinalIgnoreCase) >= 0
            || tilemapName.IndexOf("Decoration", StringComparison.OrdinalIgnoreCase) >= 0);

    internal static string SortingTilemapName(Layer layer) => layer == Layer.BelowUnits ? "HighDecoration" : "OverDecoration";

    internal readonly struct TileLayer
    {
        internal readonly string LayerName;
        internal readonly int LayerValue;
        internal readonly int LayerId;
        internal readonly int Order;

        internal TileLayer(string layerName, int layerValue, int layerId, int order)
        {
            LayerName = layerName;
            LayerValue = layerValue;
            LayerId = layerId;
            Order = order;
        }
    }

    // The waterfall lies over every tile layer of the map, wall side, roof and over decoration included: one order above
    // the topmost renderer by layer value, then order. The game's UI layers (markers, indicators) stay above it.
    internal static (int LayerId, int Order)? AboveAllTiles(IEnumerable<TileLayer> layers)
    {
        TileLayer? top = null;
        foreach (var layer in layers)
        {
            if (layer.LayerName != null && layer.LayerName.StartsWith("UI", StringComparison.Ordinal)) continue;
            if (top == null || layer.LayerValue > top.Value.LayerValue
                || (layer.LayerValue == top.Value.LayerValue && layer.Order > top.Value.Order)) top = layer;
        }
        return top == null ? null : (top.Value.LayerId, top.Value.Order + 1);
    }

    internal static (byte R, byte G, byte B, byte A) Over((byte R, byte G, byte B, byte A) top, (byte R, byte G, byte B, byte A) below)
    {
        var ta = top.A / 255f;
        var ba = below.A / 255f;
        var a = ta + ba * (1f - ta);
        if (a <= 0f) return (0, 0, 0, 0);
        byte Mix(byte t, byte b) => (byte)Math.Round((t * ta + b * ba * (1f - ta)) / a);
        return (Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B), (byte)Math.Round(a * 255f));
    }

    // A sorting order when the game's tilemap renderer cannot be read; above everything the game draws at 0.
    internal static int FallbackOrder(Layer layer) => layer switch { Layer.BelowUnits => 1, Layer.AboveUnits => 1000, _ => 1001 };

    internal static int WaterfallFrameAt(long milliseconds)
        => (int)(Math.Max(0, milliseconds) / WaterfallFrameMs % WaterfallFrames);

    internal static int WaterfallFrameX(int frame) => ((frame % WaterfallFrames) + WaterfallFrames) % WaterfallFrames * WaterfallFrameWidth;

    internal static bool WaterfallFits(Func<int, int, Cell> cell, int x, int y, int up)
    {
        for (var i = 0; i < WaterfallCells; i++)
            if (cell(x + i, y) != Cell.Water || cell(x + i, y + up) != Cell.Wall) return false;
        return true;
    }

    internal static bool BridgeFits(Func<int, int, Cell> cell, int x, int y)
        => cell(x, y) == Cell.Ground && cell(x + 1, y) == Cell.Water && cell(x + 2, y) == Cell.Water && cell(x + 3, y) == Cell.Ground;

    internal const string WaterfallKind = "waterfall";
    internal const string BridgeKind = "bridge";
    internal static readonly string[] Kinds = { WaterfallKind, BridgeKind };

    internal const string Placed = "placed";
    internal const string PlacedOffTerrain = "placed:terrain";
    internal const string RefusedKind = "refused:kind";
    internal const string RefusedCampaign = "refused:campaign";
    internal const string RefusedOccupied = "refused:occupied";

    internal readonly struct Part
    {
        internal readonly string Kind;
        internal readonly int Map;
        internal readonly int X;
        internal readonly int Y;
        internal readonly int Seed;

        internal Part(string kind, int map, int x, int y, int seed = 0)
        {
            Kind = kind;
            Map = map;
            X = x;
            Y = y;
            Seed = seed;
        }

        internal string Line => Kind + " " + X + " " + Y + " " + WidthOf(Kind) + " " + HeightOf(Kind);
    }

    internal static int WidthOf(string kind) => kind == BridgeKind ? BridgeCells : WaterfallCells;

    internal static int HeightOf(string kind) => kind == BridgeKind ? 1 : WaterfallRowsAbove + 1;

    internal static bool Shown(Part part, int map, int seed) => part.Map == map && (part.Seed == 0 || part.Seed == seed);

    internal static bool Covers(Part part, int map, int x, int y, int seed = 0)
        => Shown(part, map, seed) && x >= part.X && x < part.X + WidthOf(part.Kind) && y >= part.Y && y < part.Y + HeightOf(part.Kind);

    internal static bool IsKind(string kind) => Array.IndexOf(Kinds, kind) >= 0;

    internal static bool Overlaps(Part a, Part b)
        => a.Map == b.Map && (a.Seed == 0 || b.Seed == 0 || a.Seed == b.Seed) && a.X < b.X + WidthOf(b.Kind) && b.X < a.X + WidthOf(a.Kind)
            && a.Y < b.Y + HeightOf(b.Kind) && b.Y < a.Y + HeightOf(a.Kind);

    internal static bool TerrainFits(string kind, Func<int, int, Cell> cell, int x, int y, int up)
        => kind == BridgeKind ? BridgeFits(cell, x, y) : WaterfallFits(cell, x, y, up);

    internal static string Place(List<Part> parts, bool campaign, string kind, int map, int x, int y, bool terrainFits, int seed = 0)
    {
        if (!IsKind(kind)) return RefusedKind;
        if (!campaign) return RefusedCampaign;
        var part = new Part(kind, map, x, y, seed);
        foreach (var other in parts)
            if (Overlaps(part, other)) return RefusedOccupied;
        parts.Add(part);
        return terrainFits ? Placed : PlacedOffTerrain;
    }

    internal static bool Remove(List<Part> parts, int map, int x, int y, int seed = 0)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (!Covers(parts[i], map, x, y, seed)) continue;
            parts.RemoveAt(i);
            return true;
        }
        return false;
    }

    internal static int Prune(List<Part> parts, int map, int seed)
        => parts.RemoveAll(part => part.Map == map && part.Seed != 0 && part.Seed != seed);


    internal enum Layer { BelowUnits, AboveUnits, AboveTiles }
}
