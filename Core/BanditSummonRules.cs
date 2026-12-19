namespace DungeonSettlersDelvers.Core;

internal static class BanditSummonRules
{
    internal const float LookSeconds = 1f;
    internal const int StayCells = 2;

    internal static bool IsMage(string key) => (key ?? "").EndsWith("WaterMage", StringComparison.Ordinal);

    internal static bool IsSummon(string key) => key == WeakBanditKitKeys.Bubbling || key == WeakBanditKitKeys.BubbleToad;

    internal static bool Holds(bool mageInCombat, bool summonInCombat) => !mageInCombat && !summonInCombat;

    internal static bool KeepsCell((int X, int Y) cell, (int X, int Y) mage)
        => Math.Max(Math.Abs(cell.X - mage.X), Math.Abs(cell.Y - mage.Y)) <= StayCells;
}
