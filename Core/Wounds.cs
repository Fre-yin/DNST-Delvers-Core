using System.Globalization;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class Wounds
{
    internal const string BleedingKey = "AFFECTER_Bleeding";
    internal const string PortalHealKey = "AFFECTER_PortalHeal";
    internal const string BedSleepKey = "AFFECTER_BedSleep";
    internal const string BossKey = "AFFECTER_BossMonster";
    internal const string EliteKey = "AFFECTER_EliteMonster";

    private const float DrainLogSeconds = 30f;

    private static readonly HashSet<Guid> open = new();
    private static readonly Dictionary<Guid, double> carry = new();
    private static readonly Dictionary<Guid, double> drainedTotal = new();
    private static readonly Dictionary<Guid, double> drainedHead = new();
    private static readonly WoundSignQueue<MapType> signs = new();
    private static readonly Dictionary<Guid, float> lastDrainLog = new();
    private static readonly Dictionary<Guid, long> lastJumpTick = new();
    private static readonly Dictionary<Guid, double> forcedRoll = new();
    private static readonly HashSet<Guid> ticked = new();
    private static long lastTick = -1;

    // Units at near-death in the last tick; one that left it alive was rescued (CheckRescues).
    private const string SevereDamageKey = "AFFECTER_SevereDamage";
    private static readonly WoundRescues rescues = new();

    private const int HealCutLogCap = 5000;
    private static readonly Dictionary<Guid, HealCut> healCuts = new();
    private static int healCutLines;

    private sealed class HealCut
    {
        internal WoundRules.Stage Stage;
        internal double Factor;
        internal double Before;
        internal double After;
        internal double Buffer;
        internal int Heals;
    }

    internal static bool AnyOpen => open.Count > 0;
    internal static IReadOnlyCollection<Guid> OpenUnits => open;
    internal static bool IsOpen(Guid unit) => unit != Guid.Empty && open.Contains(unit);

    internal static void ResetCampaign()
    {
        BandageOtherWatch.ResetLifecycle();
        open.Clear();
        carry.Clear();
        drainedTotal.Clear();
        drainedHead.Clear();
        signs.Clear();
        lastDrainLog.Clear();
        lastJumpTick.Clear();
        forcedRoll.Clear();
        WoundFloor.ResetCampaign();
        healCuts.Clear();
        healCutLines = 0;
        healLines = 0;
        soon.Clear();
        later.Clear();
        waitLogged.Clear();
        regenLogged.Clear();
        rescues.Clear();
        lastTick = -1;
        WoundFx.ResetCampaign();
    }

    internal static void OnLoaded()
    {
        ResetCampaign();
        var data = CoreSaveStore.Current;
        if (data == null) return;
        foreach (var unit in data.WoundedUnits())
        {
            open.Add(unit);
            signs.Mark(unit);
        }
        EndOnCorpses();
        MarkParty();
        if (open.Count == 0) return;
        DelversHost.Info("CORE_WOUND_RESTORED units=" + open.Count);
        if (ApocalypseRules.Wounds) return;
        foreach (var unit in open.ToList()) Close(unit, "option");
    }

    private static void MarkParty()
    {
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return;
        foreach (var pair in maps)
        {
            var units = pair.Value?.GetAllPlayerUnits(false);
            for (var i = 0; units != null && i < units.Count; i++)
                if (units[i] != null && !units[i].IsDead) signs.Mark(CoreGame.GuidOf(units[i]));
        }
    }

    // A save from before the death hook can hold a dead party member with a wound or the game's bleeding: it ends now.
    private static void EndOnCorpses()
    {
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return;
        foreach (var pair in maps)
        {
            var units = pair.Value?.GetAllPlayerUnits(true);
            for (var i = 0; units != null && i < units.Count; i++)
            {
                if (units[i] == null || !units[i].IsDead) continue;
                try { OnDeath(pair.Key, units[i], "load"); }
                catch (Exception ex) { ApocalypseHooks.Report("wound-death", ex); }
            }
        }
    }

    internal static double Buffer(Guid unit) => CoreSaveStore.Current?.WoundBuffer(unit) ?? 0;

    internal static WoundRules.Stage Stage(Guid unit) => StageAt(unit, Buffer(unit));

    internal static WoundRules.Stage StageAt(Guid unit, double buffer)
        => WoundRules.StageOf(buffer, MaxLife(unit), CoreSaveStore.Current?.IsWoundFatal(unit) == true);

    internal static bool IsFatal(Guid unit) => Stage(unit) == WoundRules.Stage.Fatal;

    // The unit's whole health (body + head), remembered per unit; 0 before Core saw it (WoundRules.DefaultMaxLife then).
    private static readonly Dictionary<Guid, double> maxLife = new();

    internal static double MaxLife(Guid unit) => maxLife.TryGetValue(unit, out var max) ? max : 0;

    internal static double SeeMaxLife(UnitEntity unit, Guid guid)
    {
        var max = CoreGame.Stat(unit, StatType.MaxHealthBody) + CoreGame.Stat(unit, StatType.MaxHealthHead);
        if (max > 0 && !float.IsNaN(max) && !float.IsInfinity(max)) maxLife[guid] = max;
        return MaxLife(guid);
    }

    // Bleeding stacks landed on a party member (WoundHitPatch); only where wounds exist. The
    // game's stacks count first, then the roll (WoundRules.RollOf) with the chances of the
    // dungeon floor (WoundFloorRules); the attacker decides the elite factor.
    internal static void Hit(UnitEntity unit, int stacks, IEntity attacker)
    {
        if (stacks <= 0 || unit == null || unit.IsDead || !ApocalypseRules.Wounds || !IsPlayer(unit)) return;
        var guid = CoreGame.GuidOf(unit);
        var max = SeeMaxLife(unit, guid);
        var landed = WoundRules.Hit(Buffer(guid), stacks);
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        var since = lastJumpTick.TryGetValue(guid, out var last) ? (tick - last) / WoundRules.TicksPerSecond : double.PositiveInfinity;
        var level = WoundFloor.LevelFor(unit);
        var rolled = WoundRules.RollOf(NextRollValue(guid), IsEliteOrBoss(attacker), WoundFloorRules.Of(level));
        var roll = WoundRules.Limit(rolled, since);
        if (roll == WoundRules.Roll.Jump) lastJumpTick[guid] = tick;
        var after = WoundRules.AfterRoll(landed, roll, max);
        Set(guid, after, "hit");
        soon.Add(guid);
        if (roll == WoundRules.Roll.None) return;
        DelversHost.Info($"CORE_WOUND_ROLL unit={guid:D} roll={WoundRules.Describe(roll)} stacks={WoundRules.Stacks(landed)}->{WoundRules.Stacks(after)}"
            + " source=" + (attacker?.Key ?? "none") + (rolled != roll ? " cooldown=yes" : "") + " level=" + level);
    }

    private static double NextRollValue(Guid unit)
    {
        if (!forcedRoll.TryGetValue(unit, out var value)) return CoreRandom.Next01(CoreRandomRules.Wounds, unit);
        forcedRoll.Remove(unit);
        return value;
    }

    private static bool IsEliteOrBoss(IEntity attacker)
    {
        var affecters = CoreGame.Affecters(attacker?.TryCast<UnitEntity>());
        return affecters != null && (affecters.Has(BossKey) || affecters.Has(EliteKey));
    }

    internal static void ForceRoll(Guid unit, double? value)
    {
        if (value is { } v) forcedRoll[unit] = v;
        else
        {
            forcedRoll.Remove(unit);
            lastJumpTick.Remove(unit);
        }
    }

    internal static void Set(Guid unit, double buffer, string reason)
    {
        var data = CoreSaveStore.Current;
        if (data == null || unit == Guid.Empty) return;
        var before = data.WoundBuffer(unit);
        data.SetWoundBuffer(unit, buffer);
        var after = data.WoundBuffer(unit);
        if (before <= 0 && after > 0)
        {
            drainedTotal[unit] = 0;
            drainedHead[unit] = 0;
        }
        if (before <= 0 && after > 0 && reason == "hit") FirstHints.Request(FirstHintText.Wounds);
        if (after > 0) open.Add(unit);
        else
        {
            open.Remove(unit);
            carry.Remove(unit);
            lastDrainLog.Remove(unit);
            WoundFx.Forget(unit);
            if (before > 0) WoundTooltip.Refresh();
        }
        if (WoundRules.Stacks(before) != WoundRules.Stacks(after) || StageAt(unit, before) != StageAt(unit, after))
        {
            signs.Mark(unit);
            soon.Add(unit);
        }
        if (after <= 0) waitLogged.Remove(unit);
        if (reason == "drain" && after > 0 && StageAt(unit, before) == StageAt(unit, after)
            && lastDrainLog.TryGetValue(unit, out var last) && Time.unscaledTime - last < DrainLogSeconds) return;
        if (reason == "drain") lastDrainLog[unit] = Time.unscaledTime;
        Log(unit, after, after > 0 ? reason : "closed", after > 0 ? null : reason);
    }

    internal static void Close(Guid unit, string reason)
    {
        if (Buffer(unit) <= 0) return;
        Set(unit, 0, reason);
    }

    // A party member is saved (source: "scroll", "rescue", "firstaid" or "serum"): the wound closes
    // and the game's bleeding goes with it, the effect at once.
    internal static void ClearAll(UnitEntity unit, string source)
    {
        if (unit == null || !(ApocalypseRules.Wounds || IsOpen(CoreGame.GuidOf(unit))) || !CoreGame.TryMapOfPartyMember(unit, out var map)) return;
        var guid = CoreGame.GuidOf(unit);
        var buffer = Buffer(guid);
        var affecters = CoreGame.Affecters(unit);
        var bleeding = affecters != null && affecters.Has(BleedingKey) ? affecters.GetStack(BleedingKey) : 0;
        if (bleeding > 0)
            CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), BleedingKey, -bleeding, 0f, false, null).Cast<IApplyData>());
        Close(guid, source);
        rescues.Closed(guid);
        signs.Mark(guid);
        SyncNow(unit);
        DelversHost.Info($"CORE_WOUND_CLEARED source={source} unit={guid:D} stacks={WoundRules.Stacks(buffer)}->0 bleeding={bleeding}->0");
    }

    internal static void OnDeath(MapType map, UnitEntity unit, string source)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null) return;
        var guid = CoreGame.GuidOf(unit);
        var party = IsPlayer(unit);
        var buffer = party ? Buffer(guid) : 0;
        var bleeding = affecters.Has(BleedingKey) ? affecters.GetStack(BleedingKey) : 0;
        var effects = new List<(string Key, int Stacks)>();
        foreach (var key in new[] { WoundText.LightKey, WoundText.DeepKey, WoundText.HeavyKey, WoundText.FatalKey })
            if (affecters.Has(key) && affecters.GetStack(key) > 0) effects.Add((key, affecters.GetStack(key)));
            else if (signs.IsWaiting(guid)) effects.Add((key, 0));
        var effectStacks = effects.Sum(effect => effect.Stacks);
        if (!WoundRules.EndsAtDeath(buffer, bleeding, effectStacks) && effects.Count == 0) return;
        if (bleeding > 0) RemoveBleeding(map, unit, bleeding);
        foreach (var (key, _) in effects)
            CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), key, -WoundSignQueue<MapType>.RemoveAll, 0f, false, null).Cast<IApplyData>());
        if (party)
        {
            Close(guid, source);
            signs.Forget(guid);
            soon.Remove(guid);
            WoundFx.Forget(guid);
        }
        DelversHost.Info(WoundRules.DeathLine(guid.ToString("D"), source, party, buffer, bleeding, effectStacks));
    }

    // A heal on a wounded body (WoundHealPatch): the amount the game should apply. The buffer part
    // is taken right away.
    internal static float Heal(UnitEntity unit, float amount, bool from, bool execution, bool staffEased = false)
    {
        var guid = CoreGame.GuidOf(unit);
        SeeMaxLife(unit, guid);
        var buffer = Buffer(guid);
        var stage = StageAt(guid, buffer);
        if (stage == WoundRules.Stage.None) return amount;
        var kind = WoundRules.KindOf(from, execution, CoreGame.Affecters(unit)?.Has(PortalHealKey) == true);
        var current = CoreGame.Stat(unit, StatType.HealthBody);
        var max = CoreGame.Stat(unit, StatType.MaxHealthBody);
        var wound = WoundRules.HealFactor(stage, buffer, MaxLife(guid));
        var factor = BossEffectRules.EasedHealFactor(wound, staffEased && kind == WoundRules.HealKind.Sourced);
        if (factor != wound)
            BossEffects.Line("overgrowth-ease", unit.Cast<IEntity>(), FormattableString.Invariant($"factor={wound:0.###}->{factor:0.###}"));
        var (heal, taken) = WoundRules.Heal(stage, kind, amount, float.IsNaN(current) ? 0 : current, float.IsNaN(max) ? 0 : max, factor);
        if (taken > 0) Set(guid, buffer - taken, kind == WoundRules.HealKind.Portal ? "portal" : "heal");
        if (kind == WoundRules.HealKind.Sourced) NoteHealCut(guid, stage, amount, heal, taken, factor);
        LogHeal(guid, "body", SourceOf(from, execution), kind, stage, amount, heal, max - current, taken,
            kind == WoundRules.HealKind.Sourced ? factor : double.NaN);
        return (float)heal;
    }

    private const int HealLogCap = 3000;
    private const float RegenLogSeconds = 10f;
    private static int healLines;
    private static readonly Dictionary<Guid, float> regenLogged = new();

    internal static void LogHeadBlocked(UnitEntity unit, float amount)
    {
        var guid = CoreGame.GuidOf(unit);
        LogHeal(guid, "head", "none", WoundRules.HealKind.Regeneration, Stage(guid), amount, 0,
            CoreGame.Stat(unit, StatType.MaxHealthHead) - CoreGame.Stat(unit, StatType.HealthHead), 0);
    }

    // What a heal with a source gives beyond full health (the game capped it, or Lifebloom at full
    // health): it takes the buffer, like the overheal of WoundRules.Heal.
    internal static void Overheal(UnitEntity unit, double amount, string source)
    {
        var guid = CoreGame.GuidOf(unit);
        if (!IsOpen(guid) || !(amount > 0)) return;
        var buffer = Buffer(guid);
        var stage = StageAt(guid, buffer);
        if (stage == WoundRules.Stage.None) return;
        var max = CoreGame.Stat(unit, StatType.MaxHealthBody);
        if (float.IsNaN(max)) max = 0;
        var factor = WoundRules.HealFactor(stage, buffer, MaxLife(guid));
        var (_, taken) = WoundRules.Heal(stage, WoundRules.HealKind.Sourced, amount, max, max, factor);
        if (taken > 0) Set(guid, buffer - taken, "overheal");
        LogHeal(guid, "over", source, WoundRules.HealKind.Sourced, stage, amount, 0, max - CoreGame.Stat(unit, StatType.HealthBody), taken, factor);
    }

    private static string SourceOf(bool from, bool execution) => execution ? "exec" : from ? "from" : "none";

    private static void LogHeal(Guid guid, string stat, string source, WoundRules.HealKind kind, WoundRules.Stage stage,
        double amountIn, double amountOut, double room, double taken, double factor = double.NaN)
    {
        if (kind == WoundRules.HealKind.Regeneration)
        {
            var now = Time.realtimeSinceStartup;
            if (regenLogged.TryGetValue(guid, out var at) && now - at < RegenLogSeconds) return;
            regenLogged[guid] = now;
        }
        if (healLines++ >= HealLogCap) return;
        DelversHost.Info(WoundRules.HealLine(guid.ToString("D"), stat, source, kind, stage, amountIn, amountOut, room, taken,
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, factor));
    }

    private static void NoteHealCut(Guid guid, WoundRules.Stage stage, double before, double after, double buffer, double factor)
    {
        if (!healCuts.TryGetValue(guid, out var cut)) healCuts[guid] = cut = new HealCut();
        cut.Stage = stage;
        cut.Factor = factor;
        cut.Before += before;
        cut.After += after;
        cut.Buffer += buffer;
        cut.Heals++;
    }

    private static void FlushHealCuts()
    {
        if (healCuts.Count == 0) return;
        foreach (var pair in healCuts)
        {
            if (healCutLines++ >= HealCutLogCap) break;
            var cut = pair.Value;
            DelversHost.Info($"CORE_WOUND_HEAL_CUT unit={pair.Key:D} stage={cut.Stage} factor={cut.Factor.ToString("0.00", CultureInfo.InvariantCulture)}"
                + $" heals={cut.Heals} before={cut.Before.ToString("0.0", CultureInfo.InvariantCulture)} after={cut.After.ToString("0.0", CultureInfo.InvariantCulture)}"
                + $" buffer={cut.Buffer.ToString("0.0", CultureInfo.InvariantCulture)}");
        }
        healCuts.Clear();
    }

    // The game's refill of the head when a unit goes down (WoundHealPatch, before it is applied): a lethal wound grows by it
    // (WoundRules.FatalRecovery). CORE_WOUND_FATAL_RECOVERY unit= added= buffer= life= (life after the refill).
    internal static void OnFallRefill(UnitEntity unit, float amount, bool sourced)
    {
        var guid = CoreGame.GuidOf(unit);
        var head = CoreGame.Stat(unit, StatType.HealthHead);
        var added = WoundRules.FatalRecovery(IsFatal(guid), head, sourced, amount);
        if (!(added > 0)) return;
        var buffer = Buffer(guid) + added;
        Set(guid, buffer, "fall");
        var life = Math.Max(0, head) + added + Math.Max(0, CoreGame.Stat(unit, StatType.HealthBody));
        DelversHost.Info(FormattableString.Invariant($"CORE_WOUND_FATAL_RECOVERY unit={guid:D} added={added:0.0} buffer={buffer:0.0} life={life:0.0}"));
    }

    internal static bool BlocksHeadRegeneration(UnitEntity unit)
        => WoundRules.BlocksHeadRegeneration(Stage(CoreGame.GuidOf(unit)), CoreGame.Stat(unit, StatType.HealthBody),
            CoreGame.Stat(unit, StatType.HealthHead), CoreGame.Affecters(unit)?.Has(PortalHealKey) == true);

    internal static void Tick()
    {
        var data = CoreSaveStore.Current;
        var maps = CoreGame.Flow?._inMapDatas;
        var time = CoreGame.Flow?._campaignData?.TimeData;
        if (data == null || maps == null || time == null) return;
        var tick = time.Tick;
        var seconds = lastTick >= 0 && tick >= lastTick ? (tick - lastTick) / WoundRules.TicksPerSecond : 0;
        lastTick = tick;
        ticked.Clear();
        FlushHealCuts();
        if (open.Count > 0 || signs.AnyMarked)
        {
            if (seconds > 60) seconds = 0;
            foreach (var pair in maps)
            {
                var units = pair.Value?.GetAllPlayerUnits(false);
                for (var i = 0; units != null && i < units.Count; i++)
                {
                    var unit = units[i];
                    if (unit == null || unit.IsDead) continue;
                    var guid = CoreGame.GuidOf(unit);
                    if (open.Contains(guid))
                    {
                        if (MaxLife(guid) == 0) signs.Mark(guid);
                        SeeMaxLife(unit, guid);
                        var drained = DrainOne(pair.Key, unit, guid, seconds);
                        CheckFatal(pair.Key, unit, guid);
                        if (open.Contains(guid)) ticked.Add(guid);
                        try
                        {
                            var lying = WoundRules.IsLying(CoreGame.Affecters(unit)?.Has(ReviveSnapshots.DeadlyKey) == true, GroupAiBandits.IsDowned(unit));
                            WoundFx.OnTick(pair.Key, pair.Value, unit, guid, Stage(guid), lying, seconds, drained, tick);
                        }
                        catch (Exception ex) { ApocalypseHooks.Report("wound-fx", ex); }
                    }
                    if (!LookAtSign(pair.Key, unit, guid)) soon.Add(guid);
                }
            }
        }
        if (ApocalypseRules.Wounds) CheckRescues();
        try { BandageOtherWatch.Look(); }
        catch (Exception ex) { ApocalypseHooks.Report("bandage-other-watch", ex); }
        try { WoundFx.EndTick(ticked, tick); }
        catch (Exception ex) { ApocalypseHooks.Report("wound-fx", ex); }
    }

    // A party member that was at near-death (severe damage or deadly) in the last tick and is no longer, alive, was rescued: its wound
    // and bleeding end (ClearAll), unless the rescue itself closed them already.
    private static void CheckRescues()
    {
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return;
        rescues.Begin();
        foreach (var pair in maps)
        {
            var units = pair.Value?.GetAllPlayerUnits(false);
            for (var i = 0; units != null && i < units.Count; i++)
            {
                var unit = units[i];
                if (unit == null || unit.IsDead) continue;
                var affecters = CoreGame.Affecters(unit);
                if (affecters == null) continue;
                var guid = CoreGame.GuidOf(unit);
                if (!rescues.Look(guid, affecters.Has(SevereDamageKey) || affecters.Has(ReviveSnapshots.DeadlyKey))) continue;
                var bleeding = affecters.Has(BleedingKey) ? affecters.GetStack(BleedingKey) : 0;
                if (Buffer(guid) > 0 || bleeding > 0) ClearAll(unit, "rescue");
            }
        }
        rescues.End();
    }

    private static readonly HashSet<Guid> soon = new();

    internal static void OnGameTick()
    {
        if (soon.Count == 0) return;
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null)
        {
            soon.Clear();
            return;
        }
        foreach (var pair in maps)
        {
            var units = pair.Value?.GetAllPlayerUnits(false);
            for (var i = 0; units != null && i < units.Count && soon.Count > 0; i++)
            {
                var unit = units[i];
                if (unit == null || unit.IsDead) continue;
                var guid = CoreGame.GuidOf(unit);
                if (!soon.Remove(guid)) continue;
                if (open.Contains(guid))
                {
                    SeeMaxLife(unit, guid);
                    CheckFatal(pair.Key, unit, guid);
                }
                if (!LookAtSign(pair.Key, unit, guid)) later.Add(guid);
            }
        }
        soon.Clear();
        soon.UnionWith(later);
        later.Clear();
    }

    private static readonly HashSet<Guid> later = new();

    // The queue of this handler's map just ran (before anything else of Core's tick puts new changes in it).
    internal static void OnQueueRan(TickFlowHandler ran)
    {
        if (!signs.AnyWaiting || ran == null) return;
        var handlers = CoreGame.Flow?._tickFlowHandlers;
        if (handlers == null) return;
        foreach (var pair in handlers)
            if (pair.Value != null && pair.Value.Pointer == ran.Pointer) signs.Ran(pair.Key);
    }

    // Brings a marked unit's sign in step with its wound; false while an earlier change of it is still on its way.
    private static bool LookAtSign(MapType map, UnitEntity unit, Guid guid)
    {
        if (!signs.IsMarked(guid)) return true;
        var handler = CoreGame.TickHandler(map);
        if (handler == null || !signs.MayLook(guid, !handler.HasPendingForcedEvents)) return false;
        signs.Looked(guid, map, SyncEffect(map, unit, guid));
        return true;
    }

    private static readonly HashSet<Guid> waitLogged = new();

    // The lethal wound (WoundRules.BecomesFatal): it begins when the buffer covers the health left (by default only from
    // heavy on), takes the game's bleeding stacks into the buffer at 10 health each and stays until the wound closes.
    // While it lasts, new bleeding stacks are counted by Hit and taken off the game's bleeding here. CORE_WOUND_FATAL
    // event=enter|absorb.
    // After a bandage: a lethal wound whose buffer no longer covers the health left ends, and the stage follows the thresholds
    // again (WoundRules.LeavesFatal). CORE_WOUND_FATAL event=leave.
    internal static void LeaveFatal(UnitEntity unit, Guid guid)
    {
        var data = CoreSaveStore.Current;
        if (data == null || unit == null || !data.IsWoundFatal(guid)) return;
        var body = CoreGame.Stat(unit, StatType.HealthBody);
        var head = CoreGame.Stat(unit, StatType.HealthHead);
        var life = Math.Max(0f, body) + Math.Max(0f, head);
        var buffer = Buffer(guid);
        if (!WoundRules.LeavesFatal(buffer, life)) return;
        data.SetWoundFatal(guid, false);
        signs.Mark(guid);
        DelversHost.Info(FormattableString.Invariant(
            $"CORE_WOUND_FATAL unit={guid:D} event=leave to={WoundRules.Describe(Stage(guid))} life={life:0} buffer={buffer:0.0}"));
    }

    private static void CheckFatal(MapType map, UnitEntity unit, Guid guid)
    {
        var data = CoreSaveStore.Current;
        var buffer = Buffer(guid);
        if (data == null || !(buffer > 0)) return;
        var affecters = CoreGame.Affecters(unit);
        var bleeding = affecters != null && affecters.Has(BleedingKey) ? affecters.GetStack(BleedingKey) : 0;
        if (data.IsWoundFatal(guid))
        {
            if (bleeding <= 0) return;
            RemoveBleeding(map, unit, bleeding);
            DelversHost.Info($"CORE_WOUND_FATAL unit={guid:D} event=absorb bleeding={bleeding}->0 buffer={buffer.ToString("0.0", CultureInfo.InvariantCulture)}");
            return;
        }
        var body = CoreGame.Stat(unit, StatType.HealthBody);
        var head = CoreGame.Stat(unit, StatType.HealthHead);
        if (float.IsNaN(body) || float.IsNaN(head)) return;
        var life = Math.Max(0f, body) + Math.Max(0f, head);
        if (!WoundRules.BecomesFatal(buffer, MaxLife(guid), life, CoreSettings.FatalFromHeavyOnly))
        {
            if (buffer >= Math.Max(0f, body) && StageAt(guid, buffer) == WoundRules.Stage.Heavy && waitLogged.Add(guid))
                DelversHost.Info($"CORE_WOUND_FATAL unit={guid:D} event=wait buffer={buffer.ToString("0.0", CultureInfo.InvariantCulture)}"
                    + $" body={body.ToString("0.0", CultureInfo.InvariantCulture)} head={head.ToString("0.0", CultureInfo.InvariantCulture)}"
                    + $" max={MaxLife(guid).ToString("0", CultureInfo.InvariantCulture)}");
            return;
        }
        var from = StageAt(guid, buffer);
        data.SetWoundFatal(guid, true);
        if (bleeding > 0) RemoveBleeding(map, unit, bleeding);
        var after = WoundRules.TakeOver(buffer, bleeding);
        signs.Mark(guid);
        Set(guid, after, "fatal");
        DelversHost.Info($"CORE_WOUND_FATAL unit={guid:D} event=enter from={WoundRules.Describe(from)} life={life.ToString("0", CultureInfo.InvariantCulture)}"
            + $" max={MaxLife(guid).ToString("0", CultureInfo.InvariantCulture)} bleeding={bleeding}->0"
            + $" buffer={buffer.ToString("0.0", CultureInfo.InvariantCulture)}->{after.ToString("0.0", CultureInfo.InvariantCulture)}");
    }

    private static void RemoveBleeding(MapType map, UnitEntity unit, int stacks)
        => CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), BleedingKey, -stacks, 0f, false, null).Cast<IApplyData>());

    internal static void SyncNow(UnitEntity unit)
    {
        var guid = CoreGame.GuidOf(unit);
        if (!signs.IsMarked(guid) || !CoreGame.TryMapOfPartyMember(unit, out var map)) return;
        if (!LookAtSign(map, unit, guid)) soon.Add(guid);
    }

    private static int DrainOne(MapType map, UnitEntity unit, Guid guid, double seconds)
    {
        var buffer = Buffer(guid);
        var stage = StageAt(guid, buffer);
        var affecters = CoreGame.Affecters(unit);
        carry.TryGetValue(guid, out var rest);
        var points = WoundRules.Drain(stage, affecters?.Has(BedSleepKey) == true, seconds, ref rest);
        carry[guid] = rest;
        if (points <= 0) return 0;
        points = (int)Math.Min(points, Math.Ceiling(buffer));
        var stat = WoundRules.DrainsHead(CoreGame.Stat(unit, StatType.HealthBody)) ? StatType.HealthHead : StatType.HealthBody;
        CoreGame.Apply(map, new StatusApplyData(unit.Cast<IEntity>(), stat, -points, (StatusApplyPersistence)0).Cast<IApplyData>());
        drainedTotal[guid] = (drainedTotal.TryGetValue(guid, out var total) ? total : 0) + points;
        if (stat == StatType.HealthHead) drainedHead[guid] = (drainedHead.TryGetValue(guid, out var head) ? head : 0) + points;
        Set(guid, buffer - points, "drain");
        return points;
    }

    private static bool SyncEffect(MapType map, UnitEntity unit, Guid guid)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null) return false;
        ReviveEffects.Ensure();
        var changed = false;
        var stacks = WoundRules.Stacks(Buffer(guid));
        var stage = Stage(guid);
        foreach (var key in new[] { WoundText.LightKey, WoundText.DeepKey, WoundText.HeavyKey, WoundText.FatalKey })
        {
            var want = key == EffectKey(stage) ? WoundRules.EffectStacks(stage, stacks) : 0;
            var have = affecters.Has(key) ? affecters.GetStack(key) : 0;
            if (want == have) continue;
            CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), key, want - have, 0f, false, null).Cast<IApplyData>());
            changed = true;
        }
        return changed;
    }

    internal static string EffectKey(WoundRules.Stage stage) => stage switch
    {
        WoundRules.Stage.Light => WoundText.LightKey,
        WoundRules.Stage.Deep => WoundText.DeepKey,
        WoundRules.Stage.Heavy => WoundText.HeavyKey,
        WoundRules.Stage.Fatal => WoundText.FatalKey,
        _ => null
    };

    internal static bool IsWoundEffect(string key)
        => key == WoundText.LightKey || key == WoundText.DeepKey || key == WoundText.HeavyKey || key == WoundText.FatalKey;

    internal static string Status(Guid unit)
    {
        var buffer = Buffer(unit);
        if (!(buffer > 0)) return "none";
        var stacks = WoundRules.Stacks(buffer);
        return "stage=" + WoundRules.Describe(StageAt(unit, buffer)) + " stacks=" + stacks
            + " buffer=" + buffer.ToString("0.0", CultureInfo.InvariantCulture)
            + " drained=" + DrainedTotal(unit).ToString("0", CultureInfo.InvariantCulture)
            + " head=" + (drainedHead.TryGetValue(unit, out var head) ? head : 0).ToString("0", CultureInfo.InvariantCulture);
    }

    internal static double DrainedTotal(Guid unit) => drainedTotal.TryGetValue(unit, out var total) ? total : 0;

    internal static string StatusLine(UnitEntity unit)
    {
        if (unit == null || !AnyOpen) return null;
        var guid = CoreGame.GuidOf(unit);
        var buffer = Buffer(guid);
        var stage = StageAt(guid, buffer);
        if (stage == WoundRules.Stage.None) return null;
        var name = "<color=" + WoundText.Colour(stage) + ">" + MenuText.Pick(WoundText.Name(stage)) + "</color>";
        return string.Format(CultureInfo.InvariantCulture, MenuText.Pick(WoundText.StatusLine), name,
            Math.Ceiling(buffer).ToString("0", CultureInfo.InvariantCulture));
    }

    internal static bool IsPlayer(UnitEntity unit) => CoreGame.TryMapOfPartyMember(unit, out _);

    private static void Log(Guid unit, double buffer, string reason, string cause)
    {
        var stacks = WoundRules.Stacks(buffer);
        DelversHost.Info($"CORE_WOUND unit={unit:D} stack={stacks} stage={WoundRules.Describe(StageAt(unit, buffer))}"
            + " buffer=" + buffer.ToString("0.0", CultureInfo.InvariantCulture) + " reason=" + reason
            + (cause != null ? " by=" + cause : "")
            + (reason == "closed" ? " drained=" + DrainedTotal(unit).ToString("0", CultureInfo.InvariantCulture)
                + " head=" + (drainedHead.TryGetValue(unit, out var head) ? head : 0).ToString("0", CultureInfo.InvariantCulture) : ""));
    }
}
