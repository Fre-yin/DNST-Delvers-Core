using HarmonyLib;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
#endif

namespace DungeonSettlersDelvers.Core;

// The game carries the walk of a chosen attack to its end, also when the member is told to wait meanwhile; only its next choice stays with
// what is in reach. For a member Core leads that walk ends at the player's switch (GroupAiHoldRules), looked at once on the next tick.
internal static class GroupAiHoldAttack
{
    private static readonly List<UnitEntity> told = new();

    internal static void Reset() => told.Clear();

    // The members that do not wait yet, before the game handles the player's switch.
    internal static List<UnitEntity> Free()
        => !GroupAiSettings.Enabled && !GroupAiFormation.LeadsAny ? null
            : TacticalFormation.MapMembers().FindAll(unit => !GroupAiGate.WaitsForOrder(unit));

    internal static void Told(List<UnitEntity> free) => told.AddRange(free.FindAll(GroupAiGate.WaitsForOrder));

    internal static void OnGameTick()
    {
        if (told.Count == 0) return;
        var units = told.ToArray();
        told.Clear();
        foreach (var unit in units)
            if (unit != null && !unit.IsDead && GroupAiGate.WaitsForOrder(unit)) Stop(unit);
    }

    private static void Stop(UnitEntity unit)
    {
        var guid = CoreGame.GuidOf(unit);
        var brain = GroupAiPlayerAction.Brain(unit);
        // An order of Core under way is looked at by GroupAiMoveWatch.
        if (brain?.GetTask()?.TryCast<ActCombatBehaviourTask>() is not { } attack || GroupAiMoveWatch.Holds(unit)
            || !CoreGame.TryMapOfUnit(unit, out var map) || CoreGame.InMapOf(map) is not { } inMap) return;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var to = attack.TargetEntity is { } target ? GroupAiFormation.NearestCell(inMap, from, target) : attack.TargetPosition;
        var ordered = brain.HasInputTask() || GroupAiChase.HasOrder(guid)
            || CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null;
        var inReach = attack.Skill is not { } skill || GroupAiSituation.Distance(from, to) <= Math.Max(1, GroupAiChase.SkillRange(unit, skill.Key));
        if (!GroupAiHoldRules.EndsAttack(Led(unit, guid), ordered, brain.HasActiveExecution(), inReach)
            || GroupAiZones.StopAt(unit, map) is not { } at) return;
        GroupAiFormation.WalkEnded(guid);
        GroupAiRoleMoves.WalkEnded(guid);
        GroupAiPolicy.Log(GroupAiHoldRules.Line(guid.ToString("D"), GroupAiHoldRules.Attack, (at.x, at.y), (to.x, to.y), CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }

    private static bool Led(UnitEntity unit, Guid guid)
        => GroupAiHoldRules.Leads(GroupAiExcluded.Has(guid.ToString("D")), GroupAiFormation.Leads(guid), GroupAiSettings.Enabled,
            CoreGame.Component<EntityInfoComponent>(unit.Cast<IEntity>())?.IsBehaviourOption(BehaviourOption.AutoAttack) == true);
}

[HarmonyPatch(typeof(PlayerControlEventHandler), nameof(PlayerControlEventHandler.OnEvent), typeof(ToggleBehaviourOption))]
internal static class GroupAiHoldAttackPatch
{
    private static void Prefix(ToggleBehaviourOption msg, out List<UnitEntity> __state)
    {
        __state = null;
        try
        {
            if (msg != null && msg.Option == BehaviourOption.WaitForOrder) __state = GroupAiHoldAttack.Free();
        }
        catch (Exception ex) { ApocalypseHooks.Report("hold-attack", ex); }
    }

    private static void Postfix(List<UnitEntity> __state)
    {
        if (__state == null) return;
        try { GroupAiHoldAttack.Told(__state); }
        catch (Exception ex) { ApocalypseHooks.Report("hold-attack", ex); }
    }
}
