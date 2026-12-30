using System.Globalization;
using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using TargetType = global::Refactor.Combat.TargetType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiBandits
{
    internal enum Kit
    {
        None,
        Blade,
        Guard,
        Archer,
        Healer,
        Spear,
        Sword,
        WaterMage,
        FireMage
    }

    internal static bool IsMelee(Kit kit) => kit is Kit.Blade or Kit.Guard or Kit.Spear or Kit.Sword;

    internal sealed class Choice
    {
        internal string Skill = "";
        internal IEntity Target;
        internal string Rule = "";
        internal Vector2Int? Cell;
    }

    private static Choice NewChoice(string skill, IEntity target, string rule) => new Choice { Skill = skill, Target = target, Rule = rule };

    private sealed class Figure
    {
        internal UnitEntity Unit;
        internal string Guid = "";
        internal float Share;
        internal Vector2Int Position;
        internal int Distance;
        internal bool Player;
    }

    private sealed class Slot
    {
        internal string Key = "";
        internal SkillTableData Data;
        internal ActiveSkill_Base Skill;
        internal string State = "";
        internal float CooldownLeft;

        internal bool Free => State == "free";
    }

    private sealed class Situation
    {
        internal UnitEntity Unit;
        internal IInMapDataSupplier InMap;
        internal string Guid = "";
        internal Kit Kit;
        internal string BasicAttack = "";
        internal readonly List<Slot> Slots = new();
        internal readonly List<Figure> Allies = new();
        internal readonly List<Figure> Hostiles = new();
        internal Figure Self;
        internal IEntity CombatTarget;
        internal IEntity Focus;
        internal bool GlobalCooldown;
        internal float GlobalCooldownLeft;
        internal CombatState State;
        internal Figure Healer;
        internal Figure Guard;
        internal Figure HealerAttacker;
        internal bool AttackerByDamage;
        internal bool Protecting;
        internal Figure Taunter;
        internal List<Figure> Downed;
        internal string FinishReason;
        internal string SkippedSkill;
        internal string SkippedAlly;
        internal string SkippedFlag;

        internal Figure LowestAlly
        {
            get
            {
                Figure lowest = null;
                foreach (var ally in Allies)
                    if (lowest == null || ally.Share < lowest.Share) lowest = ally;
                return lowest;
            }
        }

        internal Figure ClosestHostile
        {
            get
            {
                Figure closest = null;
                foreach (var hostile in Hostiles)
                    if (closest == null || hostile.Distance < closest.Distance) closest = hostile;
                return closest;
            }
        }

        internal IEntity Intended => Focus ?? CombatTarget ?? ClosestHostile?.Unit.Cast<IEntity>();

        internal Slot Find(string key)
        {
            foreach (var slot in Slots)
                if (slot.Key == key) return slot;
            return null;
        }

        internal Vector2Int PositionOf(IEntity entity)
        {
            try
            {
                return InMap.GetLogicalPosition(entity.Guid);
            }
            catch (Exception)
            {
                return Self.Position;
            }
        }
    }

    internal const float EmergencyShare = 0.35f;

    internal const float FormationSeconds = 5f;
    internal const int FormationBehind = 2;
    internal const int ArcherBehind = 1;
    internal const float FormationWindowSeconds = 3f;

    internal static bool ProtectHealer = true;

    private static readonly Dictionary<string, float> holdSince = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> buffUntil = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, float> formationSince = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> combatSince = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> ruleCounts = new(StringComparer.Ordinal);
    private static int decisions;
    private static int holds;
    private static int dodges;
    private static int friendlyFireSkips;
    private static int announcedCast;
    private static int announcedDropped;

    private static bool basicOnlySetting;
    private static bool basicOnlyLogged;

    private static bool gcdSeenWritten;

    internal static string Status()
    {
        var sorted = new List<KeyValuePair<string, int>>(ruleCounts);
        sorted.Sort(CompareRuleCounts);
        var parts = new List<string>();
        foreach (var rule in sorted) parts.Add(rule.Key + ":" + rule.Value.ToString(CultureInfo.InvariantCulture));
        return string.Format(CultureInfo.InvariantCulture, "decisions={0} holds={1} dodges={2} friendlyFireSkips={3} announcedCast={4} announcedDropped={5} taunted={6} rules={7}",
            decisions, holds, dodges, friendlyFireSkips, announcedCast, announcedDropped, taunted, parts.Count == 0 ? "-" : string.Join(",", parts));
    }

    private static int CompareRuleCounts(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
    {
        var byCount = b.Value.CompareTo(a.Value);
        if (byCount == 0) return string.CompareOrdinal(a.Key, b.Key);
        return byCount;
    }

    internal static void Reset()
    {
        kits.Clear();
        holdSince.Clear();
        ResetOwnAreas();
        buffUntil.Clear();
        healers.Clear();
        ironCladFight.Clear();
        kiteSince.Clear();
        seedUpgradeNotes.Clear();
        kiteSkips.Clear();
        pulled.Clear();
        stunnedAfterPull.Clear();
        ResetOffensive();

        taunts.Clear();
        healerShares.Clear();
        watched.Clear();
        ownPulls.Clear();
        lastWatchTick = -1;
        taunted = 0;
        tauntFactor = CoreSettings.Number(GroupAiRules.TauntFactorKey) ?? GroupAiRules.TauntFactorDefault;
        tauntBreakDrop = CoreSettings.Number(GroupAiRules.TauntBreakDropKey) ?? GroupAiRules.TauntBreakDropDefault;
        tauntBreakBelow = CoreSettings.Number(GroupAiRules.TauntBreakBelowKey) ?? GroupAiRules.TauntBreakBelowDefault;
        slowMinTargets = GroupAiRules.SlowMinTargets(CoreSettings.Number(GroupAiRules.SlowMinTargetsKey));
        BanditSlowRing.Reset(GroupAiRules.SlowSeconds(CoreSettings.Number(GroupAiRules.SlowSecondsKey)));
        BanditVines.Reset();
        BanditSpearPierce.Reset();
        BanditSolarBloom.Reset();
        BanditPassives.Reset();
        BanditEffectProbe.Reset();
        supportSince.Clear();
        BanditGroupWake.Reset();
        healBelow = GroupAiRules.HealerHealBelow(CoreSettings.Number(GroupAiRules.HealerHealBelowKey));
        formationSince.Clear();
        combatSince.Clear();
        ruleCounts.Clear();
        healerHits.Clear();
        protectTarget.Clear();
        protectHeld.Clear();
        skipLogged.Clear();
        finishLogged.Clear();
        tickSkipped.Clear();
        coneLogged.Clear();
        healPaths.Clear();
        arrivals.Clear();
        finishDownedAlways = CoreSettings.FinishDownedAlways;
        spareDownedInCone = CoreSettings.SpareDownedInCone;
        areaIgnoresDowned = CoreSettings.AreaIgnoresDowned;
        areaValueLogged.Clear();
        LogSkillValues();
        chaseCells = GroupAiRules.ChaseCells(CoreSettings.Number(GroupAiRules.ChaseCellsKey));
        basicOnlySetting = CoreSettings.BanditsBasicOnly;
        basicOnlyLogged = false;
        gcdSeenWritten = false;
        decisions = holds = dodges = friendlyFireSkips = logLines = warnings = 0;
        announcedCast = announcedDropped = 0;
        ResetSeedStay();
        ResetTraits();
        ResetCombos();
        BanditSummons.Reset();
    }

    internal static void FightOver(string guid)
    {
        combatSince.Remove(guid);
        offensiveFightStart.Remove(guid);
        arrivals.Remove(guid);
        BanditGroupWake.Forget(guid);
    }

    internal static (string Skill, IEntity Target, string Rule, Vector2Int? Cell) Decide(UnitEntity unit, IInMapDataSupplier inMap)
    {
        try
        {
            if (unit == null || inMap == null) return ("", null, "bandit-nounit", null);
            if (CoreGame.TryMapOfUnit(unit, out var passiveMap)) BanditPassives.Check(unit, passiveMap);
            var kit = KitOf(unit);
            if (kit == Kit.None) return ("", null, "bandit-nokit", null);
            if (GroupAiZones.TryDodge(GroupAiZones.Bandits, unit, inMap, CombatTargetOf(unit), IsMelee(kit)))
            {
                dodges++;
                return ("", null, "bandit-dodge", null);
            }
            if (GroupAiMoveWatch.Holds(unit))
            {
                if (kit != Kit.Healer || !GroupAiRules.HealerBreaksMove(GroupAiMoveWatch.Unmoved(unit), ClosestHostileDistance(unit, inMap)))
                    return ("", null, "bandit-moving", null);
                GroupAiMoveWatch.End(unit, "threat");
            }
            var s = Build(unit, inMap, kit);
            if (s == null) return ("", null, "bandit-idle", null);
            decisions++;
            NoteGlobalCooldown(s);
            NoteFightDecision(s.State == CombatState.InCombat);
            BanditStatsProbe.Unit(kit.ToString(), unit);
            BanditStatsProbe.Attack(unit);
            BanditSerrated.ResetOldPenalty(unit);
            ReportCombo(s);
            var comboMoment = HoldCombo(s);
            var choice = FollowCombo(s) ?? SeedStay(s) ?? (kit switch
            {
                Kit.Blade => Blade(s),
                Kit.Guard => Guard(s),
                Kit.Archer => Archer(s),
                Kit.Healer => Healer(s),
                Kit.Spear => Spear(s),
                Kit.Sword => Sword(s),
                Kit.WaterMage => WaterMage(s),
                Kit.FireMage => FireMage(s),
                _ => null
            }) ?? Basic(s, "bandit-basic");
            if (choice.Rule != GroupAiRules.HoldRule) DropArrival(s, choice.Rule);
            if (spareDownedInCone) choice = SpareDownedInCone(s, choice);
            if (GroupAiRules.DropsSkill(BasicOnlyNow(), choice.Skill)) choice = Basic(s, GroupAiRules.BasicOnlyRule);
            choice = HoldBackBasic(s, choice, comboMoment);
            choice = StartCombo(s, choice);
            NoteComboChoice(s, choice);
            ruleCounts[choice.Rule] = ruleCounts.TryGetValue(choice.Rule, out var count) ? count + 1 : 1;
            NoteFinishChoice(s, choice);
            var chosen = choice.Skill.Length > 0 ? s.Find(choice.Skill) : null;
            if (chosen?.Data != null && chosen.Data.TargetType == TargetType.SelfTarget && chosen.Data.Duration > 0f)
                buffUntil[s.Guid + "|" + chosen.Key] = GameClock.Now + chosen.Data.Duration;
            var slots = new List<string>();
            foreach (var slot in s.Slots) slots.Add(GroupAiRules.Short(slot.Key) + ":" + slot.State);
            var lowest = s.LowestAlly;
            Log(GroupAiRules.BanditRuleLine(s.Guid, s.Kit.ToString(), choice.Rule, choice.Skill, TargetText(s, choice.Target),
                s.Self.Share, lowest?.Share ?? 1f, s.Hostiles.Count - DownedAmongHostiles(s), s.Downed?.Count ?? 0,
                s.Focus != null ? s.Focus.Guid.ToString() : "-", s.GlobalCooldown, s.State.ToString(), string.Join("+", slots),
                s.SkippedSkill, s.SkippedAlly, s.SkippedFlag, lowest?.Guid ?? "-", Tick()));
            return (choice.Skill, choice.Target, choice.Rule, choice.Cell);
        }
        catch (Exception ex)
        {
            Warn("CORE_AI_BANDIT_FAILED: " + ex);
            return ("", null, "bandit-error", null);
        }
    }

    private static Choice Formation(Situation s) => Formation(s, FormationBehind);

    private static Choice Formation(Situation s, int behind)
    {
        if (!ProtectHealer || s.Guard == null) return null;
        var now = GameClock.Now;
        var inCombat = s.State == CombatState.InCombat;
        var since = now;
        if (inCombat && !combatSince.TryGetValue(s.Guid, out since))
        {
            since = now;
            combatSince[s.Guid] = now;
        }
        if (s.Taunter != null && !GroupAiRules.TauntAllows(s.Kit == Kit.Healer, "move")) return null;
        if (inCombat && (GameClockRules.Since(now, since) > FormationWindowSeconds || s.HealerAttacker != null)) return null;
        var closest = s.ClosestHostile;
        if (closest == null) return null;
        if (formationSince.TryGetValue(s.Guid, out var last) && !GameClockRules.Elapsed(now, last, FormationSeconds)) return null;
        var tile = new Vector2Int(s.Guard.Position.x + behind * Math.Sign(s.Guard.Position.x - closest.Position.x),
            s.Guard.Position.y + behind * Math.Sign(s.Guard.Position.y - closest.Position.y));
        if (tile == s.Self.Position || tile == s.Guard.Position || GroupAiZones.MustWait(s.Unit, tile)) return null;
        try
        {
            if (!GroupAiGround.Takes(s.InMap, tile.x, tile.y)) return null;
        }
        catch (Exception)
        {
            return null;
        }
        formationSince[s.Guid] = now;
        if (!GroupAiBanditMoves.TryOrder(s.Unit, tile, "formation", s.InMap)) return null;
        return NewChoice("", null, "formation");
    }

    private static Choice Damage(Situation s, string prefix, params string[] order)
    {
        var intended = s.Intended;
        var redeemed = Redeem(s, prefix, order, out var waitingOn);
        if (redeemed != null) return redeemed;
        foreach (var key in order)
        {
            var slot = s.Find(key);
            if (slot == null || !slot.Free || slot.Data == null) continue;
            if (slot.Data.AffectTarget is AffectTarget.SingleAlly or AffectTarget.MultipleAlly) continue;
            IEntity target;
            Vector2Int at;
            if (slot.Data.TargetType == TargetType.SelfTarget)
            {
                if (BuffRunning(s, slot) || PassesAround(s, slot, waitingOn)) continue;
                target = s.Self.Unit.Cast<IEntity>();
                at = s.Self.Position;
            }
            else
            {
                if (intended == null) continue;
                target = intended;
                at = s.PositionOf(intended);
                if (!GroupAiRules.InRange(GroupAiSituation.Distance(s.Self.Position, at), slot.Data.Range) || PassesAtTarget(s, slot)) continue;
            }
            if (areaIgnoresDowned ? AreaLoses(s, slot, at, order) : HitsDowned(s, slot, at)) continue;
            if (GroupAiRules.CanHitAllies((int)slot.Data.AffectTarget))
            {
                if (slot.Key == waitingOn) return Basic(s, GroupAiRules.RuleFor(prefix + "-wait", slot.Key));
                switch (CheckArea(s, slot, at))
                {
                    case GroupAiRules.AreaPhase.Wait:
                        return Basic(s, GroupAiRules.RuleFor(prefix + "-wait", slot.Key));
                    case GroupAiRules.AreaPhase.Skip:
                        continue;
                }
            }
            return NewChoice(slot.Key, target, GroupAiRules.RuleFor(prefix, slot.Key));
        }
        return Basic(s, prefix + "-basic");
    }

    private static Choice Redeem(Situation s, string prefix, string[] order, out string waitingOn)
    {
        waitingOn = null;
        var start = s.Guid + "|";
        string key = null;
        foreach (var pending in holdSince.Keys)
        {
            if (!pending.StartsWith(start, StringComparison.Ordinal)) continue;
            key = pending;
            break;
        }
        if (key == null) return null;
        var skill = key.Substring(start.Length);
        if (Array.IndexOf(order, skill) < 0) return null;
        var slot = s.Find(skill);
        var ready = slot != null && slot.Free && slot.Data != null;
        IEntity target = null;
        var at = s.Self.Position;
        var hasTarget = false;
        var inRange = false;
        if (ready)
        {
            if (slot.Data.TargetType == TargetType.SelfTarget)
            {
                target = s.Self.Unit.Cast<IEntity>();
                hasTarget = inRange = !DropsAround(s, slot);
            }
            else
            {
                target = s.Intended;
                hasTarget = target != null;
                if (hasTarget)
                {
                    at = s.PositionOf(target);
                    inRange = GroupAiRules.InRange(GroupAiSituation.Distance(s.Self.Position, at), slot.Data.Range);
                }
            }
        }
        var blocker = GroupAiRules.RedeemBlocker(ready, true, hasTarget, inRange);
        if (blocker == null && !areaIgnoresDowned && HitsDowned(s, slot, at)) blocker = "downed";
        if (blocker == null && areaIgnoresDowned && AreaLoses(s, slot, at, order)) blocker = "value";
        if (blocker != null)
        {
            holdSince.Remove(key);
            GroupAiZones.Clear(s.Guid, skill);
            announcedDropped++;
            Log(GroupAiRules.AnnouncedLine(GroupAiZones.Bandits, s.Guid, skill, blocker, Tick()));
            return null;
        }
        switch (CheckArea(s, slot, at))
        {
            case GroupAiRules.AreaPhase.Wait:
                waitingOn = skill;
                return null;
            case GroupAiRules.AreaPhase.Skip:
                return null;
        }
        announcedCast++;
        Log(GroupAiRules.AnnouncedLine(GroupAiZones.Bandits, s.Guid, skill, null, Tick()));
        return NewChoice(skill, target, GroupAiRules.RuleFor(prefix, skill));
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;

    private static Choice Basic(Situation s, string rule)
    {
        var skipping = s.Downed != null && s.FinishReason == null;
        var current = skipping && s.CombatTarget != null ? s.Hostiles.Find(h => h.Guid == s.CombatTarget.Guid.ToString()) : null;
        var closest = skipping ? s.ClosestHostile : null;
        var pick = GroupAiRules.BasicTargetPick(s.Focus?.Guid.ToString(), current?.Guid, current != null, closest?.Guid);
        IEntity target = s.Focus;
        if (target == null && pick != null) target = (current != null && pick == current.Guid ? current : closest)?.Unit.Cast<IEntity>();
        return NewChoice("", target, rule);
    }

    private static void NoteGlobalCooldown(Situation s)
    {
        if (!GroupAiRules.GcdSeenDue(s.GlobalCooldown, gcdSeenWritten)) return;
        gcdSeenWritten = true;
        DelversHost.Warning(GroupAiRules.GcdSeenLine);
    }

    private static bool BasicOnlyNow()
    {
        if (!basicOnlySetting) return false;
        var data = CoreSaveStore.Current;
        var active = GroupAiRules.BasicOnlyActive(true, data != null && CampaignPresence.IsTestCampaign(data.Campaign));
        if (active && !basicOnlyLogged)
        {
            basicOnlyLogged = true;
            Log(GroupAiRules.BasicOnlyStartLine);
        }
        return active;
    }

    private static string StateOf(Situation s, SkillComponent skills, Slot slot)
    {
        try
        {
            if (slot.Data == null) return "nodata";
            if (skills == null || !skills.HasSkill(slot.Key)) return "noskill";
            if (skills.HasCooldown(slot.Key))
            {
                try { slot.CooldownLeft = skills.GetCooldown(slot.Key); }
                catch (Exception) { slot.CooldownLeft = 0f; }
                return "cd";
            }
            return UseCheck(s, slot);
        }
        catch (Exception ex)
        {
            Warn("CORE_AI_BANDIT_SLOT_FAILED slot=" + slot.Key + ": " + ex.Message);
            return "err";
        }
    }

    private static string UseCheck(Situation s, Slot slot)
    {
        slot.Skill = CombatDataManager.Instance?.GetActiveSkillData(slot.Key);
        if (slot.Skill == null) return "noactive";
        var ally = slot.Data.AffectTarget is AffectTarget.SingleAlly or AffectTarget.MultipleAlly;
        var context = SkillExecutionContext.Convert(
            target: ally
                ? (s.LowestAlly ?? s.Self).Unit.Cast<IEntity>()
                : slot.Data.TargetType != TargetType.SelfTarget ? s.Intended : s.Self.Unit.Cast<IEntity>(),
            publisher: slot.Skill.Cast<IExecutionPublisher>(),
            user: s.Unit.Cast<IEntity>(),
            useItem: null);
        var result = slot.Skill.CheckForUseSkill(s.InMap, context, execeptCooldown: true);
        return result == ExecutionCheckResult.Successed ? "free" : "check:" + result.ToString().Replace("Failed_", "");
    }

    private static bool UsableAfterCooldown(Situation s, Slot slot)
    {
        try { return UseCheck(s, slot) == "free"; }
        catch (Exception ex)
        {
            Warn("CORE_AI_BANDIT_SLOT_FAILED slot=" + slot.Key + ": " + ex.Message);
            return false;
        }
    }

    private static double GameNow() => Tick() / WoundRules.TicksPerSecond;

    private static bool BuffRunning(Situation s, Slot slot)
        => buffUntil.TryGetValue(s.Guid + "|" + slot.Key, out var until) && GroupAiRules.BuffRunning(until, GameClock.Now, slot.Data?.Duration ?? 0f);

    private static string TargetText(Situation s, IEntity target)
        => target == null ? "-" : target.Pointer == s.Unit.Pointer ? "self" : target.Guid.ToString();
}
