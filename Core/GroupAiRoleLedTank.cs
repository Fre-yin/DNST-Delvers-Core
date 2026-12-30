using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiRoleMoves, the leading main tank and the grid after a walk order of the player (GroupAiLedTankRules).
internal static partial class GroupAiRoleMoves
{
    private static float ledBackAt = float.NegativeInfinity;
    private static string ledKeptFrom;
    // When an attack order of the player on the leader was last seen to stand.
    private static float ledOrderedAt = float.NegativeInfinity;

    private static void ForgetLedTank()
    {
        ledBackAt = float.NegativeInfinity;
        ledKeptFrom = null;
        ledOrderedAt = float.NegativeInfinity;
    }

    private static bool LedTankKeeps(UnitEntity unit, Guid guid)
        => GroupAiFormation.Fights && GroupAiLedTankRules.Applies(guid == GroupAiFormation.Leader && GroupAiMainTank.Current == unit.Guid.ToString(),
            TacticalFormation.IsOn(guid), GroupAiChase.OrderedTarget(unit) != null, TacticalFormationMove.WaypointsLeft(guid) > 0, GroupAiGate.WaitsForOrder(unit),
            GroupAiSeedStay.Staying(unit) || GroupAiSeedStay.Waiting(unit), Out(guid));

    // The game's walk toward an enemy it could strike from no cell of the grid (GroupAiFormation.CancelsMove).
    internal static bool LedTankStays(UnitEntity owner, ActCombatBehaviourTask task)
    {
        if (owner == null || task?.Skill == null || CoreGame.InMap is not { } inMap) return false;
        var guid = CoreGame.GuidOf(owner);
        if (guid != GroupAiFormation.Leader || !LedTankKeeps(owner, guid)) return false;
        if (GroupAiFormation.StepTarget(owner, task)?.TryCast<UnitEntity>() is not { } foe || foe.Faction == owner.Faction) return false;
        var from = inMap.GetLogicalPosition(owner.Guid);
        var at = GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>());
        if (!GroupAiLedTankRules.EndsWalk((from.x, from.y), (at.x, at.y), GroupAiFormation.Center, Math.Max(1, GroupAiChase.SkillRange(owner, task.Skill.Key)))) return false;
        var id = foe.Guid.ToString();
        if (ledKeptFrom != id) GroupAiPolicy.Log(GroupAiRoleRules.TankLine(owner.Guid.ToString(), GroupAiLedTankRules.Kept, null, id, (from.x, from.y), Tick()));
        ledKeptFrom = id;
        return true;
    }

    // One look of the formation in a fight. playerLeads: the leader walks by an order of the player.
    internal static void LookAtLedTank(UnitEntity leader, Guid guid, bool playerLeads, float now)
    {
        if (leader == null || CoreGame.InMap is not { } inMap) return;
        // An order that ended before the fight's first look is seen by the hand it left.
        if (GroupAiChase.OrderedTarget(leader) != null || (float.IsNegativeInfinity(ledOrderedAt) && GroupAiFormation.PlacedByHand(guid))) ledOrderedAt = now;
        if (!GroupAiLedTankRules.OrderOver(ledOrderedAt, now) || !LedTankKeeps(leader, guid)) return;
        GroupAiFormation.OrderOver(guid);
        var free = GroupAiFormation.Keeps(leader) && !playerLeads;
        var from = inMap.GetLogicalPosition(leader.Guid);
        var center = GroupAiFormation.Center;
        if (GroupAiGuardRules.InGrid((from.x, from.y), center, 0) || (now >= ledBackAt && now - ledBackAt < GroupAiFormationRules.ReorderSeconds)) return;
        var begun = SkillUnderWay.Of(leader, out _, out _) != null || GroupAiRocks.Goal(leader) != null;
        var walks = GroupAiMoveWatch.Holds(leader) || GroupAiFormation.CurrentMoveTarget(leader) != null;
        if (!GroupAiLedTankRules.GoesBack(false, !free, begun, walks, GroupAiOrderReach.CanWalk(leader))) return;
        var walkable = FreeFrom(inMap, from);
        var taken = new HashSet<(int X, int Y)>();
        foreach (var unit in TacticalFormation.MapMembers())
            if (CoreGame.GuidOf(unit) is var member && member != guid && GroupAiFormation.PlaceOf(member) is { } place) taken.Add(place);
        if (GroupAiGuardRules.EdgeCell((from.x, from.y), (from.x, from.y), center, (x, y) => !taken.Contains((x, y)) && walkable(x, y)) is not { } to
            || !GroupAiZones.OrderMove(leader, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.GatherEdge)) return;
        ledBackAt = now;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(leader.Guid.ToString(), GroupAiLedTankRules.Back, null, null, to, Tick()));
    }
}
