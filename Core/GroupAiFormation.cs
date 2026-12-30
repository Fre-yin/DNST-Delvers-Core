using HarmonyLib;
using UnityEngine;
#if BEPINEX
using MoveTask = global::Refactor.Task.MoveTask;
using FeedingTask = global::Refactor.Task.FeedingTask;
using VectorExtensions = global::Refactor.VectorExtensions;
using TaskBase = global::Refactor.Task.Task_Base;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using SetSkillMoveTarget = global::Refactor.Task.SetSkillMoveTarget;
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using SetRandomTarget = global::Refactor.Task.SetRandomTarget;
using IdleTask = global::Refactor.Task.IdleTask;
#else
using MoveTask = Il2CppRefactor.Task.MoveTask;
using FeedingTask = Il2CppRefactor.Task.FeedingTask;
using VectorExtensions = Il2CppRefactor.VectorExtensions;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using SetSkillMoveTarget = Il2CppRefactor.Task.SetSkillMoveTarget;
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using SetRandomTarget = Il2CppRefactor.Task.SetRandomTarget;
using IdleTask = Il2CppRefactor.Task.IdleTask;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiFormation
{
    private static float nextLook;
    private static TacticalFormationRules.Turn turn = new(TacticalFormationRules.Facing.North);
    private static Vector2Int? lastLeader;
    private static GroupAiFormationRules.Walk walk;
    // The leader's cells since it last stood (StillLooks), for the direction where it stops (TacticalFormationRules.StopFacing).
    private static readonly List<(int X, int Y)> trail = new();
    private static (int X, int Y)? leaderGoal;

    // Whether the formation carries out an order of the player for the group now.
    internal static bool CarriesOrder => leaderGoal != null;
    private static TacticalFormationRules.Facing? goalFacing;
    private static (int X, int Y) goalFrom;
    private static float goalSetAt;
    private static bool pathPending;
    private static int pathLooks;
    private static IntPtr lastMap;
    private static Guid lastLeaderGuid;
    private static readonly Dictionary<Guid, ((int X, int Y) Cell, float At)> planned = new();
    private static readonly Dictionary<Guid, float> handNoFight = new();
    private static readonly Dictionary<Guid, Guid> handFoe = new();
    private static readonly Dictionary<Guid, HashSet<(int X, int Y)>> waypointCells = new();
    private static readonly HashSet<Guid> waypointRun = new();
    private static readonly HashSet<Guid> groupOrdered = new();
    private static readonly Dictionary<Guid, ((int X, int Y) Cell, TacticalFormationRules.Facing Facing)> anchors = new();
    private static readonly HashSet<Guid> placedByHand = new();
    private static readonly Dictionary<Guid, float> handQuiet = new();
    private static readonly Dictionary<Guid, string> lastOrdered = new();
    private static bool fight;
    private static ((int X, int Y) Cell, TacticalFormationRules.Facing Facing)? fightAnchor;
    // The cell the player's walk of the leader leads to, from the last look on which it ran; null once the middle stands on its end.
    private static (int X, int Y)? walkGoal;
    // The middle of the fight as last logged (CORE_AI_FORMATION_CENTER).
    private static (int X, int Y)? loggedCenter;
    private static (int X, int Y)? leaderOrder;
    private static readonly Dictionary<Guid, ((int X, int Y) Cell, float At)> memberOrders = new();
    private static float leaderOrderAt;
    private static readonly Dictionary<Guid, (int X, int Y)> ordered = new();
    private static readonly Dictionary<Guid, float> orderedAt = new();
    private static readonly Dictionary<Guid, ((int X, int Y) Anchor, TacticalFormationRules.Facing Facing, (int X, int Y) Place)> asides = new();
    private static readonly Dictionary<Guid, (int X, int Y)> orderedFrom = new();
    private static readonly Dictionary<Guid, int> unmoved = new();
    private static readonly Dictionary<Guid, float> lastHit = new();
    private static readonly HashSet<Guid> held = new();
    private static readonly HashSet<Guid> members = new();
    private static readonly HashSet<Guid> idleLogged = new();
    private static readonly HashSet<Guid> freeLogged = new();
    private static readonly Dictionary<Guid, string> skipped = new();
    private static readonly Dictionary<Guid, (IntPtr Task, string Type, float At)> busy = new();
    private static int skipLines;
    private const int SkipLogCap = 200;

    internal static bool Active { get; private set; }
    // Whether this member is under the formation: one applies and the member's own switch is on.
    internal static bool Leads(Guid unit) => Active && members.Contains(unit) && TacticalFormation.IsOn(unit);
    // Whether any member is under it.
    internal static bool LeadsAny
    {
        get
        {
            if (!Active) return false;
            foreach (var unit in members)
                if (TacticalFormation.IsOn(unit)) return true;
            return false;
        }
    }
    // The leader stands, or works while the places stay: the group is not on its way, as of the last look.
    internal static bool Rests => !leaderLed && leaderGoal == null && (workAnchor != null || walk.Still >= GroupAiFormationRules.StillLooks);

    // What holds the member back from its place, null for a free one.
    internal static string HeldBack(UnitEntity unit) => NotFree(unit);

    // A member of the party is in combat, as of the last look.
    internal static bool Fights => Active && fight;
    // The same read now: another member that came into combat since the last look counts at once. The unit itself does not, its own
    // first strike opens the fight.
    internal static bool FightsBeside(UnitEntity unit)
        => Active && (fight || TacticalFormation.MapMembers().Exists(member => member.Guid.ToString() != unit.Guid.ToString() && InCombat(member)));
    private static Dictionary<Guid, TacticalRole> roles = new();
    private static readonly Dictionary<Guid, (int X, int Y)> lastPlaces = new();
    internal static Guid Leader => lastLeaderGuid;
    internal static (int X, int Y) Center { get; private set; }

    internal static TacticalRole RoleOf(Guid unit) => Active && roles.TryGetValue(unit, out var role) ? role : TacticalRole.Neutral;

    internal static (int X, int Y)? PlaceOf(Guid unit) => Active && lastPlaces.TryGetValue(unit, out var place) ? place : null;

    // A member the player sent somewhere by itself in the fight: the formation leaves it alone until the fight is over.
    internal static bool PlacedByHand(Guid unit) => Active && placedByHand.Contains(unit);

    // The members held on a place in a fight, for GroupAiLeave.
    internal static IEnumerable<Guid> Watchable() => Active && fight ? held : Array.Empty<Guid>();

    // The place such a member should keep now, null while the player orders it. Only read, nothing changes here.
    internal static (int X, int Y)? WatchedPlace(Guid unit)
        => fight && held.Contains(unit) && !memberOrders.ContainsKey(unit) && !busy.ContainsKey(unit) && !placedByHand.Contains(unit) && !GroupAiChase.HasOrder(unit)
           && !GroupAiStance.PlayerQuiet(unit.ToString("D")) ? PlaceOf(unit) : null;

    internal static void Reset()
    {
        nextLook = 0f;
        turn = new TacticalFormationRules.Turn(TacticalFormationRules.Facing.North);
        lastLeader = null;
        walk = default;
        trail.Clear();
        leaderGoal = null;
        goalFacing = null;
        lastMap = IntPtr.Zero;
        lastLeaderGuid = Guid.Empty;
        planned.Clear();
        groupOrdered.Clear();
        onOrder.Clear();
        anchors.Clear();
        placedByHand.Clear();
        handQuiet.Clear();
        handNoFight.Clear();
        handFoe.Clear();
        waypointCells.Clear();
        waypointRun.Clear();
        lastOrdered.Clear();
        fight = false;
        fightAnchor = null;
        walkGoal = null;
        loggedCenter = null;
        leaderOrder = null;
        memberOrders.Clear();
        Active = false;
        roles = new Dictionary<Guid, TacticalRole>();
        lastPlaces.Clear();
        ordered.Clear();
        orderedAt.Clear();
        asides.Clear();
        orderedFrom.Clear();
        unmoved.Clear();
        lastHit.Clear();
        held.Clear();
        members.Clear();
        idleLogged.Clear();
        freeLogged.Clear();
        skipped.Clear();
        beside.Clear();
        busy.Clear();
        skipLines = 0;
        ForgetWork();
        workLines = 0;
    }

    private static void NewMap(IntPtr map)
    {
        if (map == lastMap) return;
        var known = lastMap != IntPtr.Zero;
        lastMap = map;
        if (!known) return;
        anchors.Clear();
        leaderGoal = null;
        walkGoal = null;
        goalFacing = null;
        pathPending = false;
        lastLeader = null;
        walk = default;
        trail.Clear();
        waypointCells.Clear();
        waypointRun.Clear();
        ForgetWork();
        GroupAiNearestWork.NewMap();
    }

    internal static void OnGameTick()
    {
        var now = GameClock.Now;
        if (now < nextLook) return;
        nextLook = now + GroupAiFormationRules.LookSeconds;
        GroupAiFormationIdleActionPatch.LiftReleased();
        held.Clear();
        members.Clear();
        lastPlaces.Clear();
        Active = false;
        TacticalFormationTempo.BeginLook();
        try { TacticalRoleBonus.Look(); }
        catch (Exception ex) { TacticalRoleBonus.Report(ex); }
        if (!CoreSettings.TacticalEnabled || !TacticalFormation.InDungeon)
        {
            GroupAiSummonWalk.Forget();
            return;
        }
        var party = TacticalFormation.MapMembers();
        if (party.Count < 2 || !TacticalFormation.TryGet(TacticalFormation.Guids(party), out var leaderGuid, out var slots))
        {
            GroupAiSummonWalk.Forget();
            return;
        }
        Active = true;
        roles = TacticalFormation.ActiveRoles();
        members.Add(leaderGuid);
        foreach (var slot in slots) members.Add(slot.Unit);
        var leader = party.Find(unit => CoreGame.GuidOf(unit) == leaderGuid);
        lastLeaderGuid = leaderGuid;
        var inMap = CoreGame.InMap;
        if (leader == null || inMap == null) return;
        NewMap(inMap.Pointer);
        var gatherFrom = GroupAiRoleMoves.LeaderAnchor(leaderGuid);
        var playerLeads = PlayerLeads(leader, leaderGuid);
        var frozen = fightAnchor != null ? !GroupAiFormationRules.PlacesFollow(fight, playerLeads) : gatherFrom != null;
        var at = CoreGame.Position(leader);
        LookAtWork(party, leaderGuid, (at.x, at.y), playerLeads, now);
        if (workAnchor != null)
            walk = GroupAiFormationRules.Track(walk, (at.x, at.y), lastLeader.HasValue ? (lastLeader.Value.x, lastLeader.Value.y) : null).Next;
        else if (!frozen)
        {
            var (track, moved) = GroupAiFormationRules.Track(walk, (at.x, at.y), lastLeader.HasValue ? (lastLeader.Value.x, lastLeader.Value.y) : null);
            walk = track;
            if (moved is { } step)
            {
                var facing = turn.Facing;
                turn = TacticalFormationRules.Next(turn, step.Dx, step.Dy, now);
                if (turn.Facing != facing) walk = GroupAiFormationRules.Restart((at.x, at.y));
            }
            StopTurn(party, at, inMap);
        }
        else walk = GroupAiFormationRules.Restart((at.x, at.y));
        lastLeader = at;
        GroupAiFightStart.Look(party, now, LastHit);
        var nowFight = party.Exists(InCombat);
        var starts = nowFight && !fight;
        var ended = TacticalFormationMoveRules.HandEnds(fight, nowFight);
        fight = nowFight;
        TacticalFormationTempo.Look(party, members, fight, Lying);
        GroupAiSeedStay.Look(party, fight);
        GroupAiStance.LookAtSeedSteps(party, fight, now);
        GroupAiMainTank.Look(party, leaderGuid, fight, starts, now);
        GroupAiSecondTank.Look(party, fight);
        GroupAiOpening.Look(party, fight, starts, now);
        GroupAiRoleMoves.Look(party, fight, now, LastHit);
        gatherFrom = GroupAiRoleMoves.LeaderAnchor(leaderGuid);
        if (Keeps(leader) && gatherFrom == null && !GroupAiSeedStay.Staying(leader) && !RoamsNow(leader, leaderGuid, now))
            held.Add(leaderGuid);
        if (ended)
        {
            EndHand(now);
            GroupAiFightStart.FightEnded();
        }
        NoteClicks(party, now);
        if (!fight) ReleaseIdleClicks(now);
        else handNoFight.Clear();
        if (workAnchor == null) DropAnchors(at);
        if (leaderGoal is { } reached && GroupAiFormationRules.GoalDone((at.x, at.y), reached, goalFrom, walk.Still, now - goalSetAt))
        {
            if ((at.x, at.y) == reached && goalFacing is { } kept)
            {
                turn = new TacticalFormationRules.Turn(kept);
                trail.Clear();
            }
            // It stands elsewhere: the middle comes to the leader, not to the goal it did not reach.
            if ((at.x, at.y) != reached) walkGoal = (at.x, at.y);
            leaderGoal = null;
            goalFacing = null;
            pathPending = false;
        }
        if (pathPending && leaderGoal != null) ReadLeaderPath(leader, party, inMap);
        LookAtOrders(party, now);
        var follow = leaderGoal ?? (at.x, at.y);
        var followFacing = leaderGoal != null && goalFacing is { } way ? way : turn.Facing;
        var leads = PlayerLeads(leader, leaderGuid);
        var stop = WalkEnd(leaderGuid, leads, (at.x, at.y));
        if (!fight) fightAnchor = null;
        else if (GroupAiFormationRules.PlacesFollow(fight, leads)) fightAnchor = (follow, followFacing);
        else if (stop is { } end) fightAnchor = (end, fightAnchor?.Facing ?? followFacing);
        else fightAnchor ??= (gatherFrom ?? follow, followFacing);
        var anchor = fightAnchor?.Cell ?? gatherFrom ?? workAnchor?.Cell ?? follow;
        Center = anchor;
        LogCenter(anchor, (at.x, at.y), leads ? "walk" : stop != null ? "walk-end" : "stand");
        // The middle of a fight stays where it began, whatever cell a leading tank steps in from.
        if (fight) GroupAiRoleMoves.BackTo(leaderGuid, anchor);
        if (fight) GroupAiRoleMoves.LookAtLedTank(leader, leaderGuid, leads, now);
        var anchorFacing = fightAnchor?.Facing ?? workAnchor?.Facing ?? followFacing;
        LogWork(party, leaderGuid);
        GroupAiNearestWork.Look();
        if (starts) ordered.Clear();
        if (fight) NoteTargeted(party, now);
        var standing = new HashSet<(int, int)>();
        foreach (var member in party)
            if (GroupAiFormationRules.FreesCell(CoreGame.GuidOf(member) == leaderGuid, Keeps(member), leaderGoal != null)) { var p = CoreGame.Position(member); standing.Add((p.x, p.y)); }
        foreach (var slot in slots)
            if (party.TrueForAll(member => CoreGame.GuidOf(member) != slot.Unit) && CoreGame.FindUnit(slot.Unit) is { IsDead: false } summon)
            {
                var p = CoreGame.Position(summon);
                standing.Add((p.x, p.y));
            }
        var figures = Figures(standing, inMap);
        var places = GroupAiFormationRules.PlaceWithAnchors((anchor.Item1, anchor.Item2), anchorFacing, slots, anchors, Walkable(standing, inMap), figures);
        HoldAsides(slots, places, anchor, anchorFacing, Walkable(standing, inMap), figures);
        for (var i = 0; i < slots.Count; i++)
            if (places[i] is { } spot) lastPlaces[slots[i].Unit] = spot;
        GroupAiSummonWalk.Look(slots, places, party, fight);
        SummonControl.Tally(now);
        GroupAiSummonRefill.Look(party, fight,
            unit => GroupAiFormationRules.CoreActs(Keeps(unit), GroupAiGate.OpenFor(unit)) && CurrentMoveTarget(unit) == null && !GroupAiMoveWatch.Holds(unit) && walk.Still >= GroupAiFormationRules.StillLooks);
        SendToPlaces(party, slots, places, leader, anchor, anchorFacing, starts, now, inMap);
        GroupAiKite.Look(party, fight, now);
    }

    // After an order of the player a member with an enemy in reach chooses once for itself before it is sent back; held meanwhile.
    private static bool DecidesFirst(UnitEntity unit, Guid guid)
        => GroupAiFormationRules.DecidesFirst(fight && InCombat(unit), GroupAiStance.Undecided(guid.ToString("D")), GroupAiGate.OpenFor(unit))
            && FoeInReach(unit, GroupAiRoleMoves.ReachOf(guid));

    private static void SendToPlaces(List<UnitEntity> party, IReadOnlyList<TacticalFormationRules.Slot> slots, (int X, int Y)?[] places,
        UnitEntity leader, (int X, int Y) anchor, TacticalFormationRules.Facing anchorFacing, bool starts, float now, IInMapDataSupplier inMap)
    {
        for (var i = 0; i < slots.Count; i++)
        {
            var unit = party.Find(member => CoreGame.GuidOf(member) == slots[i].Unit);
            if (unit == null) continue;
            var guid = slots[i].Unit;
            var skip = NotKept(unit) ?? (GroupAiSeedStay.Staying(unit) || GroupAiSeedStay.Waiting(unit) ? "seed" : null)
                ?? (GroupAiRoleMoves.Out(guid) || RoamsNow(unit, guid, now) ? "role" : null) ?? (GroupAiFillUp.Out(unit) ? GroupAiFillUpRules.Why : null);
            if (skip != null)
            {
                NoteSkip(guid, skip);
                continue;
            }
            held.Add(guid);
            var waits = DecidesFirst(unit, guid);
            // Still held while it is out for its seed or at the tank, so it follows no enemy meanwhile.
            var steps = GroupAiStance.StepsForSeed(guid);
            var kites = GroupAiKite.Out(guid);
            var heals = fight && !CarriesOrder && GroupAiStance.OutForEmergency(unit, now);
            NoteSkip(guid, places[i] == null ? "noplace" : waits ? "decides" : steps ? "seed-step" : kites ? "kite" : heals ? "emergency" : null);
            if (places[i] == null || waits || steps || kites || heals) continue;
            var why = GroupAiFormationRules.Why(fight, starts, now, lastHit.TryGetValue(guid, out var hit) ? hit : float.NegativeInfinity,
                GroupAiRoleMoves.NobodyLeft(unit, guid) || GroupAiKite.GoesHome(guid));
            var place = places[i].Value;
            var stands = CoreGame.Position(unit);
            var since = orderedAt.TryGetValue(guid, out var sentAt) ? now - sentAt : float.PositiveInfinity;
            if (why == null || !GroupAiFormationRules.NeedsOrder((stands.x, stands.y), place, SentCell(guid),
                    GroupAiMoveWatch.Holds(unit) || PlayerMoveRuns(unit, guid), since)) continue;
            if (!CarriesOrder && StaysBeside(party, slots, places, unit, place, now)) continue;
            if (!CarriesOrder && GroupAiZones.MustWait(unit, new Vector2Int(place.X, place.Y))) continue;
            if (GroupAiAreaWait.Holds(unit, new Vector2Int(place.X, place.Y), GroupAiPlayerHandRules.FormationWalk)) continue;
            var from = (stands.x, stands.y);
            var stuck = GroupAiFormationRules.Unmoved(unmoved.TryGetValue(guid, out var count) ? count : 0, GroupAiMoveWatch.LastUnmoved(unit.Guid.ToString()),
                from, orderedFrom.TryGetValue(guid, out var before) ? before : null);
            orderedFrom[guid] = from;
            if (stuck >= GroupAiFormationRules.AsideAfter && StepAside(unit, guid, from, place, stuck, inMap, now)) continue;
            unmoved[guid] = stuck;
            if (ordered.TryGetValue(guid, out var sentTo) && sentTo == place) LogPulled(unit, guid, place, from);
            if (!GroupAiZones.OrderMove(unit, new Vector2Int(place.X, place.Y), GroupAiPlayerHandRules.FormationWalk)) continue;
            if (!anchors.ContainsKey(guid)) LogAside(guid, slots[i], anchor, anchorFacing, place, places, leader, party);
            ordered[guid] = place;
            orderedAt[guid] = now;
            beside.Remove(guid);
            NoteAside(guid, slots[i], anchor, anchorFacing, place);
            GroupAiPolicy.Log(GroupAiFormationRules.Line(guid.ToString("D"), why.Value, place.X, place.Y, anchorFacing.ToString().ToLowerInvariant()) + " tick=" + Tick());
        }
    }

    private static void LogAside(Guid guid, TacticalFormationRules.Slot slot, (int X, int Y) anchor, TacticalFormationRules.Facing facing,
        (int X, int Y) place, (int X, int Y)?[] places, UnitEntity leader, List<UnitEntity> party)
    {
        var cell = TacticalFormationRules.CellOf(anchor.X, anchor.Y, slot.X, slot.Y, facing);
        if (cell == place) return;
        var by = "map";
        var leaderAt = CoreGame.Position(leader);
        if (cell == anchor) by = "anchor";
        else if (Array.Exists(places, other => other == cell)) by = "place";
        else if ((leaderAt.x, leaderAt.y) == cell) by = "leader";
        else
            foreach (var member in party)
            {
                var p = CoreGame.Position(member);
                if ((p.x, p.y) == cell) { by = "member:" + CoreGame.GuidOf(member).ToString("D").Substring(0, 8); break; }
            }
        GroupAiPolicy.Log($"CORE_AI_FORMATION_SLOT_TAKEN unit={guid:D} slot={cell.X},{cell.Y} place={place.X},{place.Y} by={by} goal={(leaderGoal != null ? "on" : "off")} tick={Tick()}");
    }

    internal static Func<int, int, bool> Figures(HashSet<(int, int)> leaving, IInMapDataSupplier inMap)
    {
        HashSet<(int, int)> cells = null;
        return (x, y) =>
        {
            if (cells == null)
            {
                cells = new HashSet<(int, int)>();
                var units = inMap.GetAliveUnitsOnMap();
                for (var i = 0; units != null && i < units.Count; i++)
                {
                    var p = CoreGame.Position(units[i]);
                    if (!leaving.Contains((p.x, p.y))) cells.Add((p.x, p.y));
                }
            }
            return cells.Contains((x, y));
        };
    }

    // A cell a unit can take (GroupAiGround), or a cell a unit that will move away stands on (its own cell reads as taken there). The formation's places, the direction where the leader stops and the group's move order use it.
    internal static Func<int, int, bool> Walkable(HashSet<(int, int)> standing, IInMapDataSupplier inMap)
        => (x, y) => standing.Contains((x, y)) || GroupAiGround.Takes(inMap, x, y);

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;

    internal static void NotePlan(TacticalFormationMoveRules.Result plan, IReadOnlyDictionary<Guid, (int X, int Y)> cells, (int X, int Y) leaderAt)
    {
        if (plan == null) return;
        var now = GameClock.Now;
        foreach (var pair in cells) planned[pair.Key] = (pair.Value, now);
        if (plan.WithLeader)
        {
            KeepOnOrder(cells.ContainsKey);
            trail.Clear();
            leaderGoal = plan.Click;
            goalFrom = leaderAt;
            goalSetAt = GameClock.Now;
            goalFacing = plan.Facing;
            pathPending = true;
            pathLooks = 0;
            foreach (var unit in anchors.Keys.ToList()) DropAnchor(unit, "group");
            return;
        }
        var anchored = TacticalFormationMoveRules.OutsideGrid(leaderAt, plan.Click);
        foreach (var unit in plan.Placed)
        {
            if (!anchored)
            {
                DropAnchor(unit, "inside");
                continue;
            }
            anchors[unit] = (plan.Click, plan.Facing);
            GroupAiPolicy.Log($"CORE_AI_FORMATION_ANCHOR unit={unit:D} on cell={plan.Click.X},{plan.Click.Y} facing={plan.Facing.ToString().ToLowerInvariant()} reason=order tick={Tick()}");
        }
    }

    private static void DropAnchor(Guid unit, string reason)
    {
        if (anchors.Remove(unit)) GroupAiPolicy.Log($"CORE_AI_FORMATION_ANCHOR unit={unit:D} off reason={reason} tick={Tick()}");
    }

    private static void DropAnchors(Vector2Int leaderAt)
    {
        foreach (var pair in anchors.ToList())
            if (!TacticalFormationMoveRules.OutsideGrid(pair.Value.Cell, (leaderAt.x, leaderAt.y))) DropAnchor(pair.Key, "leader");
    }

    private static void HoldAsides(IReadOnlyList<TacticalFormationRules.Slot> slots, (int X, int Y)?[] places, (int X, int Y) anchor,
        TacticalFormationRules.Facing facing, Func<int, int, bool> free, Func<int, int, bool> figures)
    {
        if (asides.Count == 0) return;
        for (var i = 0; i < slots.Count; i++)
        {
            var unit = slots[i].Unit;
            if (places[i] is not { } place || anchors.ContainsKey(unit) || !asides.TryGetValue(unit, out var sent)) continue;
            var slot = TacticalFormationRules.CellOf(anchor.X, anchor.Y, slots[i].X, slots[i].Y, facing);
            var kept = GroupAiFormationRules.HoldAside(place, slot, anchor, facing, sent,
                (x, y) => free(x, y) && !figures(x, y) && !Array.Exists(places, other => other == (x, y)));
            if (kept is { } cell) places[i] = cell;
            else asides.Remove(unit);
        }
    }

    private static void NoteAside(Guid guid, TacticalFormationRules.Slot slot, (int X, int Y) anchor, TacticalFormationRules.Facing facing, (int X, int Y) place)
    {
        if (anchors.ContainsKey(guid) || TacticalFormationRules.CellOf(anchor.X, anchor.Y, slot.X, slot.Y, facing) == place) asides.Remove(guid);
        else asides[guid] = (anchor, facing, place);
    }

    internal static void OnPlayerOrder(UnitEntity unit, TaskBase task)
    {
        if (unit == null) return;
        var guid = CoreGame.GuidOf(unit);
        if (!Active)
        {
            waypointCells.Remove(guid);
            waypointRun.Remove(guid);
            return;
        }
        var now = GameClock.Now;
        if (task != null && GroupAiFormationRules.BusyOrder(task.TryCast<MoveTask>() != null, AttacksFoe(task)))
            busy[guid] = (task.Pointer, task.GetIl2CppType().Name, now);
        else busy.Remove(guid);
        workedAt.Remove(guid);
        needAt.Remove(guid);
        if (planned.Remove(guid, out var plan) && now - plan.At <= GroupAiFormationRules.PlanSeconds)
        {
            var cell = plan.Cell;
            // The group's order goes out with the game's cell; the planned cell is written into its task here, not into the game's
            // list (writing that list hung the game).
            // Only a plain move (InteractionRange 0, no way to a chest or a person), only in the prefix, only with a fresh plan (Core).
            if (task?.TryCast<MoveTask>() is { InteractionRange: 0 } planMove && (planMove.TargetPosition.x, planMove.TargetPosition.y) != cell)
                planMove._TargetPosition_k__BackingField = new Vector2Int(cell.X, cell.Y);
            ordered[guid] = cell;
            orderedAt[guid] = GameClock.Now;
            groupOrdered.Add(guid);
            onOrder.Add(guid);
            if (guid == lastLeaderGuid) leaderOrder = null;
            memberOrders.Remove(guid);
            waypointCells.Remove(guid);
            waypointRun.Remove(guid);
            handQuiet.Remove(guid);
            ReleaseHand(guid, "group");
            return;
        }
        groupOrdered.Remove(guid);
        onOrder.Remove(guid);
        if (guid == lastLeaderGuid)
        {
            // The others only follow the leader from here on.
            if (task?.TryCast<MoveTask>() != null) onOrder.Clear();
            waypointCells.Remove(guid);
            leaderOrder = task?.TryCast<MoveTask>() is { } leaderMove ? (leaderMove.TargetPosition.x, leaderMove.TargetPosition.y) : null;
            leaderOrderAt = now;
            trail.Clear();
            return;
        }
        if (task?.TryCast<MoveTask>() is { } way && IsWaypointRun(guid, (way.TargetPosition.x, way.TargetPosition.y)))
        {
            waypointRun.Add(guid);
            groupOrdered.Add(guid);
            onOrder.Add(guid);
            memberOrders.Remove(guid);
            if (TacticalFormationMove.WaypointsLeft(guid) == 0) waypointCells.Remove(guid);
            ReleaseHand(guid, "group");
            ordered[guid] = (way.TargetPosition.x, way.TargetPosition.y);
            orderedAt[guid] = GameClock.Now;
            handQuiet.Remove(guid);
            return;
        }
        waypointRun.Remove(guid);
        waypointCells.Remove(guid);
        if (task?.TryCast<MoveTask>() is { } single) memberOrders[guid] = ((single.TargetPosition.x, single.TargetPosition.y), now);
        else memberOrders.Remove(guid);
        if (!members.Contains(guid) || !TacticalFormation.IsOn(guid) || task?.TryCast<MoveTask>() == null) return;
        if (!fight && !TacticalFormation.MapMembers().Exists(InCombat)) return;
        if (placedByHand.Add(guid)) HandLine(guid, true, "fight-order");
    }

    private static void ReadLeaderPath(UnitEntity leader, List<UnitEntity> party, IInMapDataSupplier inMap)
    {
        if (++pathLooks > GroupAiFormationRules.PathLooksMax)
        {
            pathPending = false;
            GroupAiPolicy.Log($"CORE_AI_FORMATION_PATH none looks={GroupAiFormationRules.PathLooksMax} tick={Tick()}");
            return;
        }
        var moves = CoreGame.TickHandler(CoreGame.CurrentMap)?._moveSystem;
        var entity = leader.Cast<IEntity>();
        if (moves == null || !moves.HasPath(entity) || leaderGoal is not { } goal) return;
        var path = moves.GetPath(entity)?.ToArray();
        if (path == null) return;
        pathPending = false;
        var cells = new List<(int X, int Y)> { goalFrom };
        foreach (var point in path)
        {
            var cell = VectorExtensions.ToLogicalPosition(point);
            if (cells[cells.Count - 1] != (cell.x, cell.y)) cells.Add((cell.x, cell.y));
        }
        if (cells[cells.Count - 1] != goal) cells.Add(goal);
        if (cells.Count > GroupAiFormationRules.TrailCap) cells.RemoveRange(0, cells.Count - GroupAiFormationRules.TrailCap);
        var stands = new HashSet<(int, int)>();
        foreach (var member in party)
        {
            var p = CoreGame.Position(member);
            stands.Add((p.x, p.y));
        }
        var way = TacticalFormationRules.StopFacing(cells, Walkable(stands, inMap), out var from);
        var before = goalFacing;
        GroupAiPolicy.Log($"CORE_AI_FORMATION_PATH cells={cells.Count} from={from.X},{from.Y} facing={(way?.ToString() ?? "-").ToLowerInvariant()} planned={(before?.ToString() ?? "-").ToLowerInvariant()} tick={Tick()}");
        if (way is { } turned && turned != before) goalFacing = turned;
    }

    private static (int X, int Y)? SentCell(Guid guid)
    {
        if (planned.TryGetValue(guid, out var plan) && GameClock.Now - plan.At <= GroupAiFormationRules.PlanSeconds) return plan.Cell;
        return ordered.TryGetValue(guid, out var sent) ? sent : null;
    }

    private const int PulledLineCap = 20;
    private static int pulledLines;

    private static void LogPulled(UnitEntity unit, Guid guid, (int X, int Y) place, (int X, int Y) at)
    {
        if (pulledLines >= PulledLineCap || Math.Max(Math.Abs(at.X - place.X), Math.Abs(at.Y - place.Y)) <= 1) return;
        pulledLines++;
        string task;
        try { task = CoreGame.TickHandler(CoreGame.CurrentMap)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.GetTask()?.GetIl2CppType().Name ?? "-"; }
        catch (Exception ex) { task = "error:" + ex.GetType().Name; }
        GroupAiPolicy.Log($"CORE_AI_FORMATION_PULLED unit={guid:D} place={place.X},{place.Y} at={at.X},{at.Y} task={task} tick={Tick()}");
    }

    internal static (int X, int Y)? CurrentMoveTarget(UnitEntity unit)
    {
        var brain = CoreGame.TickHandler(CoreGame.CurrentMap)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>());
        var move = brain?.GetTask()?.TryCast<MoveTask>();
        return move == null ? null : (move.TargetPosition.x, move.TargetPosition.y);
    }

    // The game queued a waypoint for a unit (TacticalFormationMove's AddWayPoint postfix). Only a member's waypoints while the
    // formation applies are a run in formation; the leader's or those of a time without it would later make a single order to one
    // of their cells look like a run (IsWaypointRun).
    internal static void NoteWaypoint(Guid unit, (int X, int Y) cell)
    {
        if (!Active || unit == lastLeaderGuid) return;
        if (!waypointCells.TryGetValue(unit, out var cells)) waypointCells[unit] = cells = new HashSet<(int X, int Y)>();
        cells.Add(cell);
    }

    private static bool IsWaypointRun(Guid unit, (int X, int Y) target)
        => (waypointCells.TryGetValue(unit, out var cells) && cells.Contains(target)) || TacticalFormationMove.WaypointsLeft(unit) > 0;

    private static bool PlayerMoveRuns(UnitEntity unit, Guid guid)
        => (planned.TryGetValue(guid, out var plan) && GameClock.Now - plan.At <= GroupAiFormationRules.PlanSeconds)
           || (groupOrdered.Contains(guid) && ordered.TryGetValue(guid, out var cell) && CurrentMoveTarget(unit) == cell)
           || (waypointRun.Contains(guid) && TacticalFormationMove.WaypointsLeft(guid) > 0);

    private static bool PlayerLeads(UnitEntity leader, Guid guid)
    {
        if (leaderGoal != null || PlayerMoveRuns(leader, guid)) return true;
        if (leaderOrder is not { } cell) return false;
        // The order counts from the moment it is given, before the game's brain has taken the task (GroupAiFormationRules.PlanSeconds).
        var target = CurrentMoveTarget(leader);
        if (GameClock.Now - leaderOrderAt <= GroupAiFormationRules.PlanSeconds || target == cell) return true;
        // The game may pick another cell on the way than the clicked one; a walk of Core's own is no walk of the player.
        leaderOrder = GroupAiMoveWatch.Holds(leader) ? null : target;
        return leaderOrder != null;
    }

    // Where the player's walk of the leader ends, on the one look that finds it over; null on every other look.
    private static (int X, int Y)? WalkEnd(Guid leader, bool leads, (int X, int Y) at)
    {
        if (leads)
        {
            walkGoal = leaderGoal ?? leaderOrder ?? (ordered.TryGetValue(leader, out var sent) ? sent : null);
            return null;
        }
        if (walkGoal is not { } goal) return null;
        walkGoal = null;
        return GroupAiFormationRules.WalkEnd(at, goal);
    }

    // One line per change of the fight's middle.
    private static void LogCenter((int X, int Y) center, (int X, int Y) leaderAt, string why)
    {
        if (!fight) loggedCenter = null;
        if (!fight || loggedCenter == center) return;
        var from = loggedCenter is { } before ? $"{before.X},{before.Y}" : "-";
        loggedCenter = center;
        GroupAiPolicy.Log($"CORE_AI_FORMATION_CENTER cell={center.X},{center.Y} from={from} leader={leaderAt.X},{leaderAt.Y} why={why} tick={Tick()}");
    }

    internal static void ForgetHand(Guid unit)
    {
        ReleaseHand(unit, "switch");
        handQuiet.Remove(unit);
        DropAnchor(unit, "switch");
    }

    // The leading main tank's attack order is over for long enough (GroupAiLedTankRules.OrderOver): it is held by hand no longer, though
    // the fight goes on.
    internal static void OrderOver(Guid unit) => ReleaseHand(unit, "order-over");

    private static void ReleaseHand(Guid unit, string reason)
    {
        handFoe.Remove(unit);
        if (placedByHand.Remove(unit)) HandLine(unit, false, reason);
    }

    private static void ReleaseIdleClicks(float now)
    {
        foreach (var guid in placedByHand.ToList())
        {
            var ordered = GroupAiChase.HasOrder(guid);
            if (ordered) handNoFight.Remove(guid);
            if (!handNoFight.TryGetValue(guid, out var since)) handNoFight[guid] = since = now;
            var foe = !ordered && handFoe.TryGetValue(guid, out var clicked) ? CoreGame.FindUnit(clicked) : null;
            var reason = GroupAiFormationRules.IdleHandRelease(ordered, foe == null || foe.IsDead, now - since);
            if (reason == null) continue;
            ReleaseHand(guid, reason);
            handNoFight.Remove(guid);
            handFoe.Remove(guid);
            handQuiet[guid] = now + GroupAiRules.StanceQuietSeconds;
        }
    }

    private static void EndHand(float now)
    {
        foreach (var unit in placedByHand.ToList())
        {
            ReleaseHand(unit, "fight-end");
            handQuiet[unit] = now + GroupAiRules.StanceQuietSeconds;
        }
    }

    private static void NoteClicks(List<UnitEntity> party, float now)
    {
        foreach (var unit in party)
        {
            var guid = CoreGame.GuidOf(unit);
            if (!members.Contains(guid) || !TacticalFormation.IsOn(guid)) continue;
            var order = GroupAiChase.OrderedTarget(unit);
            var ordered = order?.Guid.ToString();
            lastOrdered.TryGetValue(guid, out var orderedBefore);
            lastOrdered[guid] = ordered;
            if (ordered != null && ordered != orderedBefore && !placedByHand.Contains(guid)) PlaceByHand(unit, guid, order, "attack-order");
        }
    }

    private static bool PlaceByHand(UnitEntity unit, Guid guid, IEntity foe, string reason)
    {
        var basic = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill();
        var range = GroupAiChase.SkillRange(unit, basic);
        var inMap = CoreGame.InMap;
        if (inMap == null) return false;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var to = NearestCell(inMap, from, foe);
        if (GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range)) return false;
        placedByHand.Add(guid);
        handQuiet.Remove(guid);
        if (Guid.TryParse(foe.Guid.ToString(), out var foeGuid)) handFoe[guid] = foeGuid;
        HandLine(guid, true, reason);
        return true;
    }

    private static void HandLine(Guid unit, bool on, string reason)
        => GroupAiPolicy.Log($"CORE_AI_FORMATION_HAND unit={unit:D} {(on ? "on" : "off")} reason={reason} tick={Tick()}");

    private static void StopTurn(List<UnitEntity> party, Vector2Int at, IInMapDataSupplier inMap)
    {
        var cell = (at.x, at.y);
        if (lastLeader is { } last && (last.x, last.y) != cell)
        {
            if (trail.Count == 0) trail.Add((last.x, last.y));
            if (trail.Count >= GroupAiFormationRules.TrailCap) trail.RemoveAt(0);
            trail.Add(cell);
            return;
        }
        if (walk.Still < GroupAiFormationRules.StillLooks || trail.Count == 0) return;
        var stands = new HashSet<(int, int)>();
        foreach (var member in party)
        {
            var p = CoreGame.Position(member);
            stands.Add((p.x, p.y));
        }
        var facing = TacticalFormationRules.StopFacing(trail, Walkable(stands, inMap), out var from);
        var start = trail[0];
        trail.Clear();
        if (facing is not { } stop || stop == turn.Facing) return;
        turn = new TacticalFormationRules.Turn(stop);
        GroupAiPolicy.Log($"CORE_AI_FORMATION_STOP facing={stop.ToString().ToLowerInvariant()} start={start.X},{start.Y} from={from.X},{from.Y} to={cell.Item1},{cell.Item2} tick={Tick()}");
    }

    private static bool StepAside(UnitEntity unit, Guid guid, (int X, int Y) from, (int X, int Y) place, int stuck, IInMapDataSupplier inMap, float now)
    {
        var aside = GroupAiFormationRules.Aside(from, place, (x, y) =>
        {
            var cell = new Vector2Int(x, y);
            return GroupAiGround.Takes(inMap, x, y) && (CarriesOrder || !GroupAiZones.WayCrosses(unit, cell));
        });
        if (aside == null || !GroupAiZones.OrderMove(unit, new Vector2Int(aside.Value.X, aside.Value.Y), GroupAiPlayerHandRules.FormationAside)) return false;
        unmoved[guid] = 0;
        ordered[guid] = place;
        orderedAt[guid] = now;
        GroupAiPolicy.Log(GroupAiFormationRules.AsideLine(guid.ToString("D"), from, aside.Value, place, stuck));
        return true;
    }

    internal static bool StaysStill(UnitEntity unit)
    {
        if (!Active || unit == null) return false;
        var guid = CoreGame.GuidOf(unit);
        return GroupAiFormationRules.StaysStill(members.Contains(guid), TacticalFormation.IsOn(guid));
    }

    internal static void NoteIdle(UnitEntity unit, Vector2Int cell)
    {
        var guid = CoreGame.GuidOf(unit);
        freeLogged.Remove(guid);
        if (idleLogged.Add(guid)) GroupAiPolicy.Log(GroupAiFormationRules.IdleLine(guid.ToString("D"), cell.x, cell.y));
    }

    internal static void NoteFree(UnitEntity unit, IInMapDataSupplier inMap)
    {
        if (!Active || unit == null || inMap == null) return;
        var guid = CoreGame.GuidOf(unit);
        if (!members.Contains(guid) || TacticalFormation.IsOn(guid)) return;
        idleLogged.Remove(guid);
        if (!freeLogged.Add(guid)) return;
        var cell = inMap.GetLogicalPosition(unit.Guid);
        GroupAiPolicy.Log($"CORE_AI_FORMATION_IDLE_FREE unit={guid:D} cell={cell.x},{cell.y}");
    }

    // A tank waiting at the edge of the grid is held there the same way (GroupAiRoleMoves), and a member on the cell the player sent it to in
    // the fight (GroupAiHandPlace).
    internal static bool Holds(UnitEntity unit)
        => unit != null && (((held.Contains(CoreGame.GuidOf(unit)) || GroupAiRoleMoves.StandsInGrid(CoreGame.GuidOf(unit))) && Keeps(unit)) || GroupAiSeedStay.Holds(unit) || GroupAiRoleMoves.WaitsAtEdge(unit) || GroupAiHandPlace.Holds(unit));

    // The cell of a unit that the reach of any member is measured to, in its place or not (GroupAiFormationRules.StrikeCell).
    internal static Vector2Int NearestCell(IInMapDataSupplier inMap, Vector2Int from, IEntity foe)
    {
        var at = inMap.GetLogicalPosition(foe.Guid);
        var held = inMap.GetOccupyPositions(foe.Guid);
        if (held == null || held.Count <= 1) return at;
        var cells = new List<(int X, int Y)>();
        for (var i = 0; i < held.Count; i++) cells.Add((held[i].x, held[i].y));
        var nearest = GroupAiFormationRules.StrikeCell((from.x, from.y), (at.x, at.y), cells);
        return new Vector2Int(nearest.X, nearest.Y);
    }

    internal static IEntity Retarget(UnitEntity owner, ActiveSkill_Base skill, IEntity target, IInMapDataSupplier inMap)
    {
        if (!Holds(owner) || skill == null || target == null || inMap == null || target.Guid == owner.Guid || GroupAiPolicy.KeepsSeed(owner, skill)) return null;
        var range = GroupAiChase.SkillRange(owner, skill.Key);
        var from = inMap.GetLogicalPosition(owner.Guid);
        var to = NearestCell(inMap, from, target);
        if (target.Faction == owner.Faction || GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range)) return null;
        return NearestFoeInReach(owner, from, range, inMap);
    }

    // The nearest enemy in reach of the cell that is not left asleep, null for none.
    internal static IEntity NearestFoeInReach(UnitEntity owner, Vector2Int from, int range, IInMapDataSupplier inMap)
    {
        var foes = new List<UnitEntity>();
        var spots = new List<(int X, int Y)>();
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy || GroupAiAsleep.LeavesAlone(owner, unit) || !GroupAiHandPlace.Counts(owner, unit)) continue;
            var spot = NearestCell(inMap, from, unit.Cast<IEntity>());
            foes.Add(unit);
            spots.Add((spot.x, spot.y));
        }
        var nearest = GroupAiZoneRules.NearestInReach(from.x, from.y, range, spots);
        return nearest < 0 ? null : foes[nearest].Cast<IEntity>();
    }

    internal static IEntity StepTarget(UnitEntity owner, ActCombatBehaviourTask task)
        => GroupAiFormationRules.StepTarget(task?.TargetEntity,
            task == null ? null : CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetCombatBehaviour()?.TargetEntity);

    internal static bool CancelsMove(UnitEntity owner, ActCombatBehaviourTask task)
    {
        if (task == null) return false;
        if (!Holds(owner)) return GroupAiRoleMoves.LeavesGrid(owner, task) || GroupAiRoleMoves.LedTankStays(owner, task);
        var target = StepTarget(owner, task);
        if (GroupAiChase.Ordered(owner, target)) return false;
        var skill = task.Skill;
        var inMap = CoreGame.InMap;
        if (target == null || skill == null || inMap == null) return false;
        var range = GroupAiChase.SkillRange(owner, skill.Key);
        var from = inMap.GetLogicalPosition(owner.Guid);
        var to = NearestCell(inMap, from, target);
        return !GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range);
    }

    // For a damage dealer none that is asleep (GroupAiAsleep).
    internal static bool FoeInReach(UnitEntity owner, int range)
    {
        var inMap = CoreGame.InMap;
        if (owner == null || inMap == null) return false;
        var from = inMap.GetLogicalPosition(owner.Guid);
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy || GroupAiAsleep.LeavesAlone(owner, unit)) continue;
            var at = NearestCell(inMap, from, unit.Cast<IEntity>());
            if (GroupAiFormationRules.InReach(from.x, from.y, at.x, at.y, range)) return true;
        }
        return false;
    }

    internal static bool InCombat(UnitEntity unit)
        => CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;

    private static string NotFree(UnitEntity unit)
    {
        if (unit.IsDead) return "dead";
        if (!GroupAiFormationRules.OpenToFollow(GroupAiGate.WaitsForOrder(unit))) return "wait";
        var guid = CoreGame.GuidOf(unit);
        if (GroupAiFormationRules.HeldByPlayer(placedByHand.Contains(guid), GroupAiChase.HasOrder(guid))) return "hand";
        if (busy.TryGetValue(guid, out var ordered))
        {
            if (GroupAiFormationRules.BusyWithOrder(true, GameClockRules.Since(GameClock.Now, ordered.At), RunsTask(unit, ordered.Task, ordered.Type)))
                return "busy";
            busy.Remove(guid);
        }
        if (GroupAiFormationRules.FinishesFeeding(fight, !fight && TaskOf(unit)?.TryCast<FeedingTask>() != null)) return "feeding";
        if (GroupAiFormationRules.FinishesBandage(fight, !fight && GroupAiBandageUse.Puts(unit, TaskOf(unit)))) return "bandage";
        if (StaysAtWork(guid)) return GroupAiFormationWorkRules.Why;
        if ((GroupAiFormationRules.FinishesNeed(fight, leaderLed, (int?)TaskOf(unit)?.Type) ?? AfterNeed(guid)) is { } need) return need;
        if (handQuiet.TryGetValue(guid, out var until))
        {
            if (GameClock.Now < until) return "quiet";
            handQuiet.Remove(guid);
        }
        if (TacticalFormation.IsOn(guid) && groupOrdered.Contains(guid)) return null;
        if (memberOrders.TryGetValue(guid, out var order))
        {
            // The player's walk runs while the member has a MoveTask that is not Core's own: the game may pick another cell on
            // the way than the clicked one (the quiet began before the arrival). A look between the order and the game's task
            // (the same tick) finds no MoveTask yet; the order holds from its moment for PlanSeconds.
            if (GameClockRules.Since(GameClock.Now, order.At) <= GroupAiFormationRules.PlanSeconds) return "walk";
            if (CurrentMoveTarget(unit) != null && !GroupAiMoveWatch.Holds(unit)) return "walk";
            memberOrders.Remove(guid);
            handQuiet[guid] = GameClock.Now + GroupAiRules.StanceQuietSeconds;
            return "quiet";
        }
        return GroupAiStance.PlayerQuiet(guid.ToString("D")) ? "stance" : null;
    }

    private static string NotKept(UnitEntity unit)
    {
        var notFree = NotFree(unit);
        var on = TacticalFormation.IsOn(CoreGame.GuidOf(unit));
        var lying = Lying(unit);
        if (GroupAiFormationRules.Keeps(notFree == null, on, lying)) return null;
        // With its formation off nothing keeps it here, its work neither.
        return !on && notFree == GroupAiFormationWorkRules.Why ? "off" : notFree ?? (!on ? "off" : "lying");
    }

    internal static bool Keeps(UnitEntity unit) => NotKept(unit) == null;

    private static bool RunsTask(UnitEntity unit, IntPtr ordered, string type)
    {
        var task = TaskOf(unit);
        return task != null && GroupAiFormationRules.SameTask(task.Pointer == ordered, task.GetIl2CppType().Name == type);
    }

    internal static TaskBase TaskOf(UnitEntity unit)
        => CoreGame.TryMapOfUnit(unit, out var map) ? CoreGame.TickHandler(map)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.GetTask() : null;

    private static bool AttacksFoe(TaskBase task)
    {
        var act = task?.TryCast<ActCombatBehaviourTask>();
        if (act == null || act.UseItem != null) return false;
        var target = act.TargetEntity?.TryCast<UnitEntity>();
        return target != null && target.Faction != FactionType.Player && target.Faction != FactionType.Ally
            && target.Faction != FactionType.Livestock;
    }

    private static bool RoamsNow(UnitEntity unit, Guid guid, float now)
        => GroupAiGate.OpenFor(unit) && GroupAiRoleMoves.Roams(unit, guid, fight, now);

    private static void NoteSkip(Guid guid, string why)
    {
        skipped.TryGetValue(guid, out var before);
        if (why == null)
        {
            skipped.Remove(guid);
            return;
        }
        skipped[guid] = why;
        if (GroupAiFormationRules.LogsSkip(before, why) && skipLines++ < SkipLogCap)
            GroupAiPolicy.Log(GroupAiFormationRules.SkipLine(guid.ToString("D"), why) + " tick=" + Tick());
    }

    private static float LastHit(Guid unit) => lastHit.TryGetValue(unit, out var at) ? at : float.NegativeInfinity;

    internal static bool Lying(UnitEntity unit)
        => WoundRules.IsLying(CoreGame.Affecters(unit)?.Has(ReviveSnapshots.DeadlyKey) == true, GroupAiBandits.IsDowned(unit));

    internal static void OnAttacked(UnitEntity target)
    {
        if (target != null) lastHit[CoreGame.GuidOf(target)] = GameClock.Now;
    }

    private static void NoteTargeted(List<UnitEntity> party, float now)
    {
        var guids = new HashSet<Guid>(party.ConvertAll(CoreGame.GuidOf));
        foreach (var enemy in CoreGame.MapUnits())
        {
            if (enemy == null || enemy.IsDead || enemy.Faction != FactionType.Enemy || !InCombat(enemy)) continue;
            var target = CoreGame.Component<CombatInfoComponent>(enemy.Cast<IEntity>())?.GetCombatBehaviour()?.TargetEntity?.TryCast<UnitEntity>();
            var guid = target == null ? Guid.Empty : CoreGame.GuidOf(target);
            if (guids.Contains(guid)) lastHit[guid] = now;
        }
    }
}

// The game's idle wandering (the tree node SetRandomTarget sets IdleTask's target to a random cell of GetGridsInDistance): a
// member of the formation keeps its own cell as the idle target instead; a member with the group AI and no formation stands or
// walks back to the group's middle (GroupAiChase).
[HarmonyPatch(typeof(SetRandomTarget), "SetTarget")]
internal static class GroupAiFormationIdlePatch
{
    private static int failures;

    private static bool Prefix(SetRandomTarget __instance)
    {
        try
        {
            var owner = __instance._owner?.TryCast<UnitEntity>();
            if (owner == null) return true;
            if (BanditCampHome.IdleCell(owner, __instance._inMapData) is { } camp && __instance._task?.TryCast<IdleTask>() is { } campIdle)
            {
                campIdle.SetTargetPosition(new Vector2Int(camp.X, camp.Y));
                return false;
            }
            var formation = GroupAiFormation.StaysStill(owner);
            if (!formation && !TacticalFormationTest.Holds(owner))
            {
                GroupAiFormation.NoteFree(owner, __instance._inMapData);
                if (GroupAiChase.IdleTarget(owner, __instance._inMapData) is { } stand && __instance._task?.TryCast<IdleTask>() is { } own)
                {
                    own.SetTargetPosition(new Vector2Int(stand.X, stand.Y));
                    return false;
                }
                return true;
            }
            var idle = __instance._task?.TryCast<IdleTask>();
            var inMap = __instance._inMapData;
            if (idle == null || inMap == null) return true;
            var cell = inMap.GetLogicalPosition(owner.Guid);
            idle.SetTargetPosition(cell);
            if (formation) GroupAiFormation.NoteIdle(owner, cell);
            return false;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FORMATION_IDLE_FAILED: " + ex.Message);
            return true;
        }
    }
}

// The hold at the game's skill move step: a held member does not walk toward a target out of reach. While Core's own move order
// of a party member runs (GroupAiMoveWatch), the game's step toward the skill's target is cancelled, so the member follows
// Core's order alone.
[HarmonyPatch(typeof(SetSkillMoveTarget), "ShouldCancelSkill")]
internal static class GroupAiFormationHoldPatch
{
    private static int failures;
    private static int noteFailures;

    private static void Postfix(SetSkillMoveTarget __instance, ref bool __result)
    {
        UnitEntity owner = null;
        ActCombatBehaviourTask task = null;
        string reason = null;
        try
        {
            owner = __instance._owner?.TryCast<UnitEntity>();
            if (owner == null) return;
            task = __instance._task?.TryCast<ActCombatBehaviourTask>();
            reason = __result ? "game" : Why(owner, task);
            if (reason != null) __result = true;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FORMATION_HOLD_FAILED: " + ex.Message);
            return;
        }
        try { GroupAiLeave.Asked(owner, task, reason); }
        catch (Exception ex)
        {
            if (++noteFailures <= 3) DelversHost.Warning("CORE_AI_FORMATION_LEFT_FAILED: " + ex.Message);
        }
    }

    // Why the walk ends here, null when it goes on.
    private static string Why(UnitEntity owner, ActCombatBehaviourTask task)
    {
        // A bandage on the unit itself takes no step: cancelled here, it would be lost with the walk it interrupts.
        if (GroupAiBandageUse.DressesItself(owner, task)) return null;
        if (GroupAiFillUp.CancelsMove(owner, task)) return "reach";
        if (GroupAiChase.TurnsFrom(owner, task)) return "turns";
        if (owner.Faction == FactionType.Player && GroupAiSettings.Enabled && !GroupAiChase.Ordered(owner, task?.TargetEntity)
            && GroupAiMoveWatch.Stops(owner)) return "order";
        if (GroupAiRoleMoves.EndsStrayWalk(owner)) return "own-foe";
        if (GroupAiHealFirst.EndsWalk(owner, task)) return "heal";
        if (GroupAiFormation.CancelsMove(owner, task)) return "reach";
        return GroupAiChase.Holds(owner, task) ? "role" : null;
    }
}
