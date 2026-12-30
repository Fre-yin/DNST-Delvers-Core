using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AttackType = global::Refactor.Combat.AttackType;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AttackType = Il2CppRefactor.Combat.AttackType;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiRoleMoves, a damage dealer and the enemies within the tactical grid around the leader. One that strikes from the next cell goes for
// them by GroupAiGridTargetRules and leaves the grid only once none of them is left there (Roams). One that strikes from afar chooses the same
// way among those it reaches from where it stands, goes to another cell of the grid when it reaches none, for one beyond the grid only
// when none is within, and never leaves the grid.
internal static partial class GroupAiRoleMoves
{
    // Members whose enemy was chosen in the grid, and members out of their place that stay where they stand for now.
    private static readonly HashSet<Guid> inGrid = new();
    private static readonly HashSet<Guid> stands = new();
    // The cells a member that strikes from afar was sent to from where it still stands.
    private static readonly Dictionary<Guid, ((int X, int Y) From, HashSet<(int X, int Y)> Cells)> sentCells = new();

    // The enemies in the grid a member left out, each once a fight and reason in the log.
    private static readonly HashSet<(Guid Member, string Foe, string Why)> skipped = new();

    private static void Skips(Guid member, string foe, string why)
    {
        if (skipped.Add((member, foe, why))) GroupAiPolicy.Log(GroupAiGridTargetRules.SkipLine(member.ToString("D"), foe, why, Tick()));
    }

    // Held where it stands, off its place in the formation (GroupAiFormation.Holds).
    internal static bool StandsInGrid(Guid unit) => stands.Contains(unit);

    // Members gone beyond the grid from crowded enemies that have not struck there yet, and since when they have their enemy in reach.
    private static readonly Dictionary<Guid, float?> outings = new();

    // The first strike on the enemy beyond the grid, hit or not (GroupAiPartyHits).
    internal static void OnStrike(UnitEntity attacker, UnitEntity target)
    {
        NoteTankActs(attacker);
        if (outings.Count > 0 && attacker != null && GoesFor(attacker, target.Cast<IEntity>())) outings.Remove(CoreGame.GuidOf(attacker));
    }

    private static bool OutingGoesOn(UnitEntity unit, Guid guid, GroupAiGridTargetRules.Foe own, int range, float now)
    {
        if (!outings.TryGetValue(guid, out var reached)) return false;
        reached = own != null && own.Distance <= range ? reached ?? now : null;
        outings[guid] = reached;
        if (own != null && GroupAiGridTargetRules.OutingGoesOn(GroupAiMoveWatch.Holds(unit), now - reached)) return true;
        outings.Remove(guid);
        return false;
    }

    // The middle of the grid an enemy of this fight has stood in; another middle is a new grid.
    private static (int X, int Y)? filled;
    // When a member was last called back from beyond the grid by an enemy within.
    private static readonly Dictionary<Guid, float> calledBack = new();

    private static bool LeavesAtOnce(UnitEntity unit, Guid guid, bool strikes, float now)
        => GroupAiGridTargetRules.LeavesAtOnce(filled == GroupAiFormation.Center, strikes, SkillUnderWay.RunsThrough(unit, out _) != null,
            now, calledBack.TryGetValue(guid, out var back) ? back : null);

    // The enemy a member gave up last because it left the grid, and whether the log names it already.
    private static readonly Dictionary<Guid, (string Foe, float At, bool Noted)> leftGrid = new();

    private static string LeftOf(Guid guid, float now)
        => leftGrid.TryGetValue(guid, out var left) && GroupAiGridTargetRules.StillLeft(now, left.At) ? left.Foe : null;

    private static void NoteHeld(Guid guid, GroupAiGridTargetRules.Foe held, string goal, float now)
    {
        if (held == null || !leftGrid.TryGetValue(guid, out var left) || left.Noted) return;
        leftGrid[guid] = (left.Foe, left.At, true);
        GroupAiPolicy.Log(GroupAiGridTargetRules.LeftLine(guid.ToString("D"), held.Guid, goal, now - left.At, Tick()));
    }

    private static void ForgetGrid(Guid guid)
    {
        outings.Remove(guid);
        inGrid.Remove(guid);
        stands.Remove(guid);
        sentCells.Remove(guid);
    }

    private static void ForgetGrids()
    {
        filled = null;
        calledBack.Clear();
        leftGrid.Clear();
        endedWalks.Clear();
        outings.Clear();
        inGrid.Clear();
        stands.Clear();
        skipped.Clear();
        sentCells.Clear();
    }

    private static string BasicOf(UnitEntity unit) => CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill();

    internal static bool StrikesFromAfar(UnitEntity unit) => GroupAiRoles.Sheet(BasicOf(unit))?.HitType == AttackType.Ranged;

    private static int BasicReach(UnitEntity unit) => Math.Max(1, GroupAiChase.SkillRange(unit, BasicOf(unit)));

    // One look at the enemies in the grid. True: it is out for one of them, or waits where it stands. False: it keeps its place. Null: none
    // is in the grid and it may go beyond. atOnce: without the longer wait, the last enemy in the grid is gone.
    private static bool? RoamsInGrid(UnitEntity unit, Guid guid, int range, float now, out bool atOnce)
    {
        atOnce = false;
        stands.Remove(guid);
        var known = roamFoe.TryGetValue(guid, out var before);
        var all = Fighting(unit, guid, range, out var units);
        var foes = all.FindAll(foe => foe.InGrid);
        if (foes.Exists(foe => !foe.IsStone)) filled = GroupAiFormation.Center;
        var strikes = GroupAiFormation.FoeInReach(unit, range) || (known && foes.Exists(foe => foe.IsStone && foe.Struck && foe.Guid == before.ToString("D")));
        if (strikes) idleSince.Remove(guid);
        else if (!idleSince.ContainsKey(guid)) idleSince[guid] = now;
        var idle = idleSince.TryGetValue(guid, out var since) ? now - since : 0f;
        if (OutingGoesOn(unit, guid, known ? all.Find(foe => foe.Guid == before.ToString("D")) : null, range, now)) return null;
        var begun = known ? before.ToString("D") : Struck(unit, foes);
        var finishes = StrikeTarget.FinishesOn(guid.ToString("D"), begun);
        // Begun strikes on an enemy beyond the grid are finished too, then it turns to those within.
        if (known && finishes && units.ContainsKey(begun) && !foes.Exists(foe => foe.Guid == begun)) return inGrid.Contains(guid) ? Waits(guid, known) : null;
        if (foes.Count == 0)
        {
            atOnce = LeavesAtOnce(unit, guid, strikes, now);
            return LeavesGridEmpty(guid, known, strikes || (!atOnce && units.Count > 0 && !GroupAiRoleRules.RoamDue(true, now, since)));
        }
        var ownLeft = known && inGrid.Contains(guid) && !foes.Exists(foe => foe.Guid == begun);
        if (!strikes && (!known || ownLeft) && !GroupAiGridTargetRules.SwitchDue(now, since)) return Waits(guid, known);
        var (pick, why, held) = GroupAiGridTargetRules.Choose(foes, begun, LeftOf(guid, now), finishes, GroupAiSettings.AddsFirst);
        if (pick != null) NoteHeld(guid, held, pick.Guid, now);
        var crowded = pick == null;
        if (crowded)
            (pick, why) = GroupAiGridTargetRules.Choose(foes.FindAll(foe => !foe.IsStone && GroupAiCrowd.Crowded(unit, units[foe.Guid], range)), begun, finishes, GroupAiSettings.AddsFirst, anyWay: true);
        // Those it cannot get to do not keep it in the grid. Once a way opens they count again.
        var due = GroupAiRoleRules.RoamDue(true, now, since);
        var beyond = known && !inGrid.Contains(guid);
        if (pick == null)
        {
            var leaves = LeavesGridEmpty(guid, known, strikes || !due);
            if (leaves == null && !strikes && due && !beyond) outings[guid] = null;
            return leaves;
        }
        if (crowded && (beyond || (!strikes && due)))
        {
            var free = all.Exists(foe => !foe.InGrid && Reaches(unit, units[foe.Guid], range));
            // One without a free cell does not call it back from beyond the grid while it gets to somebody there.
            if (beyond && free) return null;
            if (GroupAiGridTargetRules.LeavesCrowded(strikes, due, free))
            {
                ForgetGrid(guid);
                roamFoe.Remove(guid);
                outings[guid] = null;
                return null;
            }
        }
        noWay.Remove(guid);
        var chosen = units[pick.Guid];
        var chosenGuid = Guid.Parse(pick.Guid);
        if (!known || before != chosenGuid)
        {
            crowdedLogged.Remove(guid);
            if (ownLeft && all.Exists(foe => foe.Guid == begun)) leftGrid[guid] = (begun, now, false);
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "roam", pick.Guid, pick.OnNonTank, idle, Tick(), crowded, why ?? GroupAiGridTargetRules.Reason(pick, GroupAiSettings.AddsFirst), true));
        }
        roamFoe[guid] = chosenGuid;
        NoteRock(guid, pick);
        if (beyond) calledBack[guid] = now;
        inGrid.Add(guid);
        // While it strikes somebody the game walks it to the next one, after the skill that is running.
        if (!strikes) StepInGrid(unit, guid, chosen, range, now);
        else EndWalkUnderWay(unit);
        return true;
    }

    // Nobody is left in the grid that it gets to: it stays where it stands while it strikes somebody or until the longer wait is over (stays),
    // then it may go beyond.
    private static bool? LeavesGridEmpty(Guid guid, bool known, bool stays)
    {
        if (!known || !inGrid.Contains(guid)) return null;
        if (stays) return Waits(guid, known);
        ForgetGrid(guid);
        roamFoe.Remove(guid);
        return null;
    }

    // One look of a member that strikes from afar. True: it stands where it is, off its place too, or goes to another cell of the grid. False:
    // it reaches nobody, it keeps or takes its place.
    private static bool ShootsInGrid(UnitEntity unit, Guid guid, float now)
    {
        stands.Remove(guid);
        if (CoreGame.InMap is not { } inMap) return false;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var inside = GroupAiGuardRules.InGrid((from.x, from.y), GroupAiFormation.Center, 0);
        var foes = Fighting(unit, guid, BasicReach(unit), out _);
        var targets = foes.FindAll(foe => foe.InGrid);
        var near = foes.FindAll(foe => foe.Struck);
        var struck = near.FindAll(foe => foe.InGrid);
        var known = roamFoe.ContainsKey(guid) || sentCells.ContainsKey(guid);
        // An enemy beyond the grid it strikes ends the wait only while none is within.
        if (inside && (struck.Count > 0 || (targets.Count == 0 && near.Count > 0)))
        {
            idleSince.Remove(guid);
            sentCells.Remove(guid);
        }
        else if (!idleSince.ContainsKey(guid)) idleSince[guid] = now;
        // The wait counts from the end of the step.
        else if (sentCells.ContainsKey(guid) && GroupAiMoveWatch.Holds(unit)) idleSince[guid] = now;
        var since = idleSince.TryGetValue(guid, out var idle) ? idle : now;
        var step = GroupAiGridTargetRules.ShotStep(inside, struck.Count > 0, near.Count > 0, targets.Count > 0, foes.Count > 0, GroupAiGridTargetRules.SwitchDue(now, since), known);
        if (step == GroupAiGridTargetRules.Shot.Waits || (step == GroupAiGridTargetRules.Shot.Steps
            && StepsToShoot(unit, guid, inMap, (from.x, from.y), targets.Count > 0 ? targets : foes, foes, now - since, targets.Count > 0)))
        {
            noWay.Remove(guid);
            stands.Add(guid);
            return true;
        }
        if (step != GroupAiGridTargetRules.Shot.Leaves && near.Count > 0) return Shoots(unit, guid, struck.Count > 0 ? struck : near, struck.Count > 0);
        // No cell to strike from: home, and not off again before the next wait is over.
        if (known)
        {
            idleSince[guid] = now;
            noWay.Add(guid);
        }
        roamFoe.Remove(guid);
        ForgetGrid(guid);
        return false;
    }

    private static bool Shoots(UnitEntity unit, Guid guid, List<GroupAiGridTargetRules.Foe> foes, bool grid)
    {
        var known = roamFoe.TryGetValue(guid, out var before);
        var (pick, why) = GroupAiGridTargetRules.Choose(foes, known ? before.ToString("D") : Struck(unit, foes), false, GroupAiSettings.AddsFirst);
        var chosen = Guid.Parse(pick.Guid);
        if (!known || before != chosen)
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "roam", pick.Guid, pick.OnNonTank, 0f, Tick(), false,
                grid ? why ?? GroupAiGridTargetRules.Reason(pick, GroupAiSettings.AddsFirst) : GroupAiGridTargetRules.Outside, grid));
        roamFoe[guid] = chosen;
        NoteRock(guid, pick);
        noWay.Remove(guid);
        stands.Add(guid);
        return true;
    }

    // Sends it to the cell of the grid it strikes one of the targets from. False without such a cell. One it did not get to from here is left out,
    // until no other is left.
    private static bool StepsToShoot(UnitEntity unit, Guid guid, IInMapDataSupplier inMap, (int X, int Y) from, List<GroupAiGridTargetRules.Foe> targets,
        List<GroupAiGridTargetRules.Foe> all, float idle, bool within)
    {
        if (GroupAiMoveWatch.Holds(unit)) return true;
        if (!GroupAiOrderReach.CanWalk(unit)) return false;
        if (!sentCells.TryGetValue(guid, out var sent) || sent.From != from) sentCells[guid] = sent = (from, new HashSet<(int X, int Y)>());
        var safe = SafeFrom(inMap, new Vector2Int(from.X, from.Y));
        var cell = GroupAiGridTargetRules.ShotCell(from, GroupAiFormation.PlaceOf(guid) ?? GroupAiFormation.Center, GroupAiFormation.Center, BasicReach(unit),
            targets.ConvertAll(foe => foe.At), all.ConvertAll(foe => foe.At), (x, y) => !sent.Cells.Contains((x, y)) && safe(x, y));
        if (cell is not { } to)
        {
            sentCells.Remove(guid);
            return false;
        }
        // The way opens again in a moment: it neither goes home nor beyond the grid for that.
        if (GroupAiZones.MustWait(unit, new Vector2Int(to.X, to.Y)) || GroupAiAreaWait.Holds(unit, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.Roam)) return true;
        if (!GroupAiZones.OrderMove(unit, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.Roam)) return false;
        sent.Cells.Add(to);
        idleSince[guid] = GameClock.Now;
        GroupAiPolicy.Log(GroupAiGridTargetRules.CellLine(guid.ToString("D"), to, idle, within, Tick()));
        if (within) AimsFrom(unit, guid, to, targets);
        return true;
    }

    // The enemy it steps for is its own from now on. It may begin its first shot right after the step, before the next look.
    private static void AimsFrom(UnitEntity unit, Guid guid, (int X, int Y) cell, List<GroupAiGridTargetRules.Foe> targets)
    {
        var known = roamFoe.TryGetValue(guid, out var before);
        var (pick, why) = GroupAiGridTargetRules.ChooseFrom(cell, BasicReach(unit), targets, known ? before.ToString("D") : null, GroupAiSettings.AddsFirst);
        if (pick == null || (known && pick.Guid == before.ToString("D"))) return;
        GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "roam", pick.Guid, pick.OnNonTank, 0f, Tick(), false, why, true));
        roamFoe[guid] = Guid.Parse(pick.Guid);
        NoteRock(guid, pick);
    }

    // A member held where it stands turns only to an enemy this skill reaches from there.
    private static bool OutOfSkill(UnitEntity owner, Guid foe, ActiveSkill_Base skill)
    {
        return UnitOf(foe.ToString("D")) is not { } unit || OutOfSkill(owner, unit.Cast<IEntity>(), skill);
    }

    private static bool OutOfSkill(UnitEntity owner, IEntity target, ActiveSkill_Base skill)
    {
        if (skill == null || CoreGame.InMap is not { } inMap) return true;
        var from = inMap.GetLogicalPosition(owner.Guid);
        return GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, target)) > Math.Max(1, GroupAiChase.SkillRange(owner, skill.Key));
    }

    private static void NoteRock(Guid member, GroupAiGridTargetRules.Foe foe)
    {
        var guid = member.ToString("D");
        if (foe.IsStone) GroupAiRocks.Note(guid, foe.Guid, GroupAiRockRules.Grid, foe.Distance);
        else GroupAiRocks.Drop(guid);
    }

    private static bool Waits(Guid guid, bool known)
    {
        if (known) stands.Add(guid);
        return known;
    }

    // The enemy it already strikes from its place.
    private static string Struck(UnitEntity unit, List<GroupAiGridTargetRules.Foe> foes)
    {
        var target = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString();
        return foes.Find(foe => foe.Struck && foe.Guid == target)?.Guid;
    }

    // The enemies of the fight, in the grid or not (GroupAiGridTargetRules.Counts). One that is asleep is none of them
    // while an enemy that is awake counts for the group (GroupAiSleepers), and never beyond the grid for a member that strikes the next cell.
    private static List<GroupAiGridTargetRules.Foe> Fighting(UnitEntity self, Guid member, int range, out Dictionary<string, IEntity> units)
    {
        units = new Dictionary<string, IEntity>(StringComparer.Ordinal);
        var foes = new List<GroupAiGridTargetRules.Foe>();
        if (CoreGame.InMap is not { } inMap) return foes;
        var from = inMap.GetLogicalPosition(self.Guid);
        var basic = BasicReach(self);
        var fromAfar = StrikesFromAfar(self);
        var finishes = fromAfar ? 1 : basic;
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy) continue;
            var info = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>());
            var state = info?.GetCombatState();
            var own = roamFoe.TryGetValue(member, out var kept) && CoreGame.GuidOf(unit) == kept;
            var guid = unit.Guid.ToString();
            var at = GroupAiFormation.NearestCell(inMap, from, unit.Cast<IEntity>());
            var inside = GroupAiGuardRules.InGrid((at.x, at.y), GroupAiFormation.Center, 0);
            var counts = GroupAiGridTargetRules.Counts(state == CombatState.InCombat, state == CombatState.Awaring, own, inside);
            var sleeps = !counts && GroupAiSleepersRules.GoesFor(inside, fromAfar) && GroupAiSleepers.IsTarget(unit);
            if (!sleeps && !counts)
            {
                if (inside) Skips(member, guid, state == CombatState.Unawared ? GroupAiGridTargetRules.Asleep : GroupAiGridTargetRules.State);
                continue;
            }
            units[guid] = unit.Cast<IEntity>();
            var distance = GroupAiSituation.Distance(from, at);
            var target = info.GetCombatTarget()?.TryCast<UnitEntity>();
            foes.Add(new GroupAiGridTargetRules.Foe
            {
                Guid = guid,
                At = (at.x, at.y),
                InGrid = inside,
                Sleeps = sleeps,
                Distance = distance,
                Struck = distance <= basic,
                Finishable = distance <= finishes,
                FinishKept = GroupAiGridTargetRules.KeepsFinishing(fromAfar, distance),
                Share = GroupAiSituation.ShareOf(unit),
                Boss = !CoreUnitRules.IsCoreUnit(unit.Key) && GroupAiSituation.HasAffecter(unit, CoreUnitRules.BossTrait),
                Heals = GroupAiFocus.RoleOf(unit) == GroupAiRules.EnemyHeal,
                OnNonTank = target != null && target.Faction == FactionType.Player && GroupAiRoles.ChosenOf(target.Guid.ToString()) != TacticalRole.Tank,
                Way = () =>
                {
                    if (distance <= range || (CellNextTo(self, inMap, from, at, range) != null && GroupAiOrderReach.CanGetTo(self, unit.Cast<IEntity>(), range))) return true;
                    if (inside && !GroupAiCrowd.Crowded(self, unit, range)) Skips(member, guid, GroupAiGridTargetRules.NoWay);
                    return false;
                },
            });
        }
        // The rocks in the grid, with an enemy of the fight anywhere that is awake.
        var begun = roamFoe.TryGetValue(member, out var goal) ? goal.ToString("D") : null;
        if (foes.Exists(foe => !foe.Sleeps))
            foreach (var rock in GroupAiRocks.For(self, begun, basic, null, at => GroupAiGuardRules.InGrid((at.x, at.y), GroupAiFormation.Center, 0),
                         (entity, at, distance) => distance <= basic || (CellNextTo(self, inMap, from, at, basic) != null && GroupAiOrderReach.CanGetTo(self, entity, basic))))
            {
                units[rock.Guid] = rock.Entity;
                foes.Add(GroupAiGridTargetRules.Stone(rock.Guid, (rock.At.x, rock.At.y), rock.Distance, basic));
            }
        return foes;
    }

    // The free cell of the grid it strikes the enemy from, in no enemy area. One the game just gave up the way to is left out: the next one
    // is tried, and without any the enemy is one it does not get to for now.
    private static (int X, int Y)? CellNextTo(UnitEntity unit, IInMapDataSupplier inMap, Vector2Int from, Vector2Int foe, int range)
        => GroupAiGuardRules.StrikeCell((from.x, from.y), (foe.x, foe.y), GroupAiFormation.Center, range, OpenFrom(unit, inMap, from));

    private static Func<int, int, bool> OpenFrom(UnitEntity unit, IInMapDataSupplier inMap, Vector2Int from)
    {
        var guid = unit.Guid.ToString();
        var safe = SafeFrom(inMap, from);
        return (x, y) => !GroupAiMoveWatch.Refuses(guid, from, x, y) && safe(x, y);
    }

    private static Func<int, int, bool> SafeFrom(IInMapDataSupplier inMap, Vector2Int from)
    {
        var free = FreeFrom(inMap, from);
        return (x, y) => !GroupAiZones.InEnemyAreaCell(x, y) && free(x, y);
    }

    // To a crowded enemy it goes as near as it gets within the grid.
    private static void StepInGrid(UnitEntity unit, Guid guid, IEntity foe, int range, float now)
    {
        if (CoreGame.InMap is not { } inMap || GroupAiMoveWatch.Holds(unit) || !GroupAiOrderReach.CanWalk(unit)
            || (roamOrderAt.TryGetValue(guid, out var sent) && now >= sent && now - sent < GroupAiFormationRules.LookSeconds)) return;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var at = GroupAiFormation.NearestCell(inMap, from, foe);
        if (GroupAiSituation.Distance(from, at) <= range) return;
        var open = OpenFrom(unit, inMap, from);
        var cell = CellNextTo(unit, inMap, from, at, range)
            ?? GroupAiRoleRules.ApproachCell((from.x, from.y), (at.x, at.y), range, (x, y) => GroupAiGuardRules.InGrid((x, y), GroupAiFormation.Center, 0) && open(x, y));
        if (cell is { } to && GroupAiZones.OrderMove(unit, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.Roam)) roamOrderAt[guid] = now;
    }

    // Whether the member goes for this enemy by its role: no limit from the group's middle then (GroupAiChase).
    internal static bool GoesFor(UnitEntity unit, IEntity target)
        => unit != null && target != null && roamFoe.TryGetValue(CoreGame.GuidOf(unit), out var foe) && target.Guid.ToString() == foe.ToString("D");

    // The enemy in the grid a member that strikes from the next cell goes for, null for none (GroupAiRules.TakesGridFoe).
    internal static GroupAiSituation.Figure GridFoe(GroupAiSituation s, int range)
    {
        var guid = CoreGame.GuidOf(s.Owner);
        if (!inGrid.Contains(guid) || !roamFoe.TryGetValue(guid, out var own) || s.Enemies.Find(enemy => enemy.Guid == own.ToString("D")) is not { } foe) return null;
        return GroupAiRules.TakesGridFoe(GroupAiRoles.PlayerOf(s.Guid) == TacticalRole.Damage, true, GroupAiFormation.Keeps(s.Owner), GroupAiSeedStay.Staying(s.Owner),
            GroupAiChase.Blocks(s.Guid, foe.Guid, foe.Reach, range)) ? foe : null;
    }

    // Whether the game's own walk to its enemy at the edge may end beyond the grid. It is sent to a cell of the grid instead.
    private static bool DamageAtEdge(UnitEntity owner, IEntity target, int range, out IEntity foe)
    {
        foe = null;
        var guid = CoreGame.GuidOf(owner);
        if (!inGrid.Contains(guid) || !GroupAiFormation.Keeps(owner) || GroupAiRoles.PlayerOf(owner.Guid.ToString()) != TacticalRole.Damage
            || !roamFoe.TryGetValue(guid, out var own) || CoreGame.InMap is not { } inMap) return false;
        foe = target ?? UnitOf(own.ToString("D"))?.Cast<IEntity>() ?? GroupAiRocks.Find(own.ToString("D"));
        if (foe == null || foe.Faction != FactionType.Enemy || GroupAiChase.Ordered(owner, foe)) return false;
        var from = inMap.GetLogicalPosition(owner.Guid);
        var at = GroupAiFormation.NearestCell(inMap, from, foe);
        return GroupAiSituation.Distance(from, at) > range && GroupAiGuardRules.WalkMayLeave((at.x, at.y), GroupAiFormation.Center);
    }

    private static bool DamageLeavesGrid(UnitEntity owner, ActCombatBehaviourTask task)
    {
        var range = Math.Max(1, GroupAiChase.SkillRange(owner, task.Skill.Key));
        if (GroupAiFormation.StepTarget(owner, task) is not { } target || !DamageAtEdge(owner, target, range, out var foe)) return false;
        if (GoesFor(owner, target)) StepInGrid(owner, CoreGame.GuidOf(owner), foe, range, GameClock.Now);
        return true;
    }
}
