using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BossEffectRules
{
    internal const double StaffHealBonus = 0.20;
    internal const double StaffBleedEase = 0.40;

    // The healer's bonuses on healing done add up: the staff's and a role's (TacticalRoleBonusRules.SupportHealBonus).
    internal static float HealWithBonus(float value, bool staff, double more = 0.0)
        => value > 0f ? (float)(value * (1.0 + (staff ? StaffHealBonus : 0.0) + more)) : value;

    internal static string StaffHealSource(bool fromSummon, bool healerWearsNow)
        => !healerWearsNow ? null : fromSummon ? "summon" : "self";

    internal static double EasedHealFactor(double factor, bool staff)
        => staff ? factor + StaffBleedEase * (1.0 - factor) : factor;

    internal const string BloodGuardKey = "AFFECTER_DelversCoreBossBloodGuard";

    internal static float CapRaisePercent(float maxTotal, float totalPercent, float shieldsNow, int wanted)
    {
        if (!(maxTotal > 0f) || wanted <= 0 || float.IsNaN(shieldsNow)) return 0f;
        var room = 2f * maxTotal - Math.Max(0f, shieldsNow);
        if (wanted <= room) return 0f;
        var needed = (Math.Max(0f, shieldsNow) + wanted + 1f) / 2f;
        return (needed / maxTotal - 1f) * (100f + totalPercent);
    }
    internal const string BloodGuardTemplate = "AFFECTER_Barrier";
    internal const double TriggerShare = 0.35;
    internal const double SacrificeShare = 0.40;
    internal const double ShieldShare = 3.0;
    internal const float ShieldSeconds = 8f;
    internal const double RestHealShare = 0.5;

    internal static string BloodGuardTarget(string bearer, IEnumerable<(string Guid, bool Alive, double Share)> members)
    {
        string best = null;
        var lowest = double.MaxValue;
        foreach (var (guid, alive, share) in members)
        {
            if (!alive || guid == bearer || double.IsNaN(share) || share >= TriggerShare || share >= lowest) continue;
            best = guid;
            lowest = share;
        }
        return best;
    }

    internal static (double Head, double Body, int Shield) Sacrifice(double head, double body)
    {
        var h = Math.Max(0.0, head) * SacrificeShare;
        var b = Math.Max(0.0, body) * SacrificeShare;
        return (h, b, (int)Math.Round((h + b) * ShieldShare));
    }

    internal static int ShieldMaxStack(int? templateMax) => templateMax is > 0 ? templateMax.Value : 999999;

    internal static string ShieldEndReason(long nowTick, long endTick) => Math.Abs(nowTick - endTick) <= EndTicks ? "expired" : "consumed";

    internal static double RestHeal(int restStacks) => restStacks > 0 ? restStacks * RestHealShare : 0.0;

    internal const int EndTicks = 2;

    internal const int AppliedGraceTicks = 10;

    internal static bool StillPending(bool read, long nowTick, long startTick) => !read && nowTick - startTick <= AppliedGraceTicks;

    internal static int ShieldRest(long nowTick, long endTick, int lastStacks)
        => Math.Abs(nowTick - endTick) <= EndTicks ? Math.Max(0, lastStacks) : 0;

    internal const double DamageShare = 0.30;

    internal static int BloodlettingStacks(double damage, double perStackSecond, double seconds)
    {
        if (!(damage > 0) || !(perStackSecond > 0) || !(seconds > 0)) return 0;
        return (int)Math.Round(DamageShare * damage / (perStackSecond * seconds), MidpointRounding.AwayFromZero);
    }

    internal const double HealShare = 0.20;
    internal const int LedgerCap = 512;

    internal const double HealCapPerSecond = 30.0;

    internal sealed class HealBudget
    {
        private readonly Dictionary<string, (long Second, double Used)> used = new(StringComparer.Ordinal);

        internal double Take(string bearer, long second, double asked)
        {
            if (bearer == null || !(asked > 0)) return 0.0;
            var spent = used.TryGetValue(bearer, out var entry) && entry.Second == second ? entry.Used : 0.0;
            var granted = Math.Min(asked, Math.Max(0.0, HealCapPerSecond - spent));
            used[bearer] = (second, spent + granted);
            return granted;
        }

        internal void Clear() => used.Clear();
    }

    internal sealed class BloodLedger
    {
        private sealed class Entry
        {
            internal long Seq;
            internal readonly Dictionary<string, double> Own = new(StringComparer.Ordinal);
        }

        private readonly Dictionary<string, Entry> targets = new(StringComparer.Ordinal);
        private long seq;

        internal int Count => targets.Count;

        internal double Stacks(string target, string bearer)
            => target != null && bearer != null && targets.TryGetValue(target, out var entry) && entry.Own.TryGetValue(bearer, out var stacks) ? stacks : 0.0;

        internal void Add(string target, string bearer, int before, int after)
        {
            if (target == null || bearer == null) return;
            Sync(target, before);
            if (after <= before) return;
            if (!targets.TryGetValue(target, out var entry))
            {
                if (targets.Count >= LedgerCap) targets.Remove(targets.OrderBy(pair => pair.Value.Seq).First().Key);
                targets[target] = entry = new Entry { Seq = ++seq };
            }
            entry.Own[bearer] = (entry.Own.TryGetValue(bearer, out var stacks) ? stacks : 0.0) + (after - before);
        }

        // The game's stacks now: none, and the target is forgotten (its bleeding ran out or was cleansed); fewer than counted
        // (a bandage, a cleanse of part), and every bearer's count is cut alike.
        internal void Sync(string target, int total)
        {
            if (target == null || !targets.TryGetValue(target, out var entry)) return;
            if (total <= 0)
            {
                targets.Remove(target);
                return;
            }
            var counted = entry.Own.Values.Sum();
            if (counted <= total) return;
            var factor = total / counted;
            foreach (var bearer in entry.Own.Keys.ToList()) entry.Own[bearer] *= factor;
        }

        // What one tick of the target's bleeding heals each bearer; the target's total stacks as the game reads them now.
        internal List<(string Bearer, double Heal)> Heals(string target, int total, double tickDamage)
        {
            Sync(target, total);
            var heals = new List<(string Bearer, double Heal)>();
            if (target == null || total <= 0 || !(tickDamage > 0) || !targets.TryGetValue(target, out var entry)) return heals;
            foreach (var pair in entry.Own)
                if (pair.Value > 0) heals.Add((pair.Key, HealShare * tickDamage * pair.Value / total));
            return heals;
        }

        internal void Forget(string target)
        {
            if (target != null) targets.Remove(target);
        }

        internal void Clear() => targets.Clear();
    }

    internal const int RangeBonus = 2;
    internal const string BowEquipment = "Equipment_Bow";
    internal const string BasicBowAttackKey = "SKILL_BasicBowAttack";

    internal static string ShotKeyOf(string skillKey) => skillKey + "Attack";

    internal static bool FalconSkill(string skillKey, bool basicAttack, string requiredEquipment, bool dealsDamage, Func<string, bool> isBasicAttack)
        => basicAttack ? requiredEquipment == BowEquipment || skillKey == BasicBowAttackKey
            : requiredEquipment == BowEquipment && (dealsDamage || isBasicAttack(ShotKeyOf(skillKey)));

    // Whether the bonus counts for this skill: the arrow rain is chosen by the range of the table, for its cells are.
    internal static bool ExtendsChoice(bool chooses, string skillKey) => !chooses || skillKey != GroupAiRules.RainSkill;

    internal static int RangeWithBonus(int range, bool ownSkill, bool falconSkill)
        => !ownSkill || range < 1 || !falconSkill ? range : range + RangeBonus;

    internal const int CastRangeCorrection = 1;

    internal static bool InCastRange(int distance, int range, int correction) => distance <= range + correction;

    // Each cell of distance to the target beyond CritFrom adds CritPerCell crit chance.
    internal const int CritFrom = 4;
    internal const double CritPerCell = 3.0;

    internal static double FalconCritBonus(int distance) => distance > CritFrom ? CritPerCell * (distance - CritFrom) : 0.0;

    internal static string Line(string name, string unit, string detail)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_EFFECT name={0} unit={1} {2}", name, unit, detail);
}
