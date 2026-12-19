using System.Collections;
using HarmonyLib;
using UnityEngine;
#if BEPINEX
using EntityBrain = global::Refactor.Task.EntityBrain;
#else
using EntityBrain = Il2CppRefactor.Task.EntityBrain;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationTest
{
    internal const float HoldSeconds = 20f;
    private const float ReturnSeconds = 15f;
    private const float LookSeconds = 0.5f;
    private const string Reason = "formation-test";

    private sealed class Member
    {
        internal UnitEntity Unit;
        internal Vector2Int To;
        internal string TaskBefore;
    }

    private static int generation;
    private static readonly HashSet<Guid> held = new();
    private static readonly HashSet<Guid> refusedLogged = new();

    internal static bool Running { get; private set; }

    internal static void ResetLifecycle()
    {
        generation++;
        Running = false;
        held.Clear();
        refusedLogged.Clear();
    }

    internal static bool Holds(UnitEntity unit) => Running && unit != null && held.Contains(CoreGame.GuidOf(unit));

    internal static void NoteRefused(UnitEntity unit)
    {
        var guid = CoreGame.GuidOf(unit);
        if (refusedLogged.Add(guid)) DelversHost.Info($"CORE_TACTICAL_TEST_NOWORK unit={guid:D}");
    }

    internal static bool Start(Guid leader, IReadOnlyList<TacticalFormationRules.Slot> planned)
    {
        if (Running || !CoreGame.CampaignReady) return false;
        var inMap = CoreGame.InMap;
        var crown = CoreGame.FindUnit(leader);
        if (inMap == null || crown == null) return false;
        var at = CoreGame.Position(crown);
        var slots = new List<TacticalFormationRules.Slot>();
        foreach (var slot in planned)
            if (TacticalFormation.IsOn(slot.Unit)) slots.Add(slot);
        bool Free(int x, int y) => !inMap.IsBlocked(new Vector2Int(x, y));
        var cells = TacticalFormationRules.Place(at.x, at.y, TacticalFormationRules.Facing.North, slots, Free);
        var members = new List<Member>();
        void Order(UnitEntity unit, Vector2Int to)
        {
            var member = new Member { Unit = unit, To = to, TaskBefore = TaskOf(unit) };
            if (!GroupAiZones.OrderMove(unit, to, Reason)) return;
            members.Add(member);
            DelversHost.Info($"CORE_TACTICAL_TEST_ORDER unit={unit.Guid} task={member.TaskBefore} to={to.x},{to.y}");
        }
        for (var i = 0; i < slots.Count; i++)
        {
            var unit = CoreGame.FindUnit(slots[i].Unit);
            if (unit != null && cells[i] is { } cell) Order(unit, new Vector2Int(cell.X, cell.Y));
        }
        var lined = members.Count;
        if (lined > 0) Order(crown, at);
        DelversHost.Info($"CORE_TACTICAL_TEST_START leader={leader:D} at={at.x},{at.y} members={lined} of={slots.Count} off={planned.Count - slots.Count} crown={(members.Count > lined ? 1 : 0)}");
        if (lined == 0)
        {
            DelversHost.Info("CORE_TACTICAL_TEST_END members=0 back=0");
            return false;
        }
        held.Clear();
        refusedLogged.Clear();
        foreach (var member in members) held.Add(CoreGame.GuidOf(member.Unit));
        Running = true;
        var mine = ++generation;
        DelversHost.StartCoroutine(Hold(mine, members, GameClock.Now));
        return true;
    }

    private static IEnumerator Hold(int mine, List<Member> members, float started)
    {
        while (mine == generation && !GameClock.Elapsed(started, HoldSeconds)) yield return new WaitForSecondsRealtime(LookSeconds);
        if (mine != generation) yield break;
        Running = false;
        held.Clear();
        var ended = GameClock.Now;
        foreach (var member in members)
            DelversHost.Info($"CORE_TACTICAL_TEST_RELEASED unit={member.Unit.Guid} at={Cell(member.Unit)} to={member.To.x},{member.To.y}");
        var waiting = new List<Member>(members);
        var back = 0;
        while (mine == generation && waiting.Count > 0)
        {
            yield return new WaitForSecondsRealtime(LookSeconds);
            if (mine != generation) yield break;
            var late = GameClock.Elapsed(ended, ReturnSeconds);
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                var member = waiting[i];
                var after = TaskOf(member.Unit);
                var working = Working(member.TaskBefore, after);
                if (!working && !late) continue;
                if (working) back++;
                waiting.RemoveAt(i);
                DelversHost.Info($"CORE_TACTICAL_TEST_RETURN unit={member.Unit.Guid} before={member.TaskBefore} after={after} back={working} seconds={GameClock.Since(ended).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}");
            }
        }
        DelversHost.Info($"CORE_TACTICAL_TEST_END members={members.Count} back={back}");
    }

    private static bool Working(string before, string after) => (after != "Move" && after != "Idle") || before == after;

    // The unit's task as the game's TaskComponent names it, "-" when unknown.
    private static string TaskOf(UnitEntity unit)
    {
        try { return CoreGame.Component<TaskComponent>(unit?.Cast<IEntity>())?.TaskType.ToString() ?? "-"; }
        catch (Exception) { return "-"; }
    }

    private static string Cell(UnitEntity unit)
    {
        var inMap = CoreGame.InMap;
        if (inMap == null || unit == null) return "-";
        var at = inMap.GetLogicalPosition(unit.Guid);
        return at.x + "," + at.y;
    }
}

// The tree's request for shared work (the node RequestSharedTask: no task, then EntityBrain.RequestSharedTask; false makes the
// node fail as when there is no work): refused for a unit of the running formation test.
[HarmonyPatch(typeof(EntityBrain), nameof(EntityBrain.RequestSharedTask))]
internal static class TacticalFormationTestWorkPatch
{
    private static int failures;

    private static bool Prefix(EntityBrain __instance, ref bool __result)
    {
        try
        {
            var owner = __instance.Owner?.TryCast<UnitEntity>();
            if (!TacticalFormationTest.Holds(owner)) return true;
            TacticalFormationTest.NoteRefused(owner);
            __result = false;
            return false;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_TACTICAL_TEST_NOWORK_FAILED: " + ex.Message);
            return true;
        }
    }
}
