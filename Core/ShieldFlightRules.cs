namespace DungeonSettlersDelvers.Core;

// The way of a thrown shield without the game: every length in ticks of the game's clock, so it stands still in the pause.
internal static class ShieldFlightRules
{
    internal const int TicksPerSecond = 60;
    // How long the shield stays at an enemy for the next one before it turns back by itself.
    internal const int StayTicks = 9;
    // No flight lasts longer, whatever happens.
    internal const int LongestTicks = 5 * TicksPerSecond;
    private const float BackCellsPerSecond = 30f;
    private const float BackLeastSeconds = 0.08f;
    private const float BackMostSeconds = 0.3f;
    private const float TurnsPerSecond = 3f;

    internal static int TicksOf(float seconds) => Math.Max(1, (int)Math.Round(seconds * TicksPerSecond));

    internal static int BackTicks(float distance) => TicksOf(Math.Clamp(distance / BackCellsPerSecond, BackLeastSeconds, BackMostSeconds));

    // 0 at the start of a leg, 1 at its end.
    internal static float Progress(long now, long start, int ticks) => ticks <= 0 ? 1f : Math.Clamp((now - start) / (float)ticks, 0f, 1f);

    internal static bool TurnsBack(long now, long start, int ticks) => now - start >= ticks + StayTicks;

    // A clock before the throw is that of another save.
    internal static bool Overdue(long now, long thrown) => now < thrown || now - thrown > LongestTicks;

    internal static float Angle(long now, long thrown) => (now - thrown) * 360f * TurnsPerSecond / TicksPerSecond % 360f;
}
