using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The player tells a member to wait for orders while it walks: a walk that is Core's alone ends there. Rules without the game.
internal static class GroupAiHoldRules
{
    // How the walk ends in the log of the move orders.
    internal const string Result = "hold";

    // The walk to the target of an attack the game or the group AI chose, in the log.
    internal const string Attack = "attack";

    // Only on the change to waiting, never for a walk sent while the member waited already.
    internal static bool Begins(bool waited, bool waits) => waits && !waited;

    // Whether the walk ends: not the way out of an area, not the player's order to this member that the formation carries out (byOrder), and
    // not the step that brings it into reach of the enemy the player ordered. A summon follows its owner.
    internal static bool Ends(string reason, bool summon, bool byOrder, bool attackOrder)
        => !summon && reason != GroupAiZoneRules.DodgeWalk
            && !(byOrder && reason is GroupAiPlayerHandRules.FormationWalk or GroupAiPlayerHandRules.FormationAside)
            && !(attackOrder && reason == GroupAiAreaWaitRules.Reach);

    // Whether Core leads the member: by the formation, or by the group AI, which steers only one on auto attack.
    internal static bool Leads(bool excluded, bool formation, bool groupAi, bool autoAttack) => !excluded && (formation || (groupAi && autoAttack));

    // Whether the walk of an attack ends: not one the player or a taunt gave (ordered), not a skill that has begun, not with the target in reach.
    internal static bool EndsAttack(bool led, bool ordered, bool begun, bool inReach) => led && !ordered && !begun && !inReach;

    // Whether the member still walks by the player's order: while the formation leads the group to its goal or waypoints are left, else as long as
    // it walks, by the game's task or by a walk of Core that carries the order on (reason; null for none of Core's).
    internal static bool StillOrdered(bool fresh, bool carries, bool waypoints, bool walks, string reason)
        => fresh || carries || waypoints
            || (walks && reason is null or GroupAiPlayerHandRules.FormationWalk or GroupAiPlayerHandRules.FormationAside or GroupAiZoneRules.DodgeWalk);

    internal static string Line(string unit, string walk, (int X, int Y) at, (int X, int Y) to, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_HOLD_STOP unit={0} walk={1} at={2},{3} to={4},{5} tick={6}", unit, walk, at.X, at.Y, to.X, to.Y, tick);
}
