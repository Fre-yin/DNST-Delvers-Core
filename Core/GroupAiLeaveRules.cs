namespace DungeonSettlersDelvers.Core;

// The game's question at the move step of a skill, whether the walk ends here, and Core's answer. Without a reason it goes on.
internal readonly record struct LeaveAsk(string Reason, string Target, (int X, int Y)? Foe, string Skill, int? Range, int? Distance, long Tick);

// What a held member did between leaving its place and the end of that walk.
internal sealed class LeaveWatch
{
    internal bool Armed;
    internal bool Out;
    internal (int X, int Y) Stood;
    internal (int X, int Y) Place;
    // While it stood: how often the move step asked, the last question and the last one that let it walk.
    internal int Asked;
    internal int Let;
    internal LeaveAsk? LastAsk;
    internal LeaveAsk? LastLet;
    // At the first step.
    internal (int X, int Y) At;
    internal long LeftAt;
    internal string Task = "-";
    internal (int X, int Y)? Goal;
    internal LeaveAsk Aim;
    // On the way.
    internal int Strikes;
    internal int Hits;
    internal long? FirstHit;
    internal long? LastHit;
    internal string HitWith;

    internal void Arm((int X, int Y) at)
    {
        Armed = true;
        Out = false;
        Stood = at;
        Asked = Let = Strikes = Hits = 0;
        LastAsk = LastLet = null;
        FirstHit = LastHit = null;
        HitWith = null;
    }

    internal void Note(LeaveAsk ask)
    {
        if (!Armed || Out) return;
        Asked++;
        LastAsk = ask;
        if (ask.Reason != null) return;
        Let++;
        LastLet = ask;
    }

    internal void Struck(bool landed, string skill, long tick)
    {
        if (!Out) return;
        Strikes++;
        if (!landed) return;
        Hits++;
        FirstHit ??= tick;
        LastHit = tick;
        HitWith = skill;
    }
}

// Diagnostics for a held member of the formation that walks off its place in a fight: one line for each time, written when that walk
// ends. It only watches and changes nothing.
internal static class GroupAiLeaveRules
{
    internal const int LineCap = 200;

    internal enum Step { None, Disarm, Arm, Leave, End }

    // watched: the member is held on its place in a fight and no order of the player runs. walks: a move order of Core's runs for it.
    // A step nearer to its place is the rest of the way back, so the member counts as standing there from then on.
    internal static Step Next(LeaveWatch watch, bool watched, bool walks, (int X, int Y) at, (int X, int Y) place)
    {
        var free = watched && !walks;
        if (watch.Out) return !free || at == place || at == watch.Stood ? Step.End : Step.None;
        if (!free) return watch.Armed ? Step.Disarm : Step.None;
        if (!watch.Armed) return Step.Arm;
        if (at == watch.Stood) return Step.None;
        return Distance(at, place) < Distance(watch.Stood, place) ? Step.Arm : Step.Leave;
    }

    internal static string EndOf(bool watched, bool walks) => !watched ? "free" : walks ? "sent" : "back";

    internal static string Line(string unit, LeaveWatch w, (int X, int Y) at, string end, long tick)
        => $"CORE_AI_FORMATION_LEFT unit={unit} place={Cell(w.Place)} stood={Cell(w.Stood)} first={Cell(w.At)} left={w.LeftAt} task={w.Task} goal={Cell(w.Goal)}"
           + $" aim=[{Aim(w.Aim)} fromPlace={(w.Aim.Foe is { } foe ? Distance(w.Place, foe) : "-")}] asked={w.Asked} let={w.Let}"
           + $" last=[{Ask(w.LastAsk)}] walk=[{Ask(w.LastLet)}] strikes={w.Strikes} hits={w.Hits} firstHit={Number(w.FirstHit)} lastHit={Number(w.LastHit)} with={w.HitWith ?? "-"}"
           + $" end={end} at={Cell(at)} tick={tick}";

    internal static int Distance((int X, int Y) a, (int X, int Y) b) => GroupAiRules.Distance(a.X, a.Y, b.X, b.Y);

    private static string Ask(LeaveAsk? ask) => ask is { } a ? $"answer={a.Reason ?? "walk"} {Aim(a)} tick={a.Tick}" : "none";

    private static string Aim(LeaveAsk a)
        => $"target={a.Target ?? "-"} foe={Cell(a.Foe)} skill={a.Skill ?? "-"} range={Number(a.Range)} distance={Number(a.Distance)}";

    private static string Cell((int X, int Y)? cell) => cell is { } c ? $"{c.X},{c.Y}" : "-";

    private static string Number(long? value) => value is { } v ? v.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-";
}
