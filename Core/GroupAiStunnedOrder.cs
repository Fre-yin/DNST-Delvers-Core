using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using DefaultCommand = global::Refactor.Control.DefaultCommand;
using IMoveTask = global::Refactor.Task.IMoveTask;
using MoveNearByTask = global::Refactor.Task.MoveNearByTask;
using MoveTask = global::Refactor.Task.MoveTask;
using TaskBase = global::Refactor.Task.Task_Base;
using TaskSystem = global::Refactor.Tick.TaskSystem;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using DefaultCommand = Il2CppRefactor.Control.DefaultCommand;
using IMoveTask = Il2CppRefactor.Task.IMoveTask;
using MoveNearByTask = Il2CppRefactor.Task.MoveNearByTask;
using MoveTask = Il2CppRefactor.Task.MoveTask;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using TaskSystem = Il2CppRefactor.Tick.TaskSystem;
#endif

namespace DungeonSettlersDelvers.Core;

// The player's latest order on a party member that is stunned or still in its own running skill, or its walk or its attack on an enemy out
// of reach when it is rooted before or on the way or stunned on the way, given again once that is over
// (GroupAiStunnedOrderRules). The skill runs to its end. It counts from the
// click on (GroupAiPlayerOrder.Take), so no older order leads the member meanwhile. Three ways in: the game's DirectOrder, which the
// game refuses for a stunned unit; the right click on an enemy, which gives a stunned unit no attack at all; and the choice of a target
// from the game's list, which it checks before. With the group AI on, or for a member under the formation; an order during the member's own
// skill only with the group AI.
internal static class GroupAiStunnedOrder
{
    private sealed class Held
    {
        internal UnitEntity Unit;
        // The map of the order: its cell or enemy is on no other one.
        internal IntPtr Map;
        internal TaskBase Task;
        internal IEntity Foe;
        internal bool ClickedFoe;
        // Set for an order during the member's own skill: who can tell when the skill lets go, and when the order came.
        internal TaskSystem Tasks;
        internal long Since;
        internal bool Walk;
        // The game has taken this walk, so no older order is left there.
        internal bool Taken;
        // The game lets go of it at once: the member is stunned, or rooted and to walk.
        internal bool Lost;
        // The game has begun the walk.
        internal bool Begun;
        // The last tick of a stun on the way, until the game has gone on with the walk.
        internal long? Stunned;
    }

    private static readonly Dictionary<string, Held> held = new(StringComparer.Ordinal);

    // The walks and attacks the player ordered that are under way.
    private static readonly Dictionary<string, Held> walks = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        held.Clear();
        walks.Clear();
    }

    // A player's task on its way to the game. False when it is only the walk of a click on an enemy, which is no order of its own.
    internal static bool NoteTask(TaskSystem tasks, UnitEntity unit, TaskBase task)
    {
        var guid = unit.Guid.ToString();
        if (!Applies(unit))
        {
            held.Remove(guid);
            walks.Remove(guid);
            return true;
        }
        var walk = task.TryCast<MoveTask>() != null || task.TryCast<MoveNearByTask>() != null;
        if (held.TryGetValue(guid, out var last) && GroupAiStunnedOrderRules.IsWalkOfClick(last.ClickedFoe, walk))
        {
            last.ClickedFoe = false;
            return false;
        }
        held.Remove(guid);
        walks.Remove(guid);
        var attack = task.TryCast<ActCombatBehaviourTask>();
        var stunned = GroupAiMoveWatch.IsStunned(unit);
        var foe = attack?.TargetEntity;
        var rooted = GroupAiStunnedOrderRules.KeepsRooted(!stunned && GroupAiMoveWatch.IsHeld(unit), walk, OutOfReach(unit, task));
        if (rooted || GroupAiStunnedOrderRules.Keeps(stunned || (GroupAiSettings.Enabled && Locked(tasks, unit, task)), attack != null, walk))
            Keep(new Held
            {
                Unit = unit, Map = GroupAiHandPlace.MapOf(unit), Task = task, Foe = foe, Tasks = stunned ? null : tasks, Since = Tick(), Walk = walk, Lost = stunned || rooted, Taken = rooted && !Locked(tasks, unit, task)
            });
        else if (walk || IsFoe(foe)) walks[guid] = new Held { Unit = unit, Map = GroupAiHandPlace.MapOf(unit), Task = task, Foe = foe, Since = Tick(), Walk = walk, Lost = true, Taken = true };
        return true;
    }

    // The game's own question whether a running skill of the unit holds this order back.
    private static bool Locked(TaskSystem tasks, UnitEntity unit, TaskBase task) => tasks?._orders?.CanPerformTask(unit.Cast<IEntity>(), task) == false;

    private static bool Applies(UnitEntity unit) => GroupAiSettings.Enabled || GroupAiFormation.Leads(CoreGame.GuidOf(unit));

    private static bool IsFoe(IEntity target) => target != null && (target.Faction == FactionType.Enemy || CoreFaction.IsBandit(target));

    private static bool IsGone(IEntity target)
        => target?.TryCast<UnitEntity>() is { IsDead: true } || target?.TryCast<BuildingEntity>() is { IsDead: true };

    // An attack on an enemy the member does not reach from where it stands. The game ends such a one at once while the member cannot walk
    // (SetSkillMoveTarget.ShouldCancelSkill), with the same range.
    private static bool OutOfReach(UnitEntity unit, TaskBase task)
    {
        if (task.TryCast<ActCombatBehaviourTask>() is not { Skill: { } skill, TargetEntity: { } foe } || !IsFoe(foe) || IsGone(foe)
            || !CoreGame.TryMapOfUnit(unit, out var map) || CoreGame.InMapOf(map) is not { } inMap) return false;
        var from = inMap.GetLogicalPosition(unit.Guid);
        return GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe)) > GroupAiChase.SkillRange(unit, skill.Key);
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;

    // The player's right click, before the game reads it: an enemy there is the new target of every selected member that is stunned.
    internal static void NoteClick(DefaultCommand command, Vector2Int cell)
    {
        if (!GroupAiSettings.Enabled && !GroupAiFormation.Active) return;
        var selected = command?._check?.SelectData?.GetAllSelected();
        UnitEntity foe = null;
        var looked = false;
        for (var i = 0; selected != null && i < selected.Count; i++)
        {
            var unit = selected[i]?.TryCast<UnitEntity>();
            if (unit == null || unit.Faction != FactionType.Player || !Applies(unit)) continue;
            if (held.TryGetValue(unit.Guid.ToString(), out var last)) last.ClickedFoe = false;
            if (!GroupAiMoveWatch.IsStunned(unit)) continue;
            if (!looked) foe = FoeAt(cell);
            looked = true;
            if (foe != null) TakeAttack(unit, foe, clicked: true);
        }
    }

    // The attack on a target chosen from the game's list.
    internal static void NoteTarget(UseSkillTargetRequested request)
    {
        if (request == null) return;
        var unit = Find(request.UserGuid);
        if (unit == null || unit.Faction != FactionType.Player || !Applies(unit) || !GroupAiMoveWatch.IsStunned(unit) || request.SkillKey != BasicOf(unit)) return;
        var foe = Find(request.TargetGuid);
        if (foe != null && !foe.IsDead && foe.Faction == FactionType.Enemy) TakeAttack(unit, foe, clicked: false);
    }

    internal static void OnGameTick()
    {
        FollowWalks();
        if (held.Count == 0) return;
        foreach (var guid in held.Keys.ToList())
        {
            var order = held[guid];
            var gone = order.Unit.IsDead || GroupAiFormation.Lying(order.Unit) || IsGone(order.Foe) || !Applies(order.Unit) || GroupAiHandPlace.MapOf(order.Unit) != order.Map;
            var canWalk = gone || GroupAiOrderReach.CanWalk(order.Unit);
            var far = !canWalk && OutOfReach(order.Unit, order.Task);
            var step = GroupAiStunnedOrderRules.Next(gone, !gone && GroupAiStunnedOrderRules.StillHeld(
                GroupAiMoveWatch.IsStunned(order.Unit) || Locked(order.Tasks, order.Unit, order.Task), order.Walk || far, canWalk));
            if (step == GroupAiStunnedOrderRules.Step.Waits)
            {
                // The game may take an order given during a skill and end it again, for the member is rooted.
                order.Lost |= far;
                continue;
            }
            held.Remove(guid);
            if (!GroupAiStunnedOrderRules.Forgotten(order.Lost, Tick() - order.Since, SystemVar.Player.InputBuffer)) continue;
            if (step == GroupAiStunnedOrderRules.Step.Goes && (GroupAiStunnedOrderRules.AlreadyThere(order.Walk, order.Taken, Arrived(order)) || (!order.Walk && IsRunning(order))))
            {
                Log(order, "there");
                continue;
            }
            Log(order, step == GroupAiStunnedOrderRules.Step.Goes && Send(order) ? "sent" : "dropped");
        }
    }

    private static void FollowWalks()
    {
        if (walks.Count == 0) return;
        foreach (var guid in walks.Keys.ToList())
        {
            var order = walks[guid];
            if (!Applies(order.Unit))
            {
                walks.Remove(guid);
                continue;
            }
            if (!order.Walk)
            {
                FollowAttack(guid, order);
                continue;
            }
            var running = !order.Unit.IsDead && Runs(order);
            var stunned = GroupAiMoveWatch.IsStunned(order.Unit);
            if (stunned) order.Stunned = Tick();
            var sinceStun = Tick() - order.Stunned;
            var step = order.Unit.IsDead || GroupAiFormation.Lying(order.Unit) ? GroupAiStunnedOrderRules.Walk.Over
                : GroupAiStunnedOrderRules.OnTheWay(stunned, GroupAiMoveWatch.IsHeld(order.Unit), Arrived(order), running, order.Begun,
                    Tick() - order.Since, SystemVar.Player.InputBuffer, sinceStun);
            order.Begun |= running;
            if (running && sinceStun >= GroupAiStunnedOrderRules.ResumeTicks) order.Stunned = null;
            if (step == GroupAiStunnedOrderRules.Walk.GoesOn) continue;
            walks.Remove(guid);
            if (step == GroupAiStunnedOrderRules.Walk.Kept) Keep(order);
        }
    }

    // An attack the player ordered, until the member strikes.
    private static void FollowAttack(string guid, Held order)
    {
        var running = !order.Unit.IsDead && IsRunning(order);
        var stunned = GroupAiMoveWatch.IsStunned(order.Unit);
        if (stunned) order.Stunned = Tick();
        var sinceStun = Tick() - order.Stunned;
        var step = order.Unit.IsDead || GroupAiFormation.Lying(order.Unit) || IsGone(order.Foe) ? GroupAiStunnedOrderRules.Walk.Over
            : GroupAiStunnedOrderRules.OnTheWayToFoe(running && GroupAiPlayerAction.Brain(order.Unit)?.HasActiveExecution() == true, stunned,
                GroupAiMoveWatch.IsHeld(order.Unit), OutOfReach(order.Unit, order.Task), running, order.Begun, Tick() - order.Since, SystemVar.Player.InputBuffer, sinceStun);
        order.Begun |= running;
        if (running && sinceStun >= GroupAiStunnedOrderRules.ResumeTicks) order.Stunned = null;
        if (step == GroupAiStunnedOrderRules.Walk.GoesOn) return;
        walks.Remove(guid);
        if (step == GroupAiStunnedOrderRules.Walk.Kept) Keep(order);
    }

    // The game carries out this very order now.
    private static bool IsRunning(Held order) => GroupAiPlayerAction.Brain(order.Unit)?.GetTask() is { } task && task.Pointer == order.Task.Pointer;

    // The game carries out this walk, not one of Core's or to another cell.
    private static bool Runs(Held order)
        => GroupAiPlayerAction.Brain(order.Unit)?.GetTask() is { } task && (task.TryCast<MoveTask>() != null || task.TryCast<MoveNearByTask>() != null)
            && task.TryCast<IMoveTask>() is { } walk && order.Task.TryCast<IMoveTask>() is { } ordered
            && walk.TargetPosition.x == ordered.TargetPosition.x && walk.TargetPosition.y == ordered.TargetPosition.y && !GroupAiMoveWatch.Holds(order.Unit);

    private static bool Arrived(Held order)
    {
        if (order.Task.TryCast<IMoveTask>() is not { } walk) return true;
        var at = CoreGame.Position(order.Unit);
        return GroupAiRules.Distance(at.x, at.y, walk.TargetPosition.x, walk.TargetPosition.y) <= walk.InteractionRange;
    }

    private static void TakeAttack(UnitEntity unit, UnitEntity foe, bool clicked)
    {
        var skill = CombatDataManager.Instance?.GetActiveSkillData(BasicOf(unit));
        if (skill == null) return;
        var target = foe.Cast<IEntity>();
        var task = new ActCombatBehaviourTask(skill, EntityTargetSelector.SpecificTarget(target).Cast<ICombatTargetSelector>(), null, target).Cast<TaskBase>();
        GroupAiPlayerOrder.Take(unit, task, "stunned");
        Keep(new Held { Unit = unit, Map = GroupAiHandPlace.MapOf(unit), Task = task, Foe = target, ClickedFoe = clicked, Lost = true });
    }

    private static void Keep(Held order)
    {
        held[order.Unit.Guid.ToString()] = order;
        walks.Remove(order.Unit.Guid.ToString());
        // Most orders during a skill are the game's own to carry out: those are logged only when Core gives them again.
        if (order.Lost) Log(order, "kept");
    }

    // The way the game's own click goes; it passes DirectOrder as the player's order.
    private static bool Send(Held order)
    {
        if (!CoreGame.TryMapOfUnit(order.Unit, out var map) || CoreGame.TickHandler(map) is not { } handler) return false;
        var entity = order.Unit.Cast<IEntity>();
        handler.EnqueueEvent(new DirectOrderRequested(entity, Anew(order.Task)).Cast<IEventData>());
        if (order.Foe?.TryCast<UnitEntity>() != null) handler.EnqueueEvent(new ForceTickCombatBehaviour(entity).Cast<IEventData>());
        return true;
    }

    // The game may have begun and ended the order already, so it goes out as a new one.
    private static TaskBase Anew(TaskBase task)
        => task.TryCast<MoveTask>() is { } walk ? new MoveTask(walk.TargetPosition, walk.InteractionRange, walk.PathLimit).Cast<TaskBase>()
            : task.TryCast<MoveNearByTask>() is { } near ? new MoveNearByTask(near.TargetPosition).Cast<TaskBase>()
            : task.TryCast<ActCombatBehaviourTask>() is { } attack ? new ActCombatBehaviourTask(attack.Skill, attack.TargetSelector, attack.UseItem, attack.TargetEntity).Cast<TaskBase>() : task;

    private static UnitEntity Find(Il2CppSystem.Guid id) => Guid.TryParse(id.ToString(), out var guid) ? CoreGame.FindUnit(guid) : null;

    private static string BasicOf(UnitEntity unit) => CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill() ?? "";

    // The living enemy on the cell the player can see there; a large one on any of its cells.
    private static UnitEntity FoeAt(Vector2Int cell)
    {
        var inMap = CoreGame.InMap;
        if (inMap == null) return null;
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && unit.Faction == FactionType.Enemy && !GroupAiBandits.IsDowned(unit)
                && GroupAiFormation.NearestCell(inMap, cell, unit.Cast<IEntity>()) == cell && inMap.IsEntityKnownForInteraction(unit.Guid)) return unit;
        return null;
    }

    private static void Log(Held order, string step)
        => GroupAiPolicy.Log(GroupAiStunnedOrderRules.Line(order.Unit.Guid.ToString(), order.Task.GetIl2CppType().Name, order.Foe?.Guid.ToString(), step, Tick()));
}

// The right click's entry in the game (DefaultMode.RightClickInteraction calls it without a modifier key). Nothing of it is changed.
[HarmonyPatch(typeof(DefaultCommand), "RightClick")]
internal static class GroupAiStunnedClickPatch
{
    private static void Prefix(DefaultCommand __instance, Vector2Int position)
    {
        try { GroupAiStunnedOrder.NoteClick(__instance, position); }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ORDER_HELD_FAILED: " + ex.Message); }
    }
}

// The target chosen from the game's list of actions; the game refuses it for a stunned unit before any order.
[HarmonyPatch(typeof(EntityEventHandler), nameof(EntityEventHandler.OnEvent), new[] { typeof(UseSkillTargetRequested) })]
internal static class GroupAiStunnedTargetPatch
{
    private static void Prefix(UseSkillTargetRequested msg)
    {
        try { GroupAiStunnedOrder.NoteTarget(msg); }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ORDER_HELD_FAILED: " + ex.Message); }
    }
}
