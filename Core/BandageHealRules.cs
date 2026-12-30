namespace DungeonSettlersDelvers.Core;

// The heal of the bandages: after one is put on it heals a share of the unit's whole health (body and head), evenly over Seconds
// of game time. Two never add up: a new one takes over when it heals at least as much as the running one
// has left, so a second one of the same kind starts afresh and no heal is lost. Pure; BandageHeal runs it in the game.
internal static class BandageHealRules
{
    internal const double Seconds = 12.0;
    // How often a running heal is given out, in game seconds.
    internal const double StepSeconds = 1.0;

    internal const double LightShare = 0.15;
    internal const double HeavyShare = 0.25;
    internal const double HerbalShare = 0.40;
    internal const double SalveShare = 0.60;
    // The salve bandage never heals less, so on every unit it gives more and gives it faster than the game's ointment
    // (300 health in 10 seconds).
    internal const double SalveLeast = 400.0;

    private const double Tolerance = 1e-9;

    // Last: the game second up to which it has healed.
    internal readonly record struct Running(BandageRules.Kind Kind, double PerSecond, double Last, double Until)
    {
        internal double Left => Math.Max(0, Until - Last);
        internal bool Done => Left <= Tolerance;
        internal double AmountLeft => PerSecond * Left;
    }

    internal static double Total(BandageRules.Kind kind, double maxLife)
    {
        var life = double.IsFinite(maxLife) ? Math.Max(0, maxLife) : 0;
        return kind switch
        {
            BandageRules.Kind.Light => LightShare * life,
            BandageRules.Kind.Heavy => HeavyShare * life,
            BandageRules.Kind.Herbal => HerbalShare * life,
            BandageRules.Kind.Salve => Math.Max(SalveLeast, SalveShare * life),
            _ => 0
        };
    }

    internal static Running Begin(BandageRules.Kind kind, double maxLife, double now)
        => new(kind, Total(kind, maxLife) / Seconds, now, now + Seconds);

    internal static bool TakesOver(Running? running, Running next)
        => next.PerSecond > 0 && (running is not { } old || next.AmountLeft >= old.AmountLeft - Tolerance);

    // The heal due at now, and the heal as it runs on. Nothing before a full step has passed, except at the end or when asked for (at
    // once: another bandage takes over).
    internal static (double Amount, Running After) Step(Running running, double now, bool atOnce = false)
    {
        var to = Math.Min(now, running.Until);
        var passed = to - running.Last;
        if (passed <= 0 || (!atOnce && passed < StepSeconds - Tolerance && now < running.Until)) return (0, running);
        return (passed * running.PerSecond, running with { Last = to });
    }

    internal readonly record struct Saved(BandageRules.Kind Kind, double PerSecond, double Left)
    {
        internal bool Usable => double.IsFinite(PerSecond) && PerSecond > 0 && double.IsFinite(Left) && Left > 0;
    }

    internal static Saved ToSave(Running running) => new(running.Kind, running.PerSecond, running.Left);

    internal static Running FromSave(Saved saved, double now)
        => new(saved.Kind, saved.PerSecond, now, now + Math.Min(saved.Left, Seconds));
}
