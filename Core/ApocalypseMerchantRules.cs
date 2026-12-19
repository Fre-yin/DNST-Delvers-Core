namespace DungeonSettlersDelvers.Core;

internal static class ApocalypseMerchantRules
{
    internal const int KeepNumerator = 3;
    internal const int KeepDenominator = 5;

    internal static int Reduced(int amount)
        => amount <= 1 ? amount : Math.Max(1, amount * KeepNumerator / KeepDenominator);

    internal static int[] Removals(IReadOnlyList<int> slotAmounts)
    {
        var removals = new int[slotAmounts.Count];
        var total = 0;
        foreach (var amount in slotAmounts) total += Math.Max(0, amount);
        var excess = total - Reduced(total);
        for (var i = slotAmounts.Count - 1; i >= 0 && excess > 0; i--)
        {
            var take = Math.Min(excess, Math.Max(0, slotAmounts[i]));
            removals[i] = take;
            excess -= take;
        }
        return removals;
    }
}
