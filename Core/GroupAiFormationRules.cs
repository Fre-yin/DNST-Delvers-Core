using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiFormationRules
{
    // How often the formation is looked at, in game seconds.
    internal const float LookSeconds = 0.5f;
    internal const float ReturnQuietSeconds = 2.5f;
    internal const float ReorderSeconds = 2f;

    internal enum Reason { Follow, Start, Return }

    // The leader's walk turns the formation only from two cells on; one cell is a correcting step.
    internal const int WalkCells = 2;
    internal const int StillLooks = 3;

    internal const int TrailCap = 64;
    internal const int PathLooksMax = 4;
    internal const float PlanSeconds = 1f;
    internal const float GoalWaitSeconds = 2f;

    internal static bool GoalDone((int X, int Y) at, (int X, int Y) goal, (int X, int Y) goalFrom, int stillLooks, float sinceSet)
        => at == goal || (at != goalFrom ? stillLooks >= StillLooks : sinceSet > GoalWaitSeconds);

    internal static bool IsWalk(int dx, int dy) => Math.Max(Math.Abs(dx), Math.Abs(dy)) >= WalkCells;

    internal static (int X, int Y)? HoldAside((int X, int Y) place, (int X, int Y) slot, (int X, int Y) anchor, TacticalFormationRules.Facing facing,
        ((int X, int Y) Anchor, TacticalFormationRules.Facing Facing, (int X, int Y) Place) sent, Func<int, int, bool> open)
        => place == slot || sent.Anchor != anchor || sent.Facing != facing ? null
            : place == sent.Place || open(sent.Place.X, sent.Place.Y) ? sent.Place : null;

    internal readonly struct Walk
    {
        internal Walk((int X, int Y)? from, int still)
        {
            From = from;
            Still = still;
        }

        internal (int X, int Y)? From { get; }
        internal int Still { get; }
    }

    internal static (Walk Next, (int Dx, int Dy)? Moved) Track(Walk walk, (int X, int Y) at, (int X, int Y)? last)
    {
        if (last == null) return (new Walk(at, 0), null);
        if (at == last.Value)
        {
            var still = walk.Still + 1;
            return (new Walk(still >= StillLooks ? at : walk.From ?? at, still), null);
        }
        var from = walk.From ?? last.Value;
        var before = (last.Value.X - from.X, last.Value.Y - from.Y);
        var step = (at.X - last.Value.X, at.Y - last.Value.Y);
        var dot = before.Item1 * step.Item1 + before.Item2 * step.Item2;
        if (dot < 0 || (dot == 0 && IsWalk(before.Item1, before.Item2))) from = last.Value;
        var moved = (at.X - from.X, at.Y - from.Y);
        return (new Walk(from, 0), IsWalk(moved.Item1, moved.Item2) ? moved : null);
    }

    internal static Walk Restart((int X, int Y) at) => new(at, 0);

    internal static bool StaysStill(bool member, bool on) => member && on;

    // The game's idle actions since Update 4 (Util.Sheet.IdleType: 1 hang around, 2 stroll, 3 meditate, 4 pray, 5 to 9 watch the
    // sky, fire or portal, mourn, read): all but hanging around walk to a building, a bed, an altar or outdoors (SetIdleTarget,
    // SetMeditateTarget, SetPrayTarget, SetOutdoorTarget). A unit that holds its place may only hang around, which keeps its cell, or
    // take none (0, which the game weighs as well) (GroupAiFormationIdleActionPatch).
    internal const int NoIdle = 0;
    internal const int HangAround = 1;

    internal static bool IdleActionAllowed(bool holds, int idleType) => !holds || idleType == NoIdle || idleType == HangAround;

    internal static bool OpenToFollow(bool waitsForOrder) => !waitsForOrder;

    internal static bool CoreActs(bool kept, bool gateOpen) => kept && gateOpen;

    internal enum SummonDo { Game, Place, Guard }

    internal static SummonDo SummonStep(bool fight, bool groupAi)
        => !fight ? SummonDo.Place : groupAi ? SummonDo.Guard : SummonDo.Game;

    internal static string SkipLine(string unit, string why)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FORMATION_SKIP unit={0} why={1}", unit, why);

    internal static bool LogsSkip(string before, string now) => now != null && now != before;

    internal static string IdleLine(string unit, int x, int y)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FORMATION_IDLE unit={0} cell={1},{2}", unit, x, y);

    internal const int AsideAfter = 2;

    internal static int Unmoved(int before, bool lastUnmoved, (int X, int Y) at, (int X, int Y)? orderedFrom)
        => lastUnmoved && orderedFrom == at ? before + 1 : 0;

    internal static (int X, int Y)? Aside((int X, int Y) at, (int X, int Y) place, Func<int, int, bool> free)
    {
        if (Math.Max(Math.Abs(place.X - at.X), Math.Abs(place.Y - at.Y)) <= 1) return null;
        (int X, int Y)? best = null;
        var bestDistance = int.MaxValue;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var cell = (at.X + dx, at.Y + dy);
                if (cell == place || !free(cell.Item1, cell.Item2)) continue;
                var ox = Math.Abs(place.X - cell.Item1);
                var oy = Math.Abs(place.Y - cell.Item2);
                var distance = Math.Max(ox, oy) * 10 + ox + oy;
                if (distance >= bestDistance) continue;
                best = cell;
                bestDistance = distance;
            }
        return best;
    }

    internal static string AsideLine(string unit, (int X, int Y) from, (int X, int Y) to, (int X, int Y) place, int unmoved)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FORMATION_ASIDE unit={0} from={1},{2} to={3},{4} place={5},{6} unmoved={7}",
            unit, from.X, from.Y, to.X, to.Y, place.X, place.Y, unmoved);

    internal static bool Keeps(bool free, bool on, bool lying) => free && on && !lying;

    internal static bool HeldByPlayer(bool byHand, bool ordered) => byHand || ordered;

    internal static bool BusyWithOrder(bool ordered, double sinceOrder, bool stillRunning)
        => ordered && (sinceOrder <= PlanSeconds || stillRunning);

    internal static bool BusyOrder(bool walk, bool attackOnFoe) => !walk && !attackOnFoe;

    // Feeding somebody the game sent the member to on its own is finished as well, the way there included, but only out of a fight. In a
    // fight, and for everything else the game begins by itself, the member goes to its place.
    internal static bool FinishesFeeding(bool fight, bool feeds) => !fight && feeds;

    // Whether a member chooses for itself before the formation sends it back: in a fight, once after each order of the player, when the
    // group AI may act for it.
    internal static bool DecidesFirst(bool fights, bool undecided, bool mayAct) => fights && undecided && mayAct;

    // Whether a decision counts as that choice: with the group AI on, a member chooses for its role only after the global cooldown.
    internal static bool CountsAsChoice(bool groupAi, bool globalCooldown) => !(groupAi && globalCooldown);

    // The same for a bandage or an aid kit, on the member itself or on somebody else: from the order on until it is put on or lost.
    internal static bool FinishesBandage(bool fight, bool puts) => !fight && puts;

    // A member the game sent to eat or to sleep finishes that out of a fight, the way there included, and goes to its place afterwards.
    // Once the player sends the leader on it comes along, as from its work. The reason in CORE_AI_FORMATION_SKIP, null for any other task.
    internal static string FinishesNeed(bool fight, bool leaderLed, int? taskType)
        => fight || leaderLed ? null : taskType switch { SleepingTask => "sleep", EatingTask => "eat", _ => null };

    // Afterwards it stays as long as after work, as the game often sends it to the next meal or to sleep right away. last: what it did,
    // since: the seconds since it was last seen at it, null when it was not.
    internal static string LingersAfterNeed(bool fight, bool leaderLed, string last, float? since)
        => GroupAiFormationWorkRules.Stays(fight, leaderLed, since) ? last : null;

    // The game's TaskType.
    internal const int SleepingTask = 4;
    internal const int EatingTask = 5;

    // The ordered task still runs only while the brain runs that very task: the same object, and of the same kind, as an address
    // can be used again. A later task of the same kind (the fight's next attack, the game's own feeding) is another task.
    internal static bool SameTask(bool samePointer, bool sameType) => samePointer && sameType;

    // A member placed by a click on a foe while no fight runs is let go once that foe is gone or dead, at the latest after this many
    // seconds without a fight; never while the player's attack order stands (it ends with the target, a new order or the fight).
    internal const float ClickNoFightSeconds = 5f;

    internal static string IdleHandRelease(bool ordered, bool foeGone, float secondsWithoutFight)
        => ordered ? null : foeGone ? "foe-gone" : secondsWithoutFight >= ClickNoFightSeconds ? "no-fight" : null;

    internal static bool FreesCell(bool leader, bool keeps, bool leaderWalksToGoal) => leader ? leaderWalksToGoal : keeps;

    internal static bool NeedsOrder((int X, int Y) at, (int X, int Y) place, (int X, int Y)? ordered, bool orderRuns, float sinceOrder)
        => at != place && (ordered != place || (!orderRuns && sinceOrder >= ReorderSeconds));

    // Whether a member next to its place counts as arrived: another one stands there and stays. at: where each one stands; goals: where each
    // one is sent, null for one that stays. One that is about to leave holds no place, unless it waits itself beside a held one; two that
    // stand on each other's places both go.
    internal static bool ArrivedBeside(int self, IReadOnlyList<(int X, int Y)> at, IReadOnlyList<(int X, int Y)?> goals)
    {
        var unit = self;
        for (var step = 0; step < at.Count; step++)
        {
            if (goals[unit] is not { } goal || goal == at[unit]) return true;
            if (GroupAiRules.Distance(at[unit].X, at[unit].Y, goal.X, goal.Y) > 1) return false;
            var holder = -1;
            for (var i = 0; i < at.Count; i++)
                if (i != unit && at[i] == goal) holder = i;
            if (holder < 0) return false;
            unit = holder;
        }
        return false;
    }

    internal static string BesideLine(string unit, (int X, int Y) at, (int X, int Y) place, string by)
        => FormattableString.Invariant($"CORE_AI_FORMATION_BESIDE unit={unit} at={at.X},{at.Y} place={place.X},{place.Y} by={by}");

    internal static bool SummonSends(bool heldOnCell, (int X, int Y) at, (int X, int Y) cell, bool orderRuns, float sinceOrder)
        => !heldOnCell || NeedsOrder(at, cell, cell, orderRuns, sinceOrder);

    // nobodyLeft: it was out for its role and gets to no enemy any more. It goes back at once then, as an enemy behind walls that has it
    // as its target counts as an attack without end.
    internal static Reason? Why(bool fight, bool fightStarts, float now, float lastHit, bool nobodyLeft = false)
    {
        if (!fight) return Reason.Follow;
        if (fightStarts) return Reason.Start;
        return nobodyLeft || now - lastHit >= ReturnQuietSeconds ? Reason.Return : null;
    }

    internal static bool PlacesFollow(bool fight, bool playerLeads) => !fight || playerLeads;

    // The cell a walk of the player ends on: the game ends it up to one cell before its goal, and the unit still takes that last step. A
    // walk broken off farther away ends where the unit stands.
    internal static (int X, int Y) WalkEnd((int X, int Y) at, (int X, int Y) goal)
        => GroupAiRules.Distance(at.X, at.Y, goal.X, goal.Y) <= 1 ? goal : at;

    // In a fight a member in formation strikes only what is in its skill's reach from where it stands (the game's reach,
    // GroupAiChaseRules.InReach, on the cell distance GroupAiRules.Distance).
    internal static bool InReach(int fromX, int fromY, int toX, int toY, int range)
        => GroupAiChaseRules.InReach(GroupAiRules.Distance(fromX, fromY, toX, toY), range);

    // The target of a skill's walk at the game's move step. The game's basic attack at the nearest enemy starts without a target in its
    // task and gets it only after that step; the combat behaviour, which the game itself measures there, has it already.
    internal static T StepTarget<T>(T ofTask, T ofBehaviour) where T : class => ofTask ?? ofBehaviour;

    // The cell of an enemy that a member is measured to, as the game measures: of a large enemy the held one nearest to the
    // member, of one that holds a single cell the cell it stands on.
    internal static (int X, int Y) StrikeCell((int X, int Y) from, (int X, int Y) at, IReadOnlyList<(int X, int Y)> holds)
    {
        if (holds == null || holds.Count <= 1) return at;
        var nearest = holds[0];
        foreach (var cell in holds)
            if (GroupAiRules.Distance(from.X, from.Y, cell.X, cell.Y) < GroupAiRules.Distance(from.X, from.Y, nearest.X, nearest.Y)) nearest = cell;
        return nearest;
    }

    internal static string Describe(Reason reason) => reason switch
    {
        Reason.Start => "start",
        Reason.Return => "return",
        _ => "follow"
    };

    internal static (int X, int Y)?[] PlaceWithAnchors((int X, int Y) leader, TacticalFormationRules.Facing facing,
        IReadOnlyList<TacticalFormationRules.Slot> slots,
        IReadOnlyDictionary<Guid, ((int X, int Y) Cell, TacticalFormationRules.Facing Facing)> anchors,
        Func<int, int, bool> free, Func<int, int, bool> figures)
    {
        if (anchors == null || anchors.Count == 0) return TacticalFormationRules.Place(leader.X, leader.Y, facing, slots, free, figures);
        var places = new (int X, int Y)?[slots.Count];
        var taken = new HashSet<(int X, int Y)>();
        bool Figure(int x, int y) => taken.Contains((x, y)) || (figures != null && figures(x, y));
        var groups = new List<(((int X, int Y) Cell, TacticalFormationRules.Facing Facing) Anchor, List<int> Indices)>();
        var around = new List<int>();
        for (var i = 0; i < slots.Count; i++)
        {
            if (!anchors.TryGetValue(slots[i].Unit, out var anchor))
            {
                around.Add(i);
                continue;
            }
            var group = groups.FindIndex(g => g.Anchor == anchor);
            if (group < 0) groups.Add((anchor, new List<int> { i }));
            else groups[group].Indices.Add(i);
        }
        foreach (var (anchor, indices) in groups)
            PlaceGroup(anchor.Cell, anchor.Facing, slots, indices, free, Figure, places, taken);
        PlaceGroup(leader, facing, slots, around, free, Figure, places, taken);
        return places;
    }

    private static void PlaceGroup((int X, int Y) at, TacticalFormationRules.Facing facing, IReadOnlyList<TacticalFormationRules.Slot> slots,
        List<int> indices, Func<int, int, bool> free, Func<int, int, bool> figure, (int X, int Y)?[] places, HashSet<(int X, int Y)> taken)
    {
        if (indices.Count == 0) return;
        var own = indices.ConvertAll(i => slots[i]);
        var cells = TacticalFormationRules.Place(at.X, at.Y, facing, own, free, figure);
        for (var j = 0; j < indices.Count; j++)
        {
            places[indices[j]] = cells[j];
            if (cells[j] is { } cell) taken.Add(cell);
        }
    }

    internal static string Line(string unit, Reason reason, int x, int y, string facing)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FORMATION unit={0} reason={1} cell={2},{3} facing={4}", unit, Describe(reason), x, y, facing);
}
