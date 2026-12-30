using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiChaseRules
{
    internal const string ChaseKey = "groupai.chase.cells";
    internal const string GatherKey = "groupai.gather.cells";
    internal const double ChaseDefault = 6.0;
    internal const double GatherDefault = 4.0;
    internal const float CancelSeconds = 3f;
    internal const int StuckDecisions = 8;
    internal const float StuckSeconds = 2f;
    internal const float StuckGapSeconds = 1f;
    internal const string StuckReason = "stuck";
    internal const string RefusedState = "refused";
    internal const float RefusalReportSeconds = 10f;
    internal const string OrderReason = "order";
    internal const int LogCap = 300;

    internal static int Cells(double? setting, double fallback)
        => (int)Math.Round(setting is double value && !double.IsNaN(value) ? Math.Clamp(value, 1.0, 20.0) : fallback);

    internal static bool InReach(int distance, int skillRange) => distance <= Math.Max(1, skillRange);

    internal static string Hold(GroupAiRole role, bool targetIsFoe, int skillRange, int fromMiddle, int chaseCells, bool inReach)
    {
        if (!targetIsFoe || inReach) return null;
        if (role is GroupAiRole.Ranged or GroupAiRole.Caster or GroupAiRole.Heal && skillRange <= 1)
            return role == GroupAiRole.Heal ? "healer-melee" : "ranged-melee";
        return fromMiddle > chaseCells ? "far" : null;
    }

    internal static string Hold(GroupAiRole role, bool targetIsFoe, int skillRange, int fromMiddle, int chaseCells, bool inReach, bool ordered)
        => ordered ? null : Hold(role, targetIsFoe, skillRange, fromMiddle, chaseCells, inReach);

    // The target of a player's order: an attack task the player handed the member, on an enemy or a hostile building; null for anything else.
    internal static string OrderTarget(bool directOrder, bool attackTask, bool targetIsFoe, string target)
        => directOrder && attackTask && targetIsFoe && !string.IsNullOrEmpty(target) ? target : null;

    // A member's order after one step: a new attack order replaces it; a walk, an item or a heal in the fight leaves it, before the fight
    // it ends it. The target's death ends it, and so does the end of a fight the member fought since the order.
    internal static PlayerOrder NextOrder(PlayerOrder current, bool newOrder, string newTarget, bool targetGone, bool inCombat, bool fightOver)
    {
        if (newOrder) return newTarget != null ? new PlayerOrder { Target = newTarget } : current != null && (inCombat || current.Fought) ? current : null;
        if (current == null || targetGone || (fightOver && current.Fought)) return null;
        if (inCombat) current.Fought = true;
        return current;
    }

    // The enemy a member goes for before any choice of the group AI: the one the player ordered it at, as long as it is among the enemies.
    // Only an enemy's taunt comes before it. Null leaves the choice as it is.
    internal static string OrderedFirst(PlayerOrder order, bool forced, IEnumerable<string> foes)
        => order != null && !forced && foes.Contains(order.Target) ? order.Target : null;

    // Whether an add comes before the boss as the target: never when the player ordered the boss.
    internal static bool AddFirst(string target, string boss, bool ordered) => target == boss && !ordered;

    // Whether the group AI may use a skill on this enemy by itself: on any while no order of the player stands, else on the one the order
    // leads to only.
    internal static bool MayAim(string lead, string foe) => lead == null || lead == foe;

    // The one switch for what a tank does for others without leaving its target, a taunt around itself and a mod's skill on itself: whether
    // it goes on while an order of the player stands.
    internal static readonly bool HelpsUnderOrder = true;

    internal static bool HelpsInPlace(bool ordered, bool underOrder) => !ordered || underOrder;

    // Whether a member goes for the building the player ordered it at: not under a taunt, and not while it does not get there and strikes
    // an enemy meanwhile.
    internal static bool StrikesBuilding(bool forced, bool turns) => !forced && !turns;

    // Without the group AI: whether a skill goes back to the ordered enemy, or to the one struck meanwhile.
    internal static bool BackToOrdered(bool building, bool planned, bool strikesBeside) => building || (!planned && !strikesBeside);

    internal static bool LooksAtOrder(bool groupAi, bool inFormation) => groupAi || inFormation;

    internal static bool Ordered(PlayerOrder order, string target) => order != null && target != null && order.Target == target;

    internal static (int X, int Y)? Gather((int X, int Y) self, (int X, int Y) middle, int gatherCells)
        => GroupAiRules.Distance(self.X, self.Y, middle.X, middle.Y) > gatherCells ? middle : null;

    internal static (int X, int Y)? Middle(IReadOnlyCollection<(int X, int Y)> cells)
    {
        if (cells == null || cells.Count == 0) return null;
        long x = 0, y = 0;
        foreach (var cell in cells)
        {
            x += cell.X;
            y += cell.Y;
        }
        return ((int)Math.Round((double)x / cells.Count), (int)Math.Round((double)y / cells.Count));
    }

    internal static bool Fresh(CastRefusal refusal, float now) => refusal != null && now >= refusal.At && now - refusal.At <= CancelSeconds;

    internal static bool SkillRefused(CastRefusal refusal, string skill, float now) => Fresh(refusal, now) && refusal.Skill == skill;

    internal static bool Blocks(CastRefusal refusal, string target, bool inReach, float now)
        => Fresh(refusal, now) && refusal.Target == target && (refusal.Stuck || !inReach);

    internal static bool SlotRefused(CastRefusal refusal, string skill, int range, IEnumerable<(string Guid, int Distance)> foes, float now)
    {
        if (!SkillRefused(refusal, skill, now)) return false;
        foreach (var (guid, distance) in foes)
            if (guid != refusal.Target && InReach(distance, range)) return false;
        return true;
    }

    internal static CastWatch Step(CastWatch watch, string skill, string target, (int X, int Y) cell, float now)
    {
        if (watch == null || watch.Skill != skill || watch.Target != target || watch.Cell != cell || now < watch.Last || now - watch.Last > StuckGapSeconds)
            return new CastWatch { Skill = skill, Target = target, Cell = cell, Since = now, Last = now, Decisions = 1 };
        watch.Last = now;
        watch.Decisions++;
        return watch;
    }

    internal static bool Stuck(CastWatch watch) => watch != null && watch.Decisions >= StuckDecisions && watch.Last - watch.Since >= StuckSeconds;

    internal static string RefusalLine(string unit, string role, string skill, string target, string reason, int distance, int range, int fromMiddle, int count, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_CAST_REJECTED unit={0} role={1} skill={2} target={3} reason={4} distance={5} range={6} fromMiddle={7} count={8} tick={9}",
            unit ?? "-", role ?? "-", skill ?? "-", target ?? "-", reason ?? "-", distance, range, fromMiddle, count, tick);

    internal static string ChaseLine(string unit, string role, string step, string reason, int fromMiddle, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_CHASE unit={0} role={1} step={2} reason={3} fromMiddle={4} tick={5}",
            unit ?? "-", role ?? "-", step, reason ?? "-", fromMiddle, tick);

    internal static string GatherLine(string unit, (int X, int Y) from, (int X, int Y) to, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_IDLE_GATHER unit={0} from={1},{2} to={3},{4} tick={5}",
            unit ?? "-", from.X, from.Y, to.X, to.Y, tick);
}

internal sealed class PlayerOrder
{
    internal string Target = "";
    internal bool Fought;
    internal readonly OrderReach Reach = new();
    // Given while Core did not steer the party (GroupAiStance.CoreSteers).
    internal bool OnlyNoted;
}

internal sealed class CastRefusal
{
    internal string Skill = "";
    internal string Target = "";
    internal float At;
    internal bool Stuck;
}

internal sealed class CastWatch
{
    internal string Skill = "";
    internal string Target = "";
    internal (int X, int Y) Cell;
    internal float Since;
    internal float Last;
    internal int Decisions;
}

// The tasks Core sent itself and that have not passed the game's DirectOrder yet (GroupAiDirectOrderPatch): each pointer is taken
// out when the order passes, so a second order of Core in the same tick is never read as the player's, and a pointer the game
// frees and hands out again for a player's task is no longer known as Core's. At most Cap kept; the oldest goes first. A pointer
// whose order never passed (its unit died first, the game dropped the event) goes after MaxAgeSeconds of game time, so a pointer the
// game hands out again later is never Core's; an order passes in the next tick. The game carries out the order that passed last, so one
// of Core that waits behind an order of the player for the same unit must not pass any more (Displace).
internal sealed class OwnTasks
{
    internal const int Cap = 16;
    internal const float MaxAgeSeconds = 1f;
    private readonly List<(IntPtr Task, string Unit, float At, bool Displaced)> pointers = new();

    internal int Count => pointers.Count;

    internal void Add(IntPtr task, string unit, float now)
    {
        if (task == IntPtr.Zero) return;
        pointers.RemoveAll(entry => entry.Task == task);
        if (pointers.Count >= Cap) pointers.RemoveAt(0);
        pointers.Add((task, unit, now, false));
    }

    // The player's order of the unit passes: what Core sent it before and has not passed yet gives way. True when there was one.
    internal bool Displace(string unit)
    {
        var any = false;
        for (var i = 0; i < pointers.Count; i++)
        {
            if (pointers[i].Unit != unit) continue;
            pointers[i] = (pointers[i].Task, unit, pointers[i].At, true);
            any = true;
        }
        return any;
    }

    // displaced: an order of the player for the same unit passed since it was sent.
    internal bool Take(IntPtr task, float now, out bool displaced)
    {
        displaced = false;
        if (pointers.Count == 0) return false;
        pointers.RemoveAll(entry => now < entry.At || now - entry.At > MaxAgeSeconds);
        if (task == IntPtr.Zero) return false;
        var index = pointers.FindIndex(entry => entry.Task == task);
        if (index < 0) return false;
        displaced = pointers[index].Displaced;
        pointers.RemoveAt(index);
        return true;
    }

    internal void Clear() => pointers.Clear();
}
