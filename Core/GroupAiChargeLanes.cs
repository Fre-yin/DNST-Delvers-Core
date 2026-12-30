using HarmonyLib;
using UnityEngine;
#if BEPINEX
using Execution = global::Refactor.Combat.Execution;
using MetalChargeRoutine = global::Refactor.Combat.SkillRelated.SKILL_MetalCharge._SkillRoutine_d__0;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using StoneChargeRoutine = global::Refactor.Combat.SkillRelated.SKILL_StoneCharge._SkillRoutine_d__0;
#else
using Execution = Il2CppRefactor.Combat.Execution;
using MetalChargeRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_MetalCharge._SkillRoutine_d__0;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using StoneChargeRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_StoneCharge._SkillRoutine_d__0;
#endif

namespace DungeonSettlersDelvers.Core;

// The lanes of the metal and the stone charge. Both routines wait first and only then read where their user and their target stand; the
// target may have changed its cell by then. So the zone is made from the lane the routine has just fixed, not from the start of the skill.
// A charge that is broken off before never gets there and makes no zone. The routine runs inside the game's own tick over all executions,
// so the lane is only noted there; the zone and the way out follow at the end of the same tick.
internal static class GroupAiChargeLanes
{
    private sealed class Lane
    {
        internal GroupAiAreaRules.Area Area;
        internal SkillExecutionContext Context;
        internal UnitEntity User;
        internal IInMapDataSupplier InMap;
        internal List<(int X, int Y)> Steps;
        internal (int X, int Y) Direction;
        internal (int X, int Y) Target;
    }

    private static readonly List<Lane> noted = new();
    private static readonly Dictionary<string, (IntPtr Pointer, string Id)> started = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        noted.Clear();
        started.Clear();
    }

    // The start of a charge: only which execution it is.
    internal static void NoteStart(Execution execution, SkillExecutionContext context)
    {
        if (!GroupAiChargeRules.IsOwnStart(context.DelegateIndex)) return;
        var user = context.User?.TryCast<UnitEntity>();
        if (user == null || user.Faction != FactionType.Enemy) return;
        started[user.Guid.ToString()] = (execution.Pointer, execution.Guid.ToString());
    }

    // The routine has just fixed its lane.
    internal static void OnFixed(string source, SkillExecutionContext context, IInMapDataSupplier inMap, Vector2Int from, Vector2 direction, Il2CppSystem.Collections.Generic.List<Vector2Int> cells)
    {
        var user = context?.User?.TryCast<UnitEntity>();
        if (user == null || user.Faction != FactionType.Enemy || inMap == null || cells == null || cells.Count == 0) return;
        var steps = new List<(int X, int Y)>(cells.Count);
        for (var i = 0; i < cells.Count; i++) steps.Add((cells[i].x, cells[i].y));
        var way = ((int)direction.x, (int)direction.y);
        noted.Add(new Lane
        {
            Area = GroupAiAreaRules.BySource(source), Context = context, User = user, InMap = inMap, Steps = steps, Direction = way, Target = (from.x + way.Item1, from.y + way.Item2)
        });
    }

    internal static void OnGameTick()
    {
        if (noted.Count == 0) return;
        var lanes = noted.ToArray();
        noted.Clear();
        foreach (var lane in lanes) Mark(lane);
    }

    private static void Mark(Lane lane)
    {
        if (lane.Area is not { Dodge: true } area || lane.User.IsDead) return;
        var caster = lane.User.Guid.ToString();
        var execution = started.Remove(caster, out var known) ? known : (Pointer: IntPtr.Zero, Id: "-");
        var keys = GroupAiZoneRules.LaneKeys(area, lane.Steps);
        var signs = GroupAiZoneRules.LaneDirection(0, 0, lane.Direction.X, lane.Direction.Y);
        if (GroupAiAreaDodge.Open(area, lane.User, keys, signs, area.LastHit, execution.Pointer, execution.Id, "routine", GroupAiAreaRules.LaneText(lane.Steps, lane.Direction)) is not { } cells) return;
        GroupAiAreaDodge.Compare(lane.Context, lane.InMap, lane.User, new Vector2Int(lane.Target.X, lane.Target.Y), cells, area, execution.Id);
        GroupAiAreaDodge.SendOut(lane.InMap, keys);
    }
}

[HarmonyPatch(typeof(StoneChargeRoutine), "MoveNext")]
internal static class StoneChargeLanePatch
{
    private static void Prefix(StoneChargeRoutine __instance, out bool __state) => __state = __instance != null && GroupAiChargeRules.FixesLane(__instance.__1__state);

    private static void Postfix(StoneChargeRoutine __instance, bool __state)
    {
        if (!__state) return;
        try { GroupAiChargeLanes.OnFixed("SKILL_StoneCharge", __instance.context, __instance.inMapData, __instance._userPos_5__2, __instance._direction_5__3, __instance._affectArea_5__4); }
        catch (Exception ex) { ApocalypseHooks.Report("stone-charge-lane", ex); }
    }
}

[HarmonyPatch(typeof(MetalChargeRoutine), "MoveNext")]
internal static class MetalChargeLanePatch
{
    private static void Prefix(MetalChargeRoutine __instance, out bool __state) => __state = __instance != null && GroupAiChargeRules.FixesLane(__instance.__1__state);

    private static void Postfix(MetalChargeRoutine __instance, bool __state)
    {
        if (!__state) return;
        try { GroupAiChargeLanes.OnFixed("SKILL_MetalCharge", __instance.context, __instance.inMapData, __instance._userPos_5__2, __instance._direction_5__3, __instance._affectArea_5__4); }
        catch (Exception ex) { ApocalypseHooks.Report("metal-charge-lane", ex); }
    }
}
