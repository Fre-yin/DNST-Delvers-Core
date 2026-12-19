namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationScreenRules
{
    internal static float Shift(float low, float high, float size, bool startAtHigh)
    {
        if (high - low > size) return startAtHigh ? size - high : -low;
        if (low < 0f) return -low;
        if (high > size) return size - high;
        return 0f;
    }
}
