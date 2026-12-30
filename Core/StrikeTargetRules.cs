namespace DungeonSettlersDelvers.Core;

// How long a member with the role damage stays on the enemy of its strikes. Without the game.
internal static class StrikeTargetRules
{
    // The advised strikes are for the next cell.
    internal const int Reach = 1;

    // inReach: the role could still choose the enemy. elsewhere: it is forced to attack, ordered at or gone out to another one. cells: from the
    // member to the nearest cell the enemy holds, which counts for one that keeps its place in the formation and does not follow.
    internal static bool Stays(bool alive, bool inReach, bool elsewhere, bool keepsPlace, int cells)
        => alive && inReach && !elsewhere && (!keepsPlace || GroupAiChaseRules.InReach(cells, Reach));

    // Whether a strike that landed makes the member stay on its enemy: also while the player steers it, for the time after that, but not while
    // the player's order at another enemy stands.
    internal static bool Begins(bool steered, string ordered, string struck) => !steered || ordered == null || ordered == struck;

    // Whether a mod's strikes on the kept enemy are still to be finished: seconds from since on. A time later than now is from another
    // campaign or an older save.
    internal static bool Finishes(float since, float seconds, float now) => seconds > 0f && since <= now && now - since < seconds;

    // The enemy of the strike: the kept one, else the role's choice; an add before the boss; then what the member hits from its place.
    internal static T Choose<T>(T kept, Func<T> role, Func<T, T> addBefore, Func<T, T> fromItsPlace) where T : class
        => Through(kept ?? role(), addBefore, fromItsPlace);

    // Each step may replace the target; null leaves it.
    internal static T Through<T>(T target, params Func<T, T>[] steps) where T : class
    {
        foreach (var step in steps) target = step(target) ?? target;
        return target;
    }
}
