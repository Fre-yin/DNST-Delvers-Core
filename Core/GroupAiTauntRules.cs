using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal const string TauntKey = "AFFECTER_Taunt";
    internal const string TauntFactorKey = "bandits.taunt.duration-factor";
    internal const string TauntBreakDropKey = "bandits.taunt.break-healer-drop";
    internal const string TauntBreakBelowKey = "bandits.taunt.break-healer-below";
    internal const double TauntFactorDefault = 0.5;
    internal const double TauntBreakDropDefault = 0.2;
    internal const double TauntBreakBelowDefault = 0.4;
    internal const float TauntBreakWindowSeconds = 3f;
    // When the game's taunt shows no duration: the shield's Guardian's Taunt (6 s).
    internal const double TauntFallbackSeconds = 6.0;

    internal static double TauntSeconds(double nativeSeconds, double factor)
        => Math.Max(0.0, nativeSeconds) * Math.Clamp(factor, 0.0, 1.0);

    internal static string TauntEndCause(double now, double until, double nativeEnd, bool isHealer, bool healerFellHard)
    {
        if (!isHealer && healerFellHard) return "healer_drop";
        if (now >= until) return until < nativeEnd ? "early" : "expired";
        return null;
    }

    internal sealed class TauntTrack
    {
        internal string By = "";
        internal double Until;
        internal double NativeEnd;
        internal bool Ended;
        internal bool Own;
    }

    internal const double OwnPullSeconds = 6.0;

    internal static bool IsOwnPull(string forcedBy, string pullTarget, double pullUntil, double now)
        => !string.IsNullOrEmpty(forcedBy) && forcedBy == pullTarget && now <= pullUntil;

    internal readonly struct TauntLook
    {
        internal readonly TauntTrack Track;
        internal readonly bool Started;
        internal readonly bool Release;
        internal readonly string End;
        internal readonly bool Own;
        internal readonly string Replaced;

        internal TauntLook(TauntTrack track, bool started, bool release, string end, bool own = false, string replaced = null)
        {
            Replaced = replaced;
            Track = track;
            Started = started;
            Release = release;
            End = end;
            Own = own;
        }
    }

    internal static TauntLook LookAtTaunt(TauntTrack track, string forcedBy, double now, Func<double> native, double factor, bool isHealer, string drop,
        bool ownPull = false, bool forcedDowned = false)
    {
        if (string.IsNullOrEmpty(forcedBy))
            return new TauntLook(null, false, false, track != null && !track.Ended && !track.Own ? "expired" : null);
        var started = false;
        var replaced = track != null && !track.Ended && !track.Own && track.By != forcedBy ? track.By : null;
        if (track == null || track.By != forcedBy || (track.Ended && now >= track.NativeEnd))
        {
            if (ownPull && !forcedDowned) return new TauntLook(new TauntTrack { By = forcedBy, Own = true }, false, false, null, own: true, replaced: replaced);
            var seconds = Math.Max(0.0, native());
            track = new TauntTrack { By = forcedBy, NativeEnd = now + seconds, Until = now + TauntSeconds(seconds, factor) };
            started = true;
        }
        if (forcedDowned)
        {
            if (track.Ended) return new TauntLook(track, false, true, null);
            track.Ended = true;
            return new TauntLook(track, started, true, "downed", replaced: replaced);
        }
        if (track.Own) return new TauntLook(track, false, false, null);
        if (track.Ended) return new TauntLook(track, false, true, null);
        var cause = TauntEndCause(now, track.Until, track.NativeEnd, isHealer, drop != null);
        if (cause == null) return new TauntLook(track, started, false, null, replaced: replaced);
        track.Ended = true;
        return new TauntLook(track, started, true, cause, replaced: replaced);
    }

    internal static string HealerDropReason(IEnumerable<(float At, float Share)> samples, float now, float window, double drop, double below, float current)
    {
        if (current < below) return "below";
        var highest = current;
        foreach (var (at, share) in samples)
            if (now - at <= window && share > highest) highest = share;
        return (double)highest - current + DropTolerance >= drop ? "loss" : null;
    }

    private const double DropTolerance = 1e-4;

    internal static bool TauntCancels(string aim, string taunter, string self) => aim != null && aim != taunter && aim != self;

    internal static string TauntCancelLine(string unit, string taunter, string aim, long tick)
        => $"CORE_AI_BANDIT_TAUNT_CANCEL unit={unit} by={taunter} aim={aim ?? "-"} tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static bool TauntAllows(bool healer, string action) => action switch
    {
        "attack-taunter" => true,
        "self" => true,
        "heal-ally" => healer,
        _ => false
    };

    internal static string GuardedAction(bool taunted, bool neighbourIsTaunter, bool runReady)
    {
        if (!taunted) return runReady ? "run" : "basic";
        if (runReady && TauntAllows(true, "move")) return "run";
        return neighbourIsTaunter && TauntAllows(true, "attack-taunter") ? "basic" : "hold";
    }
}
