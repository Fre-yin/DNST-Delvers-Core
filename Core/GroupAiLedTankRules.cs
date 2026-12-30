namespace DungeonSettlersDelvers.Core;

// The main tank that leads the formation, after a walk order of the player in a fight. The game then attacks the nearest enemy at any
// distance, with the automatic attack off too. That attack is no order of the player: the tank does not run beyond the grid for it, and one
// that stands beyond the grid goes back to its edge. Without the game.
internal static class GroupAiLedTankRules
{
    // CORE_AI_ROLE_TANK: the walk the game began ends here, and the way back to the edge.
    internal const string Kept = "led-kept";
    internal const string Back = "led-back";

    // Whether the grid holds it: only the main tank of the fight that leads, with its formation on. Not under an attack order of the player,
    // not while more of the player's walk is to come, not while it waits for orders, stays in a seed or is out by the tank's own rules.
    internal static bool Applies(bool leadsAsMainTank, bool formationOn, bool attackOrder, bool walkToCome, bool waitsForOrder, bool seed, bool outByRole)
        => leadsAsMainTank && formationOn && !attackOrder && !walkToCome && !waitsForOrder && !seed && !outByRole;

    // Whether the game's walk toward this enemy ends: it is out of reach from here and from every cell of the grid.
    internal static bool EndsWalk((int X, int Y) at, (int X, int Y) foe, (int X, int Y) center, int range)
        => GroupAiRules.Distance(at.X, at.Y, foe.X, foe.Y) > range && !GroupAiGuardRules.InGrid(foe, center, range);

    // Whether the player's attack order is over for as long as the quiet after any order lasts. orderedAt: when it was last seen to stand.
    internal static bool OrderOver(float orderedAt, float now) => now < orderedAt || now - orderedAt >= GroupAiRules.StanceQuietSeconds;

    // Whether it goes back now: beyond the grid, the player's quiet over, nothing begun that would be broken off, and able to walk.
    internal static bool GoesBack(bool inGrid, bool quiet, bool begun, bool walks, bool canWalk) => !inGrid && !quiet && !begun && !walks && canWalk;
}
