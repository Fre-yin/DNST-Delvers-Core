namespace DungeonSettlersDelvers.Core;

// How one strike of a skill ended for one target. Blocked still deals its lowered damage; an invulnerable target counts as immune.
public enum DelversHitResult { Hit, Blocked, Missed, Immune }

// The game's result of a strike as Core reports it, without the game.
internal static class SkillHitRules
{
    // The game's ExecutionDataResult.
    private const int Guard = 2;
    private const int Miss = 3;
    private const int Immune = 4;

    // The game's DamageRecordReason: why a strike without a special result did nothing.
    private const int ReasonMiss = 1;
    private const int ReasonImmune = 2;
    private const int ReasonIndestructible = 4;
    private const int ReasonMissingData = 5;

    // Null when the game could not reckon the strike.
    internal static DelversHitResult? ResultOf(int result, int reason)
    {
        if (reason >= ReasonMissingData) return null;
        if (result == Immune || reason is >= ReasonImmune and <= ReasonIndestructible) return DelversHitResult.Immune;
        if (result == Miss || reason == ReasonMiss) return DelversHitResult.Missed;
        return result == Guard ? DelversHitResult.Blocked : DelversHitResult.Hit;
    }
}

// The handlers of strikes by skill key.
internal sealed class SkillHitRegistry : PackHandlerRegistry
{
    internal IDisposable Register(string packId, IEnumerable<string> skills, object handler)
    {
        PackIds.Require(packId, nameof(packId));
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        var keys = new HashSet<string>(skills ?? throw new ArgumentNullException(nameof(skills)), StringComparer.Ordinal);
        if (keys.Count == 0 || keys.Contains(null) || keys.Contains("")) throw new ArgumentException("Name the skills whose strikes are reported.", nameof(skills));
        return Add(packId, handler, keys);
    }
}
