namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal const string FinishDownedAlwaysKey = "bandits.finish-downed-always";

    internal const string ChaseCellsKey = "bandits.chase-cells";
    internal const int ChaseCellsDefault = 8;

    internal static int ChaseCells(double? setting) => (int)Math.Clamp(Math.Round(setting ?? ChaseCellsDefault), 1.0, 30.0);

    internal static string FinishReason(int capableTotal, int capableInReach)
        => capableTotal <= 0 ? "all-down" : capableInReach <= 0 ? "fled" : null;

    internal static bool SkipsFallenNow(bool targetFallen, bool finishAlways, int capableTotal, int capableInReach)
        => targetFallen && !finishAlways && FinishReason(capableTotal, capableInReach) == null;

    internal static string BasicTargetPick(string focus, string current, bool currentCapable, string closest)
        => focus ?? (current != null && currentCapable ? current : closest);

    internal static string SkipTargetPick(string focus, IReadOnlyList<string> capable)
    {
        if (capable == null || capable.Count == 0) return null;
        if (focus != null)
            for (var i = 0; i < capable.Count; i++)
                if (capable[i] == focus) return focus;
        return capable[0];
    }

    internal static string CombatTargetAction(bool excluded, bool fallen, bool finishAllowed)
        => excluded ? "skip-excluded" : !fallen ? "keep" : finishAllowed ? "finish" : "skip-downed";

    internal static string ExcludedTargetAction(bool excluded, bool hasOther) => !excluded ? "keep" : hasOther ? "replace" : "drop";

    internal static bool SlowRingCounts(bool player, bool downed, int manhattan)
        => player && !downed && manhattan <= SlowRingRadius;

    internal const string GroupWakeKey = "bandits.groupWake";
    internal const int GroupWakeCells = 12;

    internal const float WakeDelayMin = 0.1f;
    internal const float WakeDelayMax = 0.3f;

    internal static float WakeDelay(double r)
        => WakeDelayMin + (WakeDelayMax - WakeDelayMin) * (float)(double.IsNaN(r) ? 0.0 : Math.Min(1.0, Math.Max(0.0, r)));

    internal static bool WakeDue(float due, float now) => now >= due;

    internal static bool IsGroupAlly(int distance) => distance <= GroupWakeCells;

    internal static List<string> WakeGroup(IReadOnlyList<(string Guid, int Distance, bool Awake, bool Fallen)> candidates)
    {
        var woken = new List<string>();
        if (candidates == null) return woken;
        foreach (var (guid, distance, awake, fallen) in candidates)
            if (!awake && !fallen && distance <= GroupWakeCells) woken.Add(guid);
        return woken;
    }

    internal static bool AvoidsDownedArea(int downedHit, bool finishAllowed, bool alternative)
        => downedHit > 0 && !finishAllowed && alternative;

    internal const string SlowRingSkill = "SKILL_GuardiansTaunt";
    internal const string SlowKey = "AFFECTER_Slow";
    internal const int SlowRingRadius = 5;
    internal const string SlowSecondsKey = "bandits.guard.slow-seconds";
    internal const string SlowMinTargetsKey = "bandits.guard.slow-min-targets";
    internal const double SlowSecondsDefault = 4.0;
    internal const int SlowMinTargetsDefault = 2;

    internal static double SlowSeconds(double? setting) => Math.Clamp(setting ?? SlowSecondsDefault, 0.5, 30.0);

    internal static int SlowMinTargets(double? setting) => (int)Math.Clamp(Math.Round(setting ?? SlowMinTargetsDefault), 1.0, 6.0);

    internal static int Manhattan(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by);

    internal static string SlowRingReason(bool free, int playersInRing, int minTargets, bool healerAttackerInRing)
        => !free ? null : healerAttackerInRing ? "protect" : playersInRing >= minTargets ? "group" : null;

    internal const string BasicOnlyKey = "bandits.basic-only";
    internal const string BasicOnlyRule = "bandit-basic-only";
    internal const string BasicOnlyStartLine = "CORE_AI_BANDIT_START basic=1";

    internal static bool BasicOnlyActive(bool setting, bool testCampaign) => setting && testCampaign;

    internal static bool DropsSkill(bool basicOnly, string skill) => basicOnly && !string.IsNullOrEmpty(skill);

    internal const string GcdSeenLine = "CORE_AI_BANDIT_GCD_SEEN note=gcd-branch-reached";

    internal static bool GcdSeenDue(bool globalCooldown, bool alreadyWritten) => globalCooldown && !alreadyWritten;
}
