namespace DungeonSettlersDelvers.Core;

internal static class DelversResearchTree
{
    // The game's last row of research in 0.4.29.
    internal const int GameLastRow = 19;
    internal const int Column = 0;
    internal const int Row = GameLastRow + 2;

    internal static (int X, int Y) Place(int right, int down) => (Column + right, Row + down);

    // A root's prerequisites as the game's own roots write them (ResearchTable "NULL"); the game counts a prerequisite that is no
    // research as done (ResearchProgressContainer.IsPrerequisitesComplete), and its edges skip "NULL".
    internal static readonly string[] NoPrerequisites = { "NULL" };

    internal static float ContentGrowth(float contentBottom, float lowestNodeBottom, float margin)
        => Math.Max(0f, contentBottom - (lowestNodeBottom - margin));

    internal static float SizeFor(float growth, float pivotY) => pivotY > 0.01f ? growth / pivotY : growth;
}
