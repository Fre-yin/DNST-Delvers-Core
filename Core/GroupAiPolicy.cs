using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using DamageType = global::Refactor.Combat.DamageType;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using DamageType = Il2CppRefactor.Combat.DamageType;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    internal sealed class Choice
    {
        internal string Skill = "";
        internal IEntity Target;
        internal string Rule = "";
        internal bool AddsFirst;
        // The free skills left out for the basic attack, each with its reason (GroupAiRules.PassedText).
        internal string Passed;
    }

    private static Choice NewChoice(string skill, IEntity target, string rule) => new Choice { Skill = skill, Target = target, Rule = rule };

    private const string SeedSkill = "SKILL_StrangeSeed";
    private const string SeedBuilding = "BUILDING_StrangeSeed";

    private static readonly Dictionary<string, Choice> pending = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (GroupAiSituation Situation, float At)> recent = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> announced = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> buffUntil = new(StringComparer.Ordinal);
    private static readonly HashSet<string> ironCladFight = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> ruleCounts = new(StringComparer.Ordinal);
    private static int decisions;
    private static int holds;
    private static int dodges;
    private static int friendlyFireSkips;
    // When allies last stayed in the way of an announced skill, per caster and skill.
    private static readonly Dictionary<string, float> blockedAt = new(StringComparer.Ordinal);
    private static int announcedCast;
    private static int announcedDropped;
    private static int shieldUpOutsideBoss;
    private static int tauntLate;
    private static int damageWhileAllyLow;
    private static int seeds;
    private static int lifeblooms;
    private static int logLines;
    private static int warnings;
    private static float lowestShare = 1f;
    private static string lastBossTarget = "";
    private static float bossTargetSince;

    internal static string Status()
        => GroupAiRules.Status(GroupAiSettings.Enabled, decisions, holds, dodges, friendlyFireSkips, shieldUpOutsideBoss, tauntLate, damageWhileAllyLow,
            lowestShare, seeds, lifeblooms, announcedCast, announcedDropped, ruleCounts);

    internal static void ResetCampaign()
    {
        casterAnswers.Clear();
        pending.Clear();
        recent.Clear();
        bloomSkips.Clear();
        seedChecks.Clear();
        nativeProbeAt.Clear();
        lastRules.Clear();
        GroupAiFocus.Reset();
        GroupAiStance.Reset();
        GroupAiCounterTank.Reset();
        GroupAiMainTank.Reset();
        GroupAiSecondTank.Reset();
        GroupAiOpening.Reset();
        GroupAiKite.Reset();
        GroupAiRangedReach.Reset();
        GroupAiOrderSource.Reset();
        GroupAiStunnedOrder.Reset();
        GroupAiPartyHits.Reset();
        GroupAiLow.Reset();
        GroupAiPlayerHand.Reset();
        GroupAiChase.Reset();
        GroupAiBandageUse.Reset();
        GroupAiSummonCast.Reset();
        GroupAiBandageSlots.Reset();
        GroupAiAftercare.Reset();
        GroupAiFillUp.Reset();
        GroupAiFormation.Reset();
        GroupAiNearestWork.Reset();
        GroupAiLeave.Reset();
        GroupAiRoleMoves.Reset();
        GroupAiGround.Reset();
        GroupAiAsleep.Reset();
        GroupAiSleepers.Reset();
        GroupAiRocks.Reset();
        GroupAiAreaStart.Reset();
        GroupAiLedArea.Reset();
        GroupAiSummonWalk.Reset();
        GroupAiFightStart.Reset();
        SummonControl.Reset();
        SilencedEnemies.Reset();
        SkillReach.Reset();
        TacticalFormationTempo.ResetLifecycle();
        TacticalRoleBonus.ResetLifecycle();
        TacticalFormationMove.Reset();
        GroupAiPriority.Reset();
        GroupAiTacRoles.Reset();
        TankAdvice.Reset();
        StrikeTarget.Reset();
        EarlySkills.Reset();
        GroupAiNearestEnemy.Reset();
        tankIdleLogged.Clear();
        seedCellLogged.Clear();
        crossedLogged.Clear();
        ResetSunHeart();
        GroupAiAreaProbe.Reset();
        GroupAiHealerSeed.Reset();
        GroupAiHealerSeedProbe.Reset();
        GroupAiVines.Reset();
        buffUntil.Clear();
        ironCladFight.Clear();
        logLines = warnings = 0;
        lastBossTarget = "";
        bossTargetSince = 0f;
        GroupAiRoles.Reset();
        GroupAiSkillRange.Reset();
        GroupAiBandits.Reset();
        GroupAiSeedStay.Reset();
        GroupAiHandPlace.Reset();
        ResetWindow();
    }

    internal static void ResetWindow()
    {
        ruleCounts.Clear();
        announced.Clear();
        blockedAt.Clear();
        GroupAiZones.Reset();
        GroupAiAreaDodge.Reset();
        GroupAiMoveWatch.Reset();
        GroupAiHoldAttack.Reset();
        GroupAiHealFirst.Reset();
        decisions = holds = dodges = friendlyFireSkips = shieldUpOutsideBoss = tauntLate = damageWhileAllyLow = seeds = lifeblooms = 0;
        announcedCast = announcedDropped = 0;
        lowestShare = 1f;
    }

    internal static void Forget(string guid)
    {
        pending.Remove(guid);
        GroupAiAreaStart.Forget(guid);
    }

    internal static GroupAiSituation SituationFor(DecidePlayerCombatBehaviour decide)
    {
        var key = decide._owner.Guid.ToString();
        if (recent.TryGetValue(key, out var cached) && !GameClock.Elapsed(cached.At, 1f)) return cached.Situation;
        var situation = GroupAiSituation.Build(decide, withSlots: false);
        recent[key] = (situation, GameClock.Now);
        return situation;
    }

    internal static Choice Decide(GroupAiSituation s)
    {
        TrackBossTarget(s);
        MarkRoleSkips(s);
        TankAdvice.MarkSlots(s);
        var choice = EscapeVines(s) ?? DamageIronClad(s) ?? SecondShieldUp(s) ?? SecondHeal(s) ?? TankAdvice.ForDamage(s) ?? (s.Role switch
        {
            GroupAiRole.Heal => TankHealer(s) ? TankHeal(s) : Heal(s),
            GroupAiRole.Shield => Shield(s),
            GroupAiRole.Ranged => Ranged(s),
            GroupAiRole.Caster => Damage(s, "caster", GroupAiRules.DamageReserve),
            _ => Damage(s, "melee", GroupAiRules.DamageReserve)
        }) ?? NewChoice("", null, "basic");
        return Record(s, choice);
    }

    internal static Choice Record(GroupAiSituation s, Choice choice)
    {
        var now = GameClock.Now;
        decisions++;
        recent[s.Guid] = (s, now);
        lowestShare = Math.Min(lowestShare, Math.Min(s.Self.Share, s.LowestAlly?.Share ?? 1f));
        ruleCounts[choice.Rule] = ruleCounts.TryGetValue(choice.Rule, out var count) ? count + 1 : 1;
        lastRules[s.Guid] = (choice.Rule, now);
        GroupAiAreaStart.Keep(s.Guid, choice.Skill);
        if (choice.Skill == SeedSkill) seeds++;
        var chosen = choice.Skill.Length > 0 ? s.Find(choice.Skill) : null;
        if (chosen?.Data != null && chosen.Data.TargetType == TargetType.SelfTarget && chosen.Data.Duration > 0f)
            buffUntil[s.Guid + "|" + chosen.Key] = now + chosen.Data.Duration;
        if (choice.Skill.Length > 0) pending[s.Guid] = choice;
        else pending.Remove(s.Guid);
        var slots = new List<string>();
        foreach (var slot in s.Slots) slots.Add(GroupAiRules.Short(slot.Key) + ":" + slot.State);
        Log(GroupAiRules.PartyRuleLine(s.Guid, s.Role, choice.Rule, choice.Skill,
            choice.Target != null ? choice.Target.Guid.ToString() : "-", s.Self.Share, s.LowestAlly?.Share ?? 1f, s.Energy, s.MaxEnergy,
            s.GlobalCooldown, s.State.ToString(), string.Join("+", slots), s.LowestAlly?.Guid ?? "-",
            s.SkippedSkill, s.SkippedAlly, s.SkippedFlag, choice.Passed));
        return choice;
    }

    // Whether Core planned the target of this skill for the unit.
    internal static bool Plans(string unit, ActiveSkill_Base skill)
        => skill != null && pending.TryGetValue(unit, out var planned) && planned.Skill == skill.Key && planned.Target != null;

    internal static IEntity PlannedTarget(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill)
    {
        var guid = decide._owner.Guid.ToString();
        if (skill == null || !pending.TryGetValue(guid, out var planned) || planned.Skill != skill.Key || planned.Target == null) return null;
        pending.Remove(guid);
        return Reaim(SituationFor(decide), skill, planned.Target);
    }

    internal static IEntity Target(GroupAiSituation s, ActiveSkill_Base skill, IEntity gameChoice)
    {
        var target = gameChoice;
        var addsFirst = true;
        if (skill != null && pending.TryGetValue(s.Guid, out var planned) && planned.Skill == skill.Key && planned.Target != null)
        {
            pending.Remove(s.Guid);
            target = Reaim(s, skill, planned.Target);
            addsFirst = planned.AddsFirst;
        }
        else if (skill != null && !GroupAiRoles.OnItself(skill.Key))
        {
            target = GroupAiFocus.Choose(s, GroupAiChase.SkillRange(s.Owner, skill.Key), skill.AffectTarget, target, lastRules.TryGetValue(s.Guid, out var last) ? last.Rule : null);
            target = NoteOwnTarget(s, skill, target);
        }
        if (!addsFirst || (skill != null && !(skill.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile))) return target;
        return AddBefore(s, target, skill?.Key) ?? target;
    }

    // The add that comes before the boss when the boss is the target; null for none.
    internal static IEntity AddBefore(GroupAiSituation s, IEntity target, string skill = null)
    {
        if (!GroupAiSettings.AddsFirst || target == null || s.Boss == null || s.Role == GroupAiRole.Shield) return null;
        var boss = s.Boss.Guid.ToString();
        if (!GroupAiChaseRules.AddFirst(target.Guid.ToString(), boss, GroupAiChase.Leads(s.Owner, target)) || StrikeTarget.FinishesOn(s, boss)) return null;
        GroupAiSituation.Figure add = null;
        foreach (var enemy in s.Enemies)
        {
            if (enemy.Guid == boss || enemy.Distance > GroupAiRules.AddsRadius) continue;
            var heals = GroupAiFocus.RoleOf(enemy.Unit) == GroupAiRules.EnemyHeal;
            var addHeals = add != null && GroupAiFocus.RoleOf(add.Unit) == GroupAiRules.EnemyHeal;
            if (add == null || (heals && !addHeals) || (heals == addHeals && enemy.Distance < add.Distance))
                add = enemy;
        }
        if (add == null || LandsInOwnZone(s, skill, add.Unit.Cast<IEntity>())) return null;
        Log(GroupAiRules.AddsFirstLine(s.Guid, add.Guid, boss));
        return add.Unit.Cast<IEntity>();
    }

    private static readonly string[] SeedUpgrades = { "SKILL_MucusSprayer", "SKILL_SolarBloom" };

    private static readonly Dictionary<string, (string Stage, float At)> seedChecks = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, (string Rule, float At)> lastRules = new(StringComparer.Ordinal);

    internal static string LastRule(string guid) => lastRules.TryGetValue(guid, out var last) ? last.Rule : null;

    internal static float LastRuleAt(string guid) => lastRules.TryGetValue(guid, out var last) ? last.At : float.NegativeInfinity;

    private static string WallReason(GroupAiSituation s)
    {
        var tanking = s.BossTarget != null && s.BossTarget.Guid.ToString() == s.Guid;
        return GroupAiRules.ShieldWallReason(tanking, s.Boss != null, s.EliteOnMe != null);
    }

    private static Choice Damage(GroupAiSituation s, string rule, float reserve = GroupAiRules.DamageReserve, params string[] skip)
    {
        // A building is struck by the basic attack alone.
        if (GroupAiBuildings.Goal(s.Owner) != null) return null;
        if (s.Role == GroupAiRole.Heal && s.AnyAllyBelow(GroupAiRules.HealShare)) damageWhileAllyLow++;
        var closest = s.ClosestEnemy?.Unit.Cast<IEntity>();
        var leader = s.Leader?.Cast<IEntity>();
        var redeemed = Redeem(s, rule, reserve, leader, closest, skip, out var waitingOn);
        if (redeemed != null) return redeemed;
        var passed = new List<string>();
        foreach (var slot in s.Slots)
        {
            if (slot.State == GroupAiSecondTankRules.Rescuing) passed.Add(GroupAiRules.PassedText(slot.Key, GroupAiSecondTankRules.Rescuing));
            if (!slot.Free || slot.Data == null || Array.IndexOf(skip, slot.Key) >= 0 || slot.Key == GroupAiRules.VinesSkill) continue;
            if (slot.Key == GroupAiSunHeartRules.SkillKey && rule == HealDamageRule)
            {
                var bloom = SunHeartTarget(s, slot, LeftOut(s, slot, reserve, waitingOn), out var why);
                if (bloom != null) return NewChoice(slot.Key, bloom, GroupAiRules.RuleFor(rule, slot.Key));
                passed.Add(GroupAiRules.PassedText(slot.Key, why));
                continue;
            }
            if (slot.Data.AffectTarget is AffectTarget.SingleAlly or AffectTarget.MultipleAlly) continue;
            if (LeftOut(s, slot, reserve, waitingOn) is { } reason)
            {
                passed.Add(GroupAiRules.PassedText(slot.Key, reason));
                continue;
            }
            var self = slot.Data.TargetType == TargetType.SelfTarget;
            IEntity target = null;
            Vector2Int at;
            GroupAiSituation.Figure beside = null;
            if (self)
            {
                at = s.Self.Position;
            }
            else
            {
                target = GroupAiRules.IsLine((int)slot.Data.AreaType)
                    ? s.CombatTarget ?? leader ?? closest
                    : GroupAiFocus.Choose(s, slot.Range, slot.Data.AffectTarget, s.CombatTarget ?? closest, rule);
                var distance = target == null ? 0 : s.ReachTo(target);
                if (target == null || !InReach(s, distance, slot.Range))
                {
                    beside = GroupAiFocus.Beside(s, slot.Range);
                    if (beside == null)
                    {
                        passed.Add(GroupAiRules.PassedText(slot.Key, target == null ? "target" : "reach", distance, slot.Range));
                        continue;
                    }
                    target = beside.Unit.Cast<IEntity>();
                }
                at = s.PositionOf(target);
                if (LandsInOwnZone(s, slot.Key, target))
                {
                    passed.Add(GroupAiRules.PassedText(slot.Key, "zone"));
                    continue;
                }
            }
            if (GroupAiRules.CanHitAllies((int)slot.Data.AffectTarget))
            {
                if (slot.Key == waitingOn)
                {
                    return NewChoice("", null, GroupAiRules.RuleFor(rule + "-wait", slot.Key));
                }
                switch (CheckArea(s, slot, at))
                {
                    case GroupAiRules.AreaPhase.Wait:
                        return NewChoice("", null, GroupAiRules.RuleFor(rule + "-wait", slot.Key));
                    case GroupAiRules.AreaPhase.Skip:
                        passed.Add(GroupAiRules.PassedText(slot.Key, "allies"));
                        continue;
                }
            }
            return new Choice
            {
                Skill = slot.Key,
                Target = target,
                Rule = GroupAiRules.RuleFor(rule, slot.Key),
                AddsFirst = beside == null
            };
        }
        var basic = NewChoice("", null, rule + "-basic");
        basic.Passed = string.Join("+", passed);
        return basic;
    }

    // Why a free damage skill is left out before its target is looked for (GroupAiRules.PassedText), null when it is not.
    private static string LeftOut(GroupAiSituation s, GroupAiSituation.Slot slot, float reserve, string waitingOn)
    {
        if (!HasReserve(s, slot, reserve)) return "reserve";
        if (RestsAfterBlock(s.Guid, slot.Key)) return "allies";
        if (slot.Data.TargetType != TargetType.SelfTarget) return null;
        if (BuffRunning(s, slot)) return "running";
        if (GroupAiCounterTank.TauntWasted(s, slot) is { } wasted) return wasted;
        // One already announced waits on, its hold ends in Redeem.
        return slot.Key != waitingOn && StrikesAround(slot) && !s.HitsFoeAround(slot) ? "nobody" : null;
    }

    internal static ActiveSkill_Base NativeLifebloomOffGcd(DecidePlayerCombatBehaviour decide)
    {
        var owner = decide?._owner;
        if (owner == null || owner.Faction != FactionType.Player || !Lifebloom.Active || GroupAiExcluded.Has(owner.Guid.ToString())) return null;
        if (!GroupAiGate.Open(decide) || decide._skillReader == null || !decide._skillReader.HasGlobalCooldown()) return null;
        if (CoreGame.Component<SkillComponent>(owner.Cast<IEntity>())?.GetAutoSkillData(LifebloomRules.SkillKey) != true) return null;
        var s = GroupAiSituation.Build(decide, withSlots: true);
        if (s == null) return null;
        var choice = DecideOffGcd(s, anyRole: true, source: "offgcd-ai");
        return choice == null ? null : CombatDataManager.Instance?.GetActiveSkillData(choice.Skill);
    }

    // The heal of a second tank with heals where its role damage alone would have it strike: during the global cooldown (Lifebloom) and at
    // a rock or a building. Null when there is nobody to heal, and for everybody else.
    internal static ActiveSkill_Base SecondHealFirst(DecidePlayerCombatBehaviour decide, GroupAiSituation s = null, bool criticalOnly = false)
    {
        if (!GroupAiSecondTank.Heals(decide._owner.Guid.ToString()) || !GroupAiGate.Open(decide)) return null;
        s ??= GroupAiSituation.Build(decide, withSlots: true);
        Choice choice;
        if (decide._skillReader.HasGlobalCooldown()) choice = DecideOffGcd(s);
        else
        {
            MarkRoleSkips(s);
            choice = RoleHeal(s, TacticalRole.Tank) ?? (criticalOnly ? null : HealTanks(s));
            if (choice != null) Record(s, choice);
        }
        return choice == null ? null : CombatDataManager.Instance?.GetActiveSkillData(choice.Skill);
    }

    internal static IEntity NativeOffGcdTarget(string unit, ActiveSkill_Base skill)
    {
        if (skill == null || skill.Key != LifebloomRules.SkillKey || !pending.TryGetValue(unit, out var planned) || planned.Skill != skill.Key) return null;
        pending.Remove(unit);
        return planned.Target;
    }

    private static bool InReach(GroupAiSituation s, int distance, int range)
        => s.ExactRange ? GroupAiRules.InRangeExact(distance, range) : GroupAiRules.InRange(distance, range);

    private static bool HasReserve(GroupAiSituation s, GroupAiSituation.Slot slot, float reserve)
        => slot.Data == null || GroupAiRules.HasReserve(s.Energy, s.MaxEnergy, slot.Data.EnergyCost, reserve);

    private static bool BuffRunning(GroupAiSituation s, GroupAiSituation.Slot slot)
        => buffUntil.TryGetValue(s.Guid + "|" + slot.Key, out var until) && GroupAiRules.BuffRunning(until, GameClock.Now, slot.Data?.Duration ?? 0f);

    private static Choice Redeem(GroupAiSituation s, string rule, float reserve, IEntity leader, IEntity closest, string[] skip, out string waitingOn)
    {
        waitingOn = null;
        var prefix = s.Guid + "|";
        string key = null;
        foreach (var pending in announced.Keys)
        {
            if (!pending.StartsWith(prefix, StringComparison.Ordinal)) continue;
            key = pending;
            break;
        }
        if (key == null) return null;
        var skill = key.Substring(prefix.Length);
        if (Array.IndexOf(skip, skill) >= 0) return null;
        var slot = s.Find(skill);
        var ready = slot != null && slot.Free && slot.Data != null;
        var energy = ready && HasReserve(s, slot, reserve);
        IEntity target = null;
        var at = s.Self.Position;
        var hasTarget = false;
        var inRange = false;
        GroupAiSituation.Figure beside = null;
        if (energy)
        {
            if (slot.Data.TargetType == TargetType.SelfTarget)
                hasTarget = inRange = !StrikesAround(slot) || !GroupAiRules.DropsAround(true, s.HitsFoeAround(slot), s.AlliesInArea(slot, at).Count);
            else
            {
                target = s.CombatTarget ?? (GroupAiRules.IsLine((int)slot.Data.AreaType) ? leader : null) ?? closest;
                hasTarget = target != null;
                if (hasTarget)
                {
                    at = s.PositionOf(target);
                    inRange = InReach(s, s.ReachTo(target), slot.Range);
                    if (!inRange) beside = GroupAiFocus.Beside(s, slot.Range);
                    if (beside != null)
                    {
                        target = beside.Unit.Cast<IEntity>();
                        at = s.PositionOf(target);
                        inRange = true;
                    }
                }
            }
        }
        var blocker = GroupAiRules.RedeemBlocker(ready, energy, hasTarget, inRange) ?? (LandsInOwnZone(s, skill, target) ? "zone" : null);
        if (blocker != null)
        {
            announced.Remove(key);
            GroupAiZones.Clear(s.Guid, skill);
            announcedDropped++;
            Log(GroupAiRules.AnnouncedLine(GroupAiZones.Players, s.Guid, skill, blocker, Tick()));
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
        Log(GroupAiRules.AnnouncedLine(GroupAiZones.Players, s.Guid, skill, null, Tick()));
        return new Choice
        {
            Skill = skill,
            Target = target,
            Rule = GroupAiRules.RuleFor(rule, skill),
            AddsFirst = beside == null
        };
    }

    private static bool StrikesAround(GroupAiSituation.Slot slot)
        => GroupAiRules.StrikesAround((int)slot.Data.TargetType, slot.Data.DamageType != DamageType.None, (int)slot.Data.AffectTarget);

    // Every game tick: announcements whose fight is over go with their area. An area whose skill was cast runs out by itself, its hit may
    // still come.
    internal static void DropAnnouncements()
    {
        if (announced.Count == 0) return;
        foreach (var key in new List<string>(announced.Keys))
        {
            var split = key.IndexOf('|');
            var guid = key.Substring(0, split);
            var unit = Guid.TryParse(guid, out var parsed) ? CoreGame.FindUnit(parsed) : null;
            var gone = unit == null || unit.IsDead;
            var fights = !gone && CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() != CombatState.Unawared;
            if (!GroupAiRules.ForgetsAnnouncement(gone, fights, GroupAiStance.OrderedSince(guid, announced[key]))) continue;
            announced.Remove(key);
            announcedDropped++;
            GroupAiZones.Clear(guid, key.Substring(split + 1));
            Log(GroupAiRules.AnnouncedLine(GroupAiZones.Players, guid, key.Substring(split + 1), gone ? "gone" : fights ? "player" : "fight-over", Tick()));
        }
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;

    private static GroupAiRules.AreaPhase CheckArea(GroupAiSituation s, GroupAiSituation.Slot slot, Vector2Int at)
    {
        var allies = s.AlliesInArea(slot, at);
        var (castX, castY) = GroupAiRules.CastCell(s.Self.Position.x, s.Self.Position.y, at.x, at.y, slot.Range);
        var from = new Vector2Int(castX, castY);
        var cells = GroupAiZones.AreaCells(slot.Data, from, at);
        if (from != s.Self.Position)
        {
            foreach (var ally in s.AlliesOn(cells))
                if (!allies.Contains(ally)) allies.Add(ally);
        }
        var entering = EntersSoon(s, allies, cells);
        allies.AddRange(entering);
        s.InWay = allies;
        GroupAiZones.LogArea(GroupAiZones.Players, s.Guid, slot.Data, from, at, allies.Count);
        var key = s.Guid + "|" + slot.Key;
        var now = GameClock.Now;
        var marked = announced.TryGetValue(key, out var since) && since <= now;
        var phase = GroupAiRules.AreaPhaseOf(allies.Count, marked, since, now);
        var flag = GroupAiRules.FlagText((int)slot.Data.AffectTarget);
        if (phase != GroupAiRules.AreaPhase.Wait)
        {
            if (marked) Log(GroupAiRules.HoldEndLine(GroupAiZones.Players, s.Guid, slot.Key, phase == GroupAiRules.AreaPhase.Cast, now - since, Tick()));
            announced.Remove(key);
            GroupAiZones.Clear(s.Guid, slot.Key);
            if (phase == GroupAiRules.AreaPhase.Cast && cells != null)
                GroupAiZones.Mark(GroupAiZones.Players, s.Guid, slot.Key, flag, cells, now + GroupAiRules.HoldSeconds);
            GroupAiZones.TurnAway(s.InMap);
            if (phase == GroupAiRules.AreaPhase.Cast) GroupAiAreaStart.Chosen(s.Guid, slot.Key);
            if (phase == GroupAiRules.AreaPhase.Skip)
            {
                friendlyFireSkips++;
                blockedAt[key] = now;
                if (s.SkippedSkill == null)
                {
                    s.SkippedSkill = slot.Key;
                    s.SkippedAlly = allies[0].Guid;
                    s.SkippedFlag = flag;
                }
            }
            return phase;
        }
        if (marked) return phase;
        announced[key] = now;
        holds++;
        var guids = new List<string>();
        var positions = new List<Vector2Int>();
        foreach (var ally in allies)
        {
            guids.Add(ally.Guid);
            positions.Add(ally.Position);
        }
        Log(GroupAiRules.AnnounceLine(false, s.Guid, slot.Key, guids, flag));
        foreach (var ally in entering) Log(GroupAiRules.EntersLine(s.Guid, slot.Key, ally.Guid, ally.Position.x, ally.Position.y, Tick()));
        var zone = cells ?? GroupAiZones.AroundCells(positions);
        GroupAiZones.Mark(GroupAiZones.Players, s.Guid, slot.Key, flag, zone, now + GroupAiRules.HoldSeconds);
        foreach (var ally in allies) StepsOut(ally.Unit, s.InMap, s.Guid, slot.Key);
        GroupAiZones.TurnAway(s.InMap);
        return phase;
    }

    // The same check for an area skill the game chose for a member the player leads (GroupAiLedArea), at the enemy the game will aim at. An
    // announcement nobody came back to in time starts anew. goesOn: its hold had begun before.
    internal static GroupAiRules.AreaPhase CheckLed(GroupAiSituation s, ActiveSkill_Base skill, out bool goesOn)
    {
        var slot = new GroupAiSituation.Slot { Key = skill.Key, Owner = s.Owner, Data = GroupAiRoles.Sheet(skill.Key), Skill = skill, State = "free" };
        var key = s.Guid + "|" + skill.Key;
        if (announced.TryGetValue(key, out var since) && !GroupAiRules.BlockedRests(since, GameClock.Now)) announced.Remove(key);
        goesOn = announced.ContainsKey(key);
        var target = slot.Data.TargetType == TargetType.SelfTarget ? null : s.CombatTarget ?? s.ClosestEnemy?.Unit.Cast<IEntity>();
        return CheckArea(s, slot, target == null ? s.Self.Position : s.PositionOf(target));
    }

    // Whether an area skill still rests because comrades stayed in the way of it.
    internal static bool RestsAfterBlock(string guid, string skill)
        => blockedAt.TryGetValue(guid + "|" + skill, out var blocked) && GroupAiRules.BlockedRests(blocked, GameClock.Now);

    // The members the player steers that stand outside the area and will be in it within a second: they count as inside, so the skill
    // waits for them as for the others. They themselves are not held.
    private static List<GroupAiSituation.Figure> EntersSoon(GroupAiSituation s, List<GroupAiSituation.Figure> inside, List<Vector2Int> cells)
    {
        var entering = new List<GroupAiSituation.Figure>();
        if (cells == null) return entering;
        foreach (var ally in s.Allies)
            if (!inside.Contains(ally) && GroupAiPlayerHand.Steers(ally.Unit)
                && GroupAiPlayerHand.CellsSoon(ally.Unit, s.InMap).Exists(cell => cells.Contains(new Vector2Int(cell.X, cell.Y)))) entering.Add(ally);
        return entering;
    }

    // Whether a skill that carries the member along would set it down in an announced or running area of another member. The way to the
    // enemy the player ordered it at stays free.
    internal static bool LandsInOwnZone(GroupAiSituation s, string skill, IEntity target)
    {
        if (target == null || !GroupAiZones.Any || !GroupAiLeapRules.Leaps(skill) || GroupAiChase.Ordered(s.Owner, target)) return false;
        var at = GroupAiFormation.NearestCell(s.InMap, s.Self.Position, target);
        var from = GroupAiRules.CastCell(s.Self.Position.x, s.Self.Position.y, at.x, at.y, GroupAiChase.SkillRange(s.Owner, skill));
        return GroupAiLeapRules.Landing(skill, from, (at.x, at.y), cell => s.InMap.IsBlocked(new Vector2Int(cell.X, cell.Y))) is { } landing
            && GroupAiZones.InOwnZone(s.Guid, landing.X, landing.Y);
    }

    // An area skill that would have hit a comrade from where the member came to stand rests like one blocked at the end of its hold.
    internal static void RestAtStart(string guid, string skill)
    {
        friendlyFireSkips++;
        blockedAt[guid + "|" + skill] = GameClock.Now;
    }

    // A member in the area of a skill that is announced or has just begun steps out of it. One that waits for orders stays where the player
    // put it and counts as inside.
    internal static void StepsOut(UnitEntity unit, IInMapDataSupplier inMap, string caster, string skill)
    {
        if (GroupAiGate.OpenFor(unit) && GroupAiZones.TryDodge(GroupAiZones.Players, unit, inMap, CombatTargetOf(unit), IsMelee(unit.Guid.ToString()))) dodges++;
        else GroupAiZones.NoteStays(unit, inMap, caster, skill);
    }

    internal static bool TryDodge(DecidePlayerCombatBehaviour decide)
    {
        var owner = decide._owner;
        if (!GroupAiZones.TryDodge(GroupAiZones.Players, owner, decide._inMapData, CombatTargetOf(owner), IsMelee(owner.Guid.ToString()))) return false;
        dodges++;
        return true;
    }

    private static IEntity CombatTargetOf(UnitEntity unit)
        => CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatTarget();

    internal static bool IsMelee(string guid)
    {
        switch (GroupAiRoles.Known(guid))
        {
            case GroupAiRole.Melee:
            case GroupAiRole.Shield:
                return true;
            default:
                return false;
        }
    }

    private static void TrackBossTarget(GroupAiSituation s)
    {
        var target = s.BossTarget != null ? s.BossTarget.Guid.ToString() : "-";
        if (target == lastBossTarget) return;
        lastBossTarget = target;
        bossTargetSince = GameClock.Now;
    }

    private const float NativeProbeSeconds = 5f;
    private static readonly Dictionary<string, float> nativeProbeAt = new(StringComparer.Ordinal);

    internal static void NoteNativeLifebloom(DecidePlayerCombatBehaviour decide, ActiveSkill_Base result)
    {
        if (!CoreProbes.OneShot) return;
        var owner = decide?._owner;
        if (owner == null || owner.Faction != FactionType.Player || !Lifebloom.Active) return;
        var guid = owner.Guid.ToString();
        var now = GameClock.Now;
        if (nativeProbeAt.TryGetValue(guid, out var at) && !GameClockRules.Elapsed(now, at, NativeProbeSeconds)) return;
        var slots = decide._quickSlotViewer?.GetAll(owner.Guid);
        var hasBloom = false;
        for (var i = 0; slots != null && i < slots.Length; i++)
            if (slots[i] == LifebloomRules.SkillKey) hasBloom = true;
        if (!hasBloom) return;
        nativeProbeAt[guid] = now;
        var s = GroupAiSituation.Build(decide, withSlots: true);
        var own = s.Find(LifebloomRules.SkillKey)?.State ?? "-";
        var native = GroupAiSituation.NativeStateOf(decide, owner, LifebloomRules.SkillKey);
        Log(GroupAiRules.NativeProbeLine(guid, own, native, result?.Key, Tick()));
    }

    internal static void NoteShieldUp(DecidePlayerCombatBehaviour decide, ActiveSkill_Base result)
    {
        if (result == null || result.Key != "SKILL_ShieldUp") return;
        var s = SituationFor(decide);
        var reason = WallReason(s);
        if (!GroupAiRules.ShieldUpOutsideBoss(result.Key, reason)) return;
        shieldUpOutsideBoss++;
        Log(GroupAiRules.ShieldUpOutsideLine(s.Guid, reason, Tick()));
    }

    internal static void Log(string line)
    {
        if (logLines++ < GroupAiRules.LogCap) DelversHost.Info(line);
    }

    internal static void Warn(string line)
    {
        if (warnings++ < GroupAiRules.WarningCap) DelversHost.Warning(line);
    }
}
