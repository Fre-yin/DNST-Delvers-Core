namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal static bool HealerKitesFirst(int closestDistance, int kiteDistance) => closestDistance <= kiteDistance;

    internal const int PrebloomStacks = 1;

    internal static bool PrebloomAllowed(int selfStacks) => selfStacks < PrebloomStacks;

    internal static bool SelfBloomAllowed(int closestDistance, int kiteDistance) => closestDistance > kiteDistance;

    internal static bool HealerKeepsAway(bool healer) => healer;

    internal static bool HealerBreaksMove(bool unmoved, int closestDistance) => unmoved && closestDistance <= 1;

    internal static bool KiteAgainNow(bool lastUnmoved, int closestDistance) => lastUnmoved || closestDistance <= 1;

    internal const string HoldRule = "healer-hold";

    internal static bool HoldsStill(string rule) => rule == HoldRule || rule == SeedStayRules.HoldRule || rule == BanditComboRules.HoldRule;

    internal const int PullNearHealerCells = 3;

    internal const double GuardComboSeconds = 8.0;

    internal static bool PullPeelsHealer(int targetToHealer, int guardToHealer)
        => targetToHealer <= PullNearHealerCells && guardToHealer > targetToHealer;

    internal const string HealerHealBelowKey = "bandits.healer.heal-below";
    internal const double HealerHealBelowDefault = 0.9;
    internal const int HealerBasicSafeCells = 2;

    internal static double HealerHealBelow(double? setting)
        => setting is { } value && value > 0 ? Math.Min(value, 1.0) : HealerHealBelowDefault;

    internal static bool HealerHeals(float share, double below) => share < below - DropTolerance;

    internal static bool HealerBasicSafe(int closestHostile) => closestHostile > HealerBasicSafeCells;

    internal const int HealPathNormalSteps = 8;
    internal const int HealPathEmergencySteps = 12;
    internal const int SupportMinFoeDistance = 3;
    internal const double SupportSeconds = 2.0;

    internal static List<int> BandDistances(int self, IEnumerable<(int Distance, bool InCombat)> allies)
    {
        var distances = new List<int> { self };
        if (allies != null)
            foreach (var (distance, inCombat) in allies)
                if (inCombat) distances.Add(distance);
        return distances;
    }

    internal static bool GroupCapableNear(IEnumerable<int> distancesToBandits, int chase)
    {
        if (distancesToBandits == null) return false;
        foreach (var distance in distancesToBandits)
            if (distance <= chase) return true;
        return false;
    }

    internal static string HealPath(float lowestShare, double healBelow, bool healSoon, int distance, int reach, bool attacked, int closestFoe, bool taunted)
    {
        if (taunted || (attacked && closestFoe <= 3) || !healSoon || distance <= reach) return null;
        if (lowestShare < EmergencyShare) return "emergency";
        return HealerHeals(lowestShare, healBelow) ? "normal" : null;
    }

    internal const float HealPathMaxSeconds = 6f;

    internal static string HealPathResult(bool atCell, int distanceToTarget, int reach, bool targetGone, bool overHeal, bool moving, float seconds)
        => targetGone || overHeal ? "aborted"
            : atCell ? "arrived"
            : distanceToTarget <= reach ? "inrange"
            : !moving || seconds >= HealPathMaxSeconds ? "aborted"
            : null;

    // What the herbalist finds where her heal path ended.
    internal sealed class HealArrival
    {
        internal bool Gone, Over, Taunted, Held, Adjacent, InReach, Useful, Free, Cooling;
        internal double SecondsLeft, Waited;
    }

    internal const string PathHealRule = "healer-path-lifebloom";
    internal const string ArrivalHeal = "heal";
    internal const string ArrivalWait = "waiting";

    // At the end of a heal path the heal for its comrade comes before any step away: "heal", "waiting" for a charge that comes within
    // HealWaitSeconds, or why there is none and her usual order goes on.
    internal static string AtHealPathEnd(HealArrival a)
        => a.Gone ? "gone"
            : a.Over ? "over"
            : a.Taunted ? "taunted"
            : a.Held ? "held"
            : a.Adjacent ? "adjacent"
            : !a.InReach ? "range"
            : !a.Useful ? "full"
            : a.Free ? ArrivalHeal
            : a.Cooling && a.Waited + a.SecondsLeft <= HealWaitSeconds ? ArrivalWait
            : "wait";

    internal static (int Steps, int PassFoes, int MinFoeDistance) HealPathLimits(string mode)
        => mode == "emergency" ? (HealPathEmergencySteps, 1, 1) : (HealPathNormalSteps, 0, 2);

    internal static bool SupportSafe(int closestFoe, bool taunted, bool held) => closestFoe > SupportMinFoeDistance && !taunted && !held;

    internal static string SupportTarget(IReadOnlyList<(string Guid, float Share, bool Fighting)> comrades, double healBelow)
    {
        if (comrades == null) return null;
        string lowest = null;
        var lowestShare = float.MaxValue;
        string fighting = null;
        foreach (var (guid, share, isFighting) in comrades)
        {
            if (HealerHeals(share, healBelow) && share < lowestShare)
            {
                lowest = guid;
                lowestShare = share;
            }
            if (isFighting && fighting == null) fighting = guid;
        }
        return lowest ?? fighting;
    }

    internal static bool HealerMayFinish(bool allDown, bool groupCapableNear, bool allyBelow90, bool regroupPossible)
        => allDown || (!groupCapableNear && !allyBelow90 && !regroupPossible);

    internal static string HealerBasicPick(IReadOnlyList<(string Guid, int Distance)> ordered, int range)
    {
        if (ordered == null) return null;
        foreach (var (guid, distance) in ordered)
            if (guid != null && distance > 0 && distance <= range) return guid;
        return null;
    }

    internal const double ProtectHoldSeconds = 1.0;

    internal const int ProtectTargetsReach = 3;

    internal static bool ProtectThreat(float damage, bool targetsHealer, int distance)
        => damage > 0f || (targetsHealer && distance <= ProtectTargetsReach);

    internal static string ProtectPick(IEnumerable<(string Guid, float Share, int Distance, float Damage, bool TargetsHealer)> candidates)
    {
        var list = new List<(string Guid, float Share, int Distance, float Damage, bool TargetsHealer)>(candidates);
        var byDamage = list.Exists(c => c.Damage > 0f);
        (string Guid, float Share, int Distance, float Damage, bool TargetsHealer)? best = null;
        foreach (var c in list)
        {
            if (string.IsNullOrEmpty(c.Guid) || (byDamage ? !(c.Damage > 0f) : !ProtectThreat(c.Damage, c.TargetsHealer, c.Distance))) continue;
            if (best == null || ProtectBefore(c, best.Value, byDamage)) best = c;
        }
        return best?.Guid;
    }

    private static bool ProtectBefore((string Guid, float Share, int Distance, float Damage, bool TargetsHealer) a,
        (string Guid, float Share, int Distance, float Damage, bool TargetsHealer) b, bool byDamage)
    {
        if (byDamage && a.Damage != b.Damage) return a.Damage > b.Damage;
        if (a.Distance != b.Distance) return a.Distance < b.Distance;
        if (a.Share != b.Share) return a.Share < b.Share;
        return string.CompareOrdinal(a.Guid, b.Guid) < 0;
    }

    internal static bool ProtectCandidate(bool player, bool fallen, bool finishAllowed) => player && (!fallen || finishAllowed);

    internal static bool KeepProtect(string held, double heldUntil, double now, bool stillThreat)
        => !string.IsNullOrEmpty(held) && now < heldUntil && stillThreat;

    internal const float ProtectWindowSeconds = 3f;

    internal static string TopAttacker(IEnumerable<(string Attacker, float Amount, float At)> hits, float now, float window, out float damage, out int hitters)
    {
        var sums = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var (attacker, amount, at) in hits)
        {
            if (string.IsNullOrEmpty(attacker) || amount <= 0f || at > now || now - at > window) continue;
            sums[attacker] = (sums.TryGetValue(attacker, out var sum) ? sum : 0f) + amount;
        }
        string top = null;
        damage = 0f;
        foreach (var entry in sums)
        {
            if (top == null || entry.Value > damage || (entry.Value == damage && string.CompareOrdinal(entry.Key, top) < 0))
            {
                top = entry.Key;
                damage = entry.Value;
            }
        }
        hitters = sums.Count;
        return top;
    }
}
