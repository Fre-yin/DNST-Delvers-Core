using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiRoleRules
{
    internal const float CriticalShare = 0.3f;
    // Below this share a member counts as hurt for the support's seed.
    internal const float HurtShare = 0.99f;
    internal const float DamageIdleSeconds = 3.5f;
    internal const float GatherQuietSeconds = 3f;
    internal const float SeedRenewSeconds = 2f;
    internal const int GridReach = TacticalFormationRules.GridSize / 2;

    internal static GroupAiRole Effective(GroupAiRole kit, TacticalRole player, bool basicRanged, bool basicMagic)
    {
        var damage = basicRanged ? GroupAiRole.Ranged : basicMagic ? GroupAiRole.Caster : GroupAiRole.Melee;
        return player switch
        {
            TacticalRole.Tank => kit == GroupAiRole.Heal ? GroupAiRole.Heal : GroupAiRole.Shield,
            TacticalRole.Damage => kit is GroupAiRole.Heal or GroupAiRole.Shield ? damage : kit,
            TacticalRole.Support => kit == GroupAiRole.Heal ? GroupAiRole.Heal : kit == GroupAiRole.Shield ? damage : kit,
            _ => kit
        };
    }

    internal const string ProvokeSkill = "SKILL_VileInsult";

    internal const string IronCladSkill = "SKILL_IronClad";
    internal const float IronCladShare = 0.3f;

    internal static bool TankIronClad(float share) => share < IronCladShare;

    internal static bool TankKeepsIronClad(TacticalRole player, string skill, float share)
        => player == TacticalRole.Tank && skill == IronCladSkill && !TankIronClad(share);

    internal static bool DamageIronClad(TacticalRole player, string skill, float share)
        => player == TacticalRole.Damage && skill == IronCladSkill && share < IronCladShare;

    internal static bool SkipsForDamage(TacticalRole player, string skill, float share)
        => player == TacticalRole.Damage && skill != null && (GroupAiRules.ShieldSkills.Contains(skill) || skill == ProvokeSkill)
            && !DamageIronClad(player, skill, share);

    internal enum TankTaunt { None, Area, Single }

    internal static TankTaunt GuardTaunt(bool areaFree, bool areaReaches, bool singleFree, bool singleReaches)
        => areaFree && areaReaches ? TankTaunt.Area : singleFree && singleReaches ? TankTaunt.Single : TankTaunt.None;

    internal static bool TauntsCooling(bool hasArea, bool areaFree, bool hasSingle, bool singleFree)
        => (hasArea || hasSingle) && !(hasArea && areaFree) && !(hasSingle && singleFree);

    // How near a gathering tank must come: the reach of the free taunt, Guardian's Taunt's area first. Provoke's range counts in
    // Manhattan cells here, which never lands beyond its real reach (the game measures it as the larger of the two axes).
    internal static int GatherReach(bool areaFree, int areaRadius, bool singleFree, int singleRange)
        => areaFree ? Math.Max(1, areaRadius) : singleFree ? Math.Max(1, singleRange) : Math.Max(1, areaRadius);

    internal static bool DropsUnderTac(bool groupAi, bool formation, TacticalRole player, string skill, bool inPriority, float share)
        => !groupAi && formation && !inPriority && SkipsForDamage(player, skill, share);

    internal static bool Critical(float share, bool lying) => lying || share < CriticalShare;

    internal static string GuardVictim(IReadOnlyList<(string Guid, TacticalRole Role, float Share, int Attackers)> allies)
    {
        if (allies == null) return null;
        string pick = null;
        var pickShare = float.MaxValue;
        foreach (var ally in allies)
        {
            if (ally.Attackers <= 0 || ally.Role is not (TacticalRole.Damage or TacticalRole.Support)) continue;
            if (ally.Share < pickShare)
            {
                pick = ally.Guid;
                pickShare = ally.Share;
            }
        }
        return pick;
    }

    // The cell a gathering tank walks to: on the straight way to the foe the first cell from which the taunt reaches it (Manhattan,
    // as the taunt's area). With that cell taken or beyond the grid's edge, the nearest free cell from which the taunt reaches, within
    // GridReach around the leader's cell. With none, the last free cell of the straight way. Null when the taunt already reaches or no
    // step brings the tank nearer.
    internal static (int X, int Y)? GatherCell((int X, int Y) from, (int X, int Y) foe, int tauntReach, (int X, int Y) leader,
        Func<int, int, bool> free)
    {
        var reach = Math.Max(1, tauntReach);
        if (GroupAiRules.Manhattan(from.X, from.Y, foe.X, foe.Y) <= reach) return null;
        var line = LineCell(from, foe, reach, leader, free);
        if (line is { } cell && GroupAiRules.Manhattan(cell.X, cell.Y, foe.X, foe.Y) <= reach) return cell;
        return ReachCell(from, foe, reach, leader, free) ?? line;
    }

    // Step by step toward the foe (a diagonal counts as one): the first free cell in reach, else the last free one before it, never
    // beyond GridReach around the leader's cell.
    private static (int X, int Y)? LineCell((int X, int Y) from, (int X, int Y) foe, int reach, (int X, int Y) leader, Func<int, int, bool> free)
    {
        (int X, int Y)? best = null;
        var at = from;
        while (GroupAiRules.Manhattan(at.X, at.Y, foe.X, foe.Y) > reach)
        {
            var next = (X: at.X + Math.Sign(foe.X - at.X), Y: at.Y + Math.Sign(foe.Y - at.Y));
            if (next == foe || GroupAiRules.Distance(next.X, next.Y, leader.X, leader.Y) > GridReach) break;
            at = next;
            if (free == null || free(at.X, at.Y)) best = at;
        }
        return best;
    }

    // The free cell in reach of the foe with the fewest steps from the tank; on a tie the straighter way, then the one nearer the foe.
    private static (int X, int Y)? ReachCell((int X, int Y) from, (int X, int Y) foe, int reach, (int X, int Y) leader, Func<int, int, bool> free)
    {
        (int X, int Y)? best = null;
        var bestCost = (Steps: int.MaxValue, Way: int.MaxValue, ToFoe: int.MaxValue);
        for (var x = leader.X - GridReach; x <= leader.X + GridReach; x++)
        for (var y = leader.Y - GridReach; y <= leader.Y + GridReach; y++)
        {
            var toFoe = GroupAiRules.Manhattan(x, y, foe.X, foe.Y);
            if (toFoe == 0 || toFoe > reach) continue;
            var cost = (Steps: GroupAiRules.Distance(x, y, from.X, from.Y), Way: GroupAiRules.Manhattan(x, y, from.X, from.Y), ToFoe: toFoe);
            if (cost.CompareTo(bestCost) >= 0 || (free != null && !free(x, y))) continue;
            best = (x, y);
            bestCost = cost;
        }
        return best;
    }

    internal static (int X, int Y)? StepInCell((int X, int Y) from, (int X, int Y) foe, (int X, int Y) victim, (int X, int Y) leader,
        Func<int, int, bool> free)
    {
        if (GroupAiRules.Distance(from.X, from.Y, foe.X, foe.Y) <= 1) return null;
        (int X, int Y)? best = null;
        var bestToVictim = int.MaxValue;
        var bestToTank = int.MaxValue;
        for (var dx = -1; dx <= 1; dx++)
        for (var dy = -1; dy <= 1; dy++)
        {
            var cell = (X: foe.X + dx, Y: foe.Y + dy);
            if ((dx == 0 && dy == 0) || cell == victim || GroupAiRules.Distance(cell.X, cell.Y, leader.X, leader.Y) > GridReach) continue;
            if (free != null && !free(cell.X, cell.Y)) continue;
            var toVictim = GroupAiRules.Distance(cell.X, cell.Y, victim.X, victim.Y);
            var toTank = GroupAiRules.Distance(cell.X, cell.Y, from.X, from.Y);
            if (toVictim > bestToVictim || (toVictim == bestToVictim && toTank >= bestToTank)) continue;
            best = cell;
            bestToVictim = toVictim;
            bestToTank = toTank;
        }
        return best ?? LineCell(from, foe, 1, leader, free);
    }

    internal static (int X, int Y)? ApproachCell((int X, int Y) from, (int X, int Y) foe, int range, Func<int, int, bool> free)
    {
        var reach = Math.Max(1, range);
        (int X, int Y)? best = null;
        var at = from;
        while (GroupAiRules.Distance(at.X, at.Y, foe.X, foe.Y) > reach)
        {
            at = (at.X + Math.Sign(foe.X - at.X), at.Y + Math.Sign(foe.Y - at.Y));
            if (free == null || free(at.X, at.Y)) best = at;
        }
        return best;
    }

    internal static bool GatherEnds(bool fight, float now, float since, float lastHit)
        => !fight || GameClockRules.Elapsed(now, Math.Max(since, lastHit), GatherQuietSeconds);

    internal static bool GathersBack(bool leader, bool atStart, bool ordered) => leader && !atStart && !ordered;

    internal static bool ActsUnderTac(bool groupAi, bool formation, TacticalRole role, bool gateOpen, bool foeNear, bool cooldown)
        => !groupAi && formation && role != TacticalRole.Neutral && gateOpen && foeNear && !cooldown;

    internal static bool RolesRead(bool groupAi, bool formation) => groupAi || formation;

    internal static bool RoamDue(bool fight, float now, float idleSince) => fight && GameClockRules.Elapsed(now, idleSince, DamageIdleSeconds);

    internal static int RoamTarget(IReadOnlyList<(int Distance, bool OnNonTank)> foes)
    {
        var pick = -1;
        for (var i = 0; foes != null && i < foes.Count; i++)
        {
            if (pick < 0) { pick = i; continue; }
            var better = foes[i].OnNonTank != foes[pick].OnNonTank ? foes[i].OnNonTank : foes[i].Distance < foes[pick].Distance;
            if (better) pick = i;
        }
        return pick;
    }

    internal const float SeedUpgradeShare = (GroupAiRules.EmergencyShare + 1f) / 2f;

    internal enum SeedStep { None, Seed, Upgrade }

    internal static SeedStep SeedRenewal(bool ownSeed, bool timeKnown, float secondsLeft, float? lowestInArea)
    {
        if (!SeedDue(ownSeed, timeKnown, secondsLeft)) return SeedStep.None;
        return ownSeed && lowestInArea is { } share && share < SeedUpgradeShare ? SeedStep.Upgrade : SeedStep.Seed;
    }

    internal const int CriticalSeedStack = 2;

    internal static bool CriticalSeed(bool critical, int ownSeedsOver) => critical && ownSeedsOver < CriticalSeedStack;

    internal static int SecondSeedFoe(IReadOnlyList<(int X, int Y)> foes, IReadOnlyList<(int X, int Y)> seeds)
    {
        var best = -1;
        var bestGap = -1;
        for (var i = 0; i < foes.Count; i++)
        {
            var gap = int.MaxValue;
            foreach (var seed in seeds) gap = Math.Min(gap, GroupAiRules.Distance(foes[i].X, foes[i].Y, seed.X, seed.Y));
            if (gap > bestGap)
            {
                best = i;
                bestGap = gap;
            }
        }
        return best;
    }

    internal static bool SeedDue(bool ownSeed, bool timeKnown, float secondsLeft)
        => !ownSeed || (timeKnown && secondsLeft <= SeedRenewSeconds);

    internal static int SeedFoe(IReadOnlyList<(int Hurt, int Members, int Distance)> foes)
    {
        var pick = -1;
        for (var i = 0; foes != null && i < foes.Count; i++)
        {
            var foe = foes[i];
            if (foe.Members <= 0) continue;
            if (pick < 0) { pick = i; continue; }
            var best = foes[pick];
            if (foe.Hurt != best.Hurt ? foe.Hurt > best.Hurt : foe.Members != best.Members ? foe.Members > best.Members : foe.Distance < best.Distance)
                pick = i;
        }
        return pick;
    }

    internal static bool TankHealAllows(TacticalRole role, bool self, bool critical)
        => self || role == TacticalRole.Tank || critical;

    internal static string RoleLine(string unit, TacticalRole player, GroupAiRole kit, GroupAiRole acts)
        => $"CORE_AI_PLAYER_ROLE unit={unit} role={TacticalRoles.Word(player) ?? "neutral"} kit={kit} acts={acts}";

    internal static string TankIdleLine(string unit, string why, long tick) => $"CORE_AI_ROLE_TANK unit={unit} action=none why={why} tick={tick}";

    internal static string TankLine(string unit, string action, string victim, string attacker, (int X, int Y)? cell, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_TANK unit={0} action={1} victim={2} attacker={3} cell={4} tick={5}",
            unit, action, victim ?? "-", attacker ?? "-", cell is { } c ? c.X + "," + c.Y : "-", tick);

    internal static string DamageLine(string unit, string action, string foe, bool onNonTank, float idle, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_DAMAGE unit={0} action={1} foe={2} nontank={3} idle={4:0.0} tick={5}",
            unit, action, foe ?? "-", onNonTank ? 1 : 0, idle, tick);

    internal static string HealLine(string unit, string role, string action, string skill, string target, float share, int hurt, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_HEAL unit={0} role={1} action={2} skill={3} target={4} share={5:0.00} hurt={6} tick={7}",
            unit, role, action, GroupAiRules.Short(skill), target ?? "-", share, hurt, tick);
}
