namespace DungeonSettlersDelvers.Core;

// The task the player gave a member: while it goes on, the member counts as steered, and the quiet after it starts at its end.
// It goes on only while something happens: a member that stands on its cell for StillSeconds without a skill under way and without
// working at the task's target (the way blocked, rooted, stunned) is no longer steered by it, so no order holds a member for good;
// once it moves again it counts again. A slowed member gets the time it needs. Rules without the game.
internal sealed class PlayerAction
{
    internal float At;
    internal bool Seen;
    internal (int X, int Y) Cell;
    internal float Still;
    internal float Last;
}

internal static class GroupAiPlayerActionRules
{
    internal const float StillSeconds = GroupAiChaseRules.StuckSeconds;

    // The via of CORE_AI_ORDER for a click on work the member already does.
    internal const string AlreadyRunning = "already-running";

    // Whether the clicked work is the one the member carries out: the same task of the game's, not only the same kind or target.
    internal static bool ClickedRunning(string runs, string clicked) => runs != null && runs == clicked;

    // Whether a member standing still is busy with its task: it feeds, tends or picks up beside the target. A walk is never done in
    // place, and a skill shows by itself.
    internal static bool WorksInPlace(bool walk, bool skill, bool stunned, int distance, int range)
        => !walk && !skill && !stunned && distance <= Math.Max(1, range);

    // Whether the member's brain still carries it out: the very task, or for a walk another walk that is not Core's.
    internal static bool Runs(bool sameTask, bool walk, bool walksNow, bool coreWalk) => sameTask || (walk && walksNow && !coreWalk);

    // One look. True while the member counts as steered by the action.
    internal static bool Goes(PlayerAction action, bool runs, (int X, int Y) cell, bool acts, double speed, float now)
    {
        var passed = now < action.Last ? 0f : now - action.Last;
        action.Last = now;
        if (!runs) return false;
        if (!action.Seen || acts || cell != action.Cell) action.Still = 0f;
        else action.Still += (float)(passed * speed);
        action.Seen = true;
        action.Cell = cell;
        return action.Still < StillSeconds;
    }

    // Whether nothing more comes of it: it ran and is over, or the brain never took it.
    internal static bool Over(PlayerAction action, bool runs, float now)
        => !runs && (action.Seen || GameClockRules.Elapsed(now, action.At, GroupAiRules.StanceQuietSeconds));
}
