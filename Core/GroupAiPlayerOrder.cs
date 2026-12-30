using HarmonyLib;
#if BEPINEX
using DirectTaskHelper = global::Refactor.Main.Event.DirectTaskHelper;
using SharedTask = global::Refactor.Task.SharedTask_Base;
using TaskBase = global::Refactor.Task.Task_Base;
using TaskGroup = global::Refactor.Task.TaskGroup;
#else
using DirectTaskHelper = Il2CppRefactor.Main.Event.DirectTaskHelper;
using SharedTask = Il2CppRefactor.Task.SharedTask_Base;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using TaskGroup = Il2CppRefactor.Task.TaskGroup;
#endif

namespace DungeonSettlersDelvers.Core;

// An order of the player on a party unit, wherever it was seen: the game's TaskSystem.DirectOrder (GroupAiDirectOrderPatch), or a
// click on the work the unit already does (GroupAiClickOnRunningTaskPatch).
internal static class GroupAiPlayerOrder
{
    // Core's own orders of the unit end, those sent and not yet carried out included; then the stance, the player's action, the chase
    // and the formation learn of the task. An open move order of Core would cancel the player's attack at the move step
    // (GroupAiFormationHoldPatch) until its deadline.
    internal static void Take(UnitEntity unit, TaskBase task, string via)
    {
        var guid = unit.Guid.ToString();
        GroupAiMoveWatch.Displace(guid);
        GroupAiBandageUse.Displace(guid);
        GroupAiSummonCast.Displace(guid);
        GroupAiFillUp.Displace(CoreGame.GuidOf(unit));
        GroupAiMoveWatch.End(unit, "player");
        StrikeTarget.Release(guid);
        GroupAiStance.NotePlayerOrder(unit, task.GetIl2CppType().Name, via);
        GroupAiPlayerAction.Note(unit, task);
        // The player's attack order goes first at the move step (GroupAiChase.Holds, GroupAiFormation.CancelsMove).
        GroupAiChase.NoteOrder(unit, task);
        // The formation takes a group's planned cell, the leader's goal or a member placed by hand from it.
        if (GroupAiStance.CoreSteers) GroupAiFormation.OnPlayerOrder(unit, task);
        GroupAiHandPlace.NoteOrder(unit, task);
    }

    // The game hands out shared work by itself (feeding, picking up, building). A click on the very work the unit already does is
    // accepted, and no order follows. From the click on that running task is the player's, until it ends.
    internal static void TakeClick(IEntity user, TaskGroup clicked)
    {
        var unit = user?.TryCast<UnitEntity>();
        if (unit == null || unit.Faction != FactionType.Player) return;
        var runs = GroupAiPlayerAction.Brain(unit)?.GetTask()?.TryCast<SharedTask>();
        if (!GroupAiPlayerActionRules.ClickedRunning(runs?.SharedTaskData?.TaskGuid.ToString(), clicked?.CurrentTask?.TaskGuid.ToString())) return;
        Take(unit, runs.Cast<TaskBase>(), GroupAiPlayerActionRules.AlreadyRunning);
    }
}

// DirectTaskHelper.HandleExistingTaskGroup takes the player's click on shared work that exists already. Only the player's input gets
// here: the right click (ActionOrder.Execute) and the action menu (DirectTaskRequested), both through OrderSharedTask. The game's own
// distribution of the work and Core's orders go other ways. Nothing of the game's is changed.
[HarmonyPatch(typeof(DirectTaskHelper), "HandleExistingTaskGroup")]
internal static class GroupAiClickOnRunningTaskPatch
{
    private static void Postfix(IEntity userEntity, TaskGroup taskGroup, bool __result)
    {
        if (!__result) return;
        try { GroupAiPlayerOrder.TakeClick(userEntity, taskGroup); }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ORDER_FAILED: " + ex.Message); }
    }
}
