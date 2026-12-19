using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal enum BanditCallKind { None, Hold, Weaken, Bunch }

internal sealed class BanditComboRow
{
    internal BanditComboRow(int number, string[] starters, string[] follows, double window, double weight, BanditCallKind call,
        bool waitsForCall = true, int walk = 0, bool alone = false, bool aimsAtCrowd = false)
    {
        Number = number;
        Starters = starters;
        Follows = follows;
        Window = window;
        Weight = weight;
        Call = call;
        WaitsForCall = waitsForCall;
        Walk = walk;
        Alone = alone;
        AimsAtCrowd = aimsAtCrowd;
    }

    internal int Number { get; }
    internal string[] Starters { get; }
    internal string[] Follows { get; }
    internal double Window { get; }
    internal double Weight { get; }
    internal BanditCallKind Call { get; }
    internal bool WaitsForCall { get; }
    internal int Walk { get; }
    internal bool Alone { get; }
    internal bool AimsAtCrowd { get; }
}

internal static class BanditComboRules
{
    internal const string CallsKey = "bandits.combo.calls";
    internal const string GraceKey = "bandits.combo.grace";
    internal const double GraceDefault = 3.0;
    internal const double SkillBusySeconds = 1.0;
    internal const double BasicBusySeconds = 2.7;
    internal const string HoldRule = "combo-hold";
    internal const string HeldState = "combo-hold";
    internal const string HeldBackState = "combo-gcd";
    internal const int NoStartCap = 400;

    internal const double WeightWarned = 1.0;
    internal const double WeightFocus = 0.8;
    internal const double WeightHard = 0.5;

    internal const double CallDelay = 1.5;
    internal const double CallThrottle = 6.0;
    internal const double ReportSeconds = 1.0;
    // A starter rolls once per use, also when its decision comes again before the skill went off.
    internal const double RollSeconds = 1.0;

    internal const string BurningKey = "AFFECTER_Burning";
    internal const int BurnStacks = 3;
    internal const double BurnRollSeconds = 6.0;
    internal const int BurnNumber = 13;
    internal const double BurnWeight = WeightFocus;

    internal const string RulePrefix = "combo";
    internal const int BoardCap = 128;
    internal const int RainRadius = 2;

    internal static readonly BanditComboRow[] Rows =
    {
        new(1, new[] { "SKILL_StunCharge" }, new[] { BanditKitKeys.Slay }, 2.0, WeightHard, BanditCallKind.Hold, walk: 1),
        new(2, new[] { BanditChainRules.SkillKey }, new[] { BanditKitKeys.Slay, BanditKitKeys.DestructiveSplit }, 2.0, WeightHard, BanditCallKind.Hold, walk: 1),
        new(4, new[] { WeakBanditKitKeys.PommelStrike }, new[] { WeakBanditKitKeys.OpeningStrike }, 1.0, WeightHard, BanditCallKind.Hold, waitsForCall: false),
        new(5, new[] { WeakBanditKitKeys.OpeningStrike, WeakBanditKitKeys.VileInsult }, new[] { WeakBanditKitKeys.Incinerate, BanditKitKeys.SnipingShot }, 8.0, WeightFocus, BanditCallKind.Weaken),
        new(6, new[] { BanditFearRules.SkillKey }, new[] { BanditKitKeys.Slay }, 5.0, WeightFocus, BanditCallKind.None, waitsForCall: false, walk: 8, alone: true),
        new(7, new[] { WeakBanditKitKeys.TidalMark }, new[] { GroupAiWaterRules.WaterDive }, 5.0, WeightFocus, BanditCallKind.None, waitsForCall: false, alone: true),
        new(8, new[] { GroupAiRules.SlowRingSkill }, new[] { BanditKitKeys.ArrowRain }, 6.0, WeightWarned, BanditCallKind.Bunch, aimsAtCrowd: true),
        new(10, new[] { BanditKitKeys.DestructiveSplit }, new[] { WeakBanditKitKeys.BlazingEcho }, 2.0, WeightFocus, BanditCallKind.Bunch),
        new(11, new[] { BanditKitKeys.AnkleBreak }, new[] { BanditKitKeys.SnipingShot }, 2.0, WeightFocus, BanditCallKind.None, waitsForCall: false, alone: true),
        new(12, new[] { GroupAiWaterRules.GlacierDrop }, new[] { WeakBanditKitKeys.Incinerate }, 2.0, WeightHard, BanditCallKind.Hold),
    };

    internal const int PairWeight = 125;
    internal const int PlainWeight = 100;
    private static readonly (string A, string B)[] Pairs =
    {
        ("Guard", "Blade"), ("Sword", "Spear"), ("Spear", "FireMage"), ("Spear", "Archer"), ("Guard", "FireMage"), ("Guard", "Archer"), ("Blade", "FireMage"), ("WaterMage", "FireMage"),
    };

    internal static bool IsPair(string a, string b) => Array.Exists(Pairs, p => (p.A == a && p.B == b) || (p.A == b && p.B == a));

    internal static int PickWeight(string candidate, IEnumerable<string> picked)
        => picked.Any(other => IsPair(candidate, other)) ? PairWeight : PlainWeight;

    private static readonly Dictionary<string, BanditComboRow[]> byStarter = RowsByStarter();
    private static readonly HashSet<string> follows = AllFollows();

    private static Dictionary<string, BanditComboRow[]> RowsByStarter()
    {
        var map = new Dictionary<string, BanditComboRow[]>(StringComparer.Ordinal);
        foreach (var row in Rows)
            foreach (var key in row.Starters)
                map[key] = map.TryGetValue(key, out var rows) ? rows.Append(row).ToArray() : new[] { row };
        return map;
    }

    private static HashSet<string> AllFollows()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in Rows) keys.UnionWith(row.Follows);
        return keys;
    }

    internal static BanditComboRow[] Of(string skill) => byStarter.TryGetValue(skill ?? "", out var rows) ? rows : Array.Empty<BanditComboRow>();

    internal static bool IsFollow(string skill) => follows.Contains(skill ?? "");

    internal static bool IsFollowChoice(string rule) => (rule ?? "").StartsWith(RulePrefix, StringComparison.Ordinal);

    internal static bool Rolls(double roll, double weight, float tendency) => roll < weight * tendency;

    internal static bool Fresh(double now, double reported) => now >= reported && now - reported <= ReportSeconds;

    internal static bool Reaches(int distance, int range, int walk) => GroupAiRules.InRangeExact(Math.Max(0, distance - walk), range);

    internal static bool Calls(BanditComboRow row, bool callsOn) => callsOn && row.Call != BanditCallKind.None;

    internal static bool MayStart(BanditComboRow row, bool callsOn) => callsOn || row.Call == BanditCallKind.None;

    internal static double HitFrom(double now, BanditComboRow row, bool callsOn) => Calls(row, callsOn) && row.WaitsForCall ? now + CallDelay : now;

    internal static bool MayCall(double now, double? last) => last is not double at || now < at || now - at >= CallThrottle;

    internal static double Grace(double? setting) => setting is double value && !double.IsNaN(value) ? Math.Clamp(value, 0.0, 10.0) : GraceDefault;

    internal static double ReadyAt(double now, double cooldownLeft, double globalCooldownLeft, double busyLeft)
        => now + Math.Max(0.0, Math.Max(cooldownLeft, Math.Max(globalCooldownLeft, busyLeft)));

    internal static double HitDelay(BanditComboRow row, bool callsOn) => HitFrom(0.0, row, callsOn);

    internal static double ComboAt(double startReadyAt, double followReadyAt, double hitDelay) => Math.Max(startReadyAt, followReadyAt - hitDelay);

    internal static bool Overlaps(double now, double comboAt, double grace) => grace > 0.0 && comboAt - now <= grace;

    internal static double HoldEnds(double at, double grace, double hitDelay) => at + grace + hitDelay;

    internal static (double Held, double Late) HeldOf(double at, double ends, double now) => (Math.Max(0.0, Math.Min(now, ends) - at), Math.Max(0.0, now - ends));

    internal static bool TauntBreaks(string taunter, string target) => taunter != null && taunter != target;

    internal const string SpentReason = "spent";
    internal const string ReplacedReason = "replaced";
    internal static bool Spent(string chosen, string startSkill, bool starter) => starter && !string.IsNullOrEmpty(chosen) && chosen == startSkill;

    internal static bool Lapsed(double now, double ends) => now > ends;

    internal static bool Counts(double now, double reported, double grace) => grace > 0.0 ? now >= reported && now - reported <= grace : Fresh(now, reported);

    internal static double FollowReady(double readyAt, double busyUntil, double reported, double grace)
        => grace > 0.0 ? Math.Max(readyAt, busyUntil) : readyAt <= reported ? reported : double.PositiveInfinity;

    internal const string PlanStart = "start";
    internal const string PlanReserve = "reserve";
    internal const string PlanWait = "wait";

    internal static string StartPlan(double now, double comboAt, double grace, double? ends, double hitDelay)
        => comboAt <= now ? PlanStart
            : ends is double end ? (comboAt + hitDelay <= end ? PlanWait : null)
            : Overlaps(now, comboAt, grace) ? PlanReserve : null;

    internal static double Busy(bool skill, bool moving) => moving ? 0.0 : skill ? SkillBusySeconds : BasicBusySeconds;

    internal static bool Allowed(double now, double busy, double moment) => now >= moment || now + busy <= moment;

    internal static double OpenUntil(double now, double hitFrom, double window, double grace) => Math.Max(now + window, hitFrom + grace);

    internal static string LapseReason(double windowEnd, double until) => until > windowEnd ? "grace" : "window";

    internal enum Stage { Waiting, Open, Closed }

    internal static Stage StageOf(double now, double hitFrom, double until) => now > until ? Stage.Closed : now < hitFrom ? Stage.Waiting : Stage.Open;

    internal static int MiddleOf(IReadOnlyList<(int X, int Y)> cells, int radius)
    {
        var best = -1;
        var bestCount = -1;
        for (var i = 0; i < cells.Count; i++)
        {
            var count = 0;
            for (var j = 0; j < cells.Count; j++)
                if (GroupAiRules.Manhattan(cells[i].X, cells[i].Y, cells[j].X, cells[j].Y) <= radius) count++;
            if (count > bestCount)
            {
                best = i;
                bestCount = count;
            }
        }
        return best;
    }

    internal static string StartLine(int number, string starter, string partner, string target, double window, bool called, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO combo={0} starter={1} partner={2} target={3} window={4:0.0} called={5} tick={6}",
            number, starter, partner, target, window, called ? "yes" : "no", tick);

    internal static string FollowLine(int number, string unit, string skill, string target, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_FOLLOW combo={0} unit={1} skill={2} target={3} tick={4}", number, unit, skill, target, tick);

    internal static string ReserveLine(int number, string unit, string part, string skill, string other, string target, double inSeconds, double grace, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_RESERVE combo={0} unit={1} part={2} skill={3} other={4} target={5} in={6:0.00} grace={7:0.0} tick={8}",
            number, unit, part, skill, other, target, inSeconds, grace, tick);

    internal static string ReleaseLine(int number, string unit, string reason, double held, double late, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_RELEASE combo={0} unit={1} reason={2} held={3:0.00} late={4:0.00} tick={5}",
            number, unit, reason, held, late, tick);

    internal static string HoldbackLine(string unit, string skill, double busy, double inSeconds, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_HOLDBACK unit={0} skill={1} busy={2:0.0} in={3:0.00} tick={4}", unit, skill, busy, inSeconds, tick);

    internal static string NoStartLine(int number, string unit, string reason, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_NOSTART combo={0} unit={1} reason={2} tick={3}", number, unit, reason, tick);

    internal static string LapseLine(int number, string unit, string reason, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_COMBO_LAPSE combo={0} unit={1} reason={2} tick={3}", number, unit, reason, tick);
}
