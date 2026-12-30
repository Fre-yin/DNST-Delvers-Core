#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    private static Choice Heal(GroupAiSituation s)
    {
        var burst = SeedBurst(s);
        if (burst != null) return burst;
        var lowest = s.LowestAlly;
        var urgent = EmergencyTarget(s);
        if (urgent != null)
        {
            var emergency = Bloom(s, urgent, "heal-emergency-lifebloom", emergency: true)
                ?? Seed(s, EnemyNextTo(s, urgent), "heal-emergency-seed")
                ?? SeedCell(s, urgent);
            if (emergency != null) return emergency;
        }
        if (lowest != null && lowest.Share < GroupAiRules.HealShare)
        {
            var bloom = Bloom(s, lowest, "heal-lifebloom", emergency: false);
            if (bloom != null) return bloom;
        }
        var refresh = Bloom(s, RefreshCandidate(s), "heal-lifebloom-refresh", emergency: false);
        if (refresh != null) return refresh;
        var anchor = SeedAnchor(s, GroupAiRules.SeedNearShare, out var left, out var instead);
        if (HealerSeeds(s) && SeedAmong(s, left, instead)) return NewChoice("", null, "heal-seed-cell");
        if (anchor != null || s.AlliesBelow(GroupAiRules.SeedShare) >= 2)
        {
            var seed = Seed(s, anchor ?? SeedAnchor(s, 2f, out _, out _), "heal-seed");
            if (seed != null) return seed;
        }
        var upkeep = Seed(s, SeedAnchor(s, 2f, out _, out _), "heal-seed-upkeep");
        if (upkeep != null) return upkeep;
        if (GroupAiRules.HealWaits(s.AnyAllyBelow(GroupAiRules.HealShare), HealSecondsUntilFree(s)))
        {
            return NewChoice("", null, "heal-wait");
        }
        return Damage(s, HealDamageRule, GroupAiRules.DamageReserve);
    }

    private sealed class SeedCheck
    {
        internal int Stage;
        internal string Upgrade;
        internal bool Free;
        internal int Seeds;
        internal int Own;
        internal string Summoner;
        internal int? Distance;
        internal int? Range;
        internal float? Lowest;
        internal bool BloomFree;

        internal void Reach(int stage) => Stage = Math.Max(Stage, stage);
    }

    private static Choice SeedBurst(GroupAiSituation s)
    {
        var check = new SeedCheck();
        GroupAiSituation.Slot upgrade = null;
        foreach (var key in SeedUpgrades)
        {
            var slot = s.Find(key);
            if (slot == null) continue;
            check.Upgrade ??= slot.Key;
            if (slot.Free && slot.Data != null) { upgrade = slot; break; }
        }
        if (upgrade == null) return SeedChecked(s, check, null);
        check.Upgrade = upgrade.Key;
        check.Free = true;
        check.Reach(1);
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        var owner = CoreGame.GuidOf(s.Owner);
        var bloom = s.Find(LifebloomRules.SkillKey);
        check.BloomFree = bloom != null && bloom.Free && Lifebloom.ChargesOf(owner) > 0;
        check.Range = upgrade.Data.Range;
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var seed = buildings[i];
            if (seed == null || seed.IsDead || seed.Key != SeedBuilding) continue;
            check.Seeds++;
            var summoner = CoreGame.SummonerGuid(seed.Cast<IEntity>());
            if (check.Summoner == null || summoner == s.Guid) check.Summoner = summoner;
            if (summoner != s.Guid) continue;
            check.Own++;
            check.Reach(2);
            var at = s.PositionOf(seed.Cast<IEntity>());
            var distance = GroupAiSituation.Distance(s.Self.Position, at);
            if (check.Distance == null || distance < check.Distance) check.Distance = distance;
            if (!InReach(s, distance, upgrade.Data.Range)) continue;
            check.Reach(3);
            float? lowest = null;
            if (GroupAiRules.NextToSeed(at.x, at.y, s.Self.Position.x, s.Self.Position.y)) lowest = GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.Emergency);
            foreach (var ally in s.Allies)
            {
                if (!GroupAiRules.NextToSeed(at.x, at.y, ally.Position.x, ally.Position.y)) continue;
                var share = GroupAiLow.Share(ally.Unit, ally.Share, LowLine.Emergency);
                if (lowest == null || share < lowest) lowest = share;
            }
            if (lowest == null) continue;
            check.Reach(4);
            if (check.Lowest == null || lowest < check.Lowest) check.Lowest = lowest;
            if (!GroupAiRules.SeedBurstNow(lowest, check.BloomFree)) continue;
            check.Reach(5);
            check.Lowest = lowest;
            Log(GroupAiRules.SeedBurstLine(s.Guid, seed.Guid.ToString(), upgrade.Key, lowest, Tick()));
            return SeedChecked(s, check, NewChoice(upgrade.Key, seed.Cast<IEntity>(), "heal-seed-burst"));
        }
        return SeedChecked(s, check, null);
    }

    private static Choice SeedChecked(GroupAiSituation s, SeedCheck check, Choice choice)
    {
        var stage = GroupAiRules.SeedCheckStages[check.Stage];
        var now = GameClock.Now;
        var last = seedChecks.TryGetValue(s.Guid, out var seen) ? seen : (Stage: (string)null, At: 0f);
        if (!GroupAiRules.SeedCheckDue(last.Stage, last.At, stage, now)) return choice;
        seedChecks[s.Guid] = (stage, now);
        DelversHost.Info(GroupAiRules.SeedCheckLine(s.Guid, stage, check.Upgrade, check.Free, check.Seeds, check.Own, check.Summoner,
            s.Guid, check.Distance, check.Range, check.Lowest, check.BloomFree, Tick()));
        return choice;
    }

    // One lying down only when nobody who stands is in an emergency; for a healer with the role tank those standing count that it may heal.
    private static GroupAiSituation.Figure EmergencyTarget(GroupAiSituation s)
    {
        var tank = TankHealer(s);
        return EmergencyAmong(s, figure => !GroupAiFormation.Lying(figure.Unit) && (!tank || TankHealAllows(s, figure))) ?? EmergencyAmong(s, _ => true);
    }

    private static GroupAiSituation.Figure EmergencyAmong(GroupAiSituation s, Func<GroupAiSituation.Figure, bool> counts)
    {
        GroupAiSituation.Figure lowest = null;
        var lowestShare = float.MaxValue;
        foreach (var ally in s.Allies)
        {
            if (!counts(ally)) continue;
            var share = GroupAiLow.Share(ally.Unit, ally.Share, LowLine.Emergency);
            if (share >= lowestShare) continue;
            lowest = ally;
            lowestShare = share;
        }
        return GroupAiRules.EmergencyPick(lowest == null ? null : lowestShare, GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.Emergency)) switch
        {
            "self" => s.Self,
            "ally" => lowest,
            _ => null
        };
    }

    private static List<double> HealSecondsUntilFree(GroupAiSituation s)
    {
        var seconds = new List<double>();
        foreach (var key in new[] { LifebloomRules.SkillKey, SeedSkill })
        {
            var slot = s.Find(key);
            if (slot == null) continue;
            if (slot.State == "cd") seconds.Add(slot.CooldownLeft);
            else if (key == LifebloomRules.SkillKey && slot.Free) seconds.Add(Lifebloom.SecondsUntilCharges(CoreGame.GuidOf(s.Owner), 2));
        }
        return seconds;
    }

    private static Choice Bloom(GroupAiSituation s, GroupAiSituation.Figure ally, string rule, bool emergency)
    {
        var slot = s.Find(LifebloomRules.SkillKey);
        if (slot == null || slot.Data == null || !slot.Free || ally == null) return null;
        if (!HealReaches(s, ally.Distance, slot.Data.Range) || !GroupAiRules.BloomTargetUseful(ally.Share)) return null;
        var charges = Lifebloom.ChargesOf(CoreGame.GuidOf(s.Owner));
        if (charges <= 0 || (!emergency && charges < 2)) return null;
        if (FullStacks(ally)) return null;
        Lifebloom.BuffOn(CoreGame.GuidOf(ally.Unit), out var stacks, out var secondsLeft);
        lifeblooms++;
        Log(GroupAiRules.LifebloomLine(s.Guid, ally.Guid, stacks, secondsLeft, charges, rule));
        return NewChoice(slot.Key, ally.Unit.Cast<IEntity>(), rule);
    }

    private static GroupAiSituation.Figure RefreshCandidate(GroupAiSituation s)
    {
        foreach (var ally in s.Allies)
        {
            if (ally.Share < GroupAiRules.SeedNearShare && Lifebloom.BuffOn(CoreGame.GuidOf(ally.Unit), out var stacks, out var secondsLeft)
                && stacks > 0 && secondsLeft <= LifebloomRules.RefreshBurstBelow)
                return ally;
        }
        return null;
    }

    internal static Choice DecideOffGcd(GroupAiSituation s) => DecideOffGcd(s, anyRole: false, source: "offgcd-ai");

    private static Choice DecideOffGcd(GroupAiSituation s, bool anyRole, string source)
    {
        if (!anyRole && s.Role != GroupAiRole.Heal && !TankHealer(s)) return null;
        var lowest = s.LowestAlly;
        Choice choice = null;
        var urgent = EmergencyTarget(s);
        if (TankHealer(s))
        {
            if (!TankHealAllows(s, urgent)) urgent = null;
            lowest = LowestTank(s);
        }
        if (urgent != null) choice = Bloom(s, urgent, "heal-emergency-lifebloom", emergency: true);
        if (choice == null && lowest != null && lowest.Share < GroupAiRules.HealShare) choice = Bloom(s, lowest, "heal-lifebloom", emergency: false);
        if (choice == null && (!TankHealer(s) || TankHealAllows(s, RefreshCandidate(s))))
            choice = Bloom(s, RefreshCandidate(s), "heal-lifebloom-refresh", emergency: false);
        if (choice == null) return null;
        decisions++;
        ruleCounts[choice.Rule] = ruleCounts.TryGetValue(choice.Rule, out var count) ? count + 1 : 1;
        pending[s.Guid] = choice;
        Log(GroupAiRules.OffGcdRuleLine(s.Guid, choice.Rule, choice.Skill, choice.Target.Guid.ToString(), lowest?.Guid ?? "-"));
        DelversHost.Info(LifebloomRules.OgcdLine(s.Guid, Lifebloom.ChargesOf(CoreGame.GuidOf(s.Owner)), source));
        var player = TankHealer(s) ? TacticalRole.Tank : GroupAiRoles.PlayerOf(s.Guid);
        if (player is TacticalRole.Support or TacticalRole.Tank && urgent != null && choice.Target.Guid.ToString() == urgent.Guid
            && IsCritical(urgent))
            Log(GroupAiRoleRules.HealLine(s.Guid, TacticalRoles.Word(player), "burst", choice.Skill, urgent.Guid, urgent.Share, 0, Tick()));
        return choice;
    }

    private static Choice Seed(GroupAiSituation s, IEntity anchor, string rule)
    {
        var slot = s.Find(SeedSkill);
        if (slot == null || slot.Data == null || !slot.Free || anchor == null) return null;
        if (!HealReaches(s, s.ReachTo(anchor), slot.Data.Range)) return null;
        return NewChoice(slot.Key, anchor, rule);
    }

    // A seed for a hurt member stays beside it, whatever would turn an attack to another target: the healer's own enemy, one in reach of its
    // place, a building the player ordered, an area in the way. The sun heart bloom grows on a solar bloom and nowhere else.
    internal static bool KeepsSeed(UnitEntity owner, ActiveSkill_Base skill)
        => skill?.Key == GroupAiSunHeartRules.SkillKey || (skill?.Key == SeedSkill && owner != null
            && GroupAiSeedCellRules.ForMember(LastRule(owner.Guid.ToString()), GameClockRules.Since(GameClock.Now, LastRuleAt(owner.Guid.ToString()))));

    private const string TankSeedRule = "tankheal-seed";

    // A second tank heals from where it stands too: with the game's extra cell it would walk to the member it heals.
    private static bool HealReaches(GroupAiSituation s, int distance, int range)
        => GroupAiSecondTank.Heals(s.Guid) ? GroupAiRules.InRangeExact(distance, range) : InReach(s, distance, range);

    // Never one in a narrow place (TakesSeed). left: the members beside such an enemy when it has more of them than the enemy taken
    // instead (reached), else null.
    private static IEntity SeedAnchor(GroupAiSituation s, float share, out List<GroupAiSituation.Figure> left, out int reached)
    {
        GroupAiSituation.Figure best = null;
        left = null;
        reached = 0;
        foreach (var enemy in s.Enemies)
        {
            var beside = new List<GroupAiSituation.Figure>();
            foreach (var figure in Party(s))
                if (figure.Share < share && GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1) beside.Add(figure);
            var count = beside.Count;
            if (count == 0 || count < reached || (count == reached && enemy.Distance >= best.Distance)) continue;
            if (TakesSeed(s, enemy))
            {
                best = enemy;
                reached = count;
            }
            else if (left == null || count > left.Count) left = beside;
        }
        if (left != null && left.Count <= reached) left = null;
        return best?.Unit.Cast<IEntity>();
    }

    private static IEntity EnemyNextTo(GroupAiSituation s, GroupAiSituation.Figure figure)
    {
        if (figure == null) return null;
        foreach (var enemy in s.Enemies)
            if (GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1 && TakesSeed(s, enemy)) return enemy.Unit.Cast<IEntity>();
        return null;
    }
}
