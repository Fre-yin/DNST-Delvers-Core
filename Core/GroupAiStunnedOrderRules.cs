namespace DungeonSettlersDelvers.Core;

// What becomes of a player's order on a member that cannot carry it out now. The game takes no order for a stunned one and forgets it, so
// an older order would come back after the stun. While a skill of the member takes effect the game keeps an order for its input buffer
// only, which a long beam outlasts. Rules without the game.
internal static class GroupAiStunnedOrderRules
{
    // A walk of a member that is held in place, by a net or vines, or its attack on an enemy it does not reach from there: the game takes
    // it and ends it on its first step.
    internal static bool KeepsRooted(bool rooted, bool walk, bool outOfReach) => rooted && (walk || outOfReach);

    internal enum Step { Waits, Goes, Falls }

    // held: stunned, or locked by its own running skill. An attack or a walk is kept until that is over, the latest one only. Everything
    // else stays with the game.
    internal static bool Keeps(bool held, bool attack, bool walk) => held && (attack || walk);

    internal enum Walk { GoesOn, Kept, Over }

    // A walk the player ordered, once a tick: kept when the member is rooted on the way, over once it arrived or the game carries it out no
    // more. running: the game carries it out now; begun: it did before; ticks: since the order, which the game may hold back for its input
    // buffer. sinceStun: the ticks since a stun on the way ended. The game gets ResumeTicks to go on with the walk by itself, else it is kept.
    internal static Walk OnTheWay(bool stunned, bool rooted, bool arrived, bool running, bool begun, long ticks, int buffer, long? sinceStun = null)
        => arrived ? Walk.Over : stunned ? Walk.GoesOn : rooted ? Walk.Kept : running || sinceStun < ResumeTicks ? Walk.GoesOn
            : sinceStun != null ? Walk.Kept : !begun && ticks <= buffer ? Walk.GoesOn : Walk.Over;

    internal const long ResumeTicks = 10;

    // An attack the player ordered, once a tick: kept when the member is rooted before it reaches the enemy or a stun has ended it before its
    // strike, over once it strikes or the game carries the order out no more. striking: the order's skill takes effect. sinceStun as for a walk.
    internal static Walk OnTheWayToFoe(bool striking, bool stunned, bool rooted, bool outOfReach, bool running, bool begun, long ticks, int buffer, long? sinceStun = null)
        => striking ? Walk.Over : stunned ? Walk.GoesOn : rooted && outOfReach ? Walk.Kept : running || sinceStun < ResumeTicks ? Walk.GoesOn
            : sinceStun != null ? Walk.Kept : !begun && ticks <= buffer ? Walk.GoesOn : Walk.Over;

    // Whether the game has let go of the order: at once for a stunned member and for the walk of a rooted one, for a locked one after its input buffer. Before that it
    // carries the order out itself.
    internal static bool Forgotten(bool atOnce, long ticks, int buffer) => atOnce || ticks >= buffer;

    // For a member it finds no action for the game makes a click on an enemy a walk there: that one walk after such a click does not
    // replace the attack.
    internal static bool IsWalkOfClick(bool clickedFoe, bool walk) => clickedFoe && walk;

    // Whether the member still cannot carry the order out: one it has to walk for also waits until it can walk again.
    internal static bool StillHeld(bool held, bool walks, bool canWalk) => held || (walks && !canWalk);

    // A walk is not given again to a member that stands on its cell already. taken: the game had taken the walk and a net or vines ended it. One
    // the game never took still goes out, or the older order would come back.
    internal static bool AlreadyThere(bool walk, bool taken, bool arrived) => walk && taken && arrived;

    // gone: the member is dead or lies unconscious, or the enemy the order was for is dead.
    internal static Step Next(bool gone, bool held) => gone ? Step.Falls : held ? Step.Waits : Step.Goes;

    internal static string Line(string unit, string task, string target, string step, long tick)
        => $"CORE_AI_ORDER_HELD unit={unit} task={task} target={target ?? "-"} step={step} tick={tick}";
}
