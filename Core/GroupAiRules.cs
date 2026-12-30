using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal enum GroupAiRole
{
    Melee,
    Ranged,
    Caster,
    Shield,
    Heal
}

internal static partial class GroupAiRules
{
    internal enum AreaPhase
    {
        Cast,
        Wait,
        Skip
    }

    internal const string EnabledKey = "groupai.enabled";
    internal const string AddsFirstKey = "groupai.adds-first";
    internal const float EmergencyShare = 0.35f;
    internal const double HealWaitSeconds = 1.0;
    internal const float BloomFullShare = 0.9f;
    internal const float HealShare = 0.6f;
    internal const float SeedShare = 0.7f;
    internal const float SeedNearShare = 0.8f;
    internal const float ShieldUpShare = 0.6f;
    internal const float DamageReserve = 0.2f;
    internal const float ShieldReserve = 0.25f;
    internal const float HoldSeconds = 2f;
    internal const int AddsRadius = 6;
    internal const int LogCap = 4000;
    internal const int WarningCap = 3;

    internal static readonly HashSet<string> ShieldSkills = new(StringComparer.Ordinal)
    {
        "SKILL_ShieldUp", "SKILL_GuardiansTaunt", "SKILL_IronClad", "SKILL_ShieldHandling", "SKILL_GuardBarrier"
    };

    internal static readonly HashSet<string> HealSkills = new(StringComparer.Ordinal)
    {
        "SKILL_StrangeSeed", "SKILL_DelversLifebloom", "SKILL_HealingTouchAttack"
    };

    internal const int MaxDodgeRing = 3;

    internal static GroupAiRole DetectRole(IReadOnlyList<string> slots, string basicAttack, Func<string, bool> isAllySkill, bool basicRanged, bool basicMagic)
    {
        if (basicAttack != null && HealSkills.Contains(basicAttack)) return GroupAiRole.Heal;
        foreach (var slot in slots)
            if (slot != null && (HealSkills.Contains(slot) || isAllySkill(slot))) return GroupAiRole.Heal;
        foreach (var slot in slots)
            if (slot != null && ShieldSkills.Contains(slot)) return GroupAiRole.Shield;
        if (basicRanged) return GroupAiRole.Ranged;
        return basicMagic ? GroupAiRole.Caster : GroupAiRole.Melee;
    }

    internal static string Short(string key) => (key ?? "").Replace("SKILL_", "");

    internal static string RuleFor(string prefix, string skill) => prefix + "-" + Short(skill).ToLowerInvariant();

    internal static int Distance(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));

    internal static float Share(float head, float body, float max)
    {
        if (max > 0f) return Math.Clamp((head + body) / max, 0f, 1f);
        return 1f;
    }

    internal static bool HasReserve(float energy, float maxEnergy, float cost, float reserve)
        => cost <= 0f || energy - cost >= reserve * maxEnergy;

    internal static bool HoldExpired(float since, float now) => GameClockRules.Elapsed(now, since, HoldSeconds);

    internal static bool HealWaits(bool anyAllyLow, IReadOnlyList<double> secondsUntilFree)
    {
        if (!anyAllyLow || secondsUntilFree == null) return false;
        foreach (var seconds in secondsUntilFree)
            if (seconds > 0 && seconds <= HealWaitSeconds) return true;
        return false;
    }

    internal static bool SeedBurstNow(float? lowestAtSeed, bool bloomFree)
        => lowestAtSeed is { } share && (share < EmergencyShare || (share < HealShare && !bloomFree));

    internal static readonly string[] SeedCheckStages = { "slot", "seed", "range", "adjacent", "rule", "burst" };

    internal const float SeedCheckGap = 2f;

    internal static bool SeedCheckDue(string lastStage, float lastAt, string stage, float now)
        => stage != lastStage && (lastStage == null || GameClockRules.Elapsed(now, lastAt, SeedCheckGap));

    // A seed is next to a cell when it stands on one of the eight cells around it (the game's GetAdjacentWithDiagonal).
    internal static bool NextToSeed(int seedX, int seedY, int x, int y)
        => (seedX != x || seedY != y) && Math.Abs(seedX - x) <= 1 && Math.Abs(seedY - y) <= 1;

    internal static bool BloomTargetUseful(float share) => share <= BloomFullShare;

    internal static string EmergencyPick(float? lowestAllyShare, float selfShare)
    {
        var ally = lowestAllyShare ?? float.MaxValue;
        if (selfShare < EmergencyShare && selfShare < ally) return "self";
        return ally < EmergencyShare ? "ally" : null;
    }

    // Whom a skill on an ally goes to among those in reach, by index: the most hurt one. The caster itself only when the skill can be
    // cast on it; without it only somebody who is hurt at all counts. -1 for nobody, the game's target then stays.
    // first: who comes before all others, however hurt those are.
    internal static int MostHurt(IReadOnlyList<float> shares, int caster, bool takesCaster, Func<int, bool> first = null)
    {
        var pick = -1;
        var ahead = false;
        for (var i = 0; i < shares.Count; i++)
        {
            if (!takesCaster && (i == caster || shares[i] >= 1f)) continue;
            var goes = first?.Invoke(i) == true;
            if (pick >= 0 && (goes != ahead ? ahead : shares[i] >= shares[pick])) continue;
            pick = i;
            ahead = goes;
        }
        return pick;
    }

    internal static bool CanHitAllies(int affectTarget) => affectTarget == 2 || affectTarget == 4 || affectTarget == 5;

    // A skill around the caster itself that deals damage (AffectTarget 1 to 5 reach enemies): without an enemy in its area it does
    // nothing. A buff, a shield or a taunt deals none.
    internal static bool StrikesAround(int targetType, bool damage, int affectTarget)
        => damage && CoreUnitRules.AimsAtSelf(targetType) && affectTarget is >= 1 and <= 5;

    // Whether the announced skill around the caster is dropped at the end of its hold: the area is free of allies, and no enemy is left in it.
    internal static bool DropsAround(bool strikesAround, bool foeInArea, int alliesInArea) => strikesAround && !foeInArea && alliesInArea == 0;

    internal static string FlagText(int affectTarget)
        => "ffFlag=AffectTarget:" + affectTarget switch
        {
            2 => "SingleAny",
            4 => "MultipleAny",
            5 => "MultipleAnyExceptMe",
            _ => affectTarget.ToString(CultureInfo.InvariantCulture)
        };

    internal static string RedeemBlocker(bool ready, bool energy, bool hasTarget, bool inRange)
        => !ready ? "cooldown" : !energy ? "energy" : !hasTarget ? "target" : !inRange ? "range" : null;

    // A skill allies stayed in the way of comes again only after this time; meanwhile the next free one is used.
    internal const float BlockedSeconds = 5f;

    internal static bool BlockedRests(float blockedAt, float now) => !GameClockRules.Elapsed(now, blockedAt, BlockedSeconds);

    // Whether a skill's announcement is dropped: its caster is gone, its fight is over or the player ordered it since. An old one would count as
    // waited out at once in the next fight.
    internal static bool ForgetsAnnouncement(bool gone, bool fights, bool ordered) => gone || !fights || ordered;

    internal static AreaPhase AreaPhaseOf(int alliesInArea, bool marked, float since, float now)
    {
        if (alliesInArea > 0)
        {
            if (marked && HoldExpired(since, now)) return AreaPhase.Skip;
            return AreaPhase.Wait;
        }
        return AreaPhase.Cast;
    }

    internal static long CellKey(int x, int y) => ((long)x << 32) | (uint)y;

    internal static (int X, int Y) CastCell(int fromX, int fromY, int targetX, int targetY, int range)
    {
        if (range <= 0) return (fromX, fromY);
        for (var i = 0; i < 64; i++)
        {
            if (Distance(fromX, fromY, targetX, targetY) <= range) break;
            fromX += Math.Sign(targetX - fromX);
            fromY += Math.Sign(targetY - fromY);
        }
        return (fromX, fromY);
    }

    internal static bool PickDodgeCell(int x, int y, bool hasAnchor, int ax, int ay, Func<int, int, bool> usable, int maxRing, out int tx, out int ty)
    {
        tx = x;
        ty = y;
        var found = false;
        var foundNear = false;
        var bestRing = int.MaxValue;
        for (var ring = 1; ring <= maxRing; ring++)
        {
            for (var dy = ring; dy >= -ring; dy--)
            {
                for (var dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring) continue;
                    var cx = x + dx;
                    var cy = y + dy;
                    if (!usable(cx, cy)) continue;
                    var near = hasAnchor && Distance(cx, cy, ax, ay) == 1;
                    if (!found || ((!foundNear || near) && (foundNear != near || ring < bestRing)))
                    {
                        found = true;
                        foundNear = near;
                        bestRing = ring;
                        tx = cx;
                        ty = cy;
                    }
                }
            }
        }
        return found;
    }

    internal static bool InRange(int distance, int range) => range <= 0 || distance <= range + 1;

    internal static bool InRangeExact(int distance, int range) => range <= 0 || distance <= range;

    // Whether a member's own choice needs the exact range: the healer always, any other that cannot walk the last cell. An attack order of the
    // player keeps the game's extra cell.
    internal static bool NeedsExactRange(GroupAiRole role, bool canWalk, bool ordered) => role == GroupAiRole.Heal || (!canWalk && !ordered);

    internal static bool BuffRunning(float until, float now, float duration) => now < until && until - now <= duration;

    internal static bool IsLine(int areaType) => areaType == 7 || areaType == 8;

    internal static string Status(bool enabled, int decisions, int holds, int dodges, int friendlyFireSkips, int shieldUpOutsideBoss, int tauntLate,
        int damageWhileAllyLow, float lowestShare, int seeds, int lifeblooms, int announcedCast, int announcedDropped, IReadOnlyDictionary<string, int> rules)
    {
        var sorted = new List<KeyValuePair<string, int>>(rules);
        sorted.Sort(CompareRuleCounts);
        var parts = new List<string>();
        foreach (var rule in sorted) parts.Add(rule.Key + ":" + rule.Value.ToString(CultureInfo.InvariantCulture));
        return string.Format(CultureInfo.InvariantCulture,
            "enabled={0} decisions={1} holds={2} dodges={3} friendlyFireSkips={4} shieldUpOutsideBoss={5} tauntLate={6} damageWhileAllyLow={7} lowestShare={8:0.00} seeds={9} lifeblooms={10} announcedCast={11} announcedDropped={12} rules={13}",
            enabled ? "true" : "false", decisions, holds, dodges, friendlyFireSkips, shieldUpOutsideBoss, tauntLate, damageWhileAllyLow, lowestShare, seeds,
            lifeblooms, announcedCast, announcedDropped, parts.Count == 0 ? "-" : string.Join(",", parts));
    }

    internal static bool NewFight(double lastCombatDecision, double now, double gap) => double.IsNegativeInfinity(lastCombatDecision) || now - lastCombatDecision >= gap || now < lastCombatDecision;

    internal static string ShieldWallReason(bool leaderTargetsMe, bool leaderIsBoss, bool eliteTargetsMe)
        => leaderTargetsMe ? (leaderIsBoss ? "boss" : "leader") : eliteTargetsMe ? "elite" : null;

    internal static bool ShieldUpOutsideBoss(string skill, string wallReason)
        => skill == "SKILL_ShieldUp" && wallReason is not ("boss" or "elite");

    private static int CompareRuleCounts(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
    {
        var byCount = b.Value.CompareTo(a.Value);
        if (byCount == 0) return string.CompareOrdinal(a.Key, b.Key);
        return byCount;
    }
}
