using System.Globalization;
#if BEPINEX
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
#else
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
#endif

namespace DungeonSettlersDelvers.Core;

// The bandages' heal in the game (BandageHealRules). It goes out as the game's heal execution, published by the effect of the game's
// ointment, so it counts like the ointment's: the wound's stage lowers it, and what is too much takes the wound's blood loss
// (HealSources). The running heals live here and in Core's save data, never in the game's part of a save. A fallen unit is not
// healed: none starts on one, and a running one ends when its unit falls.
internal static class BandageHeal
{
    private const string OintmentEffectKey = "AFFECTER_Ointment";

    private sealed class Entry
    {
        internal BandageHealRules.Running State;
        internal double Given;
    }

    private static readonly Dictionary<Guid, Entry> running = new();
    private static IExecutionPublisher publisher;

    internal static void ResetCampaign()
    {
        running.Clear();
        publisher = null;
    }

    // A bandage was put on the unit (Bandages.TakeOver).
    internal static void Start(UnitEntity unit, BandageRules.Kind kind, bool fallen)
    {
        if (unit == null) return;
        var guid = CoreGame.GuidOf(unit);
        var now = GameSeconds();
        var life = Wounds.SeeMaxLife(unit, guid);
        var next = BandageHealRules.Begin(kind, life, now);
        string result;
        if (fallen) result = "fallen";
        else if (!running.TryGetValue(guid, out var old))
        {
            running[guid] = new Entry { State = next };
            result = "start";
        }
        else if (BandageHealRules.TakesOver(old.State, next))
        {
            result = "replaces:" + Name(old.State.Kind);
            Give(unit, old, now, atOnce: true);
            End(guid, "replaced");
            running[guid] = new Entry { State = next };
        }
        else result = "keeps:" + Name(old.State.Kind);
        DelversHost.Info(string.Format(CultureInfo.InvariantCulture, "CORE_BANDAGE_HEAL unit={0:D} item={1} life={2:0} total={3:0.0} persecond={4:0.00} result={5}",
            guid, Name(kind), life, next.PerSecond * BandageHealRules.Seconds, next.PerSecond, result));
    }

    // Whether a bandage put on now would heal: no heal runs on the unit, or it takes over from the running one (Start).
    internal static bool WouldRun(UnitEntity unit, BandageRules.Kind kind)
        => unit != null && (!running.TryGetValue(CoreGame.GuidOf(unit), out var old)
            || BandageHealRules.TakesOver(old.State, BandageHealRules.Begin(kind, Wounds.SeeMaxLife(unit, CoreGame.GuidOf(unit)), GameSeconds())));

    // What the bandage put on last still heals; 0 without a running heal.
    internal static double HealLeft(Guid unit) => running.TryGetValue(unit, out var entry) ? entry.State.AmountLeft : 0;

    // Every game tick; runs after each loaded map's tick, so a unit on another map heals on too.
    internal static void OnGameTick()
    {
        if (running.Count == 0) return;
        var now = GameSeconds();
        foreach (var guid in new List<Guid>(running.Keys))
        {
            var entry = running[guid];
            if (BandageHealRules.Step(entry.State, now).Amount <= 0) continue;
            var unit = CoreGame.FindUnitOnAnyMap(guid, out _);
            if (unit == null)
            {
                // Between two maps a unit is on none for a moment.
                if (now >= entry.State.Until) End(guid, "gone");
                continue;
            }
            if (unit.IsDead || Bandages.IsFallen(unit))
            {
                End(guid, unit.IsDead ? "dead" : "fallen");
                continue;
            }
            Give(unit, entry, now, atOnce: false);
            if (entry.State.Done) End(guid, "done");
        }
    }

    private static void Give(UnitEntity unit, Entry entry, double now, bool atOnce)
    {
        var (amount, after) = BandageHealRules.Step(entry.State, now, atOnce);
        entry.State = after;
        if (!(amount > 0) || !TryMapOf(unit, out var map)) return;
        entry.Given += amount;
        var missingHead = CoreGame.Stat(unit, StatType.MaxHealthHead) - CoreGame.Stat(unit, StatType.HealthHead);
        var missingBody = CoreGame.Stat(unit, StatType.MaxHealthBody) - CoreGame.Stat(unit, StatType.HealthBody);
        // At full health no heal of 0 is shown; the blood loss still takes it.
        if (!LifebloomRules.HealsThroughGame(missingHead, missingBody))
        {
            Wounds.Overheal(unit, amount, "bandage");
            return;
        }
        publisher ??= CombatDataManager.Instance?.GetAffecterData(OintmentEffectKey)?.Cast<IExecutionPublisher>();
        GameHeal.Publish(map, publisher, unit, unit, amount);
    }

    private static void End(Guid guid, string reason)
    {
        var entry = running[guid];
        running.Remove(guid);
        DelversHost.Info(string.Format(CultureInfo.InvariantCulture, "CORE_BANDAGE_HEAL_END unit={0:D} item={1} given={2:0.0} left={3:0.0} reason={4}",
            guid, Name(entry.State.Kind), entry.Given, entry.State.Left, reason));
    }

    internal static void SyncToSave()
    {
        var left = new Dictionary<Guid, BandageHealRules.Saved>();
        foreach (var pair in running) left[pair.Key] = BandageHealRules.ToSave(pair.Value.State);
        CoreSaveStore.Current?.SetBandageHeals(left);
    }

    internal static void OnLoaded()
    {
        ResetCampaign();
        var saved = CoreSaveStore.Current?.BandageHeals();
        if (saved == null || saved.Count == 0) return;
        var now = GameSeconds();
        foreach (var pair in saved) running[pair.Key] = new Entry { State = BandageHealRules.FromSave(pair.Value, now) };
        DelversHost.Info("CORE_BANDAGE_HEAL_RESTORED units=" + saved.Count);
    }

    private static string Name(BandageRules.Kind kind) => kind.ToString().ToLowerInvariant();

    private static double GameSeconds() => (CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0) / WoundRules.TicksPerSecond;

    private static bool TryMapOf(UnitEntity unit, out MapType map)
        => CoreGame.TryMapOfPartyMember(unit, out map) || CoreGame.TryMapOfUnit(unit, out map);
}
