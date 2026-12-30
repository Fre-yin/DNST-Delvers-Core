#if BEPINEX
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    internal static Choice RoleFirst(GroupAiSituation s, out bool moved)
    {
        moved = false;
        summoned = false;
        PlacePlanned = false;
        var player = GroupAiRoles.PlayerOf(s.Guid);
        GroupAiRoleMoves.NoteReach(s);
        var first = TankAdvice.At(s, DelversTankOrderRank.First);
        if (first != null) return Record(s, first);
        if (player == TacticalRole.Neutral) return TankAdvice.At(s, DelversTankOrderRank.Rescue) is { } rescue ? Record(s, rescue) : null;
        var choice = GroupAiSecondTank.Taunt(s);
        if (player == TacticalRole.Tank)
        {
            choice = GroupAiCounterTank.Guard(s, out var foes, out var victim, out var why) ?? TankAdvice.At(s, DelversTankOrderRank.Rescue);
            // The tank's own choice takes that attack (Shield), after what is more urgent.
            if (choice == null && GroupAiGuardRules.LeavesToAttack(s.Role == GroupAiRole.Shield, GroupAiCounterTank.GatherReach(s) > 0, TankAdvice.TurnsSeveral(s))) return null;
            if (choice == null && foes.Count > 0 && GroupAiRoleMoves.TryGather(s, foes, victim, out why))
            {
                moved = true;
                return null;
            }
            choice ??= GroupAiCounterTank.Strike(s, foes, victim);
            choice ??= GroupAiOpening.Taunt(s);
            if (choice == null) TankIdle(s.Guid, why, why == GroupAiRoleRules.NoWay ? foes[0].Guid : null);
        }
        if (choice == null && s.Role == GroupAiRole.Heal && player is TacticalRole.Support or TacticalRole.Tank) choice = RoleHeal(s, player);
        if (choice == null && GroupAiSecondTank.Heals(s.Guid)) choice = RoleHeal(s, TacticalRole.Tank);
        if (choice == null && !summoned && !GroupAiSecondTank.HoldsSkills(s.Owner) && (player == TacticalRole.Damage || (player == TacticalRole.Support && s.Role != GroupAiRole.Heal)))
            choice = Water(s, player);
        if (summoned)
        {
            moved = true;
            return null;
        }
        return choice == null ? null : Record(s, choice);
    }

    // An attacker without a way to it is named, so its line comes once for each.
    private static readonly HashSet<string> tankIdleLogged = new(StringComparer.Ordinal);

    private static void TankIdle(string unit, string why, string attacker)
    {
        if (!string.IsNullOrEmpty(why) && tankIdleLogged.Add(unit + "|" + why + "|" + attacker)) Log(GroupAiRoleRules.TankIdleLine(unit, why, Tick(), attacker));
    }

    internal static void MarkRoleSkips(GroupAiSituation s)
    {
        var player = GroupAiRoles.PlayerOf(s.Guid);
        if (player == TacticalRole.Support) MarkBubblingSkips(s, player);
        if (player != TacticalRole.Damage && player != TacticalRole.Tank) return;
        foreach (var slot in s.Slots)
            if (slot.Free && (GroupAiRoleRules.SkipsForDamage(player, slot.Key, s.Self.Share, GroupAiSecondTank.KeepsShieldUp(s.Owner, slot.Key, s.Self.Share))
                || GroupAiRoleRules.TankKeepsIronClad(player, slot.Key, s.Self.Share))) slot.State = "role";
        if (!GroupAiSecondTank.HoldsSkills(s.Owner)) return;
        // Shield Up is still free here only in need.
        foreach (var slot in s.Slots)
            if (slot.Free && GroupAiSecondTankRules.WaitsForRescue(slot.Key, shieldsUp: true, s.Self.Share)) slot.State = GroupAiSecondTankRules.Rescuing;
    }

    // A support keeps its bubblelings: the skills that cost one read as not free, the wave aside (GroupAiWaterRules.SkipsForSupport).
    private static void MarkBubblingSkips(GroupAiSituation s, TacticalRole player)
    {
        int? bubblings = null;
        foreach (var slot in s.Slots)
        {
            if (!slot.Free) continue;
            if (slot.Key == WeakBanditKitKeys.SummonBubbling) bubblings ??= OwnWaterSummons(s.Guid).Bubblings;
            if (GroupAiWaterRules.SkipsForSupport(player, slot.Key, slot.Data?.CreatureKey, bubblings ?? 0)) slot.State = "role";
        }
    }

    // During the global cooldown: whether the role has something to do after it that comes before a mod's strike.
    internal static bool WaitsForRole(GroupAiSituation s)
    {
        if (GroupAiSettings.Enabled && GroupAiSeedStay.WalkDue(s)) return true;
        if (StrikeTarget.IsDamage(s)) return GroupAiSettings.Enabled && DamageIronClad(s) != null;
        if (s.Role == GroupAiRole.Heal && CriticalFigures(s).Count > 0) return true;
        return GroupAiCounterTank.GuardDue(s) || (GroupAiSettings.Enabled && s.Role == GroupAiRole.Shield && ShieldDue(s));
    }

    private static Choice DamageIronClad(GroupAiSituation s)
    {
        var slot = s.Find(GroupAiRoleRules.IronCladSkill);
        if (slot == null || slot.Data == null || !slot.Free || s.State != CombatState.InCombat
            || !GroupAiRoleRules.DamageIronClad(GroupAiRoles.PlayerOf(s.Guid), slot.Key, s.Self.Share)) return null;
        return NewChoice(slot.Key, null, "damage-ironclad");
    }

    // A second tank in need shields itself, nobody is taunted by it.
    private static Choice SecondShieldUp(GroupAiSituation s)
        => s.Find(GroupAiSecondTankRules.ShieldUpSkill) is { Free: true } slot && s.State == CombatState.InCombat && GroupAiSecondTank.KeepsShieldUp(s.Owner, slot.Key, s.Self.Share)
            ? NewChoice(slot.Key, null, "second-shield-up") : null;

    private static Choice RoleHeal(GroupAiSituation s, TacticalRole player)
    {
        var word = TacticalRoles.Word(player);
        var criticals = CriticalFigures(s);
        foreach (var critical in criticals)
        {
            var burst = Bloom(s, critical, "role-burst-lifebloom", emergency: true);
            if (burst == null) continue;
            Log(GroupAiRoleRules.HealLine(s.Guid, word, "burst", burst.Skill, critical.Guid, critical.Share, 0, Tick()));
            return burst;
        }
        if (player != TacticalRole.Support) return null;
        // None for one lying down while another critical member stands.
        if (GroupAiRoleRules.SeedMember(criticals, figure => GroupAiFormation.Lying(figure.Unit), GroupAiStance.SeedStepMember(s.Guid), figure => figure.Guid) is { } member)
        {
            var rescue = CriticalSeed(s, member, word);
            if (rescue != null || summoned) return rescue;
        }
        var water = Water(s, player);
        if (water != null || summoned) return water;
        var own = OwnSeed(s, out var standing, out var known, out var left);
        var lowest = standing != null ? LowestInSeedArea(s, standing) : null;
        var step = GroupAiRoleRules.SeedRenewal(own, known, left, lowest?.Share);
        if (step == GroupAiRoleRules.SeedStep.None) return null;
        if (step == GroupAiRoleRules.SeedStep.Upgrade)
        {
            var upgrade = HealUpgrade(s, standing);
            if (upgrade != null)
            {
                Log(GroupAiRoleRules.HealLine(s.Guid, word, "upgrade", upgrade.Skill, lowest.Guid, lowest.Share, 0, Tick()));
                return upgrade;
            }
        }
        var (anchor, hurt) = SupportSeedAnchor(s, out var missed);
        if (SeedAmong(s, missed, hurt))
        {
            Log(GroupAiRoleRules.HealLine(s.Guid, word, "seed-cell", SeedSkill, missed[0].Guid, missed[0].Share, missed.Count, Tick()));
            return null;
        }
        var seed = hurt > 0 ? Seed(s, anchor, "support-seed") : null;
        if (seed != null) Log(GroupAiRoleRules.HealLine(s.Guid, word, "seed", seed.Skill, anchor.Guid.ToString(), 0f, hurt, Tick()));
        return seed;
    }

    // The support's seed for one critical member: thrown at an enemy beside it, laid on a cell beside it, or a step toward it first. Null with
    // summoned set when an order went out, null without when nothing did.
    private static Choice CriticalSeed(GroupAiSituation s, GroupAiSituation.Figure member, string word)
    {
        var over = OwnSeedsOver(s, member);
        if (!GroupAiRoleRules.CriticalSeed(true, over.Count)) return null;
        var rescue = Seed(s, over.Count == 0 ? EnemyNextTo(s, member) : EnemyBesideSeeds(s, member, over),
            over.Count == 0 ? "support-seed-critical" : "support-seed-critical-second");
        if (rescue != null)
        {
            Log(GroupAiRoleRules.HealLine(s.Guid, word, over.Count == 0 ? "seed-critical" : "seed-critical-second", rescue.Skill,
                member.Guid, member.Share, 0, Tick()));
            GroupAiStance.NoteSeedCast(s);
            return rescue;
        }
        // No foe in reach beside the member: the seed on a free cell next to it (SeedBeside), the choice then stays empty.
        if (SeedBeside(s, member, over))
        {
            Log(GroupAiRoleRules.HealLine(s.Guid, word, over.Count == 0 ? "seed-critical-cell" : "seed-critical-second-cell", SeedSkill,
                member.Guid, member.Share, 0, Tick()));
            GroupAiStance.NoteSeedCast(s);
            summoned = true;
            return null;
        }
        // Just out of the seed's reach: one or two cells toward the member first, the seed comes with the next decision there.
        if (StepForSeed(s, member, over)) summoned = true;
        return null;
    }

    private static Choice TankHeal(GroupAiSituation s) => HealTanks(s) ?? Damage(s, "tankheal-damage", GroupAiRules.DamageReserve);

    // A second tank with heals does the same before its damage.
    private static Choice SecondHeal(GroupAiSituation s) => GroupAiSecondTank.Heals(s.Guid) ? HealTanks(s) : null;

    private static Choice HealTanks(GroupAiSituation s)
    {
        var tank = LowestTank(s);
        if (tank != null && tank.Share < GroupAiRules.HealShare)
        {
            var heal = Bloom(s, tank, "tankheal-lifebloom", emergency: false);
            if (heal != null) return heal;
        }
        var refresh = RefreshCandidate(s);
        if (refresh != null && TankHealAllows(s, refresh))
        {
            var bloom = Bloom(s, refresh, "tankheal-lifebloom-refresh", emergency: false);
            if (bloom != null) return bloom;
        }
        if (tank != null && tank.Share < GroupAiRules.SeedNearShare && OwnSeedDue(s))
        {
            var seed = Seed(s, EnemyNextTo(s, tank), TankSeedRule);
            if (seed != null) return seed;
        }
        return null;
    }

    private static bool TankHealAllows(GroupAiSituation s, GroupAiSituation.Figure figure)
        => figure != null && GroupAiRoleRules.TankHealAllows(GroupAiRoles.ChosenOf(figure.Guid), figure.Guid == s.Guid, IsCritical(figure));

    // Whether a second tank with heals may heal this other member now.
    internal static bool SecondHealAllows(GroupAiSituation.Figure figure)
        => GroupAiRoleRules.TankHealAllows(GroupAiRoles.ChosenOf(figure.Guid), false, IsCritical(figure));

    private static bool IsCritical(GroupAiSituation.Figure figure)
        => figure != null && GroupAiRoleRules.Critical(GroupAiLow.Share(figure.Unit, figure.Share, LowLine.Critical), GroupAiFormation.Lying(figure.Unit));

    private static bool TankHealer(GroupAiSituation s)
        => (s.Role == GroupAiRole.Heal && GroupAiRoles.PlayerOf(s.Guid) == TacticalRole.Tank) || GroupAiSecondTank.Heals(s.Guid);

    // A critical one that still stands comes first.
    private static GroupAiSituation.Figure LowestTank(GroupAiSituation s)
    {
        var lowest = GroupAiRoles.ChosenOf(s.Guid) == TacticalRole.Tank ? s.Self : null;
        foreach (var ally in s.Allies)
            if (GroupAiRoles.ChosenOf(ally.Guid) == TacticalRole.Tank && (lowest == null || GroupAiRoleRules.CompareCritical(!FallsNext(ally), ally.Share, !FallsNext(lowest), lowest.Share) < 0)) lowest = ally;
        return lowest;
    }

    // Those lying down come last.
    private static List<GroupAiSituation.Figure> CriticalFigures(GroupAiSituation s)
    {
        var result = new List<GroupAiSituation.Figure>();
        foreach (var figure in Party(s))
            if (IsCritical(figure)) result.Add(figure);
        result.Sort((x, y) => GroupAiRoleRules.CompareCritical(GroupAiFormation.Lying(x.Unit), x.Share, GroupAiFormation.Lying(y.Unit), y.Share));
        return result;
    }

    // Critical and still on its feet: a heal goes to it before one lying down.
    private static bool FallsNext(GroupAiSituation.Figure figure) => IsCritical(figure) && !GroupAiFormation.Lying(figure.Unit);

    private static bool OwnSeedDue(GroupAiSituation s)
    {
        var own = OwnSeed(s, out _, out var known, out var left);
        return GroupAiRoleRules.SeedDue(own, known, left);
    }

    private static bool OwnSeed(GroupAiSituation s, out IEntity seed, out bool known, out float left)
    {
        seed = null;
        known = true;
        left = 0f;
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var building = buildings[i];
            if (building == null || building.IsDead || building.Key != SeedBuilding || CoreGame.SummonerGuid(building.Cast<IEntity>()) != s.Guid) continue;
            var seconds = GroupAiHealerSeed.SecondsLeft(building.Guid.ToString(), out var life, out _);
            if (life < 0f) known = false;
            if (seed != null && seconds <= left) continue;
            seed = building.Cast<IEntity>();
            left = seconds;
        }
        return seed != null;
    }

    private static List<(int X, int Y)> OwnSeedsOver(GroupAiSituation s, GroupAiSituation.Figure figure)
    {
        var over = new List<(int X, int Y)>();
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var building = buildings[i];
            if (building == null || building.IsDead || building.Key != SeedBuilding || CoreGame.SummonerGuid(building.Cast<IEntity>()) != s.Guid) continue;
            var at = s.PositionOf(building.Cast<IEntity>());
            foreach (var cell in GroupAiHealerSeed.AuraCells(building.Guid.ToString(), at.x, at.y))
                if (cell == (figure.Position.x, figure.Position.y))
                {
                    over.Add((at.x, at.y));
                    break;
                }
        }
        return over;
    }

    private static IEntity EnemyBesideSeeds(GroupAiSituation s, GroupAiSituation.Figure figure, List<(int X, int Y)> seeds)
    {
        var near = new List<GroupAiSituation.Figure>();
        var cells = new List<(int X, int Y)>();
        foreach (var enemy in s.Enemies)
            if (GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1 && TakesSeed(s, enemy))
            {
                near.Add(enemy);
                cells.Add((enemy.Position.x, enemy.Position.y));
            }
        var pick = GroupAiRoleRules.SecondSeedFoe(cells, seeds);
        return pick < 0 ? null : near[pick].Unit.Cast<IEntity>();
    }

    private static GroupAiSituation.Figure LowestInSeedArea(GroupAiSituation s, IEntity seed)
    {
        var at = s.PositionOf(seed);
        var cells = new HashSet<(int X, int Y)>(GroupAiHealerSeed.AuraCells(seed.Guid.ToString(), at.x, at.y));
        GroupAiSituation.Figure lowest = null;
        foreach (var figure in Party(s))
            if (cells.Contains((figure.Position.x, figure.Position.y)) && (lowest == null || figure.Share < lowest.Share)) lowest = figure;
        return lowest;
    }

    private static Choice HealUpgrade(GroupAiSituation s, IEntity seed)
    {
        var slot = s.Find(SolarBloomSkill);
        if (slot == null || slot.Data == null || !slot.Free || seed == null) return null;
        if (!InReach(s, GroupAiSituation.Distance(s.Self.Position, s.PositionOf(seed)), slot.Data.Range)) return null;
        return NewChoice(slot.Key, seed, "support-seed-upgrade");
    }

    private const string SolarBloomSkill = "SKILL_SolarBloom";

    // Never one in a narrow place (TakesSeed). left: the hurt members beside such an enemy when it has more of them than the one taken
    // instead, else null.
    private static (IEntity Anchor, int Hurt) SupportSeedAnchor(GroupAiSituation s, out List<GroupAiSituation.Figure> left)
    {
        left = null;
        var slot = s.Find(SeedSkill);
        if (slot?.Data == null) return (null, 0);
        var foes = new List<GroupAiSituation.Figure>();
        var marks = new List<(int Hurt, int Members, int Distance)>();
        foreach (var enemy in s.Enemies)
        {
            if (!InReach(s, enemy.Reach, slot.Data.Range)) continue;
            var hurt = new List<GroupAiSituation.Figure>();
            var members = 0;
            foreach (var figure in Party(s))
            {
                var place = GroupAiFormation.PlaceOf(CoreGame.GuidOf(figure.Unit));
                var near = GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1
                           || (place is { } p && GroupAiRules.Distance(enemy.Position.x, enemy.Position.y, p.X, p.Y) <= 1);
                if (!near) continue;
                members++;
                if (figure.Share < GroupAiRoleRules.HurtShare) hurt.Add(figure);
            }
            if (members == 0) continue;
            if (!TakesSeed(s, enemy))
            {
                if (hurt.Count > (left?.Count ?? 0)) left = hurt;
                continue;
            }
            foes.Add(enemy);
            marks.Add((hurt.Count, members, enemy.Distance));
        }
        var pick = GroupAiRoleRules.SeedFoe(marks);
        if (left != null && pick >= 0 && marks[pick].Hurt >= left.Count) left = null;
        return pick < 0 ? (null, 0) : (foes[pick].Unit.Cast<IEntity>(), marks[pick].Hurt);
    }

    private static IEnumerable<GroupAiSituation.Figure> Party(GroupAiSituation s)
    {
        yield return s.Self;
        foreach (var ally in s.Allies) yield return ally;
    }
}
