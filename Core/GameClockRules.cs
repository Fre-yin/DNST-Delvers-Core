namespace DungeonSettlersDelvers.Core;

internal static class GameClockRules
{
    internal const float TicksPerSecond = 60f;

    internal static float SecondsOf(long ticks) => ticks / TicksPerSecond;

    internal static float Since(float now, float stamp) => now < stamp ? float.MaxValue : now - stamp;

    internal static bool Elapsed(float now, float stamp, float seconds) => Since(now, stamp) >= seconds;

    internal static bool Running(float now, float start, float until) => now >= start && now < until;
}
