using System.Globalization;
using HarmonyLib;
using UnityEngine;
#if BEPINEX
using BodyPartsStringDictionary = global::Refactor.BodyPartsStringDictionary;
using BodyPartsType = global::Refactor.BodyPartsType;
using IViewUpdateData = global::Refactor.View.IViewUpdateData;
using UnitVisualView = global::Refactor.View.UnitVisualView;
#else
using BodyPartsStringDictionary = Il2CppRefactor.BodyPartsStringDictionary;
using BodyPartsType = Il2CppRefactor.BodyPartsType;
using IViewUpdateData = Il2CppRefactor.View.IViewUpdateData;
using UnitVisualView = Il2CppRefactor.View.UnitVisualView;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // Lets the shield in a party member's shield hand fly to a unit within the seconds of the game's clock, only for the eye: it stays
    // worn, and the figure shows no shield until it is back. A shield already in the air flies on from where it is. When nothing
    // sends it on, it comes back by itself. False when there is no shield to show. Since API 1.24.0.
    public static bool FlyWornShield(IEntity unit, IEntity target, float seconds) => ShieldFlight.Fly(unit, target, seconds);
}

// The shields in the air. The picture is an own sprite and no thing of the game, so no save holds it.
internal static class ShieldFlight
{
    private sealed class Flight
    {
        internal UnitEntity Unit;
        internal MapType Map;
        internal string Shield;
        internal GameObject Picture;
        internal Transform Around;
        internal IEntity Target;
        internal Vector3 From;
        internal Vector3 Goal;
        internal long Thrown;
        internal long Start;
        internal int Ticks;
        internal bool Back;
    }

    private const string ShieldHandPath = "Body/Hand_Back/Equipment_Hand_Secondary";
    private static readonly Dictionary<string, Flight> flights = new(StringComparer.Ordinal);
    private static readonly HashSet<string> told = new(StringComparer.Ordinal);

    internal static bool IsAway(string unit) => flights.ContainsKey(unit);

    internal static bool Fly(IEntity entity, IEntity target, float seconds)
    {
        var unit = entity?.TryCast<UnitEntity>();
        if (unit == null || unit.IsDead || target == null || Tick is not { } now) return false;
        var id = unit.Guid.ToString();
        try
        {
            var leap = flights.TryGetValue(id, out var flight);
            if (!leap)
            {
                if ((flight = Take(unit, now)) == null) return false;
                flights[id] = flight;
            }
            flight.Target = target;
            flight.Goal = MiddleOf(target) ?? flight.Goal;
            flight.Back = false;
            Leg(flight, now, ShieldFlightRules.TicksOf(seconds));
            if (!leap) Redraw(flight);
            Tell(flight, leap ? "leap" : "off", now);
            return true;
        }
        catch (Exception ex)
        {
            Report("fly", ex);
            End(id, "failed");
            return false;
        }
    }

    // Every frame, after the game's animations.
    internal static void LateFrame()
    {
        if (flights.Count == 0) return;
        foreach (var (id, flight) in flights.ToArray())
        {
            try
            {
                if (Step(flight) is { } reason) End(id, reason);
            }
            catch (Exception ex)
            {
                Report("frame", ex);
                End(id, "failed");
            }
        }
    }

    // Another campaign: its figures are drawn anew, so only the pictures go.
    internal static void ResetCampaign()
    {
        foreach (var flight in flights.Values) Remove(flight);
        flights.Clear();
        told.Clear();
    }

    // Moves the shield; the reason when the flight is over.
    private static string Step(Flight flight)
    {
        if (Tick is not { } now || ShieldFlightRules.Overdue(now, flight.Thrown)) return "overdue";
        if (flight.Unit.IsDead) return "dead";
        if (SecondShield.DrawnInShieldHand(flight.Unit.Cast<IEntity>()) != flight.Shield) return "shield-changed";
        var hand = HandOf(flight.Unit);
        if (hand == null) return "no-figure";
        if (!flight.Picture || FigureOf(flight.Unit)?.Transform?.parent?.Pointer != flight.Around?.Pointer) return "other-place";
        var turn = flight.Picture.transform;
        if (!flight.Back && ShieldFlightRules.TurnsBack(now, flight.Start, flight.Ticks))
        {
            flight.Back = true;
            flight.Target = null;
            Leg(flight, now, ShieldFlightRules.BackTicks(Vector2.Distance(turn.position, hand.position)));
            Tell(flight, "back", now);
        }
        if (flight.Back) flight.Goal = hand.position;
        else if (MiddleOf(flight.Target) is { } middle) flight.Goal = middle;
        var progress = ShieldFlightRules.Progress(now, flight.Start, flight.Ticks);
        var at = Vector2.Lerp(flight.From, flight.Goal, progress);
        turn.position = new Vector3(at.x, at.y, turn.position.z);
        turn.rotation = Quaternion.Euler(0f, 0f, ShieldFlightRules.Angle(now, flight.Thrown));
        return flight.Back && progress >= 1f ? "home" : null;
    }

    private static void Leg(Flight flight, long now, int ticks)
    {
        flight.From = flight.Picture.transform.position;
        flight.Start = now;
        flight.Ticks = ticks;
    }

    // Takes the picture, size and place from the shield hand's own renderer, material and sorting from the figure's.
    private static Flight Take(UnitEntity unit, long now)
    {
        var shield = SecondShield.DrawnInShieldHand(unit.Cast<IEntity>());
        var figure = FigureOf(unit);
        var hand = HandOf(unit);
        var worn = hand?.GetComponent<SpriteRenderer>();
        var body = figure?.Graphic?._renderer;
        if (shield == null || worn == null || !worn.sprite || body == null || !CoreGame.TryMapOfPartyMember(unit, out var map))
        {
            var missing = shield == null ? "no-shield" : hand == null ? "no-hand" : worn == null || !worn.sprite ? "no-picture" : body == null ? "no-figure" : "no-map";
            DelversHost.Info($"CORE_SHIELD_FLIGHT step=refused unit={unit.Guid.ToString()} reason={missing}");
            return null;
        }
        var sprite = worn.sprite;
        var around = figure.Transform.parent;
        var picture = new GameObject("Delvers_ThrownShield") { layer = body.gameObject.layer };
        picture.transform.SetParent(around, false);
        picture.transform.localScale = hand.lossyScale;
        picture.transform.position = hand.position;
        var child = new GameObject("Shield") { layer = picture.layer };
        child.transform.SetParent(picture.transform, false);
        child.transform.localPosition = -sprite.bounds.center;
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = body.sharedMaterial;
        renderer.sortingLayerID = body.sortingLayerID;
        renderer.sortingOrder = body.sortingOrder + 1;
        return new Flight { Unit = unit, Map = map, Shield = shield, Picture = picture, Around = around, Goal = hand.position, Thrown = now };
    }

    private static void End(string id, string reason)
    {
        if (!flights.Remove(id, out var flight)) return;
        Remove(flight);
        try
        {
            Redraw(flight);
            DelversHost.Info($"CORE_SHIELD_FLIGHT step=end unit={id} reason={reason} at={Seconds(Tick ?? 0)} flown={Seconds((Tick ?? 0) - flight.Thrown)} open={flights.Count}");
        }
        catch (Exception ex) { Report("end", ex); }
    }

    private static void Remove(Flight flight)
    {
        if (flight.Picture) UnityEngine.Object.Destroy(flight.Picture);
    }

    // The game paints a figure into one picture, so it paints this one anew, with or without the shield (ShieldFlightLookPatch).
    private static void Redraw(Flight flight)
    {
        var map = CoreGame.TryMapOfPartyMember(flight.Unit, out var current) ? current : flight.Map;
        CoreGame.Flow?._viewDispatcher?.AddViewUpdateCall(
            new ViewEntityData(UpdateType.UnitVisualEquipChanged, map, flight.Unit.Cast<IEntity>()).Cast<IViewUpdateData>());
    }

    private static long? Tick => CoreGame.Flow?._campaignData?.TimeData?.Tick;

    private static IEntityObject FigureOf(UnitEntity unit) => BanditTint.EntityObjectOf(unit.Guid);

    private static Transform HandOf(UnitEntity unit)
        => FigureOf(unit)?.Graphic?.TryCast<UnitGraphic>()?._pivotTransform?.Find(ShieldHandPath);

    private static Vector3? MiddleOf(IEntity entity)
    {
        var body = entity == null ? null : BanditTint.EntityObjectOf(entity.Guid)?.Graphic?._renderer;
        return body != null && body.sprite ? body.bounds.center : null;
    }

    private static void Tell(Flight flight, string step, long now)
        => DelversHost.Info($"CORE_SHIELD_FLIGHT step={step} unit={flight.Unit.Guid.ToString()} target={flight.Target?.Guid.ToString() ?? "-"} shield={flight.Shield}"
            + $" at={Seconds(now)} lasts={Seconds(flight.Ticks)} cells={Vector2.Distance(flight.From, flight.Goal).ToString("0.0", CultureInfo.InvariantCulture)}");

    private static string Seconds(long ticks) => (ticks / (double)ShieldFlightRules.TicksPerSecond).ToString("0.00", CultureInfo.InvariantCulture);

    internal static void Report(string stage, Exception ex)
    {
        if (told.Add(stage)) DelversHost.Error($"CORE_SHIELD_FLIGHT_FAILED stage={stage}: {ex}");
    }
}

// The game draws a figure's equipment here: while the shield is in the air, the shield hand stays empty.
[HarmonyPatch(typeof(UnitVisualView), nameof(UnitVisualView.RefreshEquipVisual))]
internal static class ShieldFlightFigurePatch
{
    // Whether the figure drawn right now has its shield in the air; the equipment is read without the unit.
    internal static bool Away { get; private set; }

    private static void Prefix(Il2CppSystem.Guid guid) => Away = ShieldFlight.IsAway(guid.ToString());

    private static Exception Finalizer(Exception __exception)
    {
        Away = false;
        return __exception;
    }
}

[HarmonyPatch(typeof(UnitVisualView), "GetEquipInfo")]
internal static class ShieldFlightLookPatch
{
    private static void Postfix(BodyPartsStringDictionary __result)
    {
        if (!ShieldFlightFigurePatch.Away || __result == null) return;
        try { __result[BodyPartsType.Equipment_Hand_Secondary] = TreeSkillRules.None; }
        catch (Exception ex) { ShieldFlight.Report("look", ex); }
    }
}
