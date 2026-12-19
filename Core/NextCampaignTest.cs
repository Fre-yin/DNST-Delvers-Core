namespace DungeonSettlersDelvers.Core;

internal sealed class NextCampaignTest
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly Func<DateTime> clock;
    private DateTime? armedAt;

    internal NextCampaignTest(Func<DateTime> clock) => this.clock = clock;

    internal static NextCampaignTest Shared { get; } = new(() => DateTime.UtcNow);

    internal void Arm() => armedAt = clock();

    internal void Disarm() => armedAt = null;

    internal bool Pending
    {
        get
        {
            if (armedAt is not { } at) return false;
            if (clock() - at <= Lifetime) return true;
            armedAt = null;
            return false;
        }
    }

    internal bool Consume()
    {
        var pending = Pending;
        armedAt = null;
        return pending;
    }
}
