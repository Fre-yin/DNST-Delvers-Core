namespace DungeonSettlersDelvers.Core;

// What still acts on a member while the player steers it, while a task of
// the player goes on (GroupAiPlayerActionRules) and for GroupAiRules.StanceQuietSeconds after it: the game's own automatic skills and the player's priority places, nothing of the group AI. Rules without the game.
internal static class GroupAiPlayerHandRules
{
    internal const string FormationWalk = "formation";
    internal const string FormationAside = "formation-aside";

    // Whether Core may send this unit somewhere now. The formation asks for itself which members the player holds, as the order of a whole
    // group is carried out by it; a summon follows its owner's formation.
    internal static bool MayWalk(bool steered, bool summon, string reason)
        => !steered || summon || reason is FormationWalk or FormationAside;

    // Whether something a member has ready may take it to this enemy by itself: never while the player steers it, and with an order of
    // the player only to the ordered enemy.
    internal static bool GoesByItself(bool steered, string ordered, string foe) => !steered && (ordered == null || ordered == foe);

    // The enemy an automatic skill goes at: the one the player ordered, for a skill aimed at enemies only; null leaves the game's choice.
    internal static string AutoTarget(bool onFoes, string ordered) => onFoes ? ordered : null;

    // Whether the priority places take part: without the group AI always, with it only in a fight and with the member free to act, as
    // outside the player's orders.
    internal static bool PlacesTakePart(bool groupAi, bool gateOpen, bool foeNear) => !groupAi || (gateOpen && foeNear);

    // Cells a unit walks in a second at full speed.
    private const double CellsPerSecond = 3.5;

    internal static int StepsSoon(double speed) => (int)Math.Ceiling(CellsPerSecond * speed);

    // The cells of the straight way to a cell, up to that far from it and at most so many steps; the cell the unit stands on is left out.
    internal static List<(int X, int Y)> Way((int X, int Y) from, (int X, int Y) to, int reach, int steps)
    {
        var cells = new List<(int X, int Y)>();
        for (var step = 0; step < steps && GroupAiRules.Distance(from.X, from.Y, to.X, to.Y) > reach; step++)
        {
            from = (from.X + Math.Sign(to.X - from.X), from.Y + Math.Sign(to.Y - from.Y));
            cells.Add(from);
        }
        return cells;
    }

    // Whether the player leads a member: it steers it, or the member waits for orders. The game alone chooses its automatic skills then.
    internal static bool Leads(bool steered, bool gateOpen) => steered || !gateOpen;

    // How long a member that lay counts as getting up.
    internal const float GetsUpSeconds = 2f;

    // Why a comrade is still in the area of a skill that waits: it lies, gets up, is stunned or held, finishes a skill, or the player leads
    // it; "inside" for one that is on its way out or finds no free cell.
    internal static string WhyInside(bool lies, bool gotUp, bool stunned, bool held, bool casts, bool led)
        => lies ? "lies" : gotUp ? "gets-up" : stunned ? "stunned" : held ? "held" : casts ? "casts" : led ? "led" : "inside";

    // An automatic area skill held back: wait (the comrades step out), blocked (somebody stayed, it rests) or start (somebody came into it
    // before it began, it rests).
    internal static string HoldLine(string unit, string skill, string result, string inside, long tick)
        => FormattableString.Invariant($"CORE_AI_LED_HOLD unit={unit} skill={GroupAiRules.Short(skill)} result={result} inside={(string.IsNullOrEmpty(inside) ? "-" : inside)} tick={tick}");

    internal static string Line(string unit, string skill, string by, string target, long tick)
        => FormattableString.Invariant($"CORE_AI_PLAYER_HAND unit={unit} skill={skill ?? "-"} by={by} target={target ?? "-"} tick={tick}");
}
