using System.Globalization;
#if BEPINEX
using CreateVFXRequest = global::Refactor.FX.CreateVFXRequest;
using IFXRequest = global::Refactor.FX.IFXRequest;
using SetDurationVFXRequest = global::Refactor.FX.SetDurationVFXRequest;
using StopVFXRequest = global::Refactor.FX.StopVFXRequest;
using VFXID = global::Refactor.FX.VFXID;
#else
using CreateVFXRequest = Il2CppRefactor.FX.CreateVFXRequest;
using IFXRequest = Il2CppRefactor.FX.IFXRequest;
using SetDurationVFXRequest = Il2CppRefactor.FX.SetDurationVFXRequest;
using StopVFXRequest = Il2CppRefactor.FX.StopVFXRequest;
using VFXID = Il2CppRefactor.FX.VFXID;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    internal static readonly GroundEffectRegistry GroundEffectKinds = CoreRegistries.Track(new GroundEffectRegistry());

    // Makes an effect of the mod one that a place gives. Since API 1.26.0.
    public static IDisposable RegisterGroundEffect(string packId, DelversGroundEffect ground)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return GroundEffectKinds.Register(packId, ground);
        }
    }

    // Lays the effect on the cell the unit stands on. The place stays there for its seconds whatever happens to the unit, and ends with
    // the floor and with loading. False when the effect is not registered or the unit is on no loaded map. Since API 1.26.0.
    public static bool PlaceGroundEffect(string effect, IEntity unit) => GroundEffects.Lay(effect, unit);
}

// The effects on places in the game, looked at with every tick of its clock.
internal static class GroundEffects
{
    private const int FxSalt = 0x6700;
    private const int AllStacks = -9999;
    private static readonly MapType[] maps = { MapType.Base, MapType.Dungeon };
    private static readonly GroundEffectBook book = new();
    private static readonly Dictionary<GroundEffectBook.Place, Il2CppSystem.Guid> pictures = new();
    private static long lastTick = -1;
    private static int counter;

    internal static void ResetCampaign()
    {
        book.Clear();
        pictures.Clear();
        lastTick = -1;
    }

    // No place outlasts loading, so an effect from the save would have none around it.
    internal static void OnLoaded()
    {
        var kinds = DelversCoreRuntime.GroundEffectKinds.Snapshot();
        if (kinds.Length == 0) return;
        foreach (var map in maps)
            foreach (var unit in CoreGame.PlayerUnits(map, false))
                foreach (var kind in kinds) TakeOff(map, unit, kind.Effect);
    }

    internal static bool Lay(string effect, IEntity entity)
    {
        var unit = entity?.TryCast<UnitEntity>();
        if (unit == null || effect == null || !DelversCoreRuntime.GroundEffectKinds.TryGet(effect, out var ground) || Now is not { } now
            || !CoreGame.TryMapOfUnit(unit, out var map) || CoreGame.InMapOf(map) is not { } inMap || FloorOf((int)map) is not { } floor)
        {
            DelversHost.Warning($"CORE_GROUND_EFFECT_REFUSED effect={effect}");
            return false;
        }
        var cell = inMap.GetLogicalPosition(unit.Guid);
        var place = book.Add(ground, (int)map, floor, (cell.x, cell.y), now);
        DelversHost.Info($"CORE_GROUND_EFFECT step=laid effect={effect} map={map} cell={cell.x},{cell.y} cells={place.Cells.Count} seconds={Seconds(place.End - now)} by={unit.Guid.ToString()}");
        try { Show(place, ground, map, unit, cell); }
        catch (Exception ex) { DelversHost.Warning("CORE_GROUND_EFFECT_PICTURE_FAILED: " + ex.Message); }
        return true;
    }

    internal static void OnGameTick()
    {
        if (book.Idle || Now is not { } now || now == lastTick) return;
        lastTick = now;
        foreach (var place in book.TakeEnded(now, FloorOf)) End(place, now);
        var units = new Dictionary<string, (MapType Map, UnitEntity Unit)>(StringComparer.Ordinal);
        var members = new List<GroundEffectBook.Member>();
        foreach (var map in maps)
        {
            if (CoreGame.InMapOf(map) is not { } inMap) continue;
            foreach (var unit in CoreGame.PlayerUnits(map, true))
            {
                if (unit.Faction != FactionType.Player || !string.IsNullOrEmpty(DelversSummons.SummonerGuid(unit.Cast<IEntity>()))) continue;
                var id = unit.Guid.ToString();
                if (!units.TryAdd(id, (map, unit))) continue;
                var cell = unit.IsDead ? default : inMap.GetLogicalPosition(unit.Guid);
                members.Add(new GroundEffectBook.Member(id, (int)map, cell.x, cell.y, !unit.IsDead));
            }
        }
        foreach (var change in book.Step(now, members))
        {
            var (map, unit) = units[change.Id];
            if (change.Ticks > 0)
                CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), change.Effect, 1, GroundEffectRules.SecondsOf(change.Ticks), true, null).Cast<IApplyData>());
            else TakeOff(map, unit, change.Effect);
            DelversHost.Info($"CORE_GROUND_EFFECT step={(change.Ticks > 0 ? "in" : "out")} effect={change.Effect} unit={change.Id} left={Seconds(change.Ticks)} tick={now}");
        }
    }

    private static void TakeOff(MapType map, UnitEntity unit, string effect)
    {
        if (!unit.IsDead && CoreGame.Affecters(unit)?.Has(effect) == true)
            CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), effect, AllStacks, 0f, false, null).Cast<IApplyData>());
    }

    // Which floor a map shows now; null while it is not loaded.
    private static int? FloorOf(int map)
        => CoreGame.InMapOf((MapType)map) == null ? null : (MapType)map == MapType.Dungeon ? BanditRoomFeatureView.DungeonSeed() : 0;

    private static long? Now => CoreGame.Flow?._campaignData?.TimeData?.Tick;

    private static void Show(GroundEffectBook.Place place, DelversGroundEffect ground, MapType map, UnitEntity unit, UnityEngine.Vector2Int cell)
    {
        if (string.IsNullOrEmpty(ground.Picture)) return;
        if (!Enum.TryParse<VFXID>(ground.Picture, out var picture))
        {
            DelversHost.Warning("CORE_GROUND_EFFECT_PICTURE_UNKNOWN name=" + ground.Picture);
            return;
        }
        var guid = GuidGenerator.GuidInt(unit.Guid, FxSalt + ++counter).Generate();
        Send(map, new CreateVFXRequest(guid, picture, VectorExtensions.ToWorldPosition(cell)).Cast<IFXRequest>());
        Send(map, new SetDurationVFXRequest(guid, ground.Seconds).Cast<IFXRequest>());
        pictures[place] = guid;
    }

    // A picture ends by itself with its seconds; one whose place ended earlier is taken away.
    private static void End(GroundEffectBook.Place place, long now)
    {
        DelversHost.Info($"CORE_GROUND_EFFECT step=end effect={place.Effect} early={(now < place.End ? 1 : 0)} tick={now}");
        if (!pictures.Remove(place, out var guid) || now >= place.End) return;
        try { Send((MapType)place.Map, new StopVFXRequest(guid).Cast<IFXRequest>()); }
        catch (Exception ex) { DelversHost.Warning("CORE_GROUND_EFFECT_PICTURE_FAILED stop: " + ex.Message); }
    }

    private static void Send(MapType map, IFXRequest request)
        => CoreGame.Flow?._viewDispatcher?.AddViewUpdateCall(new ViewFXRequestData(UpdateType.FXRequested, map, request).Cast<IViewUpdateData>());

    private static string Seconds(long ticks) => GroundEffectRules.SecondsOf(ticks).ToString("0.00", CultureInfo.InvariantCulture);
}
