using HarmonyLib;
#if BEPINEX
using IdleType = global::Util.Sheet.IdleType;
using PickIdleType = global::Refactor.Task.PickIdleType;
#else
using IdleType = Il2CppUtil.Sheet.IdleType;
using PickIdleType = Il2CppRefactor.Task.PickIdleType;
#endif

namespace DungeonSettlersDelvers.Core;

// Idle units have actions of their own: the tree node PickIdleType weighs every idle type the game allows (RefreshWeights asks
// IsIdleAllowed per type), and most of them walk away to a building, a bed, an altar or outdoors. A member that holds its place
// is allowed only hanging around or none. An idle action runs 4 to 6 rounds (IdleRepeat) and only hunger or sleep break it
// (IdleInterrupt), so a member whose hold ended while it still idles is started over (InterruptActions).
[HarmonyPatch(typeof(PickIdleType), "IsIdleAllowed")]
internal static class GroupAiFormationIdleActionPatch
{
    private static int failures;
    private static readonly HashSet<string> logged = new(StringComparer.Ordinal);
    private static readonly HashSet<Guid> shut = new();

    internal static void ResetLifecycle()
    {
        logged.Clear();
        shut.Clear();
    }

    private static bool Holds(UnitEntity unit) => GroupAiFormation.StaysStill(unit) || TacticalFormationTest.Holds(unit) || GroupAiHandPlace.Waits(unit);

    internal static void LiftReleased()
    {
        if (shut.Count == 0) return;
        foreach (var guid in new List<Guid>(shut))
        {
            var unit = CoreGame.FindUnitOnAnyMap(guid, out var map);
            var alive = unit != null && !unit.IsDead;
            if (alive && Holds(unit)) continue;
            shut.Remove(guid);
            var idle = alive && CoreGame.Component<TaskComponent>(unit.Cast<IEntity>())?.TaskType.ToString() == "Idle";
            if (idle) CoreGame.TickHandler(map)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.InterruptActions(false, false, true);
            DelversHost.Info($"CORE_AI_FORMATION_IDLE_ACTION_OPEN unit={guid:D} restarted={(idle ? 1 : 0)}");
        }
    }

    private static bool Prefix(PickIdleType __instance, IdleType type, ref bool __result)
    {
        try
        {
            var owner = __instance.EntityBrain?.Value?.Owner?.TryCast<UnitEntity>();
            var holds = owner != null && Holds(owner);
            if (GroupAiFormationRules.IdleActionAllowed(holds, (int)type)) return true;
            var guid = CoreGame.GuidOf(owner);
            shut.Add(guid);
            if (logged.Add(guid.ToString() + "|" + type)) DelversHost.Info($"CORE_AI_FORMATION_IDLE_ACTION_SHUT unit={guid:D} type={type}");
            __result = false;
            return false;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FORMATION_IDLE_ACTION_FAILED: " + ex.Message);
            return true;
        }
    }
}
