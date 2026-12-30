using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// GroupAiStance, the short step of a support held on its place (GroupAiRules.SeedStepCell): a critical member stands just outside the reach of
// its healing seed and no other heal gets there. It leaves its place for one or two cells of the grid, casts the seed and goes back; the
// formation leaves it alone meanwhile. With the group AI and with the formation alone.
internal static partial class GroupAiStance
{
    internal const string SeedStepWalk = "stance-seed-step";

    private sealed class SeedStep
    {
        internal string Member;
        internal (int X, int Y) From;
        internal bool Leader;
        internal bool Back;
        // When the walk was last seen under way.
        internal float WalkedAt;
        internal float? CastAt;
    }

    private static readonly Dictionary<Guid, SeedStep> seedSteps = new();
    // Healer and member of a step that ended without a seed, and when.
    private static readonly Dictionary<string, float> missedSteps = new(StringComparer.Ordinal);

    // Out for its seed: the formation sends it to its place only when that is over.
    internal static bool StepsForSeed(Guid unit) => seedSteps.ContainsKey(unit);

    // The member it is out for, null while it is not out or on its way back.
    internal static string SeedStepMember(string unit)
        => seedSteps.Count > 0 && Guid.TryParse(unit, out var guid) && seedSteps.TryGetValue(guid, out var step) && !step.Back ? step.Member : null;

    // True when the step went out. reaches: whether the seed gets to the member from this cell.
    internal static bool StepToSeed(GroupAiSituation s, GroupAiSituation.Figure member, Func<(int X, int Y), bool> reaches)
    {
        if (s?.Owner == null || member?.Unit == null || s.InMap == null) return false;
        var guid = CoreGame.GuidOf(s.Owner);
        var pair = s.Guid + "|" + member.Guid;
        var now = GameClock.Now;
        if (seedSteps.ContainsKey(guid) || GroupAiKite.Out(guid) || !GroupAiFormation.Leads(guid) || !GroupAiFormation.Holds(s.Owner) || GroupAiFormation.Lying(member.Unit)
            || GroupAiSeedStay.Staying(s.Owner) || GroupAiSeedStay.Waiting(s.Owner) || GroupAiChase.HasOrder(guid) || !GroupAiOrderReach.CanWalk(s.Owner)
            || (missedSteps.TryGetValue(pair, out var missed) && !GameClockRules.Elapsed(now, missed, GroupAiRules.SeedStepRetrySeconds))) return false;
        var at = s.Self.Position;
        var from = (X: at.x, Y: at.y);
        if (reaches(from)) return false;
        var center = GroupAiFormation.Center;
        var places = new HashSet<(int X, int Y)>();
        foreach (var unit in TacticalFormation.MapMembers())
            if (CoreGame.GuidOf(unit) is var other && other != guid && GroupAiFormation.PlaceOf(other) is { } place) places.Add(place);
        bool Free(int x, int y) => GroupAiGuardRules.InGrid((x, y), center, 0) && !GroupAiZones.InOwnZone(s.Guid, x, y) && !GroupAiZones.InEnemyAreaCell(x, y)
            && !GroupAiMoveWatch.Refuses(s.Guid, at, x, y) && IsMovable(s, x, y);
        var foes = s.Enemies.ConvertAll(e => (e.Position.x, e.Position.y));
        if (GroupAiRules.SeedStepCell(from, reaches, Free, (x, y) => places.Contains((x, y)), foes) is not { } to
            || GroupAiAreaRules.WalkEntersZone(from, to, GroupAiZones.InEnemyAreaCell)
            || !GroupAiZones.OrderMove(s.Owner, new Vector2Int(to.X, to.Y), SeedStepWalk)) return false;
        seedSteps[guid] = new SeedStep { Member = member.Guid, From = from, Leader = guid == GroupAiFormation.Leader, WalkedAt = now };
        var state = StateOf(s.Owner);
        state.LastOrder = now;
        var nearest = int.MaxValue;
        foreach (var enemy in s.Enemies) nearest = Math.Min(nearest, enemy.Distance);
        Note(s, state, "seed-step", nearest, to.X + "," + to.Y, "member=" + member.Guid);
        return true;
    }

    // The healer casts its seed in this decision.
    internal static void NoteSeedCast(GroupAiSituation s)
    {
        if (seedSteps.TryGetValue(CoreGame.GuidOf(s.Owner), out var step)) step.CastAt = GameClock.Now;
    }

    // One look of the formation, before it sends the members to their places.
    internal static void LookAtSeedSteps(List<UnitEntity> party, bool fight, float now)
    {
        if (!fight) missedSteps.Clear();
        foreach (var guid in new List<Guid>(seedSteps.Keys))
        {
            var step = seedSteps[guid];
            var unit = party.Find(member => CoreGame.GuidOf(member) == guid);
            // An order of the player ends it: the healer stays where it is led.
            if (unit == null || unit.IsDead || GroupAiFormation.Lying(unit) || GroupAiChase.HasOrder(guid) || PlayerQuiet(unit.Guid.ToString()))
            {
                seedSteps.Remove(guid);
                continue;
            }
            if (!step.Back)
            {
                if (GroupAiMoveWatch.Goal(unit)?.Reason == SeedStepWalk)
                {
                    step.WalkedAt = now;
                    continue;
                }
                if (GroupAiRules.SeedStepWaits(step.CastAt.HasValue, now - (step.CastAt ?? step.WalkedAt), SkillUnderWay.Of(unit, out _, out _) != null)) continue;
                if (step.CastAt == null) missedSteps[unit.Guid.ToString() + "|" + step.Member] = now;
                step.Back = true;
            }
            // The formation fetches the others back; nobody sends the leader, whose place is where it set out.
            var at = CoreGame.Position(unit);
            if (step.Leader && fight && (at.x, at.y) != step.From && !GroupAiGate.WaitsForOrder(unit)
                && (!GroupAiOrderReach.CanWalk(unit) || !GroupAiZones.OrderMove(unit, new Vector2Int(step.From.X, step.From.Y), GroupAiAreaWaitRules.GatherBack))) continue;
            seedSteps.Remove(guid);
        }
    }

    private static void ForgetSeedSteps()
    {
        seedSteps.Clear();
        missedSteps.Clear();
    }
}
