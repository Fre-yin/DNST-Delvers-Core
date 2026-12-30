namespace DungeonSettlersDelvers.Core;

// Which enemy within the tactical grid a member with the role damage goes for, without the game.
internal static class GroupAiGridTargetRules
{
    // An enemy with at most this share of its health is finished first by a member that strikes it from where it stands.
    internal const float FinishShare = 0.15f;

    // The enemy a member has stays its own up to so many cells away while nearly dead, so that a step it was already taking does not turn it away.
    internal const int FinishKeepsCells = 2;

    internal static bool KeepsFinishing(bool fromAfar, int distance) => !fromAfar && distance <= FinishKeepsCells;

    // Between two enemies in the grid, for a member that strikes nobody.
    internal const float SwitchSeconds = 1f;

    // Every enemy in the grid is crowded: it waits beside them for a free cell, and goes beyond only for one it gets to there.
    internal static bool LeavesCrowded(bool strikes, bool due, bool freeBeyond) => !strikes && due && freeBeyond;

    // A member that left the crowded ones ends its way, and strikes once, before it turns back to a free cell in the grid. inReach: for how
    // long it has had its enemy in reach without a strike, null while it has not.
    internal static bool OutingGoesOn(bool walks, float? inReach) => inReach is { } seconds ? seconds < GroupAiRoleRules.DamageIdleSeconds : walks;

    // With no enemy left in the grid a member goes beyond it without the longer wait. filled: one has stood there in this fight; before that
    // the wait holds. It strikes nobody and ends its skill first. Called back into the grid a moment ago it waits, so it does not
    // run to and fro after an enemy that steps over the edge again and again.
    internal static bool LeavesAtOnce(bool filled, bool strikes, bool skillRuns, float now, float? calledBack)
        => filled && !strikes && !skillRuns && (calledBack is not { } back || GameClockRules.Elapsed(now, back, GroupAiRoleRules.DamageIdleSeconds));

    internal static bool SwitchDue(float now, float idleSince) => GameClockRules.Elapsed(now, idleSince, SwitchSeconds);

    internal const string Healer = "healer", OnNonTank = "on-nontank", Nearest = "nearest", Boss = "boss", Unreachable = "unreachable", Finish = "finish", Outside = "outside", Rock = "rock";

    // An enemy of the fight in the grid. Struck: the basic attack hits it without a step. Way: the member gets to it, always true for one struck.
    internal sealed class Foe
    {
        internal string Guid { get; init; }
        internal (int X, int Y) At { get; init; }
        internal bool InGrid { get; init; } = true;
        internal bool Heals { get; init; }
        internal bool OnNonTank { get; init; }
        internal bool Boss { get; init; }
        internal int Distance { get; init; }
        internal float Share { get; init; }
        internal bool Struck { get; init; }
        // Next to the member: finished first when nearly dead.
        internal bool Finishable { get; init; }
        // Near enough to stay the member's enemy while nearly dead (KeepsFinishing).
        internal bool FinishKept { get; init; }
        internal Func<bool> Way { get; init; } = () => true;
        // A rock that turns into an enemy (GroupAiRocks): no unit, so never nearly dead, a healer or a boss.
        internal bool IsStone { get; init; }
        // It has not noticed the group, or beyond the grid only just, and is a target all the same (GroupAiSleepers).
        internal bool Sleeps { get; init; }
        internal bool Reached => Struck || Way();
    }

    // A rock the member gets to in time, among its enemies.
    internal static Foe Stone(string guid, (int X, int Y) at, int distance, int range)
        => new() { Guid = guid, At = at, Distance = distance, Struck = distance <= range, Share = 1f, IsStone = true };

    // The enemy and why it was taken; why is null for the begun one it stays with. No enemy: nobody in the grid it gets to.
    // begun: the enemy it went for. combo: its strikes there are still to be finished. bossLast: any other enemy comes before a boss.
    // anyWay: the way to all of them counts as open.
    // An enemy it does not get to gives way at once to the one it strikes from where it stands, else to the next one with a way.
    internal static (Foe Foe, string Why) Choose(IReadOnlyList<Foe> foes, string begun, bool combo, bool bossLast, bool anyWay = false)
    {
        var own = begun == null ? null : foes.FirstOrDefault(foe => foe.Guid == begun);
        if (own != null && combo) return (own, null);
        if (own is { FinishKept: true } && own.Share <= FinishShare && own.Reached) return (own, null);
        var dying = foes.Where(foe => foe.Finishable && foe.Share <= FinishShare).OrderBy(foe => foe.Share).ThenBy(foe => foe.Guid == begun ? 0 : 1).FirstOrDefault();
        if (dying != null) return (dying, dying == own ? null : Finish);
        bool Reached(Foe foe) => anyWay || foe.Reached;
        var order = foes.OrderBy(foe => Rank(foe, bossLast)).ThenBy(foe => foe.Distance).ToList();
        if (order.Count == 0) return (null, null);
        if (own != null && order.Find(foe => Before(foe, own, bossLast) && Reached(foe)) is { } first) return (first, Reason(first, bossLast));
        if (own != null && Reached(own)) return (own, null);
        if (own == null && Reached(order[0])) return (order[0], Reason(order[0], bossLast));
        var instead = order.Find(foe => foe.Struck) ?? order.Find(foe => foe.Reached);
        return instead == null ? (null, null) : (instead, Unreachable);
    }

    // The same choice for a member that gave up an enemy when it left the grid a moment ago (left): that one does not end the stay at the next
    // one, so the member does not run to and fro after an enemy that steps over the edge again and again. It counts at once when the member
    // strikes it from where it stands, or gets to nobody else in the grid. Held: the enemy that would have been taken without this.
    internal static (Foe Foe, string Why, Foe Held) Choose(IReadOnlyList<Foe> foes, string begun, string left, bool combo, bool bossLast)
    {
        var back = combo || left == null || left == begun ? null : foes.FirstOrDefault(foe => foe.Guid == left && !foe.Struck);
        var own = back == null ? null : foes.FirstOrDefault(foe => foe.Guid == begun);
        if (own != null && Choose(foes.Where(foe => foe != back).ToList(), begun, false, bossLast) is ({ } other, var reason))
            return (other, reason, Before(back, own, bossLast) && back.Reached ? back : null);
        var (pick, why) = Choose(foes, begun, combo, bossLast);
        return (pick, why, null);
    }

    // The enemy a member that strikes from afar takes once it stands on this cell.
    internal static (Foe Foe, string Why) ChooseFrom((int X, int Y) cell, int range, IReadOnlyList<Foe> foes, string begun, bool bossLast)
        => Choose(foes.Where(foe => GroupAiRules.Distance(cell.X, cell.Y, foe.At.X, foe.At.Y) <= range).ToList(), begun, false, bossLast, anyWay: true);

    // How long an enemy given up at the edge of the grid does not call the member back.
    internal static bool StillLeft(float now, float leftAt) => !GameClockRules.Elapsed(now, leftAt, GroupAiRoleRules.DamageIdleSeconds);

    internal static string LeftLine(string unit, string foe, string goal, float seconds, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_AI_ROLE_DAMAGE unit={0} action=stay foe={1} why=left-grid goal={2} since={3:0.0} tick={4}",
            unit, foe, goal, seconds, tick);

    // Whether the walk to the target of a chosen skill ends, because the member goes for another enemy by now. free: it decides for itself,
    // without an order, a click or a taunt. reaches: it strikes the target from where it stands. turns: its next choice takes its own enemy.
    // endedAt: when a walk was last ended for the same enemy; one that comes back at once goes on.
    // resumed: the game went on with a walk that had ended under way; it ends as well.
    internal static bool EndsWalk(bool free, bool reaches, Func<bool> turns, float now, float? endedAt, bool resumed = false)
        => free && !reaches && (resumed || endedAt is not { } at || GameClockRules.Elapsed(now, at, GroupAiFormationRules.ReorderSeconds)) && turns();

    internal static string EndedLine(string unit, string foe, string from, string step, long tick)
        => $"CORE_AI_ROLE_DAMAGE unit={unit} action=stay foe={foe} why=own-foe from={from} step={step} tick={tick}";

    // The cell of the grid a member that strikes from afar goes to when it reaches nobody: the nearest free one from which it strikes an
    // enemy, on a tie one with no enemy beside it, then the one nearest to its place. targets: the enemies in the grid, or without any those beyond; all: every enemy
    // of the fight. Null without one.
    internal static (int X, int Y)? ShotCell((int X, int Y) at, (int X, int Y) place, (int X, int Y) center, int range,
        IReadOnlyList<(int X, int Y)> targets, IReadOnlyList<(int X, int Y)> all, Func<int, int, bool> free)
    {
        (int X, int Y)? best = null;
        var bestWay = (int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue);
        for (var x = center.X - GroupAiRoleRules.GridReach; x <= center.X + GroupAiRoleRules.GridReach; x++)
        for (var y = center.Y - GroupAiRoleRules.GridReach; y <= center.Y + GroupAiRoleRules.GridReach; y++)
        {
            bool Near((int X, int Y) foe, int cells) => GroupAiRules.Distance(x, y, foe.X, foe.Y) <= cells;
            if (!targets.Any(foe => Near(foe, range))) continue;
            var way = (GroupAiRules.Distance(x, y, at.X, at.Y), all.Any(foe => Near(foe, 1)) ? 1 : 0, GroupAiRules.Distance(x, y, place.X, place.Y),
                GroupAiRules.Manhattan(x, y, at.X, at.Y));
            if (way.CompareTo(bestWay) >= 0 || !free(x, y)) continue;
            best = (x, y);
            bestWay = way;
        }
        return best;
    }

    // An enemy the member may go for: one that fights, and one in the grid or its own that has noticed the group and is still surprised. An
    // enemy that gets at nobody is surprised again and again.
    internal static bool Counts(bool fights, bool noticed, bool own, bool inGrid) => fights || (noticed && (own || inGrid));

    // Why an enemy in the grid is left out: it knows of nobody (asleep or unaware), its state is unknown, or no way leads to it.
    internal const string Asleep = "asleep", State = "state", NoWay = "noway";

    internal static string SkipLine(string unit, string foe, string why, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_AI_ROLE_DAMAGE unit={0} action=skip foe={1} why={2} grid=in tick={3}", unit, foe, why, tick);

    internal enum Shot { Strikes, Waits, Steps, Leaves }

    // What a member that strikes from afar does now. inside: it stands in the grid. struckIn, struckOut: it reaches an enemy in the grid or one
    // beyond it from where it stands. targets: an enemy stands in the grid. foes: any enemy of the fight is left. due: it has reached nobody for
    // SwitchSeconds, counted anew after each step, so it does not go to and fro after one that runs. outOfPlace: it chose an enemy or a cell already, so it
    // does not walk home while it waits.
    internal static Shot ShotStep(bool inside, bool struckIn, bool struckOut, bool targets, bool foes, bool due, bool outOfPlace)
        => inside && struckIn ? Shot.Strikes
            : targets ? !inside || due ? Shot.Steps : struckOut ? Shot.Strikes : outOfPlace ? Shot.Waits : Shot.Leaves
            : !inside || !foes ? Shot.Leaves
            : struckOut ? Shot.Strikes : due ? Shot.Steps : outOfPlace ? Shot.Waits : Shot.Leaves;

    internal static string CellLine(string unit, (int X, int Y) cell, float idle, bool inGrid, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_AI_ROLE_DAMAGE unit={0} action=cell cell={1},{2} idle={3:0.0} grid={4} tick={5}",
            unit, cell.X, cell.Y, idle, inGrid ? "in" : "out", tick);

    // Whether an enemy ends the stay at the begun one: a healer while that one is none, any other while it is the boss, and a rock while that one
    // is neither a healer nor on a member who is no tank. A begun rock is struck to the end.
    private static bool Before(Foe foe, Foe own, bool bossLast)
        => foe != own && !own.IsStone && ((foe.Heals && !own.Heals) || (bossLast && own.Boss && !foe.Boss) || (foe.IsStone && Rank(own, bossLast) > Rank(foe, bossLast)));

    private static int Rank(Foe foe, bool bossLast) => bossLast && foe.Boss ? 4 : foe.Heals ? 0 : foe.OnNonTank ? 1 : foe.IsStone ? 2 : 3;

    // Its place in the order, as the reason in the log.
    internal static string Reason(Foe foe, bool bossLast)
        => Rank(foe, bossLast) switch { 0 => Healer, 1 => OnNonTank, 2 => Rock, 4 => Boss, _ => foe.Boss ? Boss : Nearest };
}
