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

    // keepsShieldUp: a second tank in need (GroupAiSecondTankRules.ShieldsUp). advised: a skill a mod registered for tanks.
    internal static bool SkipsForDamage(TacticalRole player, string skill, float share, bool keepsShieldUp = false, bool advised = false)
        => player == TacticalRole.Damage && skill != null && (advised || GroupAiRules.ShieldSkills.Contains(skill) || IsTaunt(skill))
            && !DamageIronClad(player, skill, share) && !(keepsShieldUp && skill == GroupAiSecondTankRules.ShieldUpSkill);

    // The skills of the game that take an enemy on their user.
    internal static bool IsTaunt(string skill) => skill is "SKILL_GuardiansTaunt" or ProvokeSkill or GroupAiMainTankRules.DuelSkill;

    internal enum TankTaunt { None, Area, Single }

    internal static TankTaunt GuardTaunt(bool areaFree, bool areaReaches, bool singleFree, bool singleReaches)
        => areaFree && areaReaches ? TankTaunt.Area : singleFree && singleReaches ? TankTaunt.Single : TankTaunt.None;

    // Why a tank stays where it is (GroupAiRoleMoves.StaysBecause).
    internal static string StaysBecause(bool ordered, bool formation, bool inSeed, bool isOut, bool holds)
        => ordered ? "player-order" : !formation ? "no-formation" : inSeed ? "seed-stay" : isOut || holds ? null : "not-holding";

    // Whether a tank can help the attacked member at all: by a taunt that reaches one of its attackers and lasts, or by a walk, when it
    // may go (StaysBecause). With no taunt ready it steps in next to an attacker, so there is nothing to do once it stands there.
    internal static bool GuardHelps(bool tauntReady, bool walks, IReadOnlyList<(bool Breaks, bool Reached, int Distance)> attackers)
    {
        if (!tauntReady)
        {
            foreach (var attacker in attackers) if (attacker.Distance <= 1) return false;
            return walks && attackers.Count > 0;
        }
        foreach (var attacker in attackers) if (!attacker.Breaks && (attacker.Reached || walks)) return true;
        return false;
    }

    // How near a gathering tank must come: the reach of the free taunt, Guardian's Taunt's area first. Provoke's range counts in
    // Manhattan cells here, which never lands beyond its real reach (the game measures it as the larger of the two axes).
    // 0 while no taunt is ready: the tank then steps in next to the attacker, as one without a taunt.
    internal static int GatherReach(bool areaFree, int areaRadius, bool singleFree, int singleRange)
        => areaFree ? Math.Max(1, areaRadius) : singleFree ? Math.Max(1, singleRange) : 0;

    internal static bool DropsUnderTac(bool groupAi, bool formation, TacticalRole player, string skill, bool inPriority, float share, bool keepsShieldUp = false, bool advised = false)
        => !groupAi && formation && !inPriority && SkipsForDamage(player, skill, share, keepsShieldUp, advised);

    // Below the critical line, or lying at near-death and not healed to the full: a heal gives one at full health nothing.
    internal static bool Critical(float share, bool lying) => share < CriticalShare || (lying && Math.Round(share, 3) < 1);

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

    // The last moment a tank out on its way did something itself: it set out, stood for an attacker, struck an enemy or began a taunt.
    internal static float LastDeed(float since, float stood, float acted) => Math.Max(since, Math.Max(stood, acted));

    // since: the last moment a tank without a taunt stayed at its attacker counts too (GroupAiGuardRules.StaysAt).
    internal static bool GatherEnds(bool fight, float now, float since, float lastHit)
        => !fight || GameClockRules.Elapsed(now, Math.Max(since, lastHit), GatherQuietSeconds);

    internal static bool GathersBack(bool leader, bool atStart, bool ordered) => leader && !atStart && !ordered;

    // Whether the player's word ends a tank's way out: an attack order that stands, or any order within the quiet time after it.
    internal static bool OrderEndsGather(bool attackOrder, bool quiet) => attackOrder || quiet;

    // A walk back given to a leader that is held in place ends at once. So it waits until the leader can walk, unless the player just
    // gave it an order (quiet).
    internal static bool BackWaits(bool goes, bool held, bool quiet) => goes && held && !quiet;

    internal static bool ActsUnderTac(bool groupAi, bool formation, TacticalRole role, bool gateOpen, bool foeNear, bool cooldown)
        => !groupAi && formation && role != TacticalRole.Neutral && gateOpen && foeNear && !cooldown;

    internal static bool RolesRead(bool groupAi, bool formation) => groupAi || formation;

    // The role a member acts by. Without the group AI a member whose formation is switched off does nothing by its role, it fights as in
    // the game; its bonus stays (TacticalRoleBonusRules.Wanted).
    // secondTank: another one is the main tank of the fight.
    internal static TacticalRole Acting(TacticalRole chosen, bool groupAi, bool switchedOn, bool secondTank = false)
        => !groupAi && !switchedOn ? TacticalRole.Neutral : secondTank && chosen == TacticalRole.Tank ? TacticalRole.Damage : chosen;

    // Whether a member leaves an enemy asleep that has not noticed the group: only a damage dealer, only while the group fights, and neither
    // against the player's attack order on it nor against a taunt of it.
    internal static bool LeavesAsleep(TacticalRole player, bool fight, bool unaware, bool ordered, bool forced)
        => player == TacticalRole.Damage && fight && unaware && !ordered && !forced;

    internal static string AsleepLine(string unit, string sleeper, string instead, long tick)
        => $"CORE_AI_ROLE_DAMAGE unit={unit} action=asleep sleeper={sleeper} instead={instead ?? "-"} tick={tick.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    // An attack chosen earlier that would have struck a sleeper did not start.
    internal static string AsleepStartLine(string unit, string sleeper, long tick)
        => $"CORE_AI_ROLE_DAMAGE unit={unit} action=asleep-start sleeper={sleeper} tick={tick.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    internal static bool RoamDue(bool fight, float now, float idleSince) => fight && GameClockRules.Elapsed(now, idleSince, DamageIdleSeconds);

    // How far a member strikes from its place, for that wait: its basic attack and the skills on enemies it uses by itself. A skill its
    // role never uses by itself (skipped, as SkipsForDamage and CastsByItself) counts only from the player's priority places. A skill that
    // cannot be cast now (CanCast) strikes nobody, so it does not count until it is ready; the basic attack always does.
    internal static int StrikeReach(int basicRange, IEnumerable<(int Range, bool Skipped, bool InPriority, bool NotReady)> skills)
    {
        var reach = Math.Max(1, basicRange);
        foreach (var (range, skipped, inPriority, notReady) in skills)
            if (!notReady && (inPriority || !skipped)) reach = Math.Max(reach, range);
        return reach;
    }

    // The slot states in which a skill is cast from nowhere, however near the enemy is. A refusal for the target or its distance is none
    // of them: such a skill strikes as soon as an enemy comes near enough.
    private static readonly string[] CannotCast =
        { "cd", "check:NotEquipped", "check:NotEnoughEnergy", "check:NotEnoughItem", "check:NotEnoughCreature", "check:NotHasSkill" };

    internal static bool CanCast(string state) => Array.IndexOf(CannotCast, state) < 0;

    // Whether the group AI's own choice casts a ready skill on enemies in this situation: the vines only to escape, a bow's arrow rain only
    // where it pays (rainPays), every other skill while the energy reserve stays (reserve).
    internal static bool CastsByItself(GroupAiRole role, string skill, bool rainPays, bool reserve)
        => skill != GroupAiRules.VinesSkill && (role == GroupAiRole.Ranged && skill == GroupAiRules.RainSkill ? rainPays : reserve);

    // One without a way is passed over for the next; the question is put only until one has a way.
    internal static int RoamTarget(IReadOnlyList<(int Distance, bool OnNonTank)> foes, Func<int, bool> hasWay = null)
    {
        var without = new HashSet<int>();
        while (true)
        {
            var pick = NextRoamTarget(foes, without);
            if (pick < 0 || hasWay == null || hasWay(pick)) return pick;
            without.Add(pick);
        }
    }

    // The enemies with a way first; without any, those that are only crowded (GroupAiCrowd).
    internal static int RoamTarget(IReadOnlyList<(int Distance, bool OnNonTank)> foes, Func<int, bool> hasWay, Func<int, bool> isCrowded, out bool crowded)
    {
        var pick = RoamTarget(foes, hasWay);
        crowded = false;
        if (pick >= 0) return pick;
        pick = RoamTarget(foes, isCrowded);
        crowded = pick >= 0;
        return pick;
    }

    // Whether one of the cells within the range of the enemy's cells is connected, the nearest cells first.
    internal static bool LeadsInto(IReadOnlyList<(int X, int Y)> foe, int range, Func<int, int, bool> connected)
    {
        for (var ring = 1; ring <= Math.Max(1, range); ring++)
            foreach (var cell in foe)
                for (var x = -ring; x <= ring; x++)
                    for (var y = -ring; y <= ring; y += Math.Abs(x) == ring ? 1 : 2 * ring)
                        if (connected(cell.X + x, cell.Y + y)) return true;
        return false;
    }

    private static int NextRoamTarget(IReadOnlyList<(int Distance, bool OnNonTank)> foes, HashSet<int> without)
    {
        var pick = -1;
        for (var i = 0; foes != null && i < foes.Count; i++)
        {
            if (without.Contains(i)) continue;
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

    // The order among critical members: those that still stand before those lying down, whom no heal gets up again, then the lower share.
    internal static int CompareCritical(bool lies, float share, bool otherLies, float otherShare) => lies != otherLies ? (lies ? 1 : -1) : share.CompareTo(otherShare);

    // Whom the support's seed is for: the first critical member, but the one it stepped out for while that one stands. Null for none.
    internal static T SeedMember<T>(IReadOnlyList<T> criticals, Func<T, bool> lies, string steppedFor, Func<T, string> guid) where T : class
        => (steppedFor == null ? null : criticals.FirstOrDefault(member => guid(member) == steppedFor && !lies(member))) ?? criticals.FirstOrDefault();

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

    // CORE_AI_ROLE_TANK: action taunt, provoke, gather, step-in, back, strike (the basic attack taunts), or first: the
    // attacker it goes to before the weakest member's.
    internal static string TankIdleLine(string unit, string why, long tick, string attacker = null)
        => $"CORE_AI_ROLE_TANK unit={unit} action=none why={why}{(attacker == null ? "" : " attacker=" + attacker)} tick={tick}";

    // Rooted, bound, stunned or without any speed.
    internal const string Held = "held";

    // No free way leads next to the attacker.
    internal const string NoWay = "unreachable";

    internal static string TankLine(string unit, string action, string victim, string attacker, (int X, int Y)? cell, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_TANK unit={0} action={1} victim={2} attacker={3} cell={4} tick={5}",
            unit, action, victim ?? "-", attacker ?? "-", cell is { } c ? c.X + "," + c.Y : "-", tick);

    // A strike of a member with a role turned to the enemy it goes for (GroupAiRoleMoves.Retarget).
    internal static string TurnedLine(string unit, string skill, string to, string from) => $"CORE_AI_OWN_TARGET unit={unit} skill={skill} target={to} was={from} why=role";

    // Whether a damage dealer that is out goes on to the enemy its target choice named: from the boss to any other while adds come first,
    // and to a healer from anyone who is none. Between other enemies it stays with the one it went to until that one is dead. held: it
    // finishes its strikes there, the player ordered it or it is forced.
    internal static bool RoamTurns(bool held, bool addsFirst, (bool Boss, bool Heals) from, (bool Boss, bool Heals) to)
        => !held && !to.Boss && ((from.Boss && addsFirst) || (to.Heals && !from.Heals));

    // Also unreachable: no enemy of the fight has a way to it, the member keeps its place.
    // crowded=1 when the enemy it goes to has all cells around it taken for now.
    internal static string DamageLine(string unit, string action, string foe, bool onNonTank, float idle, long tick, bool crowded = false,
        string why = null, bool inGrid = false)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_DAMAGE unit={0} action={1} foe={2} nontank={3} idle={4:0.0}{5} tick={6}",
            unit, action, foe ?? "-", onNonTank ? 1 : 0, idle, (crowded ? " crowded=1" : "") + (why == null ? "" : " why=" + why + " grid=" + (inGrid ? "in" : "out")), tick);

    internal static string HealLine(string unit, string role, string action, string skill, string target, float share, int hurt, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_HEAL unit={0} role={1} action={2} skill={3} target={4} share={5:0.00} hurt={6} tick={7}",
            unit, role, action, GroupAiRules.Short(skill), target ?? "-", share, hurt, tick);
}
