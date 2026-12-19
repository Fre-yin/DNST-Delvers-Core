namespace DungeonSettlersDelvers.Core;

internal static class GameClock
{
    internal static float Now => GameClockRules.SecondsOf(CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0);

    internal static float Since(float stamp) => GameClockRules.Since(Now, stamp);

    internal static bool Elapsed(float stamp, float seconds) => GameClockRules.Elapsed(Now, stamp, seconds);
}
