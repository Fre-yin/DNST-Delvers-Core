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
        var player = GroupAiRoles.PlayerOf(s.Guid);
        GroupAiRoleMoves.NoteReach(s);
        if (player == TacticalRole.Neutral) return null;
        Choice choice = null;
        if (player == TacticalRole.Tank)
        {
            choice = GroupAiCounterTank.Guard(s, out var foe, out var victim, out var why);
            if (choice == null && foe != null && GroupAiRoleMoves.TryGather(s, foe, victim, out why))
            {
                moved = true;
                return null;
            }
            if (choice == null) TankIdle(s.Guid, why);
        }
        if (choice == null && s.Role == GroupAiRole.Heal && player is TacticalRole.Support or TacticalRole.Tank) choice = RoleHeal(s, player);
        if (choice == null && !summoned && (player == TacticalRole.Damage || (player == TacticalRole.Support && s.Role != GroupAiRole.Heal)))
            choice = Water(s, player);
        if (summoned)
        {
            moved = true;
            return null;
        }
        return choice == null ? null : Record(s, choice);
    }

    private static readonly HashSet<string> tankIdleLogged = new(StringComparer.Ordinal);

    private static void TankIdle(string unit, string why)
    {
        if (!string.IsNullOrEmpty(why) && tankIdleLogged.Add(unit + "|" + why)) Log(GroupAiRoleRules.TankIdleLine(unit, why, Tick()));
    }

    internal static void MarkRoleSkips(GroupAiSituation s)
    {
        var player = GroupAiRoles.PlayerOf(s.Guid);
        if (player != TacticalRole.Damage && player != TacticalRole.Tank) return;
        foreach (var slot in s.Slots)
            if (slot.Free && (GroupAiRoleRules.SkipsForDamage(player, slot.Key, s.Self.Share)
                || GroupAiRoleRules.TankKeepsIronClad(player, slot.Key, s.Self.Share))) slot.State = "role";
    }

    private static Choice DamageIronClad(GroupAiSituation s)
    {
        var slot = s.Find(GroupAiRoleRules.IronCladSkill);
        if (slot == null || slot.Data == null || !slot.Free || s.State != CombatState.InCombat
            || !GroupAiRoleRules.DamageIronClad(GroupAiRoles.PlayerOf(s.Guid), slot.Key, s.Self.Share)) return null;
        return NewChoice(slot.Key, null, "damage-ironclad");
    }

    private static Choice RoleHeal(GroupAiSituation s, TacticalRole player)
    {
        var word = TacticalRoles.Word(player);
        var criticals = CriticalFigures(s);
        foreach (var critical in criticals)
        {
            var burst = SingleAlly(s, "SKILL_HealingTouchAttack", critical, "role-burst-hand")
                ?? Bloom(s, critical, "role-burst-lifebloom", emergency: true)
                ?? OtherSingleHeal(s, critical, "role-burst-heal");
            if (burst == null) continue;
            Log(GroupAiRoleRules.HealLine(s.Guid, word, "burst", burst.Skill, critical.Guid, critical.Share, 0, Tick()));
            return burst;
        }
        if (player != TacticalRole.Support) return null;
        var lowestCritical = criticals.Count > 0 ? criticals[0] : null;
        var over = lowestCritical != null ? OwnSeedsOver(s, lowestCritical) : new List<(int X, int Y)>();
        if (GroupAiRoleRules.CriticalSeed(lowestCritical != null, over.Count))
        {
            var rescue = Seed(s, over.Count == 0 ? EnemyNextTo(s, lowestCritical) : EnemyBesideSeeds(s, lowestCritical, over),
                over.Count == 0 ? "support-seed-critical" : "support-seed-critical-second");
            if (rescue != null)
            {
                Log(GroupAiRoleRules.HealLine(s.Guid, word, over.Count == 0 ? "seed-critical" : "seed-critical-second", rescue.Skill,
                    lowestCritical.Guid, lowestCritical.Share, 0, Tick()));
                return rescue;
            }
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
        var (anchor, hurt) = SupportSeedAnchor(s);
        var seed = hurt > 0 ? Seed(s, anchor, "support-seed") : null;
        if (seed != null) Log(GroupAiRoleRules.HealLine(s.Guid, word, "seed", seed.Skill, anchor.Guid.ToString(), 0f, hurt, Tick()));
        return seed;
    }

    private static Choice TankHeal(GroupAiSituation s)
    {
        var tank = LowestTank(s);
        if (tank != null && tank.Share < GroupAiRules.HealShare)
        {
            var heal = Bloom(s, tank, "tankheal-lifebloom", emergency: false) ?? SingleAlly(s, "SKILL_HealingTouchAttack", tank, "tankheal-hand");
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
            var seed = Seed(s, EnemyNextTo(s, tank), "tankheal-seed");
            if (seed != null) return seed;
        }
        return Damage(s, "tankheal-damage", GroupAiRules.DamageReserve);
    }

    private static bool TankHealAllows(GroupAiSituation s, GroupAiSituation.Figure figure)
        => figure != null && GroupAiRoleRules.TankHealAllows(GroupAiRoles.PlayerOf(figure.Guid), figure.Guid == s.Guid, IsCritical(figure));

    private static bool IsCritical(GroupAiSituation.Figure figure)
        => figure != null && GroupAiRoleRules.Critical(GroupAiLow.Share(figure.Unit, figure.Share, LowLine.Critical), GroupAiFormation.Lying(figure.Unit));

    private static bool TankHealer(GroupAiSituation s) => s.Role == GroupAiRole.Heal && GroupAiRoles.PlayerOf(s.Guid) == TacticalRole.Tank;

    private static GroupAiSituation.Figure LowestTank(GroupAiSituation s)
    {
        var lowest = GroupAiRoles.PlayerOf(s.Guid) == TacticalRole.Tank ? s.Self : null;
        foreach (var ally in s.Allies)
            if (GroupAiRoles.PlayerOf(ally.Guid) == TacticalRole.Tank && (lowest == null || ally.Share < lowest.Share)) lowest = ally;
        return lowest;
    }

    private static List<GroupAiSituation.Figure> CriticalFigures(GroupAiSituation s)
    {
        var result = new List<GroupAiSituation.Figure>();
        foreach (var figure in Party(s))
            if (IsCritical(figure)) result.Add(figure);
        result.Sort((x, y) => x.Share.CompareTo(y.Share));
        return result;
    }

    private static Choice OtherSingleHeal(GroupAiSituation s, GroupAiSituation.Figure figure, string rule)
    {
        foreach (var slot in s.Slots)
        {
            if (!slot.Free || slot.Data == null || slot.Data.AffectTarget != AffectTarget.SingleAlly || !GroupAiRules.HealSkills.Contains(slot.Key)) continue;
            if (slot.Key == LifebloomRules.SkillKey || slot.Key == SeedSkill || !InReach(s, figure.Distance, slot.Data.Range)) continue;
            return NewChoice(slot.Key, figure.Unit.Cast<IEntity>(), rule);
        }
        return null;
    }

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
            if (GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1)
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

    private static (IEntity Anchor, int Hurt) SupportSeedAnchor(GroupAiSituation s)
    {
        var slot = s.Find(SeedSkill);
        if (slot?.Data == null) return (null, 0);
        var foes = new List<GroupAiSituation.Figure>();
        var marks = new List<(int Hurt, int Members, int Distance)>();
        foreach (var enemy in s.Enemies)
        {
            if (!InReach(s, enemy.Distance, slot.Data.Range)) continue;
            var hurt = 0;
            var members = 0;
            foreach (var figure in Party(s))
            {
                var place = GroupAiFormation.PlaceOf(CoreGame.GuidOf(figure.Unit));
                var near = GroupAiSituation.Distance(enemy.Position, figure.Position) <= 1
                           || (place is { } p && GroupAiRules.Distance(enemy.Position.x, enemy.Position.y, p.X, p.Y) <= 1);
                if (!near) continue;
                members++;
                if (figure.Share < GroupAiRoleRules.HurtShare) hurt++;
            }
            foes.Add(enemy);
            marks.Add((hurt, members, enemy.Distance));
        }
        var pick = GroupAiRoleRules.SeedFoe(marks);
        return pick < 0 ? (null, 0) : (foes[pick].Unit.Cast<IEntity>(), marks[pick].Hurt);
    }

    private static IEnumerable<GroupAiSituation.Figure> Party(GroupAiSituation s)
    {
        yield return s.Self;
        foreach (var ally in s.Allies) yield return ally;
    }
}
