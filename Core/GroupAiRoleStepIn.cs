using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using UseSkill = global::Refactor.Task.UseSkill;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using UseSkill = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiRoleMoves, a tank with no taunt ready at the attacker it stepped in to: it stays there and strikes it as long as that enemy attacks
// somebody of the group, the tank included (GroupAiGuardRules.StaysAt), and never follows it beyond the edge of the grid. For one that
// attacks from beyond the grid it waits at the edge as long (GroupAiGuardRules.WaitsAtEdge); another one within the grid comes first.
internal static partial class GroupAiRoleMoves
{
    // Whether the tank stays at the attacker it stepped in to (GroupAiStance: a healer in the role tank keeps no distance meanwhile).
    internal static bool StaysAtFoe(Guid tank) => gathers.TryGetValue(tank, out var g) && Stays(g);

    // Whether the tank is out at an attacker or on its way to it, not on the way back.
    internal static bool GoesToFoe(Guid tank) => gathers.TryGetValue(tank, out var g) && g.Foe != null && !g.Back;

    private static bool Stays(Gather g) => g != null && g.Foe != null && g.Stays && !g.Back;

    // The enemy it stays at, null for none.
    private static GroupAiSituation.Figure StayedAt(GroupAiSituation s)
        => gathers.TryGetValue(CoreGame.GuidOf(s.Owner), out var g) && Stays(g) ? s.Enemies.Find(enemy => enemy.Guid == g.Foe) : null;

    private static void StepsTo(Gather g, GroupAiSituation s, GroupAiSituation.Figure foe)
    {
        if (g.Foe != foe.Guid) g.StayLogged = false;
        g.Foe = foe.Guid;
        g.Stays = GroupAiGuardRules.InGrid((foe.Position.x, foe.Position.y), CenterFor(CoreGame.GuidOf(s.Owner), (s.Self.Position.x, s.Self.Position.y)), 1);
        g.Edge = !g.Stays;
    }

    // Next to the attacker already when an order of the player ends, within the grid: it stays there as if it had stepped in.
    private static bool StandsBeside(GroupAiSituation s, GroupAiSituation.Figure foe, int tauntReach)
    {
        var self = (s.Self.Position.x, s.Self.Position.y);
        return GroupAiGuardRules.StandsBeside(GroupAiStance.DecidesFirst(s.Guid), tauntReach, foe.Reach, self, CenterFor(CoreGame.GuidOf(s.Owner), self));
    }

    // At the edge already, with no cell nearer to an attacker beyond the grid: it waits for that one.
    private static bool WaitsFor(GroupAiSituation s, Gather g, GroupAiSituation.Figure foe)
    {
        StepsTo(g, s, foe);
        if (g.Edge) g.Back = false;
        return g.Edge;
    }

    // Whether the tank waits at the edge of the grid for an attacker beyond it: held there as on its place (GroupAiFormation.Holds).
    internal static bool WaitsAtEdge(UnitEntity tank)
        => tank != null && gathers.TryGetValue(CoreGame.GuidOf(tank), out var g) && g.Foe != null && g.Edge && !g.Back && !g.TauntServes
            && GroupAiFormation.Active && !GroupAiChase.HasOrder(CoreGame.GuidOf(tank));

    private static bool KeepsToGrid(UnitEntity tank, Guid guid)
        => GroupAiFormation.Active && !GroupAiChase.HasOrder(guid) && GroupAiRoles.PlayerOf(tank.Guid.ToString()) == TacticalRole.Tank;

    // A cell a member can take from where it stands, never one behind a wall.
    private static Func<int, int, bool> FreeFrom(IInMapDataSupplier inMap, Vector2Int from)
    {
        var walkable = GroupAiFormation.Walkable(new HashSet<(int, int)>(), inMap);
        var known = inMap.IsSameRegion(from, from);
        return (x, y) => (!known || inMap.IsSameRegion(from, new Vector2Int(x, y))) && walkable(x, y);
    }

    // To an enemy at the edge the tank is sent to a cell of the grid instead of the game's walk; without a free one it stands.
    private static void StepAlongEdge(UnitEntity tank, Gather g, IInMapDataSupplier inMap, Vector2Int from, Vector2Int foe, (int X, int Y) center, int range)
    {
        var now = GameClock.Now;
        if (GroupAiMoveWatch.Holds(tank) || !GroupAiOrderReach.CanWalk(tank)
            || (now >= g.SteppedAt && now - g.SteppedAt < GroupAiFormationRules.LookSeconds)) return;
        g.SteppedAt = now;
        var free = FreeFrom(inMap, from);
        var guid = tank.Guid.ToString();
        if ((GroupAiGuardRules.StrikeCell((from.x, from.y), (foe.x, foe.y), center, range, (x, y) => !GroupAiZones.InOwnZone(guid, x, y) && free(x, y))
                ?? GroupAiGuardRules.StrikeCell((from.x, from.y), (foe.x, foe.y), center, range, free)) is not { } to
            || !GroupAiZones.OrderMove(tank, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.GatherEdge,
                intoZone: GroupAiGuardRules.MayEnterArea(guid, TargetOf(UnitOf(g.Foe)), GroupAiZones.InOwnZone(guid, to.X, to.Y), serves: true))) return;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(tank.Guid.ToString(), "edge-step", null, g.Foe, to, Tick()));
    }

    // A tank that got beyond the grid while it was after its enemy goes back to the edge, also while the fight there still keeps it out.
    private static void ReturnToEdge(UnitEntity tank, Gather g, float now)
    {
        var guid = CoreGame.GuidOf(tank);
        if (g.Foe == null || CoreGame.InMap is not { } inMap || !KeepsToGrid(tank, guid) || GroupAiMoveWatch.Holds(tank) || !GroupAiOrderReach.CanWalk(tank)
            || (now >= g.ReturnedAt && now - g.ReturnedAt < GroupAiFormationRules.ReorderSeconds)) return;
        var from = inMap.GetLogicalPosition(tank.Guid);
        var foe = UnitOf(g.Foe) is { } unit ? inMap.GetLogicalPosition(unit.Guid) : from;
        var cell = GroupAiGuardRules.EdgeCell((from.x, from.y), (foe.x, foe.y), CenterFor(guid, (from.x, from.y)), FreeFrom(inMap, from));
        if (cell is not { } to || !GroupAiZones.OrderMove(tank, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.GatherEdge)) return;
        g.ReturnedAt = now;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(tank.Guid.ToString(), "edge-back", null, g.Foe, to, Tick()));
    }

    // A blow or a taunt of a tank out on its way: it goes back only once it has been quiet itself, too.
    private static void NoteTankActs(UnitEntity tank)
    {
        if (gathers.Count > 0 && tank != null && gathers.TryGetValue(CoreGame.GuidOf(tank), out var g)) g.Acted = GameClock.Now;
    }

    internal static void OnSkillStart(UseSkill use)
    {
        if (gathers.Count == 0 || use?.EntityBrain?.Value is not { } brain || !brain.HasActiveExecution()) return;
        if (GroupAiRoleRules.IsTaunt(use._context?.Publisher?.TryCast<ActiveSkill_Base>()?.Key)) NoteTankActs(brain.Owner?.TryCast<UnitEntity>());
    }

    // One look at the attacker it stepped in to: the quiet that ends the gather begins only once it no longer stays.
    private static void LookAtFoe(UnitEntity tank, Gather g, List<UnitEntity> party, bool fight, float now, float lastHit)
    {
        if (g.Foe == null) return;
        var foe = UnitOf(g.Foe);
        var (stays, edge) = fight && foe != null ? StandsFor(tank, foe, party, g) : (false, false);
        g.Stays = stays;
        g.Edge = edge;
        if (!g.Stays && !g.Edge) return;
        if (!g.StayLogged && GroupAiRoleRules.GatherEnds(true, now, g.Since, lastHit))
        {
            g.StayLogged = true;
            GroupAiPolicy.Log(GroupAiRoleRules.TankLine(tank.Guid.ToString(), "stay", null, g.Foe, null, Tick()));
        }
        g.Stood = now;
    }

    private static (bool Stays, bool Edge) StandsFor(UnitEntity tank, UnitEntity foe, List<UnitEntity> party, Gather g)
    {
        var inMap = CoreGame.InMap;
        if (inMap == null) return (false, false);
        var from = inMap.GetLogicalPosition(tank.Guid);
        var at = GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>());
        var inGrid = GroupAiGuardRules.InGrid((at.x, at.y), CenterFor(CoreGame.GuidOf(tank), (from.x, from.y)), 1);
        var alive = !foe.IsDead && !GroupAiBandits.IsDowned(foe);
        var attacks = AttacksGroup(foe, party);
        // With a taunt ready units in the way are no barrier, as where it set out (HasWay).
        var reached = GroupAiSituation.Distance(from, at) <= 1 || GroupAiOrderReach.CanStepTo(tank, foe.Cast<IEntity>())
            || (g.Taunts && g.NoCell && GroupAiCrowd.Crowded(tank, foe, 1));
        return (GroupAiGuardRules.StaysAt(alive, attacks, inGrid, reached),
            GroupAiRoles.PlayerOf(tank.Guid.ToString()) == TacticalRole.Tank && GroupAiGuardRules.WaitsAtEdge(alive, attacks, inGrid, reached, g.TauntServes));
    }

    private static bool AttacksGroup(UnitEntity foe, List<UnitEntity> party)
    {
        var target = CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString();
        var guid = foe.Guid.ToString();
        return party.Exists(member => member.Guid.ToString() == target || GroupAiPartyHits.HitWithin(member.Guid.ToString(), guid));
    }

    // The target of its next skill: the attacker it stays at, for the basic attack and for every skill whose target is out of reach
    // (GroupAiGuardRules.TurnsToOwn). Null keeps the choice. An order of the player and a taunt on the tank come first.
    internal static IEntity AtItsFoe(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, IEntity target)
    {
        var owner = decide?._owner;
        var inMap = decide?._inMapData;
        if (owner == null || inMap == null || skill == null || target == null || target.Faction == owner.Faction || GroupAiPolicy.KeepsSeed(owner, skill)) return null;
        if (!gathers.TryGetValue(CoreGame.GuidOf(owner), out var g) || !Stays(g) || target.Guid.ToString() == g.Foe) return null;
        if (GroupAiSeedStay.Staying(owner) || GroupAiChase.HasOrder(CoreGame.GuidOf(owner))
            || CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetForceAttackTarget() != null) return null;
        var from = inMap.GetLogicalPosition(owner.Guid);
        var distance = GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, target));
        var basic = skill.Key == decide._skillReader?.GetBasicAttackSkill();
        if (!GroupAiGuardRules.TurnsToOwn(basic, distance <= Math.Max(1, GroupAiChase.SkillRange(owner, skill.Key)),
                GroupAiPolicy.LastRule(owner.Guid.ToString()) == GroupAiCounterTank.StrikeRule)) return null;
        return UnitOf(g.Foe)?.Cast<IEntity>();
    }

    // Whether the game's walk toward this target would lead a tank that stepped in out of the grid. To a target it can strike from the
    // grid it is sent itself. One that set out with a taunt ready has no enemy noted yet, for it too the walk ends at the grid.
    internal static bool LeavesGrid(UnitEntity owner, ActCombatBehaviourTask task)
    {
        if (owner == null || task?.Skill == null) return false;
        if (!gathers.TryGetValue(CoreGame.GuidOf(owner), out var g)) return DamageLeavesGrid(owner, task);
        var target = GroupAiFormation.StepTarget(owner, task);
        var inMap = CoreGame.InMap;
        if (target == null || inMap == null || target.Faction == owner.Faction || GroupAiChase.Ordered(owner, target)) return false;
        var guid = CoreGame.GuidOf(owner);
        var from = inMap.GetLogicalPosition(owner.Guid);
        var range = Math.Max(1, GroupAiChase.SkillRange(owner, task.Skill.Key));
        var at = GroupAiFormation.NearestCell(inMap, from, target);
        var center = CenterFor(guid, (from.x, from.y));
        if (GroupAiSituation.Distance(from, at) <= range) return false;
        if (g.Foe == null) return KeepsToGrid(owner, guid) && GroupAiLedTankRules.EndsWalk((from.x, from.y), (at.x, at.y), center, range);
        if (!GroupAiGuardRules.InGrid((at.x, at.y), center, range)) return true;
        if (g.Back || !KeepsToGrid(owner, guid) || !GroupAiGuardRules.WalkMayLeave((at.x, at.y), center)) return false;
        StepAlongEdge(owner, g, inMap, from, at, center, range);
        return true;
    }

    private static UnitEntity UnitOf(string guid)
    {
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && unit.Guid.ToString() == guid) return unit;
        return null;
    }
}
