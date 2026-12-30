using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class LifebloomSection
{
    internal static void Run()
    {
        Stacks();
        Tooltip();
        HealPath();
        TickWaits();
        CampWakes();
        SeedBurst();
        HealerWithoutFireMissile();
        PendingHeals();
        HealAmounts();
        OffGlobalCooldown();
        NpcStatFactor();
    }

    static void Stacks()
    {
        {
            var first = LifebloomRules.Cast(default, 100, 10, out var burstFirst);
            var second = LifebloomRules.Cast(first, 105, 10, out var burstSecond);
            var late = LifebloomRules.Cast(second, 118, 10, out var burstLate);
            Check(first.Stacks == 1 && first.Until == 115 && burstFirst == 0 && second.Stacks == 2 && second.Until == 120 && burstSecond == 0
                    && late.Stacks == 3 && late.Until == 133 && burstLate == 2
                    && Math.Abs(LifebloomRules.HealFor(second, 118, 125) - 2 * 2 * LifebloomRules.PlayerPerStackDefault * 10) < 1e-9
                    && Math.Abs(LifebloomRules.Burst(late, 3) - 3 * LifebloomRules.PlayerBurstDefault * 10) < 1e-9,
                "Lifebloom: each cast adds a stack up to three and renews the duration; a late recast blooms the old stacks");
        }
        Check(LifebloomRules.Expired(new LifebloomRules.State(2, 120, 10), 120) && !LifebloomRules.Expired(new LifebloomRules.State(2, 120, 10), 120 - 1 / 60.0)
                && !LifebloomRules.Expired(default, 130),
            "Lifebloom: a buff is due to bloom exactly when its time is up, checked on every game tick");
        Check(LifebloomRules.BloomReason(new LifebloomRules.State(2, 120, 10), 120, false) == "end"
                && LifebloomRules.BloomReason(new LifebloomRules.State(2, 120, 10), 110, true) == "dispel"
                && LifebloomRules.BloomReason(new LifebloomRules.State(2, 120, 10), 119.5, true) == "end"
                && LifebloomRules.BloomReason(new LifebloomRules.State(2, 120, 10), 110, false) == null
                && LifebloomRules.BloomReason(default, 110, true) == null
                && LifebloomRules.Split(30, 10, 30) == (7.5, 22.5) && LifebloomRules.Split(100, 10, 30) == (10, 30) && LifebloomRules.Split(5, 0, 0) == (0, 0),
            "Lifebloom: it blooms at the end or when dispelled; a heal splits over head and body by what each misses");
        {
            var full = LifebloomRules.Charges.Full;
            var one = LifebloomRules.Spend(full, 10, 12, out var cooldownOne);
            var two = LifebloomRules.Spend(one, 11, 12, out _);
            var none = LifebloomRules.Spend(two, 12, 12, out var cooldownNone);
            Check(full.Count == 3 && one.Count == 2 && one.NextAt == 22 && !cooldownOne && two.NextAt == 22 && none.Count == 0 && cooldownNone
                    && LifebloomRules.BlockSeconds(none, 15) == 7 && LifebloomRules.BlockSeconds(one, 15) == 0
                    && LifebloomRules.Recharge(none, 21).Count == 0 && LifebloomRules.Recharge(none, 22).Count == 1
                    && LifebloomRules.Recharge(none, 46) is { Count: 3 } back && back.NextAt == 58,
                "Lifebloom: three charges, one back every 12 s from the first spent; the game's cooldown only after the last");
        }
    }

    static void Tooltip()
    {
        {
            var values = LifebloomRules.TooltipValues(0.08, 0.15);
            var highest = LifebloomRules.SkillDescription.AllLanguages
                .SelectMany(text => System.Text.RegularExpressions.Regex.Matches(text, @"(?<!\{)\{(\d+)\}(?!\})").Select(m => int.Parse(m.Groups[1].Value)))
                .DefaultIfEmpty(-1).Max();
            Check(values.SequenceEqual(new[] { 8f, 15f, 3f, 15f, 3f })
                    && LifebloomRules.TooltipValues(0.125, 0.3).SequenceEqual(new[] { 12.5f, 15f, 3f, 30f, 3f })
                    && highest == 4 && highest < values.Length
                    && LifebloomRules.SkillDescription.AllLanguages.Count == 10 && LifebloomRules.SkillDescription.AllLanguages.All(text =>
                        text.Contains("[STATUS_MagicAttackPower]", StringComparison.Ordinal) && text.Contains("[STATUS_HealthTotal]", StringComparison.Ordinal)
                        && Enumerable.Range(0, 5).All(i => text.Contains("{" + i + "}", StringComparison.Ordinal)) && text.IndexOfAny(new[] { '-', '–', '—' }) < 0)
                    && LifebloomRules.SkillDescription.German.Contains("{0}% × [STATUS_MagicAttackPower]", StringComparison.Ordinal),
                "Lifebloom tooltip: {0} to {4} from the row (8 % per stack and second, 15 s, 3 stacks, 15 % bloom, 3 charges), stats as tags, no hyphens, in all ten languages");
        }
        Check(LifebloomRules.NpcPercentDefault == 0.5 && LifebloomRules.NpcPercent(1.0) == 1.0 && LifebloomRules.NpcPercent(null) == LifebloomRules.NpcPercentDefault && LifebloomRules.NpcPercent(-1) == LifebloomRules.NpcPercentDefault
                && LifebloomRules.NpcPercent(50) == LifebloomRules.NpcPercentMax && LifebloomRules.NpcPercent(2.5) == 2.5
                && Math.Abs(LifebloomRules.NpcEffectivePercent(1, 20, 10, 1) - 1.3) < 1e-9
                && Math.Abs(LifebloomRules.NpcPower(200, 2) * LifebloomRules.NpcHealPerStack - 4) < 1e-9 && LifebloomRules.NpcPower(0, 2) == 0
                && LifebloomRules.SkillNameKey == "TEXTKEY_SKILL_DelversLifebloom_NAME"
                && LifebloomRules.Name.AllLanguages.Count == 10,
            "Lifebloom: Core's enemies heal a share of the target's maximum, raised by intelligence and willpower");
    }

    static void HealPath()
    {
        bool Open(int x, int y) => Math.Abs(x) <= 12 && Math.Abs(y) <= 12;
        var bandNear = GroupAiRules.GroupCapableNear(new[] { 11, 3 }, 8) && !GroupAiRules.GroupCapableNear(new[] { 11, 9 }, 8);
        var path = GroupAiRules.HealPath(0.5f, 0.9, true, 9, 5, false, 6, false) == "normal"
            && GroupAiRules.HealPath(0.2f, 0.9, true, 9, 5, false, 6, false) == "emergency"
            && GroupAiRules.HealPath(0.5f, 0.9, true, 4, 5, false, 6, false) == null
            && GroupAiRules.HealPath(0.5f, 0.9, false, 9, 5, false, 6, false) == null
            && GroupAiRules.HealPath(0.5f, 0.9, true, 9, 5, true, 3, false) == null
            && GroupAiRules.HealPath(0.5f, 0.9, true, 9, 5, false, 6, true) == null
            && GroupAiRules.HealPath(0.95f, 0.9, true, 9, 5, false, 6, false) == null
            && GroupAiRules.HealPathLimits("normal") == (8, 0, 2) && GroupAiRules.HealPathLimits("emergency") == (12, 1, 1);
        var finish = GroupAiRules.HealerMayFinish(true, true, true, true) && GroupAiRules.HealerMayFinish(false, false, false, false)
            && !GroupAiRules.HealerMayFinish(false, true, false, false) && !GroupAiRules.HealerMayFinish(false, false, true, false)
            && !GroupAiRules.HealerMayFinish(false, false, false, true);
        var support = GroupAiRules.SupportTarget(new[] { ("a", 1f, true), ("b", 0.6f, false), ("c", 0.7f, false) }, 0.9) == "b"
            && GroupAiRules.SupportTarget(new[] { ("a", 1f, false), ("b", 1f, true) }, 0.9) == "b"
            && GroupAiRules.SupportTarget(new[] { ("a", 1f, false) }, 0.9) == null
            && GroupAiRules.SupportSafe(4, false, false) && !GroupAiRules.SupportSafe(3, false, false) && !GroupAiRules.SupportSafe(5, true, false);
        var up = EscapeRules.Approach(0, 0, 9, 0, 5, new[] { new EscapeRules.Foe(10, 1, false) }, 8, 0, 3, Open, 3);
        var farFoe = new[] { new EscapeRules.Foe(26, 0, false) };
        bool Wide(int x, int y) => Math.Abs(x) <= 40 && Math.Abs(y) <= 12;
        var farNone = EscapeRules.Approach(0, 0, 25, 0, 5, farFoe, 8, 0, 2, Wide, 3);
        var farStep = EscapeRules.Approach(0, 0, 25, 0, 5, farFoe, 8, 0, 2, Wide, 3, closer: true);
        var walled = EscapeRules.Approach(0, 0, 25, 0, 5, farFoe, 8, 0, 2, (x, y) => Wide(x, y) && x <= 0, 3, closer: true);
        var far = farNone == null && farStep != null && farStep.X == 8 && farStep.Steps == 8 && Math.Max(Math.Abs(farStep.X - 26), Math.Abs(farStep.Y)) >= 2
            && walled == null;
        var hurtPull = EscapeRules.Choose(0, 0, new[] { new EscapeRules.Foe(1, 0, false) }, new[] { (-1, 1) }, 2, 3,
            (x, y) => Open(x, y) && (x, y) != (1, 0) && (x, y) != (-1, 1), 3, new[] { (0, -6) });
        Check(bandNear && path && finish && support && far
                && up != null && Math.Max(Math.Abs(up.X - 9), Math.Abs(up.Y)) <= 5 && Math.Max(Math.Abs(up.X - 10), Math.Abs(up.Y - 1)) >= 3 && up.Steps <= 8
                && hurtPull != null && hurtPull.Y < 0 && hurtPull.HealTargets >= 0,
            "herbalist: heal path to a comrade out of reach, the band counts as one, finishing only when allowed, moving up to a far fight, a fight beyond one move covered in several");
    }

    static void TickWaits()
    {
        var lockStart = GameClockRules.SecondsOf(6000);
        bool HeldAfter(long ticks) => !GameClockRules.Elapsed(GameClockRules.SecondsOf(6000 + ticks), lockStart, 1f);
        Check(GameClockRules.SecondsOf(60 * 5) == 5f && HeldAfter(59) && !HeldAfter(60)
                && GameClockRules.Elapsed(GameClockRules.SecondsOf(120), lockStart, 1f)
                && GameClockRules.Since(GameClockRules.SecondsOf(120), lockStart) == float.MaxValue
                && GameClockRules.Since(3f, 1f) == 2f
                && GameClockRules.Running(5f, 4f, 6f) && !GameClockRules.Running(3f, 4f, 6f) && !GameClockRules.Running(6f, 4f, 6f)
                && GroupAiRules.BuffRunning(105f, 100f, 10f) && !GroupAiRules.BuffRunning(105f, 2f, 10f) && !GroupAiRules.BuffRunning(99f, 100f, 10f)
                && GroupAiRules.HoldExpired(100f, 2f) && !GroupAiRules.HoldExpired(100f, 101f)
                && GroupAiRules.TopAttacker(new List<(string Attacker, float Amount, float At)> { ("a", 50f, 100f) }, 2f, 3f, out _, out _) == null,
            "game clock: a 1 s lock lasts 60 game ticks at any speed; a tick jumping back from 6000 to 120 ends waits, buffs and hit windows");
    }

    static void CampWakes()
    {
        var camp = new[] { ("b", 2, false, false), ("c", 4, false, false), ("d", 6, false, false), ("x", 20, false, false), ("f", 3, false, true), ("w", 3, true, false) };
        var woken = GroupAiRules.WakeGroup(camp);
        Check(woken.SequenceEqual(new[] { "b", "c", "d" }) && GroupAiRules.WakeGroup(null).Count == 0
                && GroupAiRules.GroupWakeLine("t", 3, 9) == "CORE_AI_BANDIT_GROUP_WAKE trigger=t woken=3 radius=12 tick=9"
                && GroupAiRules.GroupWakeKey == "bandits.groupWake",
            "bandits: an attacked or taunted bandit wakes its three comrades; the far camp, the fallen and the already fighting stay as they are");
        Check(GroupAiRules.WakeDelay(0) == 0.1f && GroupAiRules.WakeDelay(1) == 0.3f && Math.Abs(GroupAiRules.WakeDelay(0.5) - 0.2f) < 1e-6f
                && GroupAiRules.WakeDelay(-1) == 0.1f && GroupAiRules.WakeDelay(2) == 0.3f && GroupAiRules.WakeDelay(double.NaN) == 0.1f,
            "bandits: each woken comrade waits its own 0.1 to 0.3 s of game time");
        Check(!GroupAiRules.WakeDue(10.2f, 10.1f) && GroupAiRules.WakeDue(10.2f, 10.2f) && GroupAiRules.WakeDue(10.2f, 11f),
            "bandits: a delayed wake comes when its game time has come");
    }

    static void SeedBurst()
    {
        Check(GroupAiRules.SeedBurstNow(0.3f, true) && GroupAiRules.SeedBurstNow(0.5f, false) && !GroupAiRules.SeedBurstNow(0.5f, true)
                && !GroupAiRules.SeedBurstNow(0.7f, false) && !GroupAiRules.SeedBurstNow(null, false)
                && GroupAiRules.NextToSeed(5, 5, 6, 6) && GroupAiRules.NextToSeed(5, 5, 5, 4) && !GroupAiRules.NextToSeed(5, 5, 5, 5)
                && !GroupAiRules.NextToSeed(5, 5, 7, 5),
            "party healer: the seed grows at once for its Life Burst when someone next to it is very low, or low without Lifebloom");
        {
            var owner = Guid.Parse("3f2504e0-4f89-11d3-9a0c-0305e82c3301");
            Check(SummonerRules.GuidText(true, owner.ToByteArray()) == "3f2504e0-4f89-11d3-9a0c-0305e82c3301"
                    && SummonerRules.GuidText(false, owner.ToByteArray()) == "" && SummonerRules.GuidText(true, Guid.Empty.ToByteArray()) == ""
                    && SummonerRules.GuidText(true, null) == "" && SummonerRules.GuidText(true, new byte[4]) == ""
                    && SummonerRules.ValueOffset == 4 && SummonerRules.FieldUsable(0x88) && !SummonerRules.FieldUsable(0) && !SummonerRules.FieldUsable(-1)
                    && SummonerRules.FieldLine("building", 0x88) == "CORE_SUMMON_FIELD type=building offset=136 ok=1"
                    && SummonerRules.FieldLine("unit", 0) == "CORE_SUMMON_FIELD type=unit offset=0 ok=0",
                "summons: the summoner's GUID from the backing field, \"\" without one or without the field");
        }
        Check(GroupAiRules.SeedCheckStages.SequenceEqual(new[] { "slot", "seed", "range", "adjacent", "rule", "burst" })
                && GroupAiRules.SeedCheckDue(null, 0f, "slot", 0f) && !GroupAiRules.SeedCheckDue("slot", 10f, "slot", 30f)
                && !GroupAiRules.SeedCheckDue("slot", 10f, "seed", 11.9f) && GroupAiRules.SeedCheckDue("slot", 10f, "seed", 12f)
                && GroupAiRules.SeedCheckDue("slot", 10f, "seed", 3f)
                && GroupAiRules.SeedCheckLine("u", "seed", "SKILL_MucusSprayer", true, 2, 0, "", "u", null, 6, null, true, 9)
                    == "CORE_AI_SEED_BURST_CHECK unit=u stage=seed ok=0 upgrade=MucusSprayer free=1 seeds=2 own=0 summoner=- self=u dist=- range=6 lowest=- bloomFree=1 tick=9"
                && GroupAiRules.SeedCheckLine("u", "burst", "SKILL_SolarBloom", true, 1, 1, "u", "u", 3, 6, 0.3f, false, 10)
                    == "CORE_AI_SEED_BURST_CHECK unit=u stage=burst ok=1 upgrade=SolarBloom free=1 seeds=1 own=1 summoner=u self=u dist=3 range=6 lowest=0.30 bloomFree=0 tick=10"
                && GroupAiRules.SeedCheckLine("u", "slot", null, false, 0, 0, null, "u", null, null, null, false, 1).Contains("upgrade=- free=0"),
            "party healer: the seed burst check line names where it stopped, logged on a change at most every 2 game seconds");
        Check(GroupAiRules.NativeProbeLine("u", "free", "check:InvalidTarget", "SKILL_BasicMagicMissile", 3)
                == "CORE_AI_NATIVE_PROBE unit=u skill=DelversLifebloom slotState=free slotNative=check:InvalidTarget chosen=BasicMagicMissile tick=3"
                && GroupAiRules.NativeSkipsCooldown && GroupAiRules.NativeStep(true, false, true, true, true, true) == "gcd"
                && GroupAiRules.NativeStep(false, false, true, true, true, true) == "nodata"
                && GroupAiRules.NativeStep(false, true, true, false, false, false) == "cd" && GroupAiRules.NativeStep(false, true, false, false, true, true) == "auto"
                && GroupAiRules.NativeStep(false, true, false, true, false, true) == "energy" && GroupAiRules.NativeStep(false, true, false, true, true, false) == "noskill"
                && GroupAiRules.NativeStep(false, true, false, true, true, true) == null
                && GroupAiRules.NativeProbeLine("u", "-", "auto", null, 4).EndsWith("chosen=- tick=4"),
            "group AI probe: slotState and slotNative of Lifebloom with the game's own choice");
    }

    static void HealerWithoutFireMissile()
    {
        {
            var herbalist = CoreUnitRules.Units.First(unit => unit.Role == "healer");
            Check(!herbalist.Skills.Contains("SKILL_FireMissile") && herbalist.Skills[0] == "SKILL_BasicMagicMissile"
                    && GroupAiRules.HealerHealBelow(null) == 0.9 && GroupAiRules.HealerHealBelow(2) == 1.0 && GroupAiRules.HealerHealBelow(0.75) == 0.75
                    && GroupAiRules.HealerHeals(0.89f, 0.9) && !GroupAiRules.HealerHeals(0.9f, 0.9) && !GroupAiRules.HealerHeals(1f, 0.9)
                    && GroupAiRules.HealerBasicSafe(3) && !GroupAiRules.HealerBasicSafe(2) && !GroupAiRules.HealerBasicSafe(1)
                    && GroupAiRules.HealerBasicPick(new (string, int)[] { ("a", 7), ("f", 5), ("n", 3) }, 5) == "f"
                    && GroupAiRules.HealerBasicPick(new (string, int)[] { ("a", 4), ("n", 3) }, 5) == "a"
                    && GroupAiRules.HealerBasicPick(new (string, int)[] { ("n", 6) }, 5) == null
                    && GroupAiRules.HealerBasicPick(new (string, int)[] { (null, 2), ("n", 4) }, 5) == "n",
                "herbalist: no Fire Missile, heals below 0.9 only, staff attack when safe on attacker, focus or nearest in exact range");
        }
        Check(GroupAiRules.HealWaits(true, new[] { 0.5 }) && GroupAiRules.HealWaits(true, new[] { 4.0, 1.0 })
                && !GroupAiRules.HealWaits(true, new[] { 1.5 }) && !GroupAiRules.HealWaits(true, new[] { 0.0 }) && !GroupAiRules.HealWaits(false, new[] { 0.5 })
                && !GroupAiRules.HealWaits(true, new double[0])
                && GroupAiRules.BloomTargetUseful(0.9f) && !GroupAiRules.BloomTargetUseful(0.95f)
                && GroupAiRules.EmergencyPick(0.5f, 0.2f) == "self" && GroupAiRules.EmergencyPick(0.2f, 0.3f) == "ally"
                && GroupAiRules.EmergencyPick(null, 0.1f) == "self" && GroupAiRules.EmergencyPick(0.5f, 0.5f) == null
                && LifebloomRules.SecondsUntilCharges(new LifebloomRules.Charges(3, 0, 12), 5, 2) == 0
                && LifebloomRules.SecondsUntilCharges(new LifebloomRules.Charges(1, 10.5, 12), 10, 2) == 0.5
                && LifebloomRules.SecondsUntilCharges(new LifebloomRules.Charges(0, 11, 12), 10, 2) == 13,
            "party healer: waits only for a heal free within a second, no Lifebloom above 90 %, the emergency heal may go to herself");
        Check(GroupAiRules.MostHurt(new[] { 0.6f, 0.8f }, 0, takesCaster: false) == 1
                && GroupAiRules.MostHurt(new[] { 0.6f, 0.8f, 0.7f }, 0, takesCaster: false) == 2
                && GroupAiRules.MostHurt(new[] { 0.6f, 1f }, 0, takesCaster: false) == -1
                && GroupAiRules.MostHurt(new[] { 0.6f }, 0, takesCaster: false) == -1,
            "ally skill the caster cannot be the target of: the most hurt of the others, nobody hurt keeps the game's target");
        Check(GroupAiRules.MostHurt(new[] { 0.6f, 0.8f }, 0, takesCaster: true) == 0
                && GroupAiRules.MostHurt(new[] { 0.8f, 0.6f }, 0, takesCaster: true) == 1
                && GroupAiRules.MostHurt(new[] { 1f, 1f }, 0, takesCaster: true) == 0
                && GroupAiRules.MostHurt(System.Array.Empty<float>(), -1, takesCaster: true) == -1,
            "ally skill the caster can be the target of: the most hurt one, the caster included");
        Check(GroupAiRules.MostHurt(new[] { 0.1f, 0.25f, 0.2f, 0.5f }, -1, takesCaster: true, i => i is 1 or 2) == 2
                && GroupAiRules.MostHurt(new[] { 0.25f, 0.1f }, -1, takesCaster: true, i => i == 0) == 0
                && GroupAiRules.MostHurt(new[] { 0.5f, 0.1f }, -1, takesCaster: true, _ => false) == 1,
            "ally skill: a critical member that still stands goes before one lying down");
        Check(Targets("private static IEntity MostHurtInReach(").Contains("GroupAiRules.MostHurt(shares, caster, TakesCaster(s.InMap, s.Self.Unit, skill), i => FallsNext(reached[i]))", System.StringComparison.Ordinal)
                && Targets("internal static bool TakesCaster(").Contains("skill._beforeActivationConditions", System.StringComparison.Ordinal)
                && Targets("internal static bool TakesCaster(").Contains("(int)ExecutionConditionType.ValidTarget, (int)ExecutionCheckResult.Failed_UnvalidTarget", System.StringComparison.Ordinal)
                && !Targets("internal static bool TakesCaster(").Contains("CheckForUseSkill", System.StringComparison.Ordinal),
            "ally skill: whether the caster can be the target is asked of the skill's condition for the target, not of the check of the use, which lets every target pass");
        CasterAnswers();
        HealthyCaster();
        Check(Targets("private static IEntity OwnTarget(").IndexOf("ValidTargetCondition.GetRequiredTargetEntityKey(skill.Key) != null) return current;", System.StringComparison.Ordinal) is > 0 and var building
                && Targets("private static IEntity OwnTarget(").IndexOf("OwnSeed(", System.StringComparison.Ordinal) < building
                && building < Targets("private static IEntity OwnTarget(").IndexOf("MostHurtInReach(", System.StringComparison.Ordinal),
            "ally skill: one that needs a building keeps the game's target, the upgrades of the own seed choose as before");
    }

    static string Targets(string head) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicyTargets.cs")), head) ?? "";

    static void HealthyCaster()
    {
        Check(GroupAiAllySkillRules.StaysWithGame(LifebloomRules.SkillKey, onCaster: true, 1f, gameHasOther: true),
            "ally skill: Lifebloom on its unhurt caster stays on the other unit the game chose");
        Check(!GroupAiAllySkillRules.StaysWithGame(LifebloomRules.SkillKey, onCaster: true, 0.99f, gameHasOther: true)
                && !GroupAiAllySkillRules.StaysWithGame(LifebloomRules.SkillKey, onCaster: true, 1f, gameHasOther: false)
                && !GroupAiAllySkillRules.StaysWithGame(LifebloomRules.SkillKey, onCaster: false, 1f, gameHasOther: true),
            "ally skill: a hurt caster keeps it, so does one the game chose herself, and another member in reach is not touched");
        Check(!GroupAiAllySkillRules.StaysWithGame("SKILL_EmbracingWave", onCaster: true, 1f, gameHasOther: true)
                && !GroupAiAllySkillRules.StaysWithGame("SKILL_GuardBarrier", onCaster: true, 1f, gameHasOther: true),
            "ally skill: a barrier or a buff on an unhurt caster stays as it is");
        Check(GroupAiAllySkillRules.OfAnother("mage", "healer") && !GroupAiAllySkillRules.OfAnother("Healer", "healer")
                && !GroupAiAllySkillRules.OfAnother(null, "healer") && !GroupAiAllySkillRules.OfAnother("", "healer"),
            "ally skill: a summon of somebody else is told from the healer's own and from a member");
        var choice = Targets("private static IEntity OwnTarget(");
        Check(choice.IndexOf("OfAnother(DelversSummons.OwnerOf(current), s.Guid)) current = null;", System.StringComparison.Ordinal) is > 0 and var summon
                && summon < choice.IndexOf("return hurt == null ||", System.StringComparison.Ordinal)
                && !GroupAiAllySkillRules.StaysWithGame(LifebloomRules.SkillKey, onCaster: true, 1f, gameHasOther: false),
            "ally skill: the game's target is not taken over when it is a summon of somebody else, Lifebloom then chooses as before");
        Check(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPatches.cs")).Contains("                __result = target;\n", System.StringComparison.Ordinal),
            "ally skill: a choice without a target reaches the game, so the healing touch does not go to that summon after all");
        Check(Targets("private static IEntity OwnTarget(").Contains("StaysWithGame(skill.Key, hurt.Guid == s.Self.Unit.Guid, s.Self.Share, current != null && current.Guid != s.Self.Unit.Guid)", System.StringComparison.Ordinal),
            "ally skill: the choice asks it only for a skill Core has not planned");
    }

    // The healing touch as the game has it: conditions for the user, the target, the range and the skill's use. On the caster the one for
    // the target refuses, the range is met, and the check of the use asks only the types in UseTypes.
    static void CasterAnswers()
    {
        const int target = 1, refusal = -997, fine = 1;
        var useTypes = new[] { 0, 2, 3, 4, 6, 7, 8, 9 };
        var touch = new[] { 0, 1, 5, 9 };
        var asked = new List<int>();
        int Game(int place)
        {
            asked.Add(touch[place]);
            return touch[place] == target ? refusal : fine;
        }
        Check(touch.Where(type => useTypes.Contains(type)).All(type => Game(System.Array.IndexOf(touch, type)) == fine),
            "ally skill: the check of the use lets the healing touch on the caster pass");
        asked.Clear();
        var answer = GroupAiAllySkillRules.Caster(touch, target, refusal, Game);
        Check(answer == GroupAiAllySkillRules.Refused && asked.SequenceEqual(new[] { target })
                && GroupAiRules.MostHurt(new[] { 0.5f, 0.8f }, 0, answer != GroupAiAllySkillRules.Refused) == 1,
            "ally skill: only the condition for the target is asked, it refuses the caster, and the touch goes to the other hurt member");
        Check(GroupAiAllySkillRules.Caster(touch, target, refusal, _ => fine) == GroupAiAllySkillRules.Taken
                && GroupAiAllySkillRules.Caster(new[] { 0, 5, 9 }, target, refusal, _ => refusal) == GroupAiAllySkillRules.Unasked
                && GroupAiAllySkillRules.Caster(System.Array.Empty<int>(), target, refusal, _ => refusal) == GroupAiAllySkillRules.Unasked,
            "ally skill: a skill the caster can take stays free, and a missing condition is told apart from a yes");
        Check(GroupAiRules.MostHurt(new[] { 1f }, 0, takesCaster: true) == 0 && GroupAiRules.MostHurt(new[] { 1f }, 0, takesCaster: false) == -1,
            "ally skill: a healer with nobody else in reach no longer takes herself for the touch, hurt or not, so the hurt member further off stays its target");
        Check(GroupAiAllySkillRules.Line("SKILL_HealingTouchAttack", answer) == "CORE_AI_ALLY_SKILL skill=SKILL_HealingTouchAttack caster=refused",
            "ally skill: the line names the skill and the answer");
    }

    static void PendingHeals()
    {
        Check(LifebloomRules.PendingMatch(new[] { 9.2, 86.6 }, 86.6) == 1 && LifebloomRules.PendingMatch(new[] { 9.2, 86.6 }, 9.2) == 0
                && LifebloomRules.PendingMatch(new[] { 9.2 }, 50) == -1 && LifebloomRules.PendingMatch(new[] { 9.2 }, 0) == 0
                && LifebloomRules.PendingMatch(new double[0], 9.2) == -1 && LifebloomRules.PendingMatch(new[] { 86.60001 }, 86.6) == 0
                && LifebloomRules.Effective(30, 48) == 78 && LifebloomRules.Effective(-1, 5) == 5,
            "Lifebloom: a processed heal finds its own pending entry by the amount, and effective is what arrived on head and body");
    }

    static void HealAmounts()
    {
        var npcPower = LifebloomRules.NpcPower(1800, 1.3);
        var npc = LifebloomRules.Cast(default, 0, npcPower, out _, LifebloomRules.NpcHealPerStack, LifebloomRules.NpcBurstPerStack);
        var player = LifebloomRules.Cast(default, 0, 50, out _, LifebloomRules.PlayerPerStack(null), LifebloomRules.PlayerBurst(null));
        Check(Math.Abs(LifebloomRules.HealFor(npc, 0, 1) - 1800 * 1.3 / 100) < 1e-9
                && Math.Abs(LifebloomRules.Burst(npc, 1) - 0.25 * 1800 * 1.3 / 100 / 0.04) < 1e-9
                && Math.Abs(LifebloomRules.HealFor(player, 0, 1) - 0.08 * 50) < 1e-9 && Math.Abs(LifebloomRules.Burst(player, 1) - 0.15 * 50) < 1e-9
                && LifebloomRules.PlayerPerStack(0.12) == 0.12 && LifebloomRules.PlayerPerStack(9) == LifebloomRules.PlayerPerStackMax
                && LifebloomRules.PlayerPerStack(-1) == 0.08 && LifebloomRules.PlayerBurst(5) == LifebloomRules.PlayerBurstMax && LifebloomRules.PlayerBurst(null) == 0.15
                && new LifebloomRules.State(1, 10, 10).PerStack == LifebloomRules.PlayerPerStackDefault
                && LifebloomRules.Cast(default, 0, 50, out _, LifebloomRules.PlayerPerStack(0), LifebloomRules.PlayerBurst(0)) is { PerStack: 0, BurstShare: 0 },
            "Lifebloom: players heal 0.08 per stack and 0.15 at the bloom from the settings; Core's enemies heal exactly as before");
    }

    static void OffGlobalCooldown()
    {
        var routes = new[]
        {
            (Name: "player", Key: LifebloomRules.SkillKey),
            (Name: "party AI", Key: LifebloomRules.SkillKey),
            (Name: "herbalist", Key: "SKILL_DelversLifebloom"),
        };
        foreach (var (name, key) in routes)
        {
            var full = LifebloomRules.Charges.Full;
            var one = LifebloomRules.Spend(full, 10, 12, out var cooldownOne);
            var two = LifebloomRules.Spend(one, 11, 12, out var cooldownTwo);
            LifebloomRules.Spend(two, 12, 12, out var cooldownNone);
            Check(LifebloomRules.SkipsGlobalCooldown(key) && LifebloomRules.PassesCooldownCheck(key, cooldownOne)
                    && LifebloomRules.PassesCooldownCheck(key, cooldownTwo) && !LifebloomRules.PassesCooldownCheck(key, cooldownNone),
                $"Lifebloom off the global cooldown ({name}): the check passes while a charge is left and fails once the last is spent");
        }
        Check(!LifebloomRules.SkipsGlobalCooldown(LifebloomRules.SkillTemplate) && !LifebloomRules.SkipsGlobalCooldown("SKILL_BasicMagicMissile")
                && !LifebloomRules.SkipsGlobalCooldown("") && !LifebloomRules.SkipsGlobalCooldown(null)
                && !LifebloomRules.PassesCooldownCheck(LifebloomRules.SkillTemplate, false) && !LifebloomRules.PassesCooldownCheck(null, false),
            "Lifebloom off the global cooldown: other skills, the healing touch and a publisher without a skill keep the global cooldown");
    }

    static void NpcStatFactor()
    {
        Check(LifebloomRules.NpcStatFactorKey == "bandits.lifebloom.statfactor" && LifebloomRules.NpcStatFactorDefault == 1.0 && LifebloomRules.NpcPercentMax == 10.0
                && LifebloomRules.NpcStatFactor(null) == 1.0 && LifebloomRules.NpcStatFactor(-0.5) == 1.0
                && LifebloomRules.NpcStatFactor(0) == 0.0 && LifebloomRules.NpcStatFactor(0.25) == 0.25 && LifebloomRules.NpcStatFactor(2.5) == 2.5
                && LifebloomRules.NpcStatFactor(10) == 10.0 && LifebloomRules.NpcStatFactor(10.5) == 10.0 && LifebloomRules.NpcStatFactor(1000) == 10.0
                && Math.Abs(LifebloomRules.NpcEffectivePercent(1, 20, 10, LifebloomRules.NpcStatFactor(null)) - 1.3) < 1e-9
                && LifebloomRules.NpcEffectivePercent(1, 20, 10, LifebloomRules.NpcStatFactor(0)) == 1.0,
            "Lifebloom: the NPC stat factor defaults to 1.0, keeps a set value up to the cap of 10 and is read as the effective percent's factor");
    }
}
