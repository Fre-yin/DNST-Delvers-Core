namespace DungeonSettlersDelvers.Core;

// A cooldown that always lasts what the definition says: it starts in full, nothing adds to it, and it runs down by the game's own
// step once per tick, whoever asks. Without the game.
internal sealed class FixedCooldownRules
{
    internal const float Step = 1f / GameClockRules.TicksPerSecond;

    private readonly Dictionary<string, long> counted = new(StringComparer.Ordinal);

    // What a use sets: the full time, or nothing while the cooldown runs.
    internal static float Start(float full, bool running) => running ? 0f : full;

    // How much of the wanted time goes off in this tick. The first request of a tick gets one step, every further one nothing.
    internal float Take(string id, long tick, float wanted)
    {
        if (!(wanted > 0f) || counted.TryGetValue(id, out var last) && last == tick) return 0f;
        counted[id] = tick;
        return Math.Min(wanted, Step);
    }

    internal void Clear() => counted.Clear();
}
