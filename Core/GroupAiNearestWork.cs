using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#if BEPINEX
using GridBFSState = global::Refactor.Task.GridBFSState;
using PickUpDispatchStrategy = global::Refactor.Task.PickUpDispatchStrategy;
using SharedTaskAuction = global::Refactor.Task.SharedTaskAuction;
using TaskAssignableHelper = global::Refactor.Task.TaskAssignableHelper;
using TaskGroup = global::Refactor.Task.TaskGroup;
using UnitTaskAgency = global::Refactor.Task.UnitTaskAgency;
using WorkPriority = global::Refactor.Main.TaskPriority;
using WorkType = global::Refactor.Task.TaskType;
#else
using GridBFSState = Il2CppRefactor.Task.GridBFSState;
using PickUpDispatchStrategy = Il2CppRefactor.Task.PickUpDispatchStrategy;
using SharedTaskAuction = Il2CppRefactor.Task.SharedTaskAuction;
using TaskAssignableHelper = Il2CppRefactor.Task.TaskAssignableHelper;
using TaskGroup = Il2CppRefactor.Task.TaskGroup;
using UnitTaskAgency = Il2CppRefactor.Task.UnitTaskAgency;
using WorkPriority = Il2CppRefactor.Main.TaskPriority;
using WorkType = Il2CppRefactor.Task.TaskType;
#endif

namespace DungeonSettlersDelvers.Core;

// Work the player released in the dungeon goes to the nearest free member under the formation, over all kinds of gathering alike
// (GroupAiNearestWorkRules), and none to a member whose bag is full. The game gives work to its free units in an auction, one kind
// after the other. When one begins, Core chooses one work for each free member and the game's question whether a unit may take a work
// is answered with no for the others. The game still assigns it, so its own conditions hold. A direct order of the player passes no
// auction, and a work once begun is not asked about again.
internal static class GroupAiNearestWork
{
    private sealed class Offer
    {
        internal UnitEntity Unit;
        internal string Guid;
        internal bool Full;
        internal IntPtr Work;
        internal bool Asked;
    }

    private static readonly Dictionary<IntPtr, Offer> offers = new();
    private static readonly HashSet<IntPtr> chosen = new();
    // The work each member last lost, so that it is not asked about the same one again and again.
    private static readonly Dictionary<string, IntPtr> lostLast = new(StringComparer.Ordinal);
    private static readonly HashSet<string> fullLogged = new(StringComparer.Ordinal);
    private static SharedTaskAuction auction;
    private static GridBFSState search;
    private static int token;
    private static bool asking;
    private static int lines;

    internal static void Reset()
    {
        NewMap();
        fullLogged.Clear();
        search = null;
        token = 0;
        lines = 0;
    }

    // The work and the auction of the last map are gone.
    internal static void NewMap()
    {
        Forget();
        lostLast.Clear();
        auction = null;
    }

    private static void Forget()
    {
        offers.Clear();
        chosen.Clear();
    }

    // An auction begins (SharedTaskAuction.BeginAuction): only then is chosen, never per tick.
    internal static void OnBegin(SharedTaskAuction game)
    {
        if (game._inMapData?.MapType != MapType.Dungeon) return;
        Forget();
        if (!GroupAiFormation.Active || GroupAiFormation.Fights) return;
        auction = game;
        var free = new List<Offer>();
        var units = game._auctionUnits;
        for (var i = 0; units != null && i < units.Count; i++)
        {
            var unit = units[i]?.TryCast<UnitEntity>();
            if (unit == null || unit.Faction != FactionType.Player || !GroupAiFormation.Leads(CoreGame.GuidOf(unit))) continue;
            var offer = new Offer { Unit = unit, Guid = unit.Guid.ToString(), Full = IsFull(unit, game) };
            offers[unit.Pointer] = offer;
            free.Add(offer);
        }
        if (free.Count > 0) Choose(game, free);
    }

    private static void Choose(SharedTaskAuction game, List<Offer> free)
    {
        var works = Released(game);
        if (works.Count == 0) return;
        var finds = new List<IReadOnlyList<(int Work, int Rank, int Way)>>();
        var steps = new List<int>();
        foreach (var offer in free)
        {
            finds.Add(Finds(game, offer, works, free.Count, out var looked));
            steps.Add(looked);
        }
        var picks = GroupAiNearestWorkRules.Assign(finds);
        for (var i = 0; i < free.Count; i++)
        {
            if (picks[i] is not { } pick) continue;
            free[i].Work = works[pick].Group.Pointer;
            chosen.Add(free[i].Work);
            if (lines++ >= GroupAiNearestWorkRules.LogCap) continue;
            foreach (var find in finds[i])
                if (find.Work == pick) GroupAiPolicy.Log(GroupAiNearestWorkRules.Line(free[i].Guid, works[pick].Kind, find.Way, find.Rank, works.Count, steps[i], Tick()));
        }
    }

    // The work of the chosen kinds that waits for somebody, as the game's own list for the auction reads it (TaskBucketSet.TryMake).
    private static List<(TaskGroup Group, int Kind, int Priority)> Released(SharedTaskAuction game)
    {
        var works = new List<(TaskGroup, int, int)>();
        var buckets = game._taskBuckets;
        var waiting = new Il2CppSystem.Collections.Generic.List<TaskGroup>();
        foreach (var kind in GroupAiNearestWorkRules.Kinds)
        {
            waiting.Clear();
            buckets._tasks.CopyWaiting(MapType.Dungeon, (WorkType)kind, waiting);
            for (var i = 0; i < waiting.Count; i++)
            {
                var group = waiting[i];
                var task = group?.CurrentTask;
                if (task == null || (int)group.Type != kind || group.IsPending || group.IsAssigned) continue;
                if (buckets._policy.TryGetPriority(task, out WorkPriority priority)) works.Add((group, kind, (int)priority));
            }
        }
        return works;
    }

    // What the member gets to, by the game's own search over the cells its auction uses, the nearest first.
    private static List<(int Work, int Rank, int Way)> Finds(SharedTaskAuction game, Offer offer, List<(TaskGroup Group, int Kind, int Priority)> works, int need, out int looked)
    {
        looked = 0;
        var found = new List<(int Work, int Rank, int Way)>();
        var priorities = game._priority?.TryCast<UnitTaskPriorityContainer>()?._priorities;
        if (priorities == null || !priorities.ContainsKey(offer.Unit.Guid) || priorities[offer.Unit.Guid] is not { } plan) return found;
        var ranks = new int?[works.Count];
        var highest = -1;
        var cells = new Dictionary<(int X, int Y), List<int>>();
        for (var i = 0; i < works.Count; i++)
        {
            if (GroupAiNearestWorkRules.TooFull(works[i].Kind, offer.Full)) continue;
            ranks[i] = GroupAiNearestWorkRules.Rank((int)plan.GetPriority((WorkType)works[i].Kind), works[i].Priority);
            if (ranks[i] is not { } rank) continue;
            highest = Math.Max(highest, rank);
            foreach (var cell in CellsOf(game, works[i].Group))
            {
                if (!cells.TryGetValue(cell, out var here)) cells[cell] = here = new List<int>();
                here.Add(i);
            }
        }
        if (cells.Count == 0) return found;
        var unit = offer.Unit.Cast<IEntity>();
        var bfs = game._taskBfsAgent._bfs;
        var state = Search(game);
        state.Initialize(unit, game._inMapData.GetLogicalPosition(offer.Unit.Guid), ++token);
        var asked = new HashSet<int>();
        var budget = GroupAiNearestWorkRules.MaxSteps;
        while (budget > 0 && bfs.TryStep(state, ref budget, out var visit))
        {
            looked++;
            var at = visit._Position_k__BackingField;
            if (!cells.TryGetValue((at.x, at.y), out var here) || !bfs.CanArrive(at, unit)) continue;
            foreach (var work in here)
                if (asked.Add(work) && Assignable(game, unit, works[work].Group)) found.Add((work, ranks[work].Value, visit._Depth_k__BackingField));
            if (GroupAiNearestWorkRules.Enough(found.ConvertAll(find => find.Rank), highest, need)) break;
        }
        return found;
    }

    // The cells the work is done from, as the game finds them.
    private static List<(int X, int Y)> CellsOf(SharedTaskAuction game, TaskGroup group)
    {
        var result = new List<(int X, int Y)>();
        var finder = game._taskBfsAgent._targetFinder;
        finder.Find(group);
        var cells = finder._targets;
        for (var i = 0; i < cells.Count; i++) result.Add((cells[i].x, cells[i].y));
        return result;
    }

    // An own search state beside the ones of the game, with one stamp per cell of the largest map.
    private static GridBFSState Search(SharedTaskAuction game)
    {
        if (search != null) return search;
        var size = game._taskBfsAgent._targetFinder._maxSize;
        return search = new GridBFSState(MapType.Dungeon, new Il2CppStructArray<int>(size.x * size.y));
    }

    private static bool Assignable(SharedTaskAuction game, IEntity unit, TaskGroup group)
    {
        asking = true;
        try { return game._assignable.IsAssignable(unit, group); }
        finally { asking = false; }
    }

    // The game's answer whether the unit may take the work, narrowed for the members offered one.
    internal static bool Allows(IEntity unit, TaskGroup group)
    {
        if (asking || offers.Count == 0 || unit == null || group == null || !offers.TryGetValue(unit.Pointer, out var offer)) return true;
        return GroupAiNearestWorkRules.Allows((int)group.Type, offer.Full, offer.Work != IntPtr.Zero, group.Pointer == offer.Work, chosen.Contains(group.Pointer));
    }

    // With each look of the formation: a unit the game found nothing for is asked again only when the map changes, so an emptied bag or a
    // work lost to somebody else would leave it idle beside released work.
    internal static void Look()
    {
        if (offers.Count == 0 || auction == null || GroupAiFormation.Fights || auction._reader?.TryCast<UnitTaskAgency>() is not { } agency) return;
        foreach (var offer in offers.Values)
        {
            var lost = offer.Work != IntPtr.Zero && !(lostLast.TryGetValue(offer.Guid, out var before) && before == offer.Work);
            if (offer.Asked || (!offer.Full && !lost) || !IsIdle(agency, offer.Unit)) continue;
            if (!GroupAiNearestWorkRules.AskAgain(offer.Full, offer.Full && IsFull(offer.Unit, auction), lost)) continue;
            offer.Asked = true;
            if (lost) lostLast[offer.Guid] = offer.Work;
            agency.SetWorkable(offer.Unit.Cast<IEntity>());
        }
    }

    private static bool IsIdle(UnitTaskAgency agency, UnitEntity unit)
    {
        var idle = agency._idleUnits;
        for (var i = 0; idle != null && i < idle.Count; i++)
            if (idle[i]?.Pointer == unit.Pointer) return true;
        return false;
    }

    private static bool IsFull(UnitEntity unit, SharedTaskAuction game)
    {
        var bag = CoreGame.Component<InventoryComponent>(unit.Cast<IEntity>());
        if (bag == null) return false;
        var weight = CoreGame.Stat(unit, StatType.Weight);
        var strength = CoreGame.Stat(unit, StatType.MaxWeight);
        var limit = LimitOf(game);
        var slot = bag.GetEmptyIndex() >= 0;
        var full = GroupAiNearestWorkRules.Full(weight, strength, limit, slot);
        var guid = unit.Guid.ToString();
        if (full ? fullLogged.Add(guid) : fullLogged.Remove(guid))
            GroupAiPolicy.Log(GroupAiNearestWorkRules.FullLine(guid, full, weight, strength, limit, slot, Tick()));
        return full;
    }

    // The player's setting for picking up, as the game's own rule reads it; negative when it knows no limit.
    private static float LimitOf(SharedTaskAuction game)
    {
        var strategies = game._assignable._strategies;
        return strategies != null && strategies.ContainsKey(WorkType.PickUp) && strategies[WorkType.PickUp]?.TryCast<PickUpDispatchStrategy>()?._pickupRule is { } rule
            ? rule.GetWeightLimit() : -1f;
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}

// A new auction of the game's shared work.
[HarmonyPatch(typeof(SharedTaskAuction), nameof(SharedTaskAuction.BeginAuction))]
internal static class GroupAiNearestWorkBeginPatch
{
    private static bool failed;

    private static void Postfix(SharedTaskAuction __instance, bool __result)
    {
        if (!__result || failed) return;
        try { GroupAiNearestWork.OnBegin(__instance); }
        catch (Exception ex)
        {
            failed = true;
            GroupAiNearestWork.Reset();
            DelversHost.Error("CORE_WORK_NEAREST_FAILED: " + ex);
        }
    }
}

// The game's question whether a unit may take a work, asked in the auction for each work the unit comes to and once more before it gets it.
[HarmonyPatch(typeof(TaskAssignableHelper), nameof(TaskAssignableHelper.IsAssignable))]
internal static class GroupAiNearestWorkAssignablePatch
{
    private static void Postfix(IEntity unit, TaskGroup taskGroup, ref bool __result)
    {
        if (__result && !GroupAiNearestWork.Allows(unit, taskGroup)) __result = false;
    }
}
