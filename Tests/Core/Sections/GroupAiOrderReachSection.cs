using DungeonSettlersDelvers.Core;
using static DungeonSettlersDelvers.Core.GroupAiOrderReachRules;
using static TestKit;

// The end of the player's task (GroupAiPlayerActionRules) and an ordered enemy the member does not get to (GroupAiOrderReachRules).
internal static class GroupAiOrderReachSection
{
    private const float Step = 0.5f;

    internal static void Run()
    {
        TheActionEnds();
        AClickOnRunningWork();
        AnOrderDuringAStun();
        TheActionNeverHangs();
        TheWayIsBlocked();
        NoBackAndForth();
        TheOtherEnemy();
        OnTheWay();
    }

    static void OnTheWay()
    {
        Check(GroupAiOrderReachRules.OnItsWay(true, false) && GroupAiOrderReachRules.OnItsWay(false, true) && !GroupAiOrderReachRules.OnItsWay(false, false),
            "way to an enemy: a member walks toward the cell it was sent to, also before it has a way, and with a way left to go");
        var none = new KnownWay("foe", 1, false);
        Check(!StandingAnswer(none, "foe", 1) && StandingAnswer(new KnownWay("foe", 1, true), "foe", 1) && StandingAnswer(none, "other", 1)
                && StandingAnswer(none, "foe", 6) && StandingAnswer(null, "foe", 1),
            "way to an enemy: on its way the last answer stands, for another enemy or range there is a way until it stands");
    }

    static void TheActionEnds()
    {
        var walk = new PlayerAction { At = 0f };
        var steered = true;
        for (var i = 1; i <= 20; i++) steered &= GroupAiPlayerActionRules.Goes(walk, true, (i, 0), false, 1.0, i * Step);
        Check(steered && !GroupAiPlayerActionRules.Over(walk, true, 10f), "player action: a walk of 10 s counts to its end");
        Check(!GroupAiPlayerActionRules.Goes(walk, false, (20, 0), false, 1.0, 10.5f) && GroupAiPlayerActionRules.Over(walk, false, 10.5f), "player action: it is over when the member has arrived");
        var skill = new PlayerAction { At = 0f };
        var casts = true;
        for (var i = 1; i <= 12; i++) casts &= GroupAiPlayerActionRules.Goes(skill, true, (0, 0), true, 1.0, i * Step);
        Check(casts, "player action: a skill of 6 s on one cell counts to its end");
        var never = new PlayerAction { At = 0f };
        Check(!GroupAiPlayerActionRules.Over(never, false, 1f) && GroupAiPlayerActionRules.Over(never, false, 3f), "player action: one the member never took up is forgotten after the quiet");
        Check(GroupAiPlayerActionRules.Runs(true, false, false, false) && GroupAiPlayerActionRules.Runs(false, true, true, false)
                && !GroupAiPlayerActionRules.Runs(false, true, true, true) && !GroupAiPlayerActionRules.Runs(false, false, true, false),
            "player action: the very task, or another walk of the game's, never a walk of Core's");
        var feeding = new PlayerAction { At = 0f };
        var steers = true;
        for (var i = 1; i <= 40; i++)
            steers &= GroupAiPlayerActionRules.Goes(feeding, true, (0, 0), GroupAiPlayerActionRules.WorksInPlace(false, false, false, 1, 0), 1.0, i * Step);
        Check(steers && !GroupAiPlayerActionRules.Goes(feeding, false, (0, 0), false, 1.0, 20.5f) && GroupAiPlayerActionRules.Over(feeding, false, 20.5f),
            "player action: feeding a comrade for 20 s on one cell counts to its end, not longer");
        Check(!GroupAiPlayerActionRules.WorksInPlace(false, false, false, 4, 1) && !GroupAiPlayerActionRules.WorksInPlace(false, false, true, 1, 1)
                && !GroupAiPlayerActionRules.WorksInPlace(true, false, false, 0, 1) && !GroupAiPlayerActionRules.WorksInPlace(false, true, false, 1, 1)
                && GroupAiPlayerActionRules.WorksInPlace(false, false, false, 3, 3),
            "player action: work in place needs the target in reach and no stun, a walk or a skill is none");
    }

    static void AnOrderDuringAStun()
    {
        Check(GroupAiStunnedOrderRules.Keeps(true, true, false) && GroupAiStunnedOrderRules.Keeps(true, false, true)
                && !GroupAiStunnedOrderRules.Keeps(true, false, false) && !GroupAiStunnedOrderRules.Keeps(false, true, true),
            "stunned order: an attack or a walk is kept, only while the member is stunned");
        Check(GroupAiStunnedOrderRules.IsWalkOfClick(true, true) && !GroupAiStunnedOrderRules.IsWalkOfClick(true, false)
                && !GroupAiStunnedOrderRules.IsWalkOfClick(false, true),
            "stunned order: the walk the game makes of a click on an enemy does not replace the attack, any other order does");
        Check(GroupAiStunnedOrderRules.Next(false, true) == GroupAiStunnedOrderRules.Step.Waits
                && GroupAiStunnedOrderRules.Next(false, false) == GroupAiStunnedOrderRules.Step.Goes
                && GroupAiStunnedOrderRules.Next(true, true) == GroupAiStunnedOrderRules.Step.Falls
                && GroupAiStunnedOrderRules.Next(true, false) == GroupAiStunnedOrderRules.Step.Falls,
            "stunned order: it goes out once the stun is over and falls with the member or the enemy");
        Check(GroupAiStunnedOrderRules.Forgotten(true, 0, 100) && !GroupAiStunnedOrderRules.Forgotten(false, 99, 100) && GroupAiStunnedOrderRules.Forgotten(false, 100, 100),
            "order during a skill: given again only when the game no longer keeps it, so a short skill gets no second order");
        Check(GroupAiStunnedOrderRules.KeepsRooted(true, true, false) && GroupAiStunnedOrderRules.KeepsRooted(true, false, true)
                && !GroupAiStunnedOrderRules.KeepsRooted(true, false, false) && !GroupAiStunnedOrderRules.KeepsRooted(false, true, true),
            "rooted order: a walk and an attack out of reach are kept, one in reach the member carries out itself");
        GroupAiStunnedOrderRules.Walk ToFoe(bool striking = false, bool stunned = false, bool rooted = false, bool far = true, bool running = false, bool begun = true, long ticks = 900, long? since = null)
            => GroupAiStunnedOrderRules.OnTheWayToFoe(striking, stunned, rooted, far, running, begun, ticks, 100, since);
        Check(ToFoe(rooted: true) == GroupAiStunnedOrderRules.Walk.Kept && ToFoe(rooted: true, running: true) == GroupAiStunnedOrderRules.Walk.Kept
                && ToFoe(rooted: true, begun: false, ticks: 1) == GroupAiStunnedOrderRules.Walk.Kept
                && ToFoe(rooted: true, far: false, running: true) == GroupAiStunnedOrderRules.Walk.GoesOn && ToFoe(rooted: true, far: false) == GroupAiStunnedOrderRules.Walk.Over,
            "rooted order: an attack is kept when the member is rooted before it reaches the enemy, in reach it strikes");
        Check(ToFoe(striking: true, rooted: true, running: true) == GroupAiStunnedOrderRules.Walk.Over && ToFoe() == GroupAiStunnedOrderRules.Walk.Over
                && ToFoe(running: true) == GroupAiStunnedOrderRules.Walk.GoesOn && ToFoe(begun: false, ticks: 100) == GroupAiStunnedOrderRules.Walk.GoesOn
                && ToFoe(begun: false, ticks: 101) == GroupAiStunnedOrderRules.Walk.Over && ToFoe(stunned: true) == GroupAiStunnedOrderRules.Walk.GoesOn
                && ToFoe(striking: true, stunned: true, since: 0) == GroupAiStunnedOrderRules.Walk.Over,
            "rooted order: an attack that has struck or ended is not given again by a later net");
        Check(ToFoe(since: 9) == GroupAiStunnedOrderRules.Walk.GoesOn && ToFoe(since: 10) == GroupAiStunnedOrderRules.Walk.Kept
                && ToFoe(since: 10, running: true) == GroupAiStunnedOrderRules.Walk.GoesOn && ToFoe(since: 0, rooted: true) == GroupAiStunnedOrderRules.Walk.Kept
                && ToFoe(stunned: true, far: false) == GroupAiStunnedOrderRules.Walk.GoesOn && ToFoe(since: 10, far: false) == GroupAiStunnedOrderRules.Walk.Kept,
            "stunned order: an attack that had not struck yet goes on after a stun, by the game or given again when the game has dropped it");
        Check(GroupAiStunnedOrderRules.StillHeld(false, true, false) && !GroupAiStunnedOrderRules.StillHeld(false, true, true)
                && !GroupAiStunnedOrderRules.StillHeld(false, false, false) && GroupAiStunnedOrderRules.StillHeld(true, true, true),
            "rooted order: one the member has to walk for waits until it can walk again");
        Check(GroupAiStunnedOrderRules.AlreadyThere(true, true, true) && !GroupAiStunnedOrderRules.AlreadyThere(true, true, false)
                && !GroupAiStunnedOrderRules.AlreadyThere(true, false, true) && !GroupAiStunnedOrderRules.AlreadyThere(false, true, true),
            "rooted order: a walk whose cell the member stands on is not given again, one with a way left is, and so is one the game never took");
        GroupAiStunnedOrderRules.Walk Way(bool stunned = false, bool rooted = false, bool arrived = false, bool running = false, bool begun = false, long ticks = 0)
            => GroupAiStunnedOrderRules.OnTheWay(stunned, rooted, arrived, running, begun, ticks, 100);
        Check(Way(rooted: true, begun: true) == GroupAiStunnedOrderRules.Walk.Kept && Way(rooted: true, running: true) == GroupAiStunnedOrderRules.Walk.Kept
                && Way(rooted: true, arrived: true) == GroupAiStunnedOrderRules.Walk.Over,
            "rooted order: a walk the member is rooted on is kept, one that arrived is not");
        Check(Way(running: true, begun: true, ticks: 900) == GroupAiStunnedOrderRules.Walk.GoesOn && Way(begun: true) == GroupAiStunnedOrderRules.Walk.Over
                && Way(ticks: 100) == GroupAiStunnedOrderRules.Walk.GoesOn && Way(ticks: 101) == GroupAiStunnedOrderRules.Walk.Over
                && Way(stunned: true, rooted: true, begun: true) == GroupAiStunnedOrderRules.Walk.GoesOn,
            "rooted order: a walk that ended by itself is forgotten, so a later net brings none back");
        GroupAiStunnedOrderRules.Walk After(long since, bool running = false, bool rooted = false, bool arrived = false)
            => GroupAiStunnedOrderRules.OnTheWay(false, rooted, arrived, running, true, 900, 100, since);
        Check(After(9) == GroupAiStunnedOrderRules.Walk.GoesOn && After(10) == GroupAiStunnedOrderRules.Walk.Kept
                && After(10, running: true) == GroupAiStunnedOrderRules.Walk.GoesOn && After(0, rooted: true) == GroupAiStunnedOrderRules.Walk.Kept
                && After(10, arrived: true) == GroupAiStunnedOrderRules.Walk.Over,
            "stunned order: a walk goes on after a stun on the way, by the game or given again when the game has dropped it");
        Check(GroupAiStunnedOrderRules.Line("u", "MoveTask", null, "kept", 7) == "CORE_AI_ORDER_HELD unit=u task=MoveTask target=- step=kept tick=7",
            "stunned order: its line");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var direct = Body("GroupAiPatches.cs", "private static bool Prefix(TaskSystem __instance, IEntity target, TaskBase task)");
        var attack = Body("GroupAiStunnedOrder.cs", "private static void TakeAttack(");
        var noted = Body("GroupAiStunnedOrder.cs", "internal static bool NoteTask(");
        var ticked = Body("GroupAiStunnedOrder.cs", "internal static void OnGameTick(");
        Check(noted.Contains("Keeps(stunned || (GroupAiSettings.Enabled && Locked(tasks, unit, task))", StringComparison.Ordinal) && ticked.Contains("|| Locked(order.Tasks, order.Unit, order.Task)", StringComparison.Ordinal)
                && ticked.IndexOf("Forgotten(", StringComparison.Ordinal) is > 0 and var asked && asked < ticked.IndexOf("Send(order)", StringComparison.Ordinal),
            "order during a skill: kept while the member's own skill holds it back, and given again at the skill's end");
        var order = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiStunnedOrder.cs"));
        Check(noted.Contains("KeepsRooted(!stunned && GroupAiMoveWatch.IsHeld(unit), walk, OutOfReach(unit, task))", StringComparison.Ordinal) && noted.Contains("Lost = stunned || rooted", StringComparison.Ordinal)
                && ticked.Contains("order.Walk || far, canWalk", StringComparison.Ordinal) && order.Contains("new DirectOrderRequested(entity, Anew(order.Task))", StringComparison.Ordinal)
                && noted.IndexOf("held.Remove(guid);", StringComparison.Ordinal) is > 0 and var drops && drops < noted.IndexOf("KeepsRooted(", StringComparison.Ordinal)
                && noted.Contains("walks.Remove(guid);", StringComparison.Ordinal) && ticked.Contains("FollowWalks();", StringComparison.Ordinal)
                && Body("GroupAiStunnedOrder.cs", "private static void FollowWalks(").Contains("if (stunned) order.Stunned = Tick();", StringComparison.Ordinal),
            "rooted order: the latest order counts, and the walk goes out as a new one");
        Check(ticked.IndexOf("GroupAiHandPlace.MapOf(order.Unit) != order.Map", StringComparison.Ordinal) is > 0 and var elsewhere && elsewhere < ticked.IndexOf("Send(order)", StringComparison.Ordinal)
                && order.Split("new Held").Length - 1 == 3 && order.Split("Map = GroupAiHandPlace.MapOf(unit)").Length - 1 == 3,
            "kept order: one from another map is dropped and never given again");
        Check(ticked.IndexOf("AlreadyThere(order.Walk, order.Taken, Arrived(order))", StringComparison.Ordinal) is > 0 and var there
                && there < ticked.IndexOf("Send(order)", StringComparison.Ordinal) && noted.Contains("Taken = rooted", StringComparison.Ordinal),
            "rooted order: whether the member stands there is asked before the walk goes out again");
        Check(order.Contains("bool Applies(UnitEntity unit) => GroupAiSettings.Enabled || GroupAiFormation.Leads(CoreGame.GuidOf(unit));", StringComparison.Ordinal)
                && noted.IndexOf("if (!Applies(unit))", StringComparison.Ordinal) is > 0 and var gate && gate < noted.IndexOf("IsWalkOfClick(", StringComparison.Ordinal)
                && Body("GroupAiStunnedOrder.cs", "internal static void NoteClick(").Contains("!Applies(unit)", StringComparison.Ordinal)
                && Body("GroupAiStunnedOrder.cs", "internal static void NoteTarget(").Contains("!Applies(unit)", StringComparison.Ordinal)
                && ticked.Contains("!Applies(order.Unit)", StringComparison.Ordinal),
            "kept order: with the group AI, and without it for a member under the formation");
        Check(direct.IndexOf("GroupAiStunnedOrder.NoteTask(__instance, unit, task)", StringComparison.Ordinal) is > 0 and var notes
                && notes < direct.IndexOf("GroupAiPlayerOrder.Take(", StringComparison.Ordinal)
                && notes > direct.IndexOf("TakeOwnTask(", StringComparison.Ordinal)
                && attack.Contains("GroupAiPlayerOrder.Take(unit, task, \"stunned\")", StringComparison.Ordinal),
            "stunned order: only the player's orders are noted, and the attack counts from the click on");
    }

    static void AClickOnRunningWork()
    {
        Check(GroupAiPlayerActionRules.ClickedRunning("a", "a") && !GroupAiPlayerActionRules.ClickedRunning("a", "b")
                && !GroupAiPlayerActionRules.ClickedRunning(null, "a") && !GroupAiPlayerActionRules.ClickedRunning("a", null)
                && !GroupAiPlayerActionRules.ClickedRunning(null, null),
            "player action: a click counts for the running work only when it is that very work");
        Check(GroupAiRules.StanceOrderLine("f", "player", "FeedingTask", null, 7, GroupAiPlayerActionRules.AlreadyRunning)
                == "CORE_AI_ORDER unit=f source=player task=FeedingTask forced=- via=already-running tick=7",
            "player action: the line of a click on running work names it");
        const float clicked = 5f;
        var plan = GroupAiFormationRules.PlanSeconds;
        Check(GroupAiFormationRules.BusyOrder(false, false)
                && GroupAiFormationRules.BusyWithOrder(true, plan + 1, GroupAiFormationRules.SameTask(true, true))
                && !GroupAiFormationRules.BusyWithOrder(true, plan + 1, GroupAiFormationRules.SameTask(false, true)),
            "player action: the clicked work keeps the member from its place until it ends, a later one of the same kind does not");
        var work = new PlayerAction { At = clicked };
        var steers = true;
        for (var i = 1; i <= 10; i++) steers &= GroupAiPlayerActionRules.Goes(work, true, (i, 0), false, 1.0, clicked + i * Step);
        Check(steers && !GroupAiPlayerActionRules.Goes(work, false, (10, 0), false, 1.0, clicked + 5.5f) && GroupAiPlayerActionRules.Over(work, false, clicked + 5.5f),
            "player action: work clicked in the middle of it counts from the click to its end");
    }

    static void TheActionNeverHangs()
    {
        var action = new PlayerAction { At = 0f };
        var last = 0f;
        for (var i = 1; i <= 200; i++)
            if (GroupAiPlayerActionRules.Goes(action, true, (0, 0), false, 1.0, i * Step)) last = i * Step;
        Check(last <= Step + GroupAiPlayerActionRules.StillSeconds, "player action: a walk that never gets off its cell stops counting after 2 s, last at " + last);
        Check(GroupAiPlayerActionRules.Goes(action, true, (1, 0), false, 1.0, 100.5f), "player action: it counts again once the member moves");
        var slow = new PlayerAction { At = 0f };
        GroupAiPlayerActionRules.Goes(slow, true, (0, 0), false, 0.5, 0f);
        Check(GroupAiPlayerActionRules.Goes(slow, true, (0, 0), false, 0.5, 3.5f) && !GroupAiPlayerActionRules.Goes(slow, true, (0, 0), false, 0.5, 4f), "player action: at half speed the time doubles");
    }

    static OrderReach Stand(OrderReach reach, ref float now, float seconds, bool wayFree = false, bool counts = true, bool casts = false, bool inReach = false, int x = 0)
    {
        for (var end = now + seconds; now < end - 0.01f;)
        {
            now += Step;
            Look(reach, inReach, (x, 0), counts, casts, 1.0, () => wayFree, now);
        }
        return reach;
    }

    static void TheWayIsBlocked()
    {
        var now = 0f;
        var reach = Stand(new OrderReach(), ref now, 2f);
        Check(!reach.Blocked && Stand(reach, ref now, Step).Blocked, "order reach: 2 s on one cell out of reach is blocked, not sooner");
        Check(!Stand(reach, ref now, Step, inReach: true).Blocked, "order reach: in reach again it goes back at once");
        Check(!Stand(new OrderReach(), ref now, 20f, counts: false).Blocked, "order reach: a member that something else holds is not blocked");
        Check(!Stand(new OrderReach(), ref now, 20f, casts: true).Blocked, "order reach: a skill under way is not blocked");
        Check(!Stand(new OrderReach(), ref now, 20f, inReach: true).Blocked, "order reach: in reach nothing is blocked");
        var walks = new OrderReach();
        for (var x = 0; x < 20; x++) Stand(walks, ref now, 1f, x: x);
        Check(!walks.Blocked, "order reach: a member that walks is not blocked");
    }

    static void NoBackAndForth()
    {
        var now = 0f;
        var reach = Stand(new OrderReach(), ref now, 2.5f);
        Check(Stand(reach, ref now, 60f).Blocked, "order reach: without a way it stays with the other enemy");
        Stand(reach, ref now, 1.5f, wayFree: true);
        Check(Stand(reach, ref now, Step).Blocked && Stand(reach, ref now, 1.5f, wayFree: true).Blocked, "order reach: a way that opens for a moment changes nothing");
        Check(!Stand(reach, ref now, Step, wayFree: true).Blocked, "order reach: a way free for 2 s sends it back");
        var turns = 0;
        var was = reach.Blocked;
        for (var i = 0; i < 120; i++)
        {
            Stand(reach, ref now, Step, wayFree: true);
            if (reach.Blocked != was) turns++;
            was = reach.Blocked;
        }
        Check(turns <= 9 && FreeWait(0) == 2f && FreeWait(1) == 4f && FreeWait(9) == WaitCap, "order reach: a way back that keeps failing is tried less and less, turns in 60 s: " + turns);
        Stand(reach, ref now, Step, x: 1);
        Check(!reach.Blocked && reach.Failed == 0, "order reach: from another cell the count starts anew");
    }

    static void TheOtherEnemy()
    {
        var foes = new[] { ("ordered", 5), ("near", 1), ("also", 1), ("far", 3) };
        Check(Instead(null, "ordered", foes, 1) == "near" && Instead("also", "ordered", foes, 1) == "also", "order reach: the nearest in reach, and it stays with that one");
        Check(Instead("far", "ordered", foes, 1) == "near" && Instead(null, "ordered", new[] { ("ordered", 1), ("far", 3) }, 1) == null, "order reach: nothing out of reach, never the ordered one");
        var reach = new OrderReach { Blocked = true, Instead = "near", Distance = 5 };
        Check(Turns(reach, 1) && Turns(reach, null) && !Turns(reach, 6), "order reach: a skill that reaches the ordered enemy goes at that one");
        string Lead(int? range) => Turns(reach, range) ? reach.Instead : "ordered";
        Check(GroupAiChaseRules.MayAim(Lead(6), "ordered") && !GroupAiChaseRules.MayAim(Lead(6), "near") && GroupAiChaseRules.MayAim(Lead(1), "near")
                && !GroupAiChaseRules.MayAim(Lead(null), "ordered")
                && System.IO.File.ReadAllText(System.IO.Path.Combine(SourceTree.Current.Root, "Core", "GroupAiCounterTank.cs"))
                    .Contains("GroupAiChase.MayAim(s, attacker.Guid, Math.Max(1, provoke.Data.Range))", System.StringComparison.Ordinal),
            "order reach: a tank that gets to the ordered enemy with Provoke alone provokes that one, not the enemy it strikes meanwhile");
        Check(!Turns(new OrderReach { Blocked = true }, 1) && !Turns(new OrderReach { Instead = "near" }, 1) && !Turns(null, 1), "order reach: without another enemy in reach the ordered one stays");
        Check(Line("u", "o", "blocked", null, 5, 1, 7) == "CORE_AI_ORDER_REACH unit=u target=o step=blocked instead=- distance=5 failed=1 tick=7", "order reach: the log line");
    }
}
