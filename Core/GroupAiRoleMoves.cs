using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

//   the damage dealer goes for the enemies in the tactical grid first (GroupAiRoleGrid.cs), and out of it only like this:
internal static partial class GroupAiRoleMoves
{
    private const string GatherWalk = "gather";

    private sealed class Gather
    {
        internal float Since;
        internal (int X, int Y) From;
        internal bool Leader;
        internal bool Back;
        internal float BackAt;
        // Due to walk back but held in place (rooted, stunned, down): it goes once it can walk again.
        internal bool Waits;
        // A tank with no taunt ready: the attacker it stepped in to, whether it stays there, when it last did, and whether that was logged.
        internal string Foe;
        // The enemy of its last walk, with a taunt ready or not.
        internal string Toward;
        internal bool Stays;
        internal float Stood = float.NegativeInfinity;
        // When it last struck an enemy or began a taunt.
        internal float Acted = float.NegativeInfinity;
        internal bool StayLogged;
        // Its attacker stands beyond the grid, the tank waits at the edge; taunts: a taunt was ready at its last decision.
        internal bool Edge;
        // When the tank was last sent back to the edge from beyond the grid.
        internal float ReturnedAt = float.NegativeInfinity;
        // When it was last sent to a cell of the grid next to an enemy at the edge.
        internal float SteppedAt = float.NegativeInfinity;
        internal bool Taunts;
        // The taunt ready then reached the enemy beyond the grid from no cell nearer to it.
        internal bool NoCell;
        // Whether a taunt still takes it on instead of waiting at the edge.
        internal bool TauntServes => GroupAiGuardRules.TauntServes(Taunts, NoCell);
    }

    private static readonly Dictionary<Guid, Gather> gathers = new();
    private static readonly Dictionary<Guid, float> idleSince = new();
    private static readonly Dictionary<Guid, Guid> roamFoe = new();
    private static readonly Dictionary<Guid, float> roamOrderAt = new();
    // Members that get to no enemy any more, until they go for one again.
    private static readonly HashSet<Guid> noWay = new();
    // Members whose own enemy is noted as crowded, for one log line with each enemy.
    private static readonly HashSet<Guid> crowdedLogged = new();
    private static readonly Dictionary<Guid, int> reach = new();

    internal static void Reset()
    {
        gathers.Clear();
        idleSince.Clear();
        roamFoe.Clear();
        turned.Clear();
        roamOrderAt.Clear();
        noWay.Clear();
        crowdedLogged.Clear();
        ForgetGrids();
        GroupAiCrowd.Reset();
        reach.Clear();
        ForgetLedTank();
    }

    internal static bool Out(Guid unit) => gathers.ContainsKey(unit);

    // Whether a tank is on its way to this enemy.
    internal static bool GoesTo(UnitEntity tank, string foe)
        => gathers.TryGetValue(CoreGame.GuidOf(tank), out var g) && !g.Back && g.Toward == foe && GroupAiMoveWatch.Goal(tank)?.Reason == GatherWalk;

    // Whether a member of the role damage is on its way to this enemy.
    internal static bool RoamsTo(UnitEntity unit, UnitEntity foe)
        => roamFoe.TryGetValue(CoreGame.GuidOf(unit), out var goal) && goal == CoreGame.GuidOf(foe) && GroupAiMoveWatch.Goal(unit)?.Reason == GroupAiAreaWaitRules.Roam;

    internal static string Status(Guid unit)
        => $"reach={(reach.TryGetValue(unit, out var cells) ? cells : 0)} out={(gathers.ContainsKey(unit) ? 1 : 0)} roam={(roamFoe.ContainsKey(unit) ? 1 : 0)}";

    internal static (int X, int Y)? LeaderAnchor(Guid leader) => gathers.TryGetValue(leader, out var g) && g.Leader ? g.From : null;

    // In a fight a leading tank walks back to the middle of the formation, which only an order of the player moves.
    internal static void BackTo(Guid leader, (int X, int Y) middle)
    {
        if (gathers.TryGetValue(leader, out var g) && g.Leader) g.From = middle;
    }

    // Where a tank that steps in now walks back to.
    private static (int X, int Y) StartOf(Guid guid, (int X, int Y) self)
        => guid == GroupAiFormation.Leader && GroupAiFormation.Fights ? GroupAiFormation.Center : self;

    // Nor does the reach of a skill the damage dealer does not use by itself now, or cannot cast now (GroupAiRoleRules.StrikeReach). Without
    // the group AI the game picks the skills, so there only the tank skills are left out.
    internal static void NoteReach(GroupAiSituation s)
    {
        if (s?.Owner == null) return;
        var guid = CoreGame.GuidOf(s.Owner);
        if (gathers.TryGetValue(guid, out var g)) g.Taunts = GroupAiCounterTank.GatherReach(s) > 0;
        var player = GroupAiRoles.PlayerOf(s.Guid);
        var places = GroupAiPriority.Applies ? TacticalFormation.PriorityCasts(guid) : Array.Empty<string>();
        var skills = new List<(int Range, bool Skipped, bool InPriority, bool NotReady)>();
        foreach (var slot in s.Slots)
            if (slot.Data?.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile && TakesPart(s.Owner, slot.Key))
            {
                var skipped = GroupAiRoleRules.SkipsForDamage(player, slot.Key, s.Self.Share, advised: TankAdvice.Owns(slot.Key)) || (GroupAiSettings.Enabled && !GroupAiPolicy.CastsByItself(s, slot));
                skills.Add((slot.Range, skipped, places.Contains(slot.Key), !GroupAiRoleRules.CanCast(slot.State)));
            }
        reach[guid] = GroupAiRoleRules.StrikeReach(GroupAiChase.SkillRange(s.Owner, s.BasicAttack), skills);
    }

    private static bool TakesPart(UnitEntity owner, string skill)
    {
        try { return TacticalFormation.CastTakesPart(owner, skill); }
        catch (Exception) { return true; }
    }

    // Why a tank is not sent toward an attacker, null when it may go: no order of the player stands, and it is in its place or out already
    // and goes on from there.
    // In a seed's aura it stays (the formation leaves it alone too; Look ends its gather).
    internal static string StaysBecause(UnitEntity tank)
        => GroupAiRoleRules.StaysBecause(GroupAiChase.HasOrder(CoreGame.GuidOf(tank)), GroupAiFormation.Active, GroupAiSeedStay.Staying(tank), Out(CoreGame.GuidOf(tank)), GroupAiFormation.Holds(tank));

    // Whether the tank may walk and gets to a cell where it can do something about the attacker of this member (GroupAiGuardRules.Serves).
    internal static bool GetsTo(GroupAiSituation s, GroupAiSituation.Figure foe, GroupAiSituation.Figure attacked)
    {
        if (s?.Owner == null || StaysBecause(s.Owner) != null || !GroupAiOrderReach.CanWalk(s.Owner)) return false;
        var tauntReach = GroupAiCounterTank.GatherReach(s);
        // While it stays at one attacker it goes to no other.
        if (tauntReach == 0 && StayedAt(s) is { } own && own != foe) return foe.Reach <= 1;
        return Serves(s, foe, attacked, tauntReach);
    }

    // The same by the ground alone, whatever keeps the tank in its place now.
    internal static bool CanServe(GroupAiSituation s, GroupAiSituation.Figure foe, GroupAiSituation.Figure attacked)
        => s?.Owner != null && Serves(s, foe, attacked, GroupAiCounterTank.GatherReach(s));

    // Whether the tank would be sent to one of these attackers. One waiting at the edge of the grid leaves it only for one it gets to.
    internal static bool WalksTo(GroupAiSituation s, List<GroupAiSituation.Figure> foes, string victim)
    {
        if (s?.Owner == null || StaysBecause(s.Owner) != null || !GroupAiOrderReach.CanWalk(s.Owner)) return false;
        var tauntReach = GroupAiCounterTank.GatherReach(s);
        if (tauntReach == 0 && StayedAt(s) is { } own) return own.Reach > 1;
        var attacked = s.Allies.Find(ally => ally.Guid == victim);
        var waits = WaitsAtEdge(s.Owner);
        return foes.Exists(foe => Serves(s, foe, attacked, tauntReach) || (!waits && HasWay(s, foe, tauntReach)));
    }

    private static bool Serves(GroupAiSituation s, GroupAiSituation.Figure foe, GroupAiSituation.Figure attacked, int tauntReach)
    {
        var foeCell = (foe.Position.x, foe.Position.y);
        if (GroupAiGuardRules.Serves((s.Self.Position.x, s.Self.Position.y), foeCell, tauntReach) || (tauntReach == 0 && foe.Distance <= 1)) return true;
        if (tauntReach == 0 && (attacked == null || !HasWay(s, foe, 0))) return false;
        return CellFor(s, foe, attacked, tauntReach) is { } cell && GroupAiGuardRules.Serves(cell, foeCell, tauntReach);
    }

    // A tank with a taunt ready goes on while only units stand in the way, one without waits in its place.
    private static bool HasWay(GroupAiSituation s, GroupAiSituation.Figure foe, int tauntReach)
        => GroupAiOrderReach.CanStepTo(s.Owner, foe.Unit.Cast<IEntity>()) || (tauntReach > 0 && GroupAiCrowd.Crowded(s.Owner, foe.Unit, 1));

    // With a taunt into its reach; without one next to the enemy, between it and the attacked member. Never a cell behind a wall.
    private static (int X, int Y)? CellFor(GroupAiSituation s, GroupAiSituation.Figure foe, GroupAiSituation.Figure attacked, int tauntReach)
    {
        var guid = CoreGame.GuidOf(s.Owner);
        var self = (s.Self.Position.x, s.Self.Position.y);
        var center = CenterFor(guid, self);
        var free = FreeFrom(s.InMap, s.Self.Position);
        var foeCell = (foe.Position.x, foe.Position.y);
        (int X, int Y)? Cell(Func<int, int, bool> open) => tauntReach > 0
            ? GroupAiRoleRules.GatherCell(self, foeCell, tauntReach, center, open)
            : GroupAiRoleRules.StepInCell(self, foeCell, (attacked.Position.x, attacked.Position.y), center, open);
        return GroupAiGuardRules.OutsideFirst(Cell, free, (x, y) => GroupAiZones.InOwnZone(s.Guid, x, y), foeCell, tauntReach);
    }

    // The middle of the grid a tank may walk in: that of the formation, before the fight for a leading tank the cell it set out from.
    private static (int X, int Y) CenterFor(Guid guid, (int X, int Y) self)
        => GroupAiFormation.Fights ? GroupAiFormation.Center
            : gathers.TryGetValue(guid, out var g) && g.Leader ? g.From : guid == GroupAiFormation.Leader ? self : GroupAiFormation.Center;

    // Of several attackers, the nearest first, it takes the first it gets to within the grid, else the one it waits for at the edge, else
    // the first it has a way to.
    internal static bool TryGather(GroupAiSituation s, IReadOnlyList<GroupAiSituation.Figure> foes, string victim, out string why)
    {
        why = "no-formation";
        if (s?.Owner == null || foes.Count == 0) return false;
        // A tank that cannot walk is given no walk: it would be asked for again at every decision, and no skill would be chosen meanwhile.
        why = StaysBecause(s.Owner) ?? (!GroupAiOrderReach.CanWalk(s.Owner) ? GroupAiRoleRules.Held : GroupAiMoveWatch.Holds(s.Owner) ? "walking" : "");
        if (why.Length != 0) return false;
        var guid = CoreGame.GuidOf(s.Owner);
        gathers.TryGetValue(guid, out var g);
        var tauntReach = GroupAiCounterTank.GatherReach(s);
        var attacked = s.Allies.Find(ally => ally.Guid == victim);
        var own = tauntReach == 0 ? StayedAt(s) : null;
        if (own != null) attacked = s.Allies.Find(ally => ally.Guid == TargetOf(own)) ?? s.Self;
        why = "no-victim";
        if (tauntReach == 0 && attacked == null) return false;
        // Behind a barrier nobody can step in: the tank would walk up to it, find nothing to do and go back, again and again.
        why = GroupAiRoleRules.NoWay;
        var foe = own ?? foes.FirstOrDefault(attacker => Serves(s, attacker, attacked, tauntReach))
            ?? foes.FirstOrDefault(attacker => g is { Edge: true } && attacker.Guid == g.Foe && HasWay(s, attacker, tauntReach)) ?? foes.FirstOrDefault(attacker => HasWay(s, attacker, tauntReach));
        if (foe == null) return false;
        if (g == null && StandsBeside(s, foe, tauntReach)) gathers[guid] = g = new Gather { Since = GameClock.Now, From = StartOf(guid, (s.Self.Position.x, s.Self.Position.y)), Leader = guid == GroupAiFormation.Leader };
        if (g != null && tauntReach == 0 && foe.Reach <= 1)
        {
            StepsTo(g, s, foe);
            why = "at-attacker";
            return false;
        }
        var leader = guid == GroupAiFormation.Leader;
        var self = (s.Self.Position.x, s.Self.Position.y);
        var cell = CellFor(s, foe, attacked, tauntReach);
        why = cell == null ? "no-cell" : "order-failed";
        if (g != null) g.NoCell = cell == null && tauntReach > 0 && !GroupAiGuardRules.InGrid((foe.Position.x, foe.Position.y), CenterFor(guid, self), 1);
        if (cell == null && g != null && (tauntReach == 0 || g.NoCell) && WaitsFor(s, g, foe)) why = "at-edge";
        if (cell == null || !GroupAiZones.OrderMove(s.Owner, new Vector2Int(cell.Value.X, cell.Value.Y), GatherWalk,
                intoZone: GroupAiGuardRules.MayEnterArea(s.Guid, attacked?.Guid ?? victim, GroupAiZones.InOwnZone(s.Guid, cell.Value.X, cell.Value.Y),
                    GroupAiGuardRules.Serves(cell.Value, (foe.Position.x, foe.Position.y), tauntReach)))) return false;
        why = "";
        var now = GameClock.Now;
        if (g == null) gathers[guid] = g = new Gather { Since = now, From = StartOf(guid, self), Leader = leader };
        else
        {
            g.Since = now;
            g.Back = g.Waits = false;
        }
        g.Toward = foe.Guid;
        if (tauntReach == 0) StepsTo(g, s, foe);
        else g.Foe = null;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, tauntReach > 0 ? "gather" : "step-in", attacked?.Guid ?? victim, foe.Guid, cell, Tick()));
        return true;
    }

    private static string TargetOf(GroupAiSituation.Figure foe) => TargetOf(foe.Unit);

    private static string TargetOf(UnitEntity foe)
        => foe == null ? null : CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString();

    internal static void Look(List<UnitEntity> party, bool fight, float now, Func<Guid, float> lastHit)
    {
        foreach (var guid in new List<Guid>(gathers.Keys))
        {
            var g = gathers[guid];
            var unit = party.Find(member => CoreGame.GuidOf(member) == guid);
            // One that waits for orders now stays where it is.
            // A second tank gathers nobody any more.
            if (unit == null || unit.IsDead || GroupAiSeedStay.Staying(unit) || GroupAiMainTank.IsSecond(guid.ToString("D")) || GroupAiGate.WaitsForOrder(unit))
            {
                gathers.Remove(guid);
                continue;
            }
            var at = CoreGame.Position(unit);
            var atStart = (at.x, at.y) == g.From;
            bool Held() => !GroupAiOrderReach.CanWalk(unit) || GroupAiZones.MustWait(unit, new Vector2Int(g.From.X, g.From.Y))
                || GroupAiAreaWait.Holds(unit, new Vector2Int(g.From.X, g.From.Y), GroupAiAreaWaitRules.GatherBack);
            var quiet = GroupAiStance.PlayerQuiet(unit.Guid.ToString());
            if (g.Back)
            {
                var walks = GroupAiMoveWatch.Holds(unit);
                var due = GoesBack(g, guid, atStart, GroupAiRoleRules.OrderEndsGather(GroupAiChase.HasOrder(guid), quiet));
                if (!walks && GroupAiRoleRules.BackWaits(due, due && Held(), quiet)) WaitToGoBack(g, guid);
                else if (atStart || (!walks && now - g.BackAt >= 2f * GroupAiFormationRules.LookSeconds)) gathers.Remove(guid);
                continue;
            }
            // Any order of the player ends it at once, whatever the tank went out for: it stays where the order leads it, and nothing is left
            // to pull it back or to the attacker again.
            var ordered = GroupAiRoleRules.OrderEndsGather(GroupAiChase.HasOrder(guid), quiet);
            if (!ordered)
            {
                LookAtFoe(unit, g, party, fight, now, lastHit(guid));
                if (!GroupAiRoleRules.GatherEnds(fight, now, GroupAiRoleRules.LastDeed(g.Since, g.Stood, g.Acted), lastHit(guid)))
                {
                    g.Waits = false;
                    ReturnToEdge(unit, g, now);
                    continue;
                }
            }
            var goes = GoesBack(g, guid, atStart, ordered);
            if (GroupAiRoleRules.BackWaits(goes, goes && Held(), quiet))
            {
                WaitToGoBack(g, guid);
                continue;
            }
            var sent = goes && GroupAiZones.OrderMove(unit, new Vector2Int(g.From.X, g.From.Y), GroupAiAreaWaitRules.GatherBack);
            GroupAiPolicy.Log(GroupAiRoleRules.TankLine(guid.ToString("D"), "back", null, null, sent ? g.From : null, Tick()));
            if (!sent)
            {
                gathers.Remove(guid);
                continue;
            }
            g.Back = true;
            g.Waits = false;
            g.BackAt = now;
        }
        if (fight) return;
        ForgetLedTank();
        idleSince.Clear();
        noWay.Clear();
        crowdedLogged.Clear();
        ForgetGrids();
        GroupAiCrowd.Reset();
        foreach (var guid in new List<Guid>(roamFoe.Keys))
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "back", null, false, 0f, Tick()));
        roamFoe.Clear();
        roamOrderAt.Clear();
    }

    // A leader that had to wait goes back only while it still leads: the formation has moved on with another one.
    private static bool GoesBack(Gather g, Guid guid, bool atStart, bool ordered)
        => GroupAiRoleRules.GathersBack(g.Leader && (!g.Waits || guid == GroupAiFormation.Leader), atStart, ordered);

    private static void WaitToGoBack(Gather g, Guid guid)
    {
        if (!g.Waits) GroupAiPolicy.Log(GroupAiRoleRules.TankLine(guid.ToString("D"), GroupAiRoleRules.Held, null, null, g.From, Tick()));
        g.Waits = true;
        g.Back = false;
    }

    // The reach of the member's own attacks as last seen, the next cell when unknown.
    internal static int ReachOf(Guid guid) => reach.TryGetValue(guid, out var known) ? known : 1;

    internal static bool Roams(UnitEntity unit, Guid guid, bool fight, float now)
    {
        if (!fight || GroupAiRoles.PlayerOf(guid.ToString("D")) != TacticalRole.Damage)
        {
            idleSince.Remove(guid);
            noWay.Remove(guid);
            ForgetGrid(guid);
            if (fight && roamFoe.Remove(guid))
            {
                roamOrderAt.Remove(guid);
                GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "back", null, false, 0f, Tick()));
            }
            return false;
        }
        var range = ReachOf(guid);
        if (StrikesFromAfar(unit)) return ShootsInGrid(unit, guid, now);
        if (Rescues(unit, guid, range, now)) return true;
        // A leader the player sent to a cell in the fight stays there while it strikes somebody beside it.
        if (GroupAiHandPlace.StrikesBeside(unit))
        {
            GroupAiRocks.Drop(guid.ToString("D"));
            return false;
        }
        if (GroupAiOpening.Waits(unit)) return LetsTankGoFirst(guid, now);
        if (RoamsInGrid(unit, guid, range, now, out var atOnce) is { } roams) return roams;
        if (!roamFoe.ContainsKey(guid))
        {
            if (GroupAiFormation.FoeInReach(unit, range))
            {
                idleSince.Remove(guid);
                return false;
            }
            if (!idleSince.TryGetValue(guid, out var since)) idleSince[guid] = since = now;
            if (!atOnce && !GroupAiRoleRules.RoamDue(fight, now, since)) return false;
        }
        var foe = FoeOf(guid, unit, range, out var onNonTank, out var crowded, out var shutOff);
        if (foe == null)
        {
            if (shutOff) return StaysWithoutWay(guid, now);
            // Nobody is left to go for: it takes its place again.
            roamFoe.Remove(guid);
            return false;
        }
        noWay.Remove(guid);
        var first = !roamFoe.TryGetValue(guid, out var before) || before != CoreGame.GuidOf(foe);
        roamFoe[guid] = CoreGame.GuidOf(foe);
        if (first) crowdedLogged.Remove(guid);
        var newlyCrowded = crowded && crowdedLogged.Add(guid);
        if (first || newlyCrowded)
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "roam", CoreGame.GuidOf(foe).ToString("D"), onNonTank,
                idleSince.TryGetValue(guid, out var idle) ? now - idle : 0f, Tick(), crowded, GroupAiGridTargetRules.Outside));
        var from = CoreGame.Position(unit);
        var to = CoreGame.Position(foe);
        if (GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range) || GroupAiMoveWatch.Holds(unit)) return true;
        if (!first && roamOrderAt.TryGetValue(guid, out var sent) && now - sent < GroupAiFormationRules.ReorderSeconds) return true;
        var cell = GroupAiRoleRules.ApproachCell((from.x, from.y), (to.x, to.y), range,
            GroupAiFormation.Walkable(new HashSet<(int, int)>(), CoreGame.InMap));
        if (cell != null && GroupAiZones.OrderMove(unit, new Vector2Int(cell.Value.X, cell.Value.Y), GroupAiAreaWaitRules.Roam)) roamOrderAt[guid] = now;
        return true;
    }

    // A roaming member whose target choice names another enemy goes on to that one when it comes first (GroupAiRoleRules.RoamTurns). It walks
    // there at the next look (Roams).
    internal static void Turn(GroupAiSituation s, IEntity target, int range)
    {
        if (s?.Owner == null || target == null || !roamFoe.TryGetValue(CoreGame.GuidOf(s.Owner), out var foe)) return;
        var from = s.Enemies.Find(enemy => enemy.Guid == foe.ToString("D"));
        var to = s.Enemies.Find(enemy => enemy.Guid == target.Guid.ToString());
        if (from == null || to == null || from == to || !Noticed(CoreGame.Component<CombatInfoComponent>(to.Unit.Cast<IEntity>())) || GroupAiChase.Blocks(s.Guid, to.Guid, to.Reach, range)) return;
        // Among the enemies in the grid it chooses by itself (RoamsInGrid, ShootsInGrid).
        if (inGrid.Contains(CoreGame.GuidOf(s.Owner)) || StandsInGrid(CoreGame.GuidOf(s.Owner))) return;
        var held = StrikeTarget.FinishesOn(s, from.Guid) || GroupAiChase.OrderedFoe(s) != null || GroupAiSecondTank.RescueFoe(s.Guid) != null
            || CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget() != null;
        if (!GroupAiRoleRules.RoamTurns(held, GroupAiSettings.AddsFirst, KindOf(s, from), KindOf(s, to))) return;
        var member = CoreGame.GuidOf(s.Owner);
        var strikes = reach.TryGetValue(member, out var known) ? known : 1;
        var crowded = !Reaches(s.Owner, to.Unit, strikes);
        if (crowded && !GroupAiCrowd.Crowded(s.Owner, to.Unit, strikes)) return;
        // Gone beyond the grid it is not called back by one without a free cell (RoamsInGrid), and beyond it too a free one comes first (FoeOf).
        if (outings.ContainsKey(member) || (crowded && (InGrid(to.Unit) || Reaches(s.Owner, from.Unit, strikes)))) return;
        roamFoe[member] = CoreGame.GuidOf(to.Unit);
        roamOrderAt.Remove(member);
        crowdedLogged.Remove(member);
        GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(s.Guid, "turn", to.Guid, OnNonTank(CoreGame.Component<CombatInfoComponent>(to.Unit.Cast<IEntity>())), 0f, Tick(), crowded, GroupAiGridTargetRules.Outside));
    }

    private static bool InGrid(UnitEntity foe)
    {
        if (CoreGame.InMap is not { } inMap) return false;
        var at = GroupAiFormation.NearestCell(inMap, new Vector2Int(GroupAiFormation.Center.X, GroupAiFormation.Center.Y), foe.Cast<IEntity>());
        return GroupAiGuardRules.InGrid((at.x, at.y), GroupAiFormation.Center, 0);
    }

    // An enemy that fights or, still surprised, has noticed the group. One that knows of nobody is never gone for, so nobody wakes it.
    private static bool Noticed(CombatInfoComponent info) => info?.GetCombatState() is CombatState.InCombat or CombatState.Awaring;

    private static (bool Boss, bool Heals) KindOf(GroupAiSituation s, GroupAiSituation.Figure foe)
        => (s.Boss != null && s.Boss.Guid.ToString() == foe.Guid, GroupAiFocus.RoleOf(foe.Unit) == GroupAiRules.EnemyHeal);

    private static bool OnNonTank(CombatInfoComponent info)
        => info?.GetCombatTarget()?.TryCast<UnitEntity>() is { } target && target.Faction == FactionType.Player
            && GroupAiRoles.ChosenOf(CoreGame.GuidOf(target).ToString("D")) != TacticalRole.Tank;

    // It keeps its place at the beginning of the fight. The time counts for the way beyond the grid afterwards.
    private static bool LetsTankGoFirst(Guid guid, float now)
    {
        ForgetGrid(guid);
        roamFoe.Remove(guid);
        if (!idleSince.ContainsKey(guid)) idleSince[guid] = now;
        return false;
    }

    // A second tank on its way to the enemy it takes off a member, in the grid or beyond (GroupAiSecondTank).
    private static bool Rescues(UnitEntity unit, Guid guid, int range, float now)
    {
        if (GroupAiSecondTank.RescueFoe(guid.ToString("D")) is not { } id || UnitOf(id) is not { } foe || !Reaches(unit, foe, range)) return false;
        var first = !roamFoe.TryGetValue(guid, out var before) || before != CoreGame.GuidOf(foe);
        ForgetGrid(guid);
        noWay.Remove(guid);
        idleSince.Remove(guid);
        crowdedLogged.Remove(guid);
        roamFoe[guid] = CoreGame.GuidOf(foe);
        var from = CoreGame.Position(unit);
        var to = GroupAiFormation.NearestCell(CoreGame.InMap, from, foe.Cast<IEntity>());
        if (GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range) || GroupAiMoveWatch.Holds(unit)) return true;
        if (!first && roamOrderAt.TryGetValue(guid, out var sent) && now - sent < GroupAiFormationRules.ReorderSeconds) return true;
        var cell = GroupAiRoleRules.ApproachCell((from.x, from.y), (to.x, to.y), range, GroupAiFormation.Walkable(new HashSet<(int, int)>(), CoreGame.InMap));
        if (cell is { } step && GroupAiZones.OrderMove(unit, new Vector2Int(step.X, step.Y), GroupAiAreaWaitRules.Roam)) roamOrderAt[guid] = now;
        return true;
    }

    // The same for a second tank the player placed by hand, which the formation asks nothing.
    internal static bool GoesToRescue(UnitEntity unit, Guid guid, float now) => Rescues(unit, guid, ReachOf(guid), now);

    // Whether the member goes back to its place although an enemy has it as its target (GroupAiFormationRules.Why).
    internal static bool NobodyLeft(UnitEntity unit, Guid guid) => noWay.Contains(guid) && !GroupAiFormation.FoeInReach(unit, ReachOf(guid));

    // No enemy of the fight has a way to it: the member keeps its place, or takes it again and waits as at first before it goes out anew.
    private static bool StaysWithoutWay(Guid guid, float now)
    {
        outings.Remove(guid);
        if (roamFoe.Remove(guid))
        {
            roamOrderAt.Remove(guid);
            idleSince[guid] = now;
        }
        if (noWay.Add(guid)) GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), GroupAiRoleRules.NoWay, null, false, 0f, Tick()));
        return false;
    }

    // The enemy the player ordered the member at comes before the one it went to.
    internal static IEntity Retarget(UnitEntity owner, IEntity target, ActiveSkill_Base skill = null)
    {
        if (GroupAiHandPlace.StrikesBeside(owner)) return GroupAiHandPlace.Turns(owner, target, skill);
        if (owner == null || target == null || target.Faction == owner.Faction || !roamFoe.TryGetValue(CoreGame.GuidOf(owner), out var foe)
            || (StandsInGrid(CoreGame.GuidOf(owner)) && OutOfSkill(owner, foe, skill))) return null;
        if (GroupAiSeedStay.Staying(owner))
        {
            roamFoe.Remove(CoreGame.GuidOf(owner));
            ForgetGrid(CoreGame.GuidOf(owner));
            return null;
        }
        if (Turned(owner, target, skill) is not { } own) return null;
        NoteTurned(owner, skill, target, foe);
        return own;
    }

    // The enemy a strike at this one is turned to; null when it stays.
    private static IEntity Turned(UnitEntity owner, IEntity target, ActiveSkill_Base skill)
    {
        if (GroupAiPolicy.KeepsSeed(owner, skill)) return null;
        if (GroupAiHandPlace.StrikesBeside(owner)) return null;
        if (target.Faction == owner.Faction || !roamFoe.TryGetValue(CoreGame.GuidOf(owner), out var foe)
            || (StandsInGrid(CoreGame.GuidOf(owner)) && OutOfSkill(owner, foe, skill))) return null;
        if (target.Guid.ToString() == foe.ToString("D") || GroupAiChase.Leads(owner, target)) return null;
        if (skill != null && GroupAiRules.KeepsBeside(skill.IsBasicAttackSkill, !OutOfSkill(owner, target, skill), !OutOfSkill(owner, foe, skill))) return null;
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && CoreGame.GuidOf(unit) == foe) return unit.Cast<IEntity>();
        return null;
    }

    private static readonly Dictionary<Guid, string> turned = new();

    // A strike turned to the member's own enemy, once for the same skill and the same two enemies.
    private static void NoteTurned(UnitEntity owner, ActiveSkill_Base skill, IEntity from, Guid to)
    {
        if (skill == null) return;
        var line = GroupAiRoleRules.TurnedLine(owner.Guid.ToString(), skill.Key, to.ToString("D"), from.Guid.ToString());
        if (turned.TryGetValue(CoreGame.GuidOf(owner), out var last) && last == line) return;
        turned[CoreGame.GuidOf(owner)] = line;
        GroupAiPolicy.Log(line);
    }

    // Its own counts from the moment it noticed the group, the same as where it turns to it (Turn).
    // Its own until it is shut off, and another with a way to it or, without any, a crowded one. shutOff: there are enemies, all shut off.
    private static UnitEntity FoeOf(Guid member, UnitEntity self, int range, out bool onNonTank, out bool crowded, out bool shutOff)
    {
        onNonTank = false;
        crowded = false;
        shutOff = false;
        var at = CoreGame.Position(self);
        var foes = new List<UnitEntity>();
        var marks = new List<(int Distance, bool OnNonTank)>();
        UnitEntity own = null;
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy) continue;
            var info = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>());
            var nonTank = OnNonTank(info);
            if (Noticed(info) && roamFoe.TryGetValue(member, out var kept) && CoreGame.GuidOf(unit) == kept)
            {
                crowded = !Reaches(self, unit, range);
                if (crowded && !GroupAiCrowd.Crowded(self, unit, range))
                {
                    crowded = false;
                    shutOff = true;
                    continue;
                }
                onNonTank = nonTank;
                own = unit;
                if (!crowded || GroupAiMoveWatch.Holds(self)) return unit;
                continue;
            }
            if (info?.GetCombatState() != CombatState.InCombat) continue;
            var p = CoreGame.Position(unit);
            foes.Add(unit);
            marks.Add((GroupAiRules.Distance(at.x, at.y, p.x, p.y), nonTank));
        }
        // Its own one is crowded: a free one comes first, without any it stays with its own.
        if (own != null)
        {
            var free = GroupAiRoleRules.RoamTarget(marks, i => Reaches(self, foes[i], range));
            if (free < 0) return own;
            crowded = false;
            onNonTank = marks[free].OnNonTank;
            return foes[free];
        }
        var pick = GroupAiRoleRules.RoamTarget(marks, i => Reaches(self, foes[i], range), i => GroupAiCrowd.Crowded(self, foes[i], range), out crowded);
        shutOff |= foes.Count > 0;
        if (pick < 0) return null;
        onNonTank = marks[pick].OnNonTank;
        return foes[pick];
    }

    private static bool Reaches(UnitEntity self, UnitEntity foe, int range) => Reaches(self, foe.Cast<IEntity>(), range);

    private static bool Reaches(UnitEntity self, IEntity foe, int range)
    {
        var from = CoreGame.Position(self);
        var to = CoreGame.InMap.GetLogicalPosition(foe.Guid);
        return GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range)
               || (GroupAiCrowd.HasFreeCell(self, foe, range) && GroupAiOrderReach.CanGetTo(self, foe, range));
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
