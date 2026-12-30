namespace DungeonSettlersDelvers.Core;

// Which members strike a building, without the game.
internal static class GroupAiBuildingRules
{
    // A tank and a healer keep their own skills beside it.
    internal static bool StrikesOnly(GroupAiRole role, bool goal) => goal && role is GroupAiRole.Melee or GroupAiRole.Ranged or GroupAiRole.Caster;
}
