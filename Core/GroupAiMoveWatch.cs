using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiMoveWatch
{
    private sealed class Order
    {
        internal UnitEntity Unit;
        internal string Guid;
        internal bool Player;
        internal MapType Map;
        internal Vector2Int From;
        internal Vector2Int To;
        internal int StartDistance;
        internal string Reason;
        internal string Path;
        internal IntPtr TaskPointer;
        internal long Tick;
        internal long LastTick;
        internal double Budget;
        internal double SlowestSpeed = 1.0;
        internal int Deadline;
        internal int Moved;
        internal string Task = "-";
        internal bool Own;
        internal bool Seen;
        internal string By = "-";
        internal bool Probed;
        internal int Waits;
        internal int Stops;
    }

    private const int LogCap = 2000;

    private static readonly Dictionary<string, Order> orders = new(StringComparer.Ordinal);
    private static readonly HashSet<string> lastUnmoved = new(StringComparer.Ordinal);
    private static readonly OwnTasks ownTasks = new();
    private static long lastTick = -1;
    private static int logLines;
    private static int warnings;

    internal static void Reset()
    {
        orders.Clear();
        lastUnmoved.Clear();
        ownTasks.Clear();
        lastTick = -1;
        logLines = warnings = 0;
    }

    internal static void Start(UnitEntity unit, bool player, MapType map, Vector2Int to, string reason, string path, IntPtr task)
    {
        var inMap = CoreGame.InMapOf(map);
        if (unit == null || inMap == null) return;
        var guid = unit.Guid.ToString();
        var from = inMap.GetLogicalPosition(unit.Guid);
        var tick = Tick();
        if (orders.TryGetValue(guid, out var open)) Finish(open, from, "replaced", tick);
        // Only a party member's order passes the game's DirectOrder; the bandits' go another way and would crowd the party's out.
        if (player) ownTasks.Add(task, GameClock.Now);
        var startDistance = GroupAiRules.Distance(from.x, from.y, to.x, to.y);
        orders[guid] = new Order
        {
            Unit = unit,
            Guid = guid,
            Player = player,
            Map = map,
            From = from,
            To = to,
            StartDistance = startDistance,
            Reason = string.IsNullOrEmpty(reason) ? "-" : reason,
            Path = path,
            TaskPointer = task,
            Tick = tick,
            LastTick = tick,
            Deadline = GroupAiRules.MoveDeadlineTicks(startDistance)
        };
    }

    internal static bool TakeOwnTask(IntPtr task) => ownTasks.Take(task, GameClock.Now);

    internal static bool Holds(UnitEntity unit, bool count = false)
    {
        var o = Open(unit);
        if (o == null) return false;
        if (count) o.Waits++;
        return true;
    }

    // The game's own step toward the hostile while the unit's order runs (CoreUnitMovePatch for the bandits,
    // GroupAiFormationHoldPatch for the party with the group AI): held back and counted (stops=).
    internal static bool Stops(UnitEntity unit)
    {
        var o = Open(unit);
        if (o == null) return false;
        o.Stops++;
        return true;
    }

    internal static bool Unmoved(UnitEntity unit)
    {
        var o = Open(unit);
        return o != null && o.Moved == 0 && Tick() - o.Tick >= GroupAiRules.MoveProbeTicks;
    }

    internal static bool LastUnmoved(string guid) => guid != null && lastUnmoved.Contains(guid);

    internal static void End(UnitEntity unit, string result)
    {
        if (unit == null || !orders.TryGetValue(unit.Guid.ToString(), out var o)) return;
        var inMap = CoreGame.InMapOf(o.Map);
        Finish(o, inMap != null ? inMap.GetLogicalPosition(o.Unit.Guid) : o.From, result, Tick());
        orders.Remove(o.Guid);
    }

    internal static string Fields(string guid)
        => guid != null && orders.TryGetValue(guid, out var o)
            ? GroupAiRules.MoveOrderFields(o.From.x, o.From.y, o.Path, o.Deadline, o.Tick)
            : "";

    // Every game tick (postfix of TickFlowHandler.Tick; once per tick however many maps tick).
    internal static void OnGameTick()
    {
        if (orders.Count == 0) return;
        var tick = Tick();
        if (tick == lastTick) return;
        lastTick = tick;
        List<string> done = null;
        foreach (var pair in orders)
        {
            var o = pair.Value;
            var at = o.From;
            string result;
            try
            {
                result = Look(o, tick, ref at);
            }
            catch (Exception ex)
            {
                result = "failed";
                if (warnings++ < GroupAiRules.WarningCap) DelversHost.Warning("CORE_AI_MOVE_WATCH_FAILED unit=" + o.Guid + ": " + ex.Message);
            }
            if (result == null) continue;
            Finish(o, at, result, tick);
            (done ??= new List<string>()).Add(pair.Key);
        }
        if (done != null)
            foreach (var key in done) orders.Remove(key);
    }

    private static Order Open(UnitEntity unit)
    {
        if (unit == null || orders.Count == 0 || !orders.TryGetValue(unit.Guid.ToString(), out var o)) return null;
        return GroupAiRules.MoveHolds(true, (long)o.Budget, o.Deadline) ? o : null;
    }

    private static string Look(Order o, long tick, ref Vector2Int at)
    {
        if (o.Unit == null || o.Unit.IsDead) return "dead";
        var inMap = CoreGame.InMapOf(o.Map);
        if (inMap == null) return "gone";
        at = inMap.GetLogicalPosition(o.Unit.Guid);
        o.Moved = Math.Max(o.Moved, GroupAiRules.Distance(o.From.x, o.From.y, at.x, at.y));
        var speed = GroupAiRules.MoveSpeedFactor(CoreGame.Stat(o.Unit, StatType.MovementSpeedPerModifier));
        o.SlowestSpeed = Math.Min(o.SlowestSpeed, speed);
        o.Budget += speed * Math.Max(0, tick - o.LastTick);
        o.LastTick = tick;
        var current = BrainTask(o);
        var own = current != null && o.TaskPointer != IntPtr.Zero && current.Pointer == o.TaskPointer;
        if (own) o.Seen = true;
        if (!o.Probed && tick - o.Tick >= GroupAiRules.MoveProbeTicks)
        {
            o.Probed = true;
            o.Task = NameOf(current);
            o.Own = own;
        }
        var lost = o.Seen && !own;
        if (lost) o.By = NameOf(current);
        var distance = GroupAiRules.Distance(at.x, at.y, o.To.x, o.To.y);
        return GroupAiRules.MoveResult(distance, o.StartDistance, (long)o.Budget, o.Deadline, o.Moved, Held(o.Unit), lost, o.Reason == "dodge");
    }

    private static void Finish(Order o, Vector2Int at, string result, long tick)
    {
        if (result == "arrived" || result == "held" || o.Moved > 0) lastUnmoved.Remove(o.Guid);
        else lastUnmoved.Add(o.Guid);
        if (logLines++ >= LogCap) return;
        DelversHost.Info(GroupAiRules.MoveDoneLine(o.Player, o.Guid, o.From.x, o.From.y, o.To.x, o.To.y, at.x, at.y,
            result, o.Reason, o.Path, o.Moved, tick - o.Tick, o.Task, o.Own, o.By, o.Waits, o.Stops, o.SlowestSpeed, tick));
    }

    private static Il2CppSystem.Object BrainTask(Order o)
    {
        var brain = CoreGame.TickHandler(o.Map)?._taskSystem?._performers?.GetEntityBrain(o.Unit.Cast<IEntity>());
        return brain != null ? brain.GetTask() : null;
    }

    private static string NameOf(Il2CppSystem.Object task) => task != null ? task.GetIl2CppType().Name : "none";

    internal static bool IsHeld(UnitEntity unit) => unit != null && Held(unit);

    internal static string HeldWhy(UnitEntity unit)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null) return "-";
        var why = new List<string>();
        if (affecters.HasCategory(AffecterCategory.Stun)) why.Add("stun");
        if (affecters.HasCategory(AffecterCategory.Bondage)) why.Add("bondage");
        if (affecters.HasCategory(AffecterCategory.Unconscious)) why.Add("unconscious");
        if (affecters.Has(ReviveSnapshots.DeadlyKey)) why.Add("deadly");
        return why.Count == 0 ? "-" : string.Join("+", why);
    }

    private static bool Held(UnitEntity unit)
    {
        var affecters = CoreGame.Affecters(unit);
        return affecters != null
            && (affecters.HasCategory(AffecterCategory.Stun) || affecters.HasCategory(AffecterCategory.Bondage)
                || affecters.HasCategory(AffecterCategory.Unconscious));
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
