using System.Globalization;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;
#if BEPINEX
using GridAccess = global::Refactor.Tick.GridAccess;
using MoveData = global::Refactor.Tick.MoveData;
#else
using GridAccess = Il2CppRefactor.Tick.GridAccess;
using MoveData = Il2CppRefactor.Tick.MoveData;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiZones, the way the game really takes: a walk to a taken cell ends beside it, and one around an obstacle leaves the straight line.
// Before an order the free cells near a taken one are looked at (AsideZone), under way the game's own path (PathZone).
internal static partial class GroupAiZones
{
    // A one cell step takes about three times as long.
    private const long WayLookTicks = 5;

    // Per unit and cell the area its walk was turned away from: it is not sent there again while that one runs.
    private static readonly Dictionary<(string Unit, long To), (string Caster, string Skill, float Until)> turnedFrom = new();
    private static long lastWayLook;

    // An announced area is marked once more when its skill begins, so the turned walk waits for that one too.
    private static void NoteTurned(string guid, Vector2Int to, GroupAiZoneRules.Zone zone)
        => turnedFrom[(guid, GroupAiRules.CellKey(to.x, to.y))] = (zone.Caster, zone.Skill, zone.Until + GroupAiRules.HoldSeconds);

    // A few times a second while an announced area runs: walks of Core whose path leads into it are turned away.
    internal static void WatchWays(IInMapDataSupplier inMap, long tick)
    {
        if (book.Zones.Count == 0 || inMap == null || Math.Abs(tick - lastWayLook) < WayLookTicks) return;
        lastWayLook = tick;
        foreach (var side in new[] { Players, Bandits })
            if (book.AnyOwn(side, GameClock.Now)) TurnAway(inMap, side, underWay: true);
    }

    private static GroupAiZoneRules.Zone TurnedZone(string side, string guid, Vector2Int to)
        => turnedFrom.TryGetValue((guid, GroupAiRules.CellKey(to.x, to.y)), out var from) && GameClock.Now < from.Until
            ? book.OwnOf(side, from.Caster, from.Skill, GameClock.Now) : null;

    // The area one of the cells lies in, or behind, where the walk may end while the ordered cell is taken; null for none.
    private static GroupAiZoneRules.Zone AsideZone(UnitEntity unit, string side, string guid, Vector2Int at, Vector2Int to)
    {
        if (!book.AnyOwn(side, GameClock.Now) || !CoreGame.TryMapOfUnit(unit, out var map) || CoreGame.TickHandler(map)?._moveSystem is not { } moves) return null;
        var entity = unit.Cast<IEntity>();
        foreach (var end in GroupAiWayRules.Ends((at.x, at.y), (to.x, to.y), (x, y) => moves.GetGridAccess(entity, new Vector2Int(x, y)) == GridAccess.Ready))
            if (book.OnWay(side, guid, (at.x, at.y), end, GameClock.Now) is { } zone) return zone;
        return null;
    }

    // The area the path of the unit's running walk leads into; null for none and while the game has no path for it.
    private static GroupAiZoneRules.Zone PathZone(UnitEntity unit, string side, string guid)
    {
        if (!GroupAiMoveWatch.RunsOwn(unit) || !CoreGame.TryMapOfUnit(unit, out var map)) return null;
        var data = CoreGame.TickHandler(map)?._moveSystem?._context?.Paths?.PeekMoveData(unit.Cast<IEntity>());
        if (data == null) return null;
        var cells = new List<(int X, int Y)>();
        var steps = data.PathQueue?.ToArray();
        if (steps != null)
            foreach (var step in steps) cells.Add(CellOf(step));
        cells.Add(CellOf(data.BestTarget));
        var at = CoreGame.Position(unit);
        return book.OnPath(side, guid, (at.x, at.y), GroupAiWayRules.Ahead((at.x, at.y), StepOf(data), cells), GameClock.Now);
    }

    private static (int X, int Y) CellOf(Vector3 point)
    {
        var cell = VectorExtensions.ToLogicalPosition(point);
        return (cell.x, cell.y);
    }

    // The point the game last took off the path. A Nullable<Vector3>, read in place as in DelversSummons: hasValue at +0, the point at +4.
    private const string StepField = "_lastDequeued";
    private static int stepOffset = -1;

    private static (int X, int Y)? StepOf(MoveData data)
    {
        if (stepOffset < 0)
        {
            var field = IL2CPP.GetIl2CppField(Il2CppClassPointerStore<MoveData>.NativeClassPtr, StepField);
            stepOffset = field == IntPtr.Zero ? 0 : (int)IL2CPP.il2cpp_field_get_offset(field);
            Log("CORE_AI_ZONE_STEP_FIELD offset=" + stepOffset.ToString(CultureInfo.InvariantCulture));
        }
        if (stepOffset <= 0 || data.Pointer == IntPtr.Zero) return null;
        var address = data.Pointer + stepOffset;
        if (Marshal.ReadByte(address) == 0) return null;
        var point = new float[3];
        Marshal.Copy(address + SummonerRules.ValueOffset, point, 0, point.Length);
        return CellOf(new Vector3(point[0], point[1], point[2]));
    }
}
