using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiLeaveSection
{
    private static readonly (int X, int Y) Place = (10, 10);

    internal static void Run()
    {
        Steps();
        Notes();
        Lines();
    }

    private static LeaveWatch Standing((int X, int Y) at)
    {
        var watch = new LeaveWatch();
        watch.Arm(at);
        watch.Place = Place;
        return watch;
    }

    private static void Steps()
    {
        var idle = new LeaveWatch();
        Check(GroupAiLeaveRules.Next(idle, false, false, Place, Place) == GroupAiLeaveRules.Step.None
                && GroupAiLeaveRules.Next(idle, true, true, Place, Place) == GroupAiLeaveRules.Step.None
                && GroupAiLeaveRules.Next(idle, true, false, Place, Place) == GroupAiLeaveRules.Step.Arm,
            "leave: a member is watched once it is held and no move order of its own runs");
        var watch = Standing((11, 10));
        Check(GroupAiLeaveRules.Next(watch, true, false, (11, 10), Place) == GroupAiLeaveRules.Step.None
                && GroupAiLeaveRules.Next(watch, true, false, Place, Place) == GroupAiLeaveRules.Step.Arm
                && GroupAiLeaveRules.Next(watch, true, false, (12, 10), Place) == GroupAiLeaveRules.Step.Leave
                && GroupAiLeaveRules.Next(watch, true, true, (12, 10), Place) == GroupAiLeaveRules.Step.Disarm
                && GroupAiLeaveRules.Next(watch, false, false, (12, 10), Place) == GroupAiLeaveRules.Step.Disarm,
            "leave: a step toward the place, an ordered walk and a member no longer held are not leaving");
        watch.Out = true;
        Check(GroupAiLeaveRules.Next(watch, true, false, (13, 10), Place) == GroupAiLeaveRules.Step.None
                && GroupAiLeaveRules.Next(watch, true, true, (13, 10), Place) == GroupAiLeaveRules.Step.End
                && GroupAiLeaveRules.Next(watch, true, false, (11, 10), Place) == GroupAiLeaveRules.Step.End
                && GroupAiLeaveRules.Next(watch, false, false, (13, 10), Place) == GroupAiLeaveRules.Step.End,
            "leave: one line for each time, when the member is sent back, returns or is free");
        Check(GroupAiLeaveRules.EndOf(false, true) == "free" && GroupAiLeaveRules.EndOf(true, true) == "sent" && GroupAiLeaveRules.EndOf(true, false) == "back",
            "leave: the end is named");
    }

    private static void Notes()
    {
        var watch = Standing(Place);
        watch.Struck(true, "early", 1);
        watch.Note(new LeaveAsk("reach", "f", (12, 10), "S", 1, 2, 5));
        watch.Note(new LeaveAsk(null, "f", (11, 10), "S", 1, 1, 6));
        watch.Note(new LeaveAsk("role", "f", (13, 10), "S", 1, 3, 7));
        watch.Out = true;
        watch.Note(new LeaveAsk(null, "f", (14, 10), "S", 1, 4, 8));
        watch.Struck(false, "S", 9);
        watch.Struck(true, "S", 10);
        watch.Struck(true, "S", 12);
        Check(watch.Asked == 3 && watch.Let == 1 && watch.LastAsk?.Tick == 7 && watch.LastLet?.Tick == 6,
            "leave: the questions count only while the member stands, the last and the last that let it walk are kept");
        Check(watch.Strikes == 3 && watch.Hits == 2 && watch.FirstHit == 10 && watch.LastHit == 12 && watch.HitWith == "S",
            "leave: strikes count only off the place, a miss is no hit");
        watch.Arm(Place);
        Check(watch is { Asked: 0, Let: 0, LastAsk: null, LastLet: null, Strikes: 0, Hits: 0, FirstHit: null, Out: false }, "leave: every time starts anew");
    }

    private static void Lines()
    {
        var watch = Standing(Place);
        watch.Out = true;
        watch.At = (11, 10);
        watch.LeftAt = 20;
        watch.Task = "T";
        watch.Goal = (13, 10);
        watch.Aim = new LeaveAsk(null, "f", (13, 10), "S", 1, 2, 20);
        Check(GroupAiLeaveRules.Line("u", watch, (12, 10), "sent", 90)
                == "CORE_AI_FORMATION_LEFT unit=u place=10,10 stood=10,10 first=11,10 left=20 task=T goal=13,10"
                + " aim=[target=f foe=13,10 skill=S range=1 distance=2 fromPlace=3] asked=0 let=0 last=[none] walk=[none]"
                + " strikes=0 hits=0 firstHit=- lastHit=- with=- end=sent at=12,10 tick=90",
            "leave: a walk that never came to the move step shows asked=0");
        watch.LastAsk = watch.LastLet = new LeaveAsk(null, "f", (11, 10), "S", 1, 1, 18);
        watch.Asked = watch.Let = 1;
        Check(GroupAiLeaveRules.Line("u", watch, (12, 10), "sent", 90).Contains(
                "asked=1 let=1 last=[answer=walk target=f foe=11,10 skill=S range=1 distance=1 tick=18] walk=[answer=walk "),
            "leave: a walk the hold let through shows where the enemy stood");
    }
}
