namespace DungeonSettlersDelvers.Core;

// The game's numbers behind GroupAiChargeLanes.
internal static class GroupAiChargeRules
{
    private const int AfterPause = 3;

    // Whether the routine's next step reads the cells of its user and its target and sets the lane.
    internal static bool FixesLane(int state) => state == AfterPause;

    // The skill's own execution; the ones it hands on for damage and push carry an index.
    internal static bool IsOwnStart(int delegateIndex) => delegateIndex == -1;
}
