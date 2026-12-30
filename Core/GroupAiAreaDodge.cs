using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using Execution = global::Refactor.Combat.Execution;
using ExecutionDataType = global::Refactor.Combat.ExecutionDataType;
using ExecutionEnd = global::Refactor.Combat.ExecutionProcess.ExecutionEnd;
using ExecutionFXHandler = global::Refactor.FX.System.ExecutionFXHandler;
using IExecutionState = global::Refactor.Combat.ExecutionProcess.IExecutionState;
using ExecutionNodeState = global::Refactor.Combat.ExecutionProcess.ExecutionNodeState;
using ExecutionNodeStateType = global::Refactor.Combat.ExecutionProcess.ExecutionNodeStateType;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using Execution = Il2CppRefactor.Combat.Execution;
using ExecutionDataType = Il2CppRefactor.Combat.ExecutionDataType;
using ExecutionEnd = Il2CppRefactor.Combat.ExecutionProcess.ExecutionEnd;
using ExecutionFXHandler = Il2CppRefactor.FX.System.ExecutionFXHandler;
using IExecutionState = Il2CppRefactor.Combat.ExecutionProcess.IExecutionState;
using ExecutionNodeState = Il2CppRefactor.Combat.ExecutionProcess.ExecutionNodeState;
using ExecutionNodeStateType = Il2CppRefactor.Combat.ExecutionProcess.ExecutionNodeStateType;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiAreaDodge
{
    private const int LogCap = 600;
    private static int lines;
    private static readonly HashSet<IntPtr> damageLogged = new();

    internal static void Reset()
    {
        lines = 0;
        ticks = 0;
        damageLogged.Clear();
        GroupAiChargeLanes.Reset();
        GroupAiZoneLock.Reset();
    }

    private const int WatchEveryTicks = 10;
    private static int ticks;

    internal static void OnGameTick()
    {
        GroupAiChargeLanes.OnGameTick();
        GroupAiAreaWait.OnGameTick();
        if (GroupAiZones.AreaZones == 0 || ++ticks % WatchEveryTicks != 0) return;
        GroupAiZones.WatchReturns(CoreGame.InMap);
    }

    internal static void OnStart(ExecutionFXHandler handler, Execution execution)
    {
        var context = execution?.Context;
        var key = context?.Publisher?.Key;
        var area = GroupAiAreaRules.BySource(key);
        if (area is { FixedByRoutine: true }) GroupAiChargeLanes.NoteStart(execution, context);
        if (area == null || !area.Dodge || !area.Shows(context.DelegateIndex)) return;
        var user = context.User?.TryCast<UnitEntity>();
        if (user == null || user.Faction != FactionType.Enemy) return;
        var inMap = handler?._inMapData ?? CoreGame.InMap;
        if (inMap == null) return;
        var from = inMap.GetLogicalPosition(user.Guid);
        var to = context.TargetGrid != null ? context.TargetGrid.Position
            : context.TargetEntity != null ? inMap.GetLogicalPosition(context.TargetEntity.Guid) : from;
        var data = key.StartsWith("SKILL_", StringComparison.Ordinal) ? DataSheetManager.Instance?.GetSkillData(key) : null;
        (int X, int Y)? lane = null;
        var laneText = "";
        HashSet<(int X, int Y)> keys;
        if (area.Lane)
        {
            lane = GroupAiZoneRules.LaneDirection(from.x, from.y, to.x, to.y);
            var steps = GroupAiAreaRules.LaneCells(from.x, from.y, to.x, to.y, data != null ? data.Range : GroupAiZoneRules.DefaultLaneRange);
            keys = GroupAiZoneRules.LaneKeys(area, steps);
            laneText = GroupAiAreaRules.LaneText(steps, (to.x - from.x, to.y - from.y));
        }
        else if (area.CenterOnUser)
        {
            var size = DataSheetManager.Instance?.GetUnitData(user.Key)?.Size;
            var width = size != null && size.Length > 0 ? size[0] : 1;
            var height = size != null && size.Length > 1 ? size[1] : width;
            keys = GroupAiZoneRules.CenterKeys(area, from.x, from.y, width, height);
        }
        else
        {
            var game = data != null && !area.OwnShape ? GroupAiZones.AreaCells(data, from, to) : null;
            keys = GroupAiZoneRules.ShapeKeys(area, data != null, from.x, from.y, to.x, to.y, game != null ? GroupAiZones.Points(game) : null);
        }
        var values = data?.FloatValues;
        var row = values == null ? null : Enumerable.Range(0, values.Length).Select(i => values[i]).ToArray();
        var exec = execution.Guid.ToString();
        if (Open(area, user, keys, lane, GroupAiAreaRules.LastHitFor(area, row), execution.Pointer, exec, data != null ? "cast" : "rule", laneText) is not { } cells) return;
        if (!area.OwnShape) Compare(context, inMap, user, to, cells, area, exec);
        SendOut(inMap, keys);
    }

    // Marks the zone and writes its line. Null when there is nothing to mark or the execution joined the caster's zone.
    internal static List<Vector2Int> Open(GroupAiAreaRules.Area area, UnitEntity user, HashSet<(int X, int Y)> keys, (int X, int Y)? lane, float lastHit,
        IntPtr pointer, string exec, string via, string laneText)
    {
        if (keys.Count == 0) return null;
        var cells = keys.Select(c => new Vector2Int(c.X, c.Y)).ToList();
        var now = GameClock.Now;
        if (!GroupAiZones.MarkArea(pointer, user.Guid.ToString(), area, cells, now, lane, lastHit, exec)) return null;
        Log(GroupAiAreaRules.ZoneLine(area.Flag, user.Guid.ToString(), area.Source, via, cells.Count, GroupAiAreaRules.HoldUntil(now, lastHit), exec) + laneText);
        return cells;
    }

    internal static void SendOut(IInMapDataSupplier inMap, HashSet<(int X, int Y)> keys)
    {
        foreach (var unit in CoreGame.PlayerUnits(false))
        {
            if (unit == null || unit.IsDead || GroupAiExcluded.Has(unit.Guid.ToString()) || !GroupAiGate.OpenFor(unit)) continue;
            var at = inMap.GetLogicalPosition(unit.Guid);
            if (!keys.Contains((at.x, at.y)) && !GroupAiZones.DodgesInto(unit, keys)) continue;
            var target = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatTarget();
            GroupAiZones.TryDodge(GroupAiZones.Players, unit, inMap, target, GroupAiPolicy.IsMelee(unit.Guid.ToString()));
        }
    }

    internal static void Compare(SkillExecutionContext context, IInMapDataSupplier inMap, UnitEntity user, Vector2Int to, List<Vector2Int> cells, GroupAiAreaRules.Area area, string exec)
    {
        var skill = context.Publisher?.TryCast<ActiveSkill_Base>();
        if (skill == null) return;
        try
        {
            var affected = skill.GetAffectTargets(inMap, user.Cast<IEntity>(), to);
            int total = 0, inside = 0;
            for (var i = 0; affected != null && i < affected.Count; i++)
            {
                if (affected[i] == null) continue;
                total++;
                var at = inMap.GetLogicalPosition(affected[i].Guid);
                if (cells.Any(c => c.x == at.x && c.y == at.y)) inside++;
            }
            Log($"CORE_AI_ZONE_CHECK area={area.Flag} exec={exec} cells={cells.Count} affect={total} affectInCells={inside}");
        }
        catch (Exception ex) { Log($"CORE_AI_ZONE_CHECK area={area.Flag} exec={exec} failed={ex.GetType().Name}"); }
    }

    internal static void OnProcess(IExecutionState state)
    {
        if (GroupAiZones.AreaZones == 0 || state == null) return;
        var execution = state.BaseExecution;
        if (execution == null) return;
        var pointer = execution.Pointer;
        var own = GroupAiZones.IsAreaExecution(pointer);
        if (state.TryCast<ExecutionEnd>() != null)
        {
            damageLogged.Remove(pointer);
            if (own && GroupAiZones.EndExecution(pointer)) Log("CORE_AI_ZONE_END exec=" + execution.Guid + " end=end");
            return;
        }
        var node = state.TryCast<ExecutionNodeState>();
        if (node == null || node.Type != ExecutionNodeStateType.Successed || node.BaseNode?.GetData()?.Type != ExecutionDataType.Damage) return;
        var via = "-";
        string zoneExec = null;
        if (!own)
        {
            var context = execution.Context;
            var user = context?.User?.Guid.ToString();
            var delegator = context?.Delegator?.Guid.ToString();
            if ((zoneExec = GroupAiZones.ZoneExecOf(user)) != null) via = "user";
            else if ((zoneExec = GroupAiZones.ZoneExecOf(delegator)) != null) via = "delegator";
            else return;
        }
        if (!damageLogged.Add(pointer)) return;
        var inMap = CoreGame.InMap;
        var inside = new List<string>();
        foreach (var unit in CoreGame.PlayerUnits(false))
            if (unit != null && GroupAiZones.InEnemyArea(unit, inMap)) inside.Add(unit.Guid.ToString());
        Log("CORE_AI_ZONE_HIT exec=" + execution.Guid + " via=" + (own ? "zone" : via) + (own ? "" : " zone=" + zoneExec)
            + " inside=" + (inside.Count == 0 ? "-" : string.Join("+", inside)));
    }

    private static void Log(string line)
    {
        if (lines++ < LogCap) DelversHost.Info(line);
    }
}

[HarmonyPatch(typeof(ExecutionFXHandler), "StartFX")]
internal static class GroupAiAreaDodgeStartPatch
{
    private static void Postfix(ExecutionFXHandler __instance, Execution execution)
    {
        try { GroupAiAreaDodge.OnStart(__instance, execution); }
        catch (Exception ex) { ApocalypseHooks.Report("area-dodge-start", ex); }
    }
}

[HarmonyPatch(typeof(ExecutionFXHandler), nameof(ExecutionFXHandler.ProcessFX))]
internal static class GroupAiAreaDodgeProcessPatch
{
    private static void Prefix(IExecutionState processState)
    {
        if (GroupAiZones.AreaZones == 0) return;
        try { GroupAiAreaDodge.OnProcess(processState); }
        catch (Exception ex) { ApocalypseHooks.Report("area-dodge-process", ex); }
    }
}
