using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampChoice
{
    // The camp's floor: forest, floor index 3 (the game counts from 0), phase 4.
    internal const int ForestRegion = 0;
    internal const int CampFloor = 3;
    internal const int CampPhase = 4;

    internal const int Normal = 0;
    internal const int Mirrored = 1;

    internal const string GateReason = "gate";
    internal const string AlphaReason = "alpha";
    internal const string NoAnchorReason = "no-anchor";
    internal const string GraphReasonPrefix = "graph-";

    private const uint VariantSalt = 0x7A3C5E91u;

    internal sealed class Decision
    {
        internal int Seed;
        internal int Region;
        internal int Floor;
        internal bool Alpha;
        internal int Variant;
        internal bool Forced;
        internal string Reason;
        internal List<string> Anchors = new();
        internal List<(string Id, string Reason)> Excluded = new();

        internal bool CampComes => Reason == null;
    }

    internal static bool InGate(int region, int floor) => region == ForestRegion && floor == CampFloor;

    internal static bool HasAlpha(IReadOnlyList<BanditCampRules.Node> nodes)
    {
        if (nodes == null) return false;
        foreach (var node in nodes)
        {
            if (node.Type == BanditCampRules.EliteType) return true;
            if (node.Type != BanditCampRules.CorridorType && BanditCampRules.HoldsAlpha(node)) return true;
        }
        return false;
    }

    internal static int Variant(int seed, int region, int floor)
    {
        unchecked
        {
            var h = (uint)seed * 0x9E3779B1u ^ (uint)region * 0x85EBCA77u ^ (uint)floor * 0xC2B2AE3Du ^ VariantSalt;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (int)(h % 2u);
        }
    }

    internal static int Variant(int seed, int region, int floor, bool mirroredAllowed)
        => mirroredAllowed ? Variant(seed, region, floor) : Normal;

    internal static Decision Decide(IReadOnlyList<BanditCampRules.Node> nodes, ICollection<string> questRoomKeys, int longCorridor,
        int seed, int region, int floor, bool mirroredAllowed, bool ignoreAlpha = false, bool allowMainPath = false)
    {
        var decision = new Decision
        {
            Seed = seed,
            Region = region,
            Floor = floor,
            Alpha = HasAlpha(nodes),
            Variant = Variant(seed, region, floor, mirroredAllowed)
        };
        if (!InGate(region, floor)) return Refuse(decision, GateReason);
        if (decision.Alpha && !ignoreAlpha) return Refuse(decision, AlphaReason);
        decision.Forced = decision.Alpha;
        var result = BanditCampRules.Evaluate(nodes ?? new List<BanditCampRules.Node>(), questRoomKeys, longCorridor, seed, allowMainPath);
        var candidates = new List<BanditCampRules.Room>();
        foreach (var room in result.Rooms)
        {
            if (room.Reason == null) candidates.Add(room);
            else decision.Excluded.Add((room.Node.Id, room.Reason));
        }
        if (result.Problem != null) return Refuse(decision, GraphReasonPrefix + result.Problem);
        candidates.Sort((a, b) => Compare(a, b, seed));
        foreach (var room in candidates) decision.Anchors.Add(room.Node.Id);
        return decision.Anchors.Count == 0 ? Refuse(decision, NoAnchorReason) : decision;
    }

    private static Decision Refuse(Decision decision, string reason)
    {
        decision.Reason = reason;
        return decision;
    }

    private static int Compare(BanditCampRules.Room a, BanditCampRules.Room b, int seed)
    {
        if (BanditCampRules.Better(a, b, seed)) return -1;
        return BanditCampRules.Better(b, a, seed) ? 1 : 0;
    }

    internal static string VariantName(int variant) => variant == Mirrored ? "mirrored" : "normal";

    internal static string ChoiceLine(Decision d)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_BANDITS_CAMP_CHOICE seed={0} region={1} floor={2} alpha={3} variant={4} candidates={5} first={6} reason={7}",
            d.Seed, d.Region, d.Floor, d.Alpha ? "yes" : "no", VariantName(d.Variant), d.Anchors.Count,
            d.Anchors.Count == 0 ? "none" : BanditCampRules.LogId(d.Anchors[0]), d.Reason ?? "none") + (d.Forced ? " forced=yes" : "");
}
