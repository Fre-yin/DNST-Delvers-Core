using DungeonSettlersDelvers.Core;
using static TestKit;

// The nearest released work for a free member of the formation (GroupAiNearestWorkRules): the priorities, the way, one work each, the full bag.
internal static class GroupAiNearestWorkSection
{
    internal static void Run()
    {
        const int logging = 152, mining = 153, gathering = 151, building = 110;
        Check(new[] { 101, 150, 151, 152, 153 }.All(GroupAiNearestWorkRules.ByWay) && !new[] { 110, 111, 112, 120, 102, 130 }.Any(GroupAiNearestWorkRules.ByWay),
            "nearest work: picking up, harvesting, gathering, logging and mining go by the way, building, tearing down and carrying do not");
        Check(GroupAiNearestWorkRules.Rank(3, 0) > GroupAiNearestWorkRules.Rank(2, 4) && GroupAiNearestWorkRules.Rank(2, 3) > GroupAiNearestWorkRules.Rank(2, 2)
                && GroupAiNearestWorkRules.Rank(5, 2) == null && GroupAiNearestWorkRules.Rank(2, 5) == null && GroupAiNearestWorkRules.Rank(0, 0) == 0,
            "nearest work: the work plan comes before the single work's priority, banned work is left out");
        Check(Assign(new[] { (7, 12, 9), (8, 12, 4), (9, 12, 6) }) == "8" && Assign(new[] { (7, 13, 9), (8, 12, 1) }) == "7" && Assign(Array.Empty<(int, int, int)>()) == "-",
            "nearest work: the shortest way within the highest priority");
        Check(Assign(new[] { (1, 12, 5), (2, 12, 8) }, new[] { (1, 12, 3), (2, 12, 4) }) == "2|1" && Assign(new[] { (1, 12, 5) }, new[] { (1, 12, 3) }) == "-|1",
            "nearest work: two never get the same, the nearer one takes it and the other its next");
        Check(GroupAiNearestWorkRules.Full(50f, 50f, 1f, true) && !GroupAiNearestWorkRules.Full(49.9f, 50f, 1f, true) && !GroupAiNearestWorkRules.Full(50f, 50f, 1.25f, true)
                && GroupAiNearestWorkRules.Full(0f, 50f, 1f, false) && !GroupAiNearestWorkRules.Full(500f, 50f, -1f, true) && !GroupAiNearestWorkRules.Full(float.NaN, float.NaN, 1f, true),
            "nearest work: a bag is full at the limit the player set or without an empty slot");
        Check(GroupAiNearestWorkRules.TooFull(logging, true) && GroupAiNearestWorkRules.TooFull(mining, true) && !GroupAiNearestWorkRules.TooFull(101, true)
                && !GroupAiNearestWorkRules.TooFull(building, true) && !GroupAiNearestWorkRules.TooFull(logging, false),
            "nearest work: with a full bag nothing is felled, mined or gathered, picking up keeps the game's rule");
        Check(GroupAiNearestWorkRules.Allows(gathering, false, true, true, true) && !GroupAiNearestWorkRules.Allows(gathering, false, true, false, false)
                && GroupAiNearestWorkRules.Allows(gathering, false, false, false, false) && !GroupAiNearestWorkRules.Allows(gathering, false, false, false, true)
                && !GroupAiNearestWorkRules.Allows(gathering, true, false, false, false) && GroupAiNearestWorkRules.Allows(building, true, true, false, false),
            "nearest work: the game gives a member only what was chosen for it, without a choice what no other one goes for");
        Check(!GroupAiNearestWorkRules.Enough(new[] { 12, 13 }, 13, 2) && GroupAiNearestWorkRules.Enough(new[] { 12, 13, 13 }, 13, 2) && !GroupAiNearestWorkRules.Enough(Array.Empty<int>(), 0, 1),
            "nearest work: the search ends with one work of the highest priority for each free member");
        Check(GroupAiNearestWorkRules.AskAgain(true, false, false) && !GroupAiNearestWorkRules.AskAgain(true, true, true) && GroupAiNearestWorkRules.AskAgain(false, false, true)
                && !GroupAiNearestWorkRules.AskAgain(false, false, false),
            "nearest work: an idle member is asked again once its bag has room or its work went to another");
        Check(GroupAiNearestWorkRules.Line("u", logging, 7, 12, 3, 80, 5) == "CORE_WORK_NEAREST unit=u type=152 way=7 rank=12 of=3 steps=80 tick=5"
                && GroupAiNearestWorkRules.FullLine("u", true, 50.5f, 50f, 1f, true, 5) == "CORE_WORK_BAG unit=u full=1 weight=50.5 of=50 limit=1 slot=1 tick=5",
            "nearest work: the lines name the way, the priority and why a bag is full");
        var core = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiNearestWork.cs"));
        var begin = PatchPlanSection.MethodBody(core, "internal static void OnBegin(") ?? "";
        Check(begin.Contains("MapType != MapType.Dungeon", StringComparison.Ordinal) && begin.Contains("GroupAiFormation.Fights", StringComparison.Ordinal)
                && begin.Contains("!GroupAiFormation.Leads(", StringComparison.Ordinal),
            "nearest work: only in the dungeon, out of a fight and for members whose formation is on");
    }

    static string Assign(params (int Work, int Rank, int Way)[][] finds)
        => string.Join("|", GroupAiNearestWorkRules.Assign(finds).Select(work => work?.ToString() ?? "-"));
}
