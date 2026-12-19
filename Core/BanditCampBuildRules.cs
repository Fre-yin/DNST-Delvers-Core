using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampBuildRules
{
    internal const string CampKey = "DUNGEONROOM_VeilSilence_Common_Combat_Middle14";
    internal const string CorridorKey = "DUNGEONROOM_VeilSilence_Common_HorizontalCorridor_2";
    internal const string CampTypeName = "Combat";
    internal const string CorridorTypeName = "Corridor";
    private const string IdSeparator = " - ";

    internal const string NoCellsReason = "no-cells";
    internal const string OriginReason = "origin";
    internal const string FileReason = "file";

    internal readonly struct CampRule
    {
        internal CampRule(int maxLength, bool otherSide, bool alphaFloors, bool mainPath)
        {
            MaxLength = maxLength;
            OtherSide = otherSide;
            AlphaFloors = alphaFloors;
            MainPath = mainPath;
        }

        internal int MaxLength { get; }
        internal bool OtherSide { get; }
        internal bool AlphaFloors { get; }
        internal bool MainPath { get; }
    }

    internal static readonly CampRule InUse = new(BanditCampPlacement.MaxLength, true, false, false);

    internal static int[] Variants(int chosen, bool otherSide, bool otherAvailable)
    {
        var other = chosen == BanditCampChoice.Mirrored ? BanditCampChoice.Normal : BanditCampChoice.Mirrored;
        var otherThere = other == BanditCampChoice.Normal || otherAvailable;
        return otherSide && otherThere ? new[] { chosen, other } : new[] { chosen };
    }

    internal static string NextId(string typeName, string key, IEnumerable<string> ids)
    {
        var highest = 0;
        foreach (var id in ids ?? Enumerable.Empty<string>()) highest = Math.Max(highest, NumberOf(id, key));
        return typeName + IdSeparator + key + "_" + (highest + 1).ToString(CultureInfo.InvariantCulture);
    }

    internal static int NumberOf(string id, string key)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(key)) return 0;
        var at = id.IndexOf(key + "_", StringComparison.Ordinal);
        if (at < 0) return 0;
        var rest = id.Substring(at + key.Length + 1);
        return int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    internal static BanditCampAnchor? AnchorBox(IEnumerable<(int X, int Y)> floorCells)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        var any = false;
        foreach (var (x, y) in floorCells ?? Enumerable.Empty<(int X, int Y)>())
        {
            any = true;
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }
        return any ? new BanditCampAnchor(minX, minY, maxX, maxY) : null;
    }

    internal static bool JointOpensOnFloor(BanditCampPlan plan, Func<int, int, bool> isFloor)
    {
        if (plan?.Joint == null || plan.Joint.Count == 0 || isFloor == null) return false;
        var step = plan.Side == BanditCampSide.Right ? 1 : -1;
        var rows = new Dictionary<int, int>();
        foreach (var (x, y) in plan.Joint)
            rows[y] = rows.TryGetValue(y, out var edge) ? (step > 0 ? Math.Max(edge, x) : Math.Min(edge, x)) : x;
        foreach (var row in rows)
            if (!isFloor(row.Value + step, row.Key)) return false;
        return true;
    }

    internal static List<(int X, int Y)> JointFaces(BanditCampPlan plan)
    {
        var faces = new List<(int X, int Y)>();
        if (plan?.Joint == null || plan.Joint.Count == 0) return faces;
        var top = plan.Joint.Max(cell => cell.Y);
        foreach (var x in plan.Joint.Select(cell => cell.X).Distinct().OrderBy(x => x))
            for (var row = 1; row <= BanditCampLayout.SideRows; row++)
                faces.Add((x, top + row));
        return faces;
    }

    internal static string PlacedLine(int seed, int region, int floor, int variant, string campId, string corridorId, string anchorId,
        BanditCampPlan plan, int campWidth, int campHeight)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_BANDIT_CAMP_PLACED seed={0} region={1} floor={2} camp={3} mirrored={4} box={5},{6},{7},{8} entrance={9},{10}"
            + " neighbour={11} corridor={12} cells={13} length={14}",
            seed, region, floor, BanditCampRules.LogId(campId), variant == BanditCampChoice.Mirrored ? "yes" : "no",
            plan.CampOriginX, plan.CampOriginY, plan.CampOriginX + campWidth - 1, plan.CampOriginY + campHeight - 1, plan.ExitX, plan.ExitY,
            BanditCampRules.LogId(anchorId), BanditCampRules.LogId(corridorId), CellsOf(plan.Corridor), plan.Length);

    internal static string MapLine(string campId, BanditCampPlan plan, int campWidth, int campHeight, int dx, int dy)
    {
        var corridor = plan.Corridor == null ? null : plan.Corridor.Select(cell => (cell.X + dx, cell.Y + dy)).ToList();
        return string.Format(CultureInfo.InvariantCulture,
            "CORE_BANDIT_CAMP_MAP camp={0} offset={1},{2} box={3},{4},{5},{6} entrance={7},{8} cells={9}",
            BanditCampRules.LogId(campId), dx, dy, plan.CampOriginX + dx, plan.CampOriginY + dy, plan.CampOriginX + campWidth - 1 + dx,
            plan.CampOriginY + campHeight - 1 + dy, plan.ExitX + dx, plan.ExitY + dy, CellsOf(corridor));
    }

    internal static string FailedLine(int seed, int region, int floor, string reason, string tried)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDITS_CAMP_FAILED seed={0} region={1} floor={2} reason={3} tried={4}",
            seed, region, floor, reason ?? "unknown", string.IsNullOrEmpty(tried) ? "-" : tried);

    private static string CellsOf(IReadOnlyList<(int X, int Y)> cells)
    {
        if (cells == null || cells.Count == 0) return "-";
        var box = AnchorBox(cells).Value;
        return string.Format(CultureInfo.InvariantCulture, "{0},{1}..{2},{3}", box.MinX, box.MinY, box.MaxX, box.MaxY);
    }
}
