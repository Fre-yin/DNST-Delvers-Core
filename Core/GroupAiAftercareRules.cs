using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiAftercareRules
{
    internal const float QuietSeconds = 3f;
    // How often the party is looked at, in game seconds.
    internal const float TickSeconds = 1f;

    private static readonly string[] LethalOrder =
        { GroupAiBandageRules.AidKit, GroupAiBandageRules.Salve, GroupAiBandageRules.Herbal, GroupAiBandageRules.Heavy, GroupAiBandageRules.Light };
    private static readonly string[] StacksOrder =
        { GroupAiBandageRules.Herbal, GroupAiBandageRules.Salve, GroupAiBandageRules.Heavy, GroupAiBandageRules.Light };
    // A heavy wound: only the salve closes it. The herbal one halves it, and the next look finds what is left.
    private static readonly string[] HeavyOrder =
        { GroupAiBandageRules.Salve, GroupAiBandageRules.Herbal, GroupAiBandageRules.Heavy, GroupAiBandageRules.Light };
    private static readonly string[] SmallOrder =
        { GroupAiBandageRules.Light, GroupAiBandageRules.Heavy, GroupAiBandageRules.Herbal, GroupAiBandageRules.Salve };
    private static readonly string[] MiddleOrder =
        { GroupAiBandageRules.Heavy, GroupAiBandageRules.Herbal, GroupAiBandageRules.Salve, GroupAiBandageRules.Light };
    private static readonly string[] LargeOrder =
        { GroupAiBandageRules.Herbal, GroupAiBandageRules.Salve, GroupAiBandageRules.Heavy, GroupAiBandageRules.Light };

    internal static string[] Order(WoundRules.Stage stage, double buffer, double maxLife, bool stacksRunning)
    {
        if (stage == WoundRules.Stage.Fatal) return LethalOrder;
        if (stage == WoundRules.Stage.Heavy) return HeavyOrder;
        if (stacksRunning) return StacksOrder;
        if (!(maxLife > 0)) return LargeOrder;
        if (buffer <= BandageRules.ShareOf(BandageRules.Kind.Light) * maxLife) return SmallOrder;
        return buffer <= BandageRules.ShareOf(BandageRules.Kind.Heavy) * maxLife ? MiddleOrder : LargeOrder;
    }

    internal static string Pick(WoundRules.Stage stage, double buffer, double maxLife, bool stacksRunning, Func<string, bool> ready)
    {
        foreach (var kind in Order(stage, buffer, maxLife, stacksRunning))
            if (ready(kind)) return kind;
        return null;
    }

    internal static int Urgency((WoundRules.Stage Stage, double Buffer) a, (WoundRules.Stage Stage, double Buffer) b)
        => a.Stage != b.Stage ? b.Stage.CompareTo(a.Stage) : b.Buffer.CompareTo(a.Buffer);

    // Whether the running heal of the bandage put on last closes the wound, so another bandage would be wasted. The heal arrives weakened by the
    // wound's stage (WoundRules.HealFactor), fills the missing health first, and only the rest takes the blood loss, point for point. What the
    // wound drains meanwhile changes nothing: the blood loss falls by what the missing health grows. Running bleeding adds blood loss and a
    // lethal wound does not wait, so both are dressed at once.
    internal static bool HealCloses(WoundRules.Stage stage, double buffer, double maxLife, double missing, double healLeft, bool bleeding)
        => stage != WoundRules.Stage.None && stage != WoundRules.Stage.Fatal && !bleeding && healLeft > 0
            && healLeft * WoundRules.HealFactor(stage, buffer, maxLife) >= buffer + Math.Max(0, missing);

    internal const string Healing = "none:healing";

    internal static string HealingLine(string unit, string stage, double buffer, float pool, double healLeft, double missing, long tick)
        => Line(unit, null, stage, buffer, pool, Healing, null, tick)
            + string.Format(CultureInfo.InvariantCulture, " heal-left={0:0.0} missing={1:0.0}", healLeft, Math.Max(0, missing));

    internal static bool Quiet(float now, float lastCombat) => now - lastCombat >= QuietSeconds;

    internal static string Line(string unit, string item, string stage, double buffer, float pool, string result, string from, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_AFTERCARE unit={0} item={1} stage={2} buffer={3:0.0} pool={4:0.00} result={5} from={6} tick={7}",
            unit, item ?? "-", stage, buffer, pool, result, from ?? "-", tick);

    internal static string DoneLine(float seconds, int used)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_AFTERCARE_DONE seconds={0:0.0} used={1}", seconds, used);
}
