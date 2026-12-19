using UnityEngine;
#if BEPINEX
using CreateVFXRequest = global::Refactor.FX.CreateVFXRequest;
using IFXRequest = global::Refactor.FX.IFXRequest;
using SetOwnerVFXRequest = global::Refactor.FX.SetOwnerVFXRequest;
using SetVFXLocalPositionRequest = global::Refactor.FX.SetVFXLocalPositionRequest;
using StopVFXRequest = global::Refactor.FX.StopVFXRequest;
using VFXID = global::Refactor.FX.VFXID;
using VFXView = global::Refactor.FX.VFXView;
#else
using CreateVFXRequest = Il2CppRefactor.FX.CreateVFXRequest;
using IFXRequest = Il2CppRefactor.FX.IFXRequest;
using SetOwnerVFXRequest = Il2CppRefactor.FX.SetOwnerVFXRequest;
using SetVFXLocalPositionRequest = Il2CppRefactor.FX.SetVFXLocalPositionRequest;
using StopVFXRequest = Il2CppRefactor.FX.StopVFXRequest;
using VFXID = Il2CppRefactor.FX.VFXID;
using VFXView = Il2CppRefactor.FX.VFXView;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class WoundFx
{
    internal enum Kind { Drop, Center, Ground, Always, Spot, Body, Lying }
    internal enum Mode { Off, Pop, Loop }

    private readonly struct Placed
    {
        internal Il2CppSystem.Guid Fx { get; }
        internal MapType Map { get; }
        internal Guid Owner { get; }
        internal Kind Anchor { get; }
        internal bool Stain { get; }
        internal long Until { get; }

        internal Placed(Il2CppSystem.Guid fx, MapType map, Guid owner, Kind anchor, bool stain, long until)
        {
            Fx = fx;
            Map = map;
            Owner = owner;
            Anchor = anchor;
            Stain = stain;
            Until = until;
        }
    }

    private const float HeightBase = 1f;
    private const float HeightScale = 0.4f;
    private const int GameBloodCap = 256;
    private const int HiddenLogCap = 100;

    internal static Mode Current { get; private set; } = Mode.Pop;

    private static int counter;
    private static readonly List<Placed> timed = new();
    // The game's bleeding effects just created and not yet bound (HideGameBlood): Guid to effect id.
    private static readonly Dictionary<string, int> gameBlood = new(StringComparer.Ordinal);
    private static int hiddenLines;

    // The game's bleeding pictures hidden on a party member (HideGameBlood): their renderers switched off, by the effect's Guid.
    private sealed class Hidden
    {
        internal Guid Unit;
        internal int Id;
        internal List<Renderer> Off;
    }

    private static readonly Dictionary<string, Hidden> hidden = new(StringComparer.Ordinal);
    private static readonly Dictionary<Guid, Vector2Int> lastStain = new();
    private static readonly Dictionary<Guid, (Vector2Int Cell, long Tick)> lastSpot = new();
    private static readonly Dictionary<Guid, (Vector2Int Cell, double Seconds)> still = new();
    private static readonly HashSet<Guid> announced = new();

    internal static void ResetCampaign()
    {
        var stains = 0;
        foreach (var placed in timed)
        {
            Stop(placed);
            if (placed.Stain) stains++;
        }
        if (stains > 0) DelversHost.Info("CORE_WOUND_FX_STAINS_GONE count=" + stains + " reason=load");
        timed.Clear();
        gameBlood.Clear();
        // A hidden effect the game stops only after this reset still returns to its pool switched on.
        foreach (var entry in hidden.Values) SwitchOn(entry);
        hidden.Clear();
        hiddenLines = 0;
        lastStain.Clear();
        lastSpot.Clear();
        still.Clear();
        announced.Clear();
        skipLogged.Clear();
        groundLines = 0;
        WoundBodyArt.ResetCampaign();
    }

    internal static void Forget(Guid unit)
    {
        ShowGameBlood(unit, "closed");
        WoundBodyArt.OnWound(null, unit, WoundRules.Stage.None, false);
        lastStain.Remove(unit);
        lastSpot.Remove(unit);
        still.Remove(unit);
        announced.Remove(unit);
    }

    internal static bool TryParseMode(string text, out Mode mode)
    {
        switch (text)
        {
            case "loop": mode = Mode.Loop; return true;
            case "pop": mode = Mode.Pop; return true;
            case "off": mode = Mode.Off; return true;
            default: mode = Mode.Loop; return false;
        }
    }

    internal static void SetMode(Mode mode)
    {
        Current = mode;
        if (mode == Mode.Off)
            foreach (var unit in hidden.Values.Select(entry => entry.Unit).Distinct().ToList()) ShowGameBlood(unit, "off");
        announced.Clear();
    }

    internal static void OnTick(MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid guid, WoundRules.Stage stage, bool lying,
        double seconds, int drained, long tick)
    {
        if (Current == Mode.Off || stage == WoundRules.Stage.None) return;
        var dispatcher = CoreGame.Flow?._viewDispatcher;
        if (dispatcher == null || inMap == null || unit == null) return;
        if (Skipped(unit)) return;
        WoundBodyArt.OnWound(unit, guid, stage, lying);
        var anchor = lying ? Kind.Center : Kind.Drop;
        var here = inMap.GetLogicalPosition(unit.Guid);
        var knownStill = still.TryGetValue(guid, out var before);
        var stood = WoundRules.StillSeconds(knownStill, knownStill ? WoundRules.Cells(here.x - before.Cell.x, here.y - before.Cell.y) : 0,
            knownStill ? before.Seconds : 0, seconds);
        still[guid] = (here, stood);
        if (drained > 0)
        {
            Spots(dispatcher, map, inMap, unit, guid, stage, stood, tick);
            if (lying && WoundRules.LyingMarksAllowed(stood, CoreSettings.PoolStillSeconds)) LyingMarks(dispatcher, map, inMap, unit, guid, stage, tick);
            Trail(dispatcher, map, inMap, unit, guid, stage, lying, tick);
        }
        if (announced.Add(guid))
            DelversHost.Info($"CORE_WOUND_FX_ACTIVE unit={guid:D} stage={WoundRules.Describe(stage)} mode={Describe(Current)} anchor={Describe(anchor)}");
    }

    internal static void EndTick(HashSet<Guid> ticked, long tick)
    {
        WoundBodyArt.EndTick(ticked);
        Expire(tick);
    }

    internal static void Expire(long tick)
    {
        if (timed.Count == 0) return;
        var stains = 0;
        for (var i = timed.Count - 1; i >= 0; i--)
        {
            if (timed[i].Until > tick) continue;
            Stop(timed[i]);
            if (timed[i].Stain) stains++;
            timed.RemoveAt(i);
        }
        if (stains > 0) DelversHost.Info("CORE_WOUND_FX_STAINS_GONE count=" + stains + " reason=lifetime");
    }

    private static void Spots(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid guid, WoundRules.Stage stage,
        double stood, long tick)
    {
        var cell = inMap.GetLogicalPosition(unit.Guid);
        var known = lastSpot.TryGetValue(guid, out var last);
        var since = known ? Math.Max(0, tick - last.Tick) / WoundRules.TicksPerSecond : 0;
        var kind = WoundRules.BloodSpot(stage, known, known ? WoundRules.Cells(cell.x - last.Cell.x, cell.y - last.Cell.y) : 0, stood,
            CoreSettings.PoolStillSeconds, since);
        if (kind == null) return;
        var detail = Spot(dispatcher, map, inMap, unit, guid, tick);
        if (groundLines++ < 200) DelversHost.Info(FormattableString.Invariant($"CORE_WOUND_FX_SPOT unit={guid:D} cell={cell.x},{cell.y} still={stood:0.0} {detail} tick={tick}"));
        lastSpot[guid] = (cell, tick);
    }

    private static string Spot(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid owner, long tick)
    {
        var fx = GuidGenerator.GuidInt(unit.Guid, WoundRules.FxIndex(++counter)).Generate();
        var vfx = (VFXID)WoundRules.GroundStain(counter);
        Send(dispatcher, map, new CreateVFXRequest(fx, vfx, inMap.GetWorldPosition(unit.Guid)).Cast<IFXRequest>());
        timed.Add(new Placed(fx, map, owner, Kind.Spot, false, WoundRules.TickAfter(tick, WoundRules.SpotSeconds)));
        var count = 0;
        foreach (var placed in timed)
            if (placed.Anchor == Kind.Spot && placed.Owner == owner) count++;
        for (var i = 0; i < timed.Count && count > WoundRules.SpotMaxPerUnit; i++)
        {
            if (timed[i].Anchor != Kind.Spot || timed[i].Owner != owner) continue;
            Stop(timed[i]);
            timed.RemoveAt(i--);
            count--;
        }
        return FormattableString.Invariant($"vfx={vfx} owner=none lifetime={WoundRules.SpotSeconds:0}");
    }

    private static readonly (float X, float Y)[] MarkSpread = { (0f, 0f), (-0.14f, 0.08f), (0.12f, -0.07f) };

    private static int groundLines;

    private static void LyingMarks(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid owner,
        WoundRules.Stage stage, long tick)
    {
        var want = WoundRules.BodyMarks(stage);
        var have = 0;
        foreach (var placed in timed)
            if (placed.Anchor == Kind.Lying && placed.Owner == owner) have++;
        var at = inMap.GetWorldPosition(unit.Guid);
        for (var i = have; i < want; i++)
        {
            var fx = GuidGenerator.GuidInt(unit.Guid, WoundRules.FxIndex(++counter)).Generate();
            var vfx = (VFXID)WoundRules.BodyMarkPicture(counter);
            var spread = MarkSpread[i % MarkSpread.Length];
            Send(dispatcher, map, new CreateVFXRequest(fx, vfx, new Vector2(at.x + spread.X, at.y + spread.Y)).Cast<IFXRequest>());
            timed.Add(new Placed(fx, map, owner, Kind.Lying, false, WoundRules.TickAfter(tick, WoundRules.SpotSeconds)));
            if (groundLines++ < 200) DelversHost.Info(WoundRules.GroundLine(owner.ToString("D"), "lying", (int)vfx, i + 1, want, tick));
        }
    }

    private static void Trail(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid guid, WoundRules.Stage stage,
        bool lying, long tick)
    {
        var cell = inMap.GetLogicalPosition(unit.Guid);
        var known = lastStain.TryGetValue(guid, out var last);
        var cells = known ? WoundRules.Cells(cell.x - last.x, cell.y - last.y) : 0;
        if (!WoundRules.LeavesTrail(stage, known, cells)) return;
        var detail = Ground(dispatcher, map, inMap, unit, guid, tick);
        if (groundLines++ < 200)
            DelversHost.Info(FormattableString.Invariant($"CORE_WOUND_FX_TRAIL unit={guid:D} cell={cell.x},{cell.y} stage={WoundRules.Describe(stage)} lying={(lying ? 1 : 0)} first={(known ? 0 : 1)} {detail} tick={tick}"));
        lastStain[guid] = cell;
    }

    private static readonly HashSet<string> skipLogged = new(StringComparer.Ordinal);

    internal static bool Skipped(UnitEntity unit)
    {
        var id = unit?.Guid.ToString();
        if (!GroupAiExcluded.Has(id)) return false;
        if (skipLogged.Count < 64 && skipLogged.Add(id)) DelversHost.Info(WoundRules.FxSkipLine(id, "excluded"));
        return true;
    }

    internal static void PlayHeal(UnitEntity unit)
    {
        if (Skipped(unit)) return;
        var dispatcher = CoreGame.Flow?._viewDispatcher;
        if (dispatcher == null || unit == null || !CoreGame.TryMapOfUnit(unit, out var map)) return;
        var maps = CoreGame.Flow?._inMapDatas;
        var inMap = maps != null && maps.ContainsKey(map) ? maps[map] : null;
        if (inMap == null) return;
        Show(dispatcher, map, inMap, unit, Kind.Drop, VFXID.Heal, out _);
    }

    internal static bool TryParse(string text, out Kind kind)
    {
        switch (text)
        {
            case "drop": kind = Kind.Drop; return true;
            case "center": kind = Kind.Center; return true;
            case "ground": kind = Kind.Ground; return true;
            case "always": kind = Kind.Always; return true;
            case "spot": kind = Kind.Spot; return true;
            default: kind = Kind.Drop; return false;
        }
    }

    internal static string Play(Guid unitGuid, Kind kind)
    {
        var dispatcher = CoreGame.Flow?._viewDispatcher ?? throw new InvalidOperationException("the game's view dispatcher is not ready");
        if (!TryFind(unitGuid, out var map, out var inMap, out var unit)) throw new InvalidOperationException("unit " + unitGuid.ToString("D") + " is on no map");
        var position = inMap.GetWorldPosition(unit.Guid);
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        string detail;
        switch (kind)
        {
            case Kind.Ground:
                detail = Ground(dispatcher, map, inMap, unit, unitGuid, tick);
                break;
            case Kind.Always:
            case Kind.Spot:
                detail = Spot(dispatcher, map, inMap, unit, unitGuid, tick);
                break;
            default:
                detail = Show(dispatcher, map, inMap, unit, kind, VFXID.Bleeding, out _);
                break;
        }
        var line = FormattableString.Invariant(
            $"CORE_WOUND_FX kind={Describe(kind)} unit={unitGuid:D} map={map} pos=({position.x:0.00},{position.y:0.00}) {detail}");
        DelversHost.Info(line);
        return line;
    }

    // Bound to the unit: at the game's height (Drop) or the middle of the body (Center). The caller
    // keeps fx to stop it.
    private static string Show(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Kind anchor,
        VFXID vfx, out Il2CppSystem.Guid fx)
    {
        fx = GuidGenerator.GuidInt(unit.Guid, WoundRules.FxIndex(++counter)).Generate();
        var offset = Offset(unit, anchor, out var height);
        Send(dispatcher, map, new CreateVFXRequest(fx, vfx, inMap.GetWorldPosition(unit.Guid)).Cast<IFXRequest>());
        Send(dispatcher, map, new SetOwnerVFXRequest(fx, unit.Cast<IEntity>()).Cast<IFXRequest>());
        Send(dispatcher, map, new SetVFXLocalPositionRequest(fx, new Vector3(0f, offset, 0f)).Cast<IFXRequest>());
        return FormattableString.Invariant($"vfx={vfx} anchor={Describe(anchor)} spriteHeight={height:0.00} offset={offset:0.00}");
    }

    private static float Offset(UnitEntity unit, Kind anchor, out float height)
    {
        height = DataSheetManager.Instance?.GetUnitData(unit.Key)?.SpriteHeight ?? HeightBase;
        return anchor == Kind.Center ? 0f : (height - HeightBase) * HeightScale;
    }

    private static string Ground(ViewUpdateDispatcher dispatcher, MapType map, IInMapDataSupplier inMap, UnitEntity unit, Guid owner, long tick)
    {
        var guid = GuidGenerator.GuidInt(unit.Guid, WoundRules.FxIndex(++counter)).Generate();
        var vfx = (VFXID)WoundRules.GroundStain(counter);
        Send(dispatcher, map, new CreateVFXRequest(guid, vfx, inMap.GetWorldPosition(unit.Guid)).Cast<IFXRequest>());
        timed.Add(new Placed(guid, map, owner, Kind.Ground, true, WoundRules.TickAfter(tick, WoundRules.TrailStainSeconds)));
        var count = 0;
        foreach (var placed in timed)
            if (placed.Stain && placed.Owner == owner) count++;
        var stopped = 0;
        for (var i = 0; i < timed.Count; i++)
        {
            if (count <= WoundRules.TrailMaxStains) break;
            if (!timed[i].Stain || timed[i].Owner != owner) continue;
            Stop(timed[i]);
            timed.RemoveAt(i--);
            count--;
            stopped++;
        }
        return FormattableString.Invariant($"vfx={vfx} lifetime={WoundRules.TrailStainSeconds:0} stopped={stopped}");
    }

    // A new effect (CoreVfxPatches, VFXView.CreateVFX): the game's Bleeding and Bleeding_Always are noted until the game binds
    // them; whose they are shows only then (HideGameBlood).
    internal static void NoteGameVfx(Il2CppSystem.Guid fx, int id)
    {
        if (id != WoundRules.BleedingVfx && id != WoundRules.BleedingAlwaysVfx) return;
        if (gameBlood.Count >= GameBloodCap) gameBlood.Clear();
        gameBlood[fx.ToString()] = id;
    }

    // The game binds an effect to its owner (WoundGameBloodOwnerPatch, VFXView.SetVFXOwner): a noted bleeding picture on a party
    // member is hidden while Core's body blood shows for it (WoundRules.HidesGameBleed: combat wounds on, an open Core wound, the
    // effects on and the unit not left out). It is hidden, not stopped: its renderers are switched off and the game keeps the effect
    // and its own end. When Core's body blood ends (Forget: the wound closed, the unit died) while the game's bleeding still runs,
    // the same effect shows again (ShowGameBlood), so nothing bleeds unseen; before the game stops it, its renderers are switched
    // back on (OnGameStop), so the effect returns to the game's pool as it came.
    internal static void HideGameBlood(VFXView view, Il2CppSystem.Guid fx, IEntity owner)
    {
        if (gameBlood.Count == 0 || view == null || owner == null) return;
        if (!gameBlood.Remove(fx.ToString(), out var id)) return;
        if (!ApocalypseRules.Wounds) return;
        var unit = owner.TryCast<UnitEntity>();
        var party = unit != null && !unit.IsDead && Wounds.IsPlayer(unit);
        var bodyBlood = party && Wounds.IsOpen(CoreGame.GuidOf(unit)) && Current != Mode.Off && !Skipped(unit);
        if (!WoundRules.HidesGameBleed(id, true, party, bodyBlood)) return;
        var effect = view._vfxContainer?.GetVFX(fx);
        if (effect == null || !effect) return;
        var key = fx.ToString();
        if (hidden.ContainsKey(key)) return;
        var off = new List<Renderer>();
        var renderers = effect.GetComponentsInChildren<Renderer>(true);
        for (var i = 0; renderers != null && i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null || !r || !r.enabled) continue;
            r.enabled = false;
            off.Add(r);
        }
        hidden[key] = new Hidden { Unit = CoreGame.GuidOf(unit), Id = id, Off = off };
        if (hiddenLines++ < HiddenLogCap)
            DelversHost.Info($"CORE_WOUND_FX_GAME_HIDDEN unit={CoreGame.GuidOf(unit):D} vfx={id} renderers={off.Count}");
    }

    // Core's body blood of the unit ended: the game's bleeding pictures hidden on it show again.
    internal static void ShowGameBlood(Guid unit, string reason)
    {
        if (hidden.Count == 0) return;
        var shown = 0;
        foreach (var key in hidden.Keys.ToList())
        {
            var entry = hidden[key];
            if (entry.Unit != unit) continue;
            hidden.Remove(key);
            shown += SwitchOn(entry);
        }
        if (shown > 0 && hiddenLines++ < HiddenLogCap) DelversHost.Info($"CORE_WOUND_FX_GAME_SHOWN unit={unit:D} renderers={shown} reason={reason}");
    }

    // The game stops an effect (WoundGameBloodStopPatch, VFXView.StopVFX): at its last stack a hidden one gets its renderers back first.
    internal static void OnGameStop(VFXView view, Il2CppSystem.Guid fx)
    {
        if (hidden.Count == 0) return;
        var key = fx.ToString();
        if (!hidden.TryGetValue(key, out var entry)) return;
        if ((view?._vfxContainer?.GetStack(fx) ?? 0) > 1) return;
        hidden.Remove(key);
        SwitchOn(entry);
    }

    private static int SwitchOn(Hidden entry)
    {
        var on = 0;
        foreach (var r in entry.Off)
        {
            if (r == null || !r) continue;
            r.enabled = true;
            on++;
        }
        return on;
    }

    private static void Stop(Placed placed)
    {
        try
        {
            var dispatcher = CoreGame.Flow?._viewDispatcher;
            if (dispatcher != null) Send(dispatcher, placed.Map, new StopVFXRequest(placed.Fx).Cast<IFXRequest>());
        }
        catch (Exception ex) { ApocalypseHooks.Report("wound-fx-stop", ex); }
    }

    private static void Send(ViewUpdateDispatcher dispatcher, MapType map, IFXRequest request)
        => dispatcher.AddViewUpdateCall(new ViewFXRequestData(UpdateType.FXRequested, map, request).Cast<IViewUpdateData>());

    private static bool TryFind(Guid unitGuid, out MapType map, out IInMapDataSupplier inMap, out UnitEntity unit)
    {
        map = default;
        inMap = null;
        unit = null;
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null || unitGuid == Guid.Empty) return false;
        foreach (var pair in maps)
        {
            var units = pair.Value?.GetAllPlayerUnits(true);
            for (var i = 0; units != null && i < units.Count; i++)
            {
                if (units[i] == null || CoreGame.GuidOf(units[i]) != unitGuid) continue;
                map = pair.Key;
                inMap = pair.Value;
                unit = units[i];
                return true;
            }
        }
        return false;
    }

    private static string Describe(Kind kind) => kind switch
    {
        Kind.Center => "center",
        Kind.Ground => "ground",
        Kind.Always => "always",
        Kind.Spot => "spot",
        _ => "drop"
    };

    private static string Describe(Mode mode) => mode switch
    {
        Mode.Pop => "pop",
        Mode.Off => "off",
        _ => "loop"
    };
}
