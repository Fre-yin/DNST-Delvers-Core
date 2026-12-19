namespace DungeonSettlersDelvers.Core;

internal static class TargetSortRules
{
    // Skip the game's comparison only where it would throw; every other pair is the game's.
    internal static bool SkipsGame(bool firstHasReader, bool secondHasReader) => !firstHasReader || !secondHasReader;

    // The order of a pair the game skips: the gone one is the greater, so it comes after; two gone ones are equal.
    internal static int GoneOrder(bool firstHasReader, bool secondHasReader)
        => firstHasReader == secondHasReader ? 0 : firstHasReader ? -1 : 1;

    internal static string Line(string side, string guid, string key, long tick, int count)
        => "CORE_TARGET_SORT_NULL side=" + side + " guid=" + guid + " key=" + key + " tick=" + tick + " count=" + count;
}
