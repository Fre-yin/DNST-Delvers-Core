using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampHome
{
    private static CoreSaveData readFrom;
    private static Dictionary<string, (int X, int Y)> homes = new(StringComparer.Ordinal);
    private static (int MinX, int MinY, int MaxX, int MaxY)? box;
    private static int seed;
    private static float lastLook = float.NegativeInfinity;
    private static int lines;
    private static readonly HashSet<string> fought = new(StringComparer.Ordinal);
    private static readonly HashSet<string> ordered = new(StringComparer.Ordinal);

    internal static void ResetLifecycle()
    {
        readFrom = null;
        homes = new Dictionary<string, (int X, int Y)>(StringComparer.Ordinal);
        box = null;
        lastLook = float.NegativeInfinity;
        lines = 0;
        fought.Clear();
        ordered.Clear();
    }

    internal static void Reload() => readFrom = null;

    private static void Read()
    {
        var data = CoreSaveStore.Current;
        if (ReferenceEquals(readFrom, data)) return;
        readFrom = data;
        box = data?.CampBox(out seed);
        homes = data?.CampHomes() ?? new Dictionary<string, (int X, int Y)>(StringComparer.Ordinal);
        fought.Clear();
        ordered.Clear();
    }

    private static bool OnCampFloor => box != null && homes.Count > 0 && CoreGame.CurrentMap == MapType.Dungeon && seed == BanditRoomFeatureView.FloorSeed();

    internal static void OnGameTick()
    {
        Read();
        if (!OnCampFloor) return;
        var now = GameClock.Now;
        if (!GameClockRules.Elapsed(now, lastLook, BanditCampHomeRules.LookSeconds)) return;
        lastLook = now;
        var inMap = CoreGame.InMap;
        if (inMap == null) return;
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || !homes.TryGetValue(unit.Key ?? "", out var home)) continue;
            var guid = unit.Guid.ToString();
            var inCombat = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;
            if (inCombat)
            {
                fought.Add(guid);
                ordered.Remove(guid);
                continue;
            }
            var cell = inMap.GetLogicalPosition(unit.Guid);
            var at = (cell.x, cell.y);
            if (!BanditCampHomeRules.WalksHome(false, fought.Contains(guid), ordered.Contains(guid), at, home, box.Value)) continue;
            if (GroupAiZones.MustWait(unit, new Vector2Int(home.X, home.Y))) continue;
            ordered.Add(guid);
            fought.Remove(guid);
            if (!GroupAiBanditMoves.TryOrder(unit, new Vector2Int(home.X, home.Y), "camp-home")) continue;
            if (lines++ < BanditCampHomeRules.LogCap)
                DelversHost.Info(BanditCampHomeRules.Line(guid, at, home, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        }
    }

    internal static (int X, int Y)? IdleCell(UnitEntity unit, IInMapDataSupplier inMap)
    {
        Read();
        if (!OnCampFloor || unit == null || inMap == null || !homes.TryGetValue(unit.Key ?? "", out var home)) return null;
        var cell = inMap.GetLogicalPosition(unit.Guid);
        return BanditCampHomeRules.IdleCell((cell.x, cell.y), home, box.Value);
    }
}

internal static class BanditTakeoverProbe
{
    private static readonly Dictionary<string, (long Tick, string Task)> woken = new(StringComparer.Ordinal);
    private static int lines;

    internal static void ResetLifecycle()
    {
        woken.Clear();
        lines = 0;
    }

    internal static void OnWake(UnitEntity unit)
    {
        if (!CoreProbes.OneShot || unit == null || lines >= BanditTakeoverRules.LogCap) return;
        var guid = unit.Guid.ToString();
        if (woken.ContainsKey(guid)) return;
        string task;
        try { task = CoreGame.TickHandler(CoreGame.CurrentMap)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.GetTask()?.GetIl2CppType().Name ?? "-"; }
        catch (Exception ex) { task = "error:" + ex.GetType().Name; }
        woken[guid] = (CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, task);
    }

    internal static void OnDecide(UnitEntity unit)
    {
        if (!CoreProbes.OneShot || unit == null) return;
        var guid = unit.Guid.ToString();
        if (!woken.TryGetValue(guid, out var wake) || wake.Tick < 0) return;
        woken[guid] = (-1, wake.Task);
        if (lines++ < BanditTakeoverRules.LogCap)
            DelversHost.Info(BanditTakeoverRules.Line(guid, wake.Tick, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, wake.Task));
    }
}
