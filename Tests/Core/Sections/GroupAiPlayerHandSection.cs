using DungeonSettlersDelvers.Core;
using static DungeonSettlersDelvers.Core.GroupAiPlayerHandRules;
using static TestKit;

// A member the player steers (GroupAiPlayerHandRules), and that every way the group AI acts on a member asks it.
internal static class GroupAiPlayerHandSection
{
    internal static void Run()
    {
        TheRules();
        TheWayAhead();
        EveryWayAsks();
        WaitsForOrders();
        AutomaticAreas();
        AutomaticLifebloom();
    }

    // Told to wait for orders on its way, a member stops where only Core sent it and goes on where the player did.
    static void WaitsForOrders()
    {
        Check(GroupAiHoldRules.Begins(false, true) && !GroupAiHoldRules.Begins(true, true) && !GroupAiHoldRules.Begins(true, false) && !GroupAiHoldRules.Begins(false, false),
            "waiting for orders: only the change to it ends a walk, once");
        bool Ends(string reason, bool summon = false, bool byOrder = false, bool attack = false) => GroupAiHoldRules.Ends(reason, summon, byOrder, attack);
        foreach (var reason in new[] { FormationWalk, FormationAside, GroupAiAreaWaitRules.Reach, GroupAiAreaWaitRules.Roam, GroupAiAreaWaitRules.WalkBack, GroupAiAreaWaitRules.GatherBack,
                     GroupAiAreaWaitRules.GatherEdge, GroupAiHandPlaceRules.BackWalk, GroupAiKiteRules.Walk, GroupAiFillUpRules.Walk, "seed-stay", "stance-in", "stance-back" })
            Check(Ends(reason) && !Ends(reason, summon: true), "waiting for orders: the walk of Core ends, a summon's does not, " + reason);
        Check(!Ends(GroupAiZoneRules.DodgeWalk) && !Ends(GroupAiZoneRules.DodgeWalk, byOrder: true), "waiting for orders: a step out of an area goes on");
        Check(!Ends(FormationWalk, byOrder: true) && !Ends(FormationAside, byOrder: true) && Ends(GroupAiAreaWaitRules.Roam, byOrder: true) && Ends(GroupAiKiteRules.Walk, byOrder: true),
            "waiting for orders: the formation still carries out the player's order to the member, other walks end");
        Check(!Ends(GroupAiAreaWaitRules.Reach, attack: true) && Ends(GroupAiAreaWaitRules.Roam, attack: true), "waiting for orders: the step to the enemy the player ordered goes on");
        bool Still(bool fresh = false, bool carries = false, bool waypoints = false, bool walks = false, string reason = null) => GroupAiHoldRules.StillOrdered(fresh, carries, waypoints, walks, reason);
        Check(Still(fresh: true) && Still(carries: true) && Still(waypoints: true) && Still(walks: true) && Still(walks: true, reason: FormationWalk)
                && Still(walks: true, reason: GroupAiZoneRules.DodgeWalk) && !Still() && !Still(reason: FormationWalk) && !Still(walks: true, reason: GroupAiAreaWaitRules.Roam),
            "waiting for orders: the player's order lasts until the walk ends or another walk of the group AI follows");
        Check(GroupAiHoldRules.Line("a", "formation", (1, 2), (3, 4), 5) == "CORE_AI_HOLD_STOP unit=a walk=formation at=1,2 to=3,4 tick=5", "waiting for orders: the line names the walk");

        Check(GroupAiHoldRules.EndsAttack(true, false, false, false), "waiting for orders: the walk of an attack the member chose itself ends");
        Check(!GroupAiHoldRules.EndsAttack(true, true, false, false) && !GroupAiHoldRules.EndsAttack(true, false, true, false)
                && !GroupAiHoldRules.EndsAttack(true, false, false, true) && !GroupAiHoldRules.EndsAttack(false, false, false, false),
            "waiting for orders: an ordered attack, a begun one, one with the target in reach and a member Core does not lead go on");
        Check(GroupAiHoldRules.Leads(false, true, false, false) && GroupAiHoldRules.Leads(false, false, true, true) && !GroupAiHoldRules.Leads(false, false, true, false)
                && !GroupAiHoldRules.Leads(false, false, false, true) && !GroupAiHoldRules.Leads(true, true, true, true),
            "waiting for orders: Core leads by the formation, or by the group AI with auto attack on");

        var core = FindCoreSourceDirectory();
        string Body(string file, string head) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), head) ?? "";
        var stop = Body("GroupAiZones.cs", "internal static Vector2Int? StopAt(");
        Check(stop.IndexOf("NoteOwnTask(", StringComparison.Ordinal) is var own && own >= 0 && own < stop.IndexOf("EnqueueEvent(", StringComparison.Ordinal),
            "waiting for orders: the order that ends the walk is known as Core's before it goes out, so it is no order of the player");
        Check(Body("GroupAiMoveWatch.cs", "internal static void OnGameTick(").Contains("StopsHere(o)", StringComparison.Ordinal)
                && !Body("GroupAiMoveWatch.cs", "private static bool StopsHere(").Contains("GroupAiSettings.Enabled", StringComparison.Ordinal),
            "waiting for orders: every tick, with and without the group AI");
        var attack = Body("GroupAiHoldAttack.cs", "private static void Stop(");
        Check(attack.Contains("brain.HasInputTask() || GroupAiChase.HasOrder(guid)", StringComparison.Ordinal) && attack.Contains("GetForceAttackTarget()", StringComparison.Ordinal)
                && attack.Contains("|| GroupAiMoveWatch.Holds(unit)", StringComparison.Ordinal),
            "waiting for orders: a click, an ordered enemy, a taunt and a walk of Core are no attack of its own choice");
        Check(Body("GroupAiHoldAttack.cs", "internal static void OnGameTick(").Contains("told.Clear();", StringComparison.Ordinal), "waiting for orders: the attack is looked at once");
        Check(Body("GroupAiFormationHold.cs", "internal static void WalkEnded(").Contains("ordered.Remove(unit);", StringComparison.Ordinal),
            "waiting for orders: afterwards the member follows again without a wait");
    }

    static GroupAiBloomRules.Mark Hurt(float share, bool lying = false, bool summon = false, bool full = false, bool tank = false, bool critical = false, bool self = false)
        => new() { Share = share, Low = share, Lying = lying, Summon = summon, Full = full, Tank = tank, Critical = critical, Self = self };

    // Lifebloom on automatic where the game chooses the skills: below 60 %, the last charge for an emergency, everybody hurt on a priority place.
    static void AutomaticLifebloom()
    {
        int Auto(int charges, bool tankHeals, params GroupAiBloomRules.Mark[] marks) => GroupAiBloomRules.Auto(marks, charges, tankHeals, out _);
        bool Emergency(int charges, params GroupAiBloomRules.Mark[] marks) => GroupAiBloomRules.Auto(marks, charges, false, out var emergency) >= 0 && emergency;
        int Place(int charges, params GroupAiBloomRules.Mark[] marks) => GroupAiBloomRules.Place(marks, charges);

        Check(Auto(3, false, Hurt(1f), Hurt(0.6f)) == -1 && Auto(3, false, Hurt(1f), Hurt(0.59f)) == 1 && Auto(3, false, Hurt(0.5f, self: true), Hurt(0.55f), Hurt(0.45f)) == 2
                && Auto(3, false, Hurt(0.5f, self: true), Hurt(0.55f)) == 0 && Auto(3, false) == -1,
            "automatic lifebloom: the most hurt one below 60 %, the caster itself included, nobody above");
        Check(Auto(1, false, Hurt(0.5f)) == -1 && Auto(2, false, Hurt(0.5f)) == 0 && Auto(1, false, Hurt(0.34f)) == 0 && Auto(0, false, Hurt(0.1f)) == -1
                && Emergency(1, Hurt(0.34f)) && !Emergency(2, Hurt(0.5f)),
            "automatic lifebloom: the last charge is kept for an emergency");
        Check(Auto(3, false, Hurt(0.1f, lying: true), Hurt(0.3f)) == 1 && Auto(3, false, Hurt(0.3f), Hurt(0.1f, lying: true)) == 0 && Auto(3, false, Hurt(0.1f, lying: true)) == 0,
            "automatic lifebloom: in an emergency somebody standing goes before somebody lying");
        Check(Auto(3, false, Hurt(0.1f, summon: true), Hurt(0.55f)) == 1 && Auto(3, false, Hurt(0.1f, summon: true), Hurt(0.9f)) == 0
                && Auto(1, false, Hurt(0.1f, summon: true)) == -1 && Auto(3, false, Hurt(0.6f, summon: true)) == -1,
            "automatic lifebloom: the party before the own summons, which never take the last charge");
        Check(Auto(3, false, Hurt(0.2f, full: true), Hurt(0.5f)) == 1 && Auto(3, false, Hurt(0.2f, full: true)) == -1,
            "automatic lifebloom: nobody whose stacks are full with time left");
        Check(Auto(3, true, Hurt(0.4f), Hurt(0.55f, tank: true)) == 1 && Auto(3, true, Hurt(0.4f)) == -1 && Auto(3, true, Hurt(0.25f, critical: true), Hurt(0.5f, tank: true)) == 0
                && Auto(3, true, Hurt(0.33f)) == -1 && Auto(3, true, Hurt(0.1f, summon: true)) == -1,
            "automatic lifebloom: a tank that heals takes the tanks, others once critical, no summons");
        Check(Place(1, Hurt(1f), Hurt(0.99f)) == 1 && Place(3, Hurt(1f), Hurt(1f)) == -1 && Place(0, Hurt(0.2f)) == -1 && Place(1, Hurt(0.1f, summon: true), Hurt(0.9f)) == 1
                && Place(1, Hurt(0.9f, summon: true)) == 0 && Place(1, Hurt(0.1f, lying: true, critical: true), Hurt(0.25f, critical: true)) == 1 && Place(1, Hurt(0.5f, full: true), Hurt(0.8f)) == 1,
            "automatic lifebloom: on a priority place everybody hurt, with the last charge too, nobody at full life");
        var bar = new[] { "", "A", "L", "B" };
        Check(GroupAiBloomRules.ComesBefore(bar, "L", "B") && GroupAiBloomRules.ComesBefore(bar, "L", "BASIC") && !GroupAiBloomRules.ComesBefore(bar, "L", "A")
                && !GroupAiBloomRules.ComesBefore(new[] { "A", "" }, "L", "BASIC"),
            "automatic lifebloom: it keeps its place on the bar");
        Check(GroupAiBloomRules.SkipLine("u", "SKILL_A", 2, 7) == "CORE_LIFEBLOOM_SKIP unit=u instead=SKILL_A charges=2 tick=7", "automatic lifebloom: the log line");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var hook = Body("GroupAiPatches.cs", "internal static class GroupAiDecideSkillPatch");
        var bloom = hook.IndexOf("GroupAiBuildings.Castable(__instance, GroupAiPolicy.AutoBloom(__instance, __result))", StringComparison.Ordinal);
        Check(bloom > hook.IndexOf("GroupAiPriority.Pick(__instance, owner) : null", StringComparison.Ordinal) && bloom >= 0
                && bloom < hook.IndexOf("GroupAiTacRoles.DropTankSkill(", StringComparison.Ordinal)
                && Body("GroupAiPriority.cs", "internal static ActiveSkill_Base Pick(").Contains("GroupAiPolicy.PlanBloom(decide, place: true)", StringComparison.Ordinal)
                && Body("GroupAiLedArea.cs", "private static ActiveSkill_Base Free(").Contains("GroupAiPolicy.PlanBloom(decide, place: false)", StringComparison.Ordinal),
            "automatic lifebloom: after the priority places and before the role leaves a skill out, and no other way to it");
    }

    // The automatic area skill of a member the player leads waits for the comrades, a click never does.
    static void AutomaticAreas()
    {
        Check(Leads(true, true) && Leads(false, false) && !Leads(false, true), "led area: a member the player steers or that waits for orders is led");
        Check(WhyInside(true, true, true, true, true, true) == "lies" && WhyInside(false, true, true, true, true, true) == "gets-up" && WhyInside(false, false, true, true, true, true) == "stunned"
                && WhyInside(false, false, false, true, true, true) == "held" && WhyInside(false, false, false, false, true, true) == "casts" && WhyInside(false, false, false, false, false, true) == "led"
                && WhyInside(false, false, false, false, false, false) == "inside",
            "led area: the log names why a comrade is still inside");
        Check(HoldLine("u", "SKILL_WhirlwindSlash", "wait", "a:lies,b:led", 7) == "CORE_AI_LED_HOLD unit=u skill=WhirlwindSlash result=wait inside=a:lies,b:led tick=7"
                && HoldLine("u", "SKILL_WhirlwindSlash", "blocked", "", 7).Contains(" inside=- ", StringComparison.Ordinal),
            "led area: the log line");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        bool Before(string body, string first, string second)
            => body.IndexOf(first, StringComparison.Ordinal) is var at and >= 0 && body.IndexOf(second, StringComparison.Ordinal) > at;
        var patch = File.ReadAllText(Path.Combine(core, "GroupAiPatches.cs"));
        Check(Body("GroupAiPlayerHand.cs", "internal static bool TakesSkill(").Contains("else result = GroupAiLedArea.Choose(decide, GroupAiBuildings.Castable(decide, GroupAiPolicy.AutoBloom(decide, result)));", StringComparison.Ordinal)
                && Before(patch, "if (!GroupAiGate.Open(__instance) || noEnemy)", "__result = GroupAiLedArea.Choose(__instance, __result);")
                && Before(patch, "__result = GroupAiLedArea.Choose(__instance, __result);", "Wounds.Stage(woundGuid)")
                && Before(patch, "if (!GroupAiSettings.Enabled)", "GroupAiLedArea.Choose("),
            "led area: asked for the game's own choice only, under an order and while the member waits for orders, not for a priority place");
        var choose = Body("GroupAiLedArea.cs", "internal static ActiveSkill_Base Choose(");
        Check(choose.Contains("if (!GroupAiSettings.Enabled || !HitsOwn(choice)) return choice;", StringComparison.Ordinal) && Before(choose, "GroupAiPolicy.RestsAfterBlock(", "GroupAiPolicy.CheckLed(")
                && Before(choose, "GroupAiPolicy.CheckLed(", "if (waits) break;") && choose.Contains("GetBasicAttackSkill()", StringComparison.Ordinal),
            "led area: without the group AI the game's choice stays, a blocked one rests and the next free one comes");
        var led = File.ReadAllText(Path.Combine(core, "GroupAiLedArea.cs"));
        Check(!led.Contains("OrderMove(", StringComparison.Ordinal) && !led.Contains("ChangeAutoSkillData", StringComparison.Ordinal) && !led.Contains("SetTask(", StringComparison.Ordinal),
            "led area: it neither moves the member nor changes its automatic marks");
        Check(Before(Body("GroupAiAreaStart.cs", "internal static bool HoldsStart("), "brain.HasInputTask()", "GroupAiLedArea.Note(owner, key, \"start\", area.Inside);")
                && Body("GroupAiPolicy.cs", "internal static void DropAnnouncements(").Contains("GroupAiStance.OrderedSince(guid, announced[key])", StringComparison.Ordinal),
            "led area: looked at again when it begins, and a new order ends the announcement");
    }

    static void TheRules()
    {
        foreach (var reason in new[] { "dodge", "seed-stay", "stance-back", "reach", "gather", "gather-back", "roam", "something-new" })
            Check(!MayWalk(true, false, reason) && MayWalk(false, false, reason), "player hand: no walk of the group AI for a steered member, " + reason);
        Check(MayWalk(true, false, FormationWalk) && MayWalk(true, false, FormationAside), "player hand: a group's order is carried out by the formation");
        Check(MayWalk(true, true, "summon"), "player hand: a summon keeps following the formation");
        Check(AutoTarget(true, "foe") == "foe" && AutoTarget(true, null) == null, "player hand: an automatic attack goes at the ordered enemy, without one the game chooses");
        Check(AutoTarget(false, "foe") == null, "player hand: an automatic heal or a skill on oneself keeps the game's target");
        Check(PlacesTakePart(false, false, false) && PlacesTakePart(true, true, true) && !PlacesTakePart(true, false, true) && !PlacesTakePart(true, true, false),
            "player hand: the priority places take part as they do outside the player's orders");
        Check(GoesByItself(false, null, "foe") && GoesByItself(false, "foe", "foe") && !GoesByItself(false, "foe", "other") && !GoesByItself(true, null, "foe") && !GoesByItself(true, "foe", "foe"),
            "player hand: what a member has ready waits while it is steered, and with an order goes at the ordered enemy only");
        var stance = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiStance.cs"));
        var chase = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiChase.cs"));
        var starts = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "SkillStarts.cs"));
        Check(stance.Contains("PlayerQuiet(string guid) => PlayerSteers(guid) && !states[guid].OnlyNoted", StringComparison.Ordinal) && stance.Contains("state.OnlyNoted = !CoreSteers", StringComparison.Ordinal)
                && chase.Contains("&& !order.OnlyNoted ? StandingTarget(unit) : null", StringComparison.Ordinal) && chase.Contains("out var order) && !order.OnlyNoted;", StringComparison.Ordinal)
                && starts.Contains("GroupAiStance.PlayerSteers(", StringComparison.Ordinal) && starts.Contains("GroupAiChase.StandingTarget(", StringComparison.Ordinal),
            "player hand: an order without group AI and formation counts for a mod's skills alone");
        Check(Line("u", "SKILL_A", "place", null, 5) == "CORE_AI_PLAYER_HAND unit=u skill=SKILL_A by=place target=- tick=5", "player hand: the log line");
    }

    // Where a steered member will be within a second, for the area skills of the others.
    static void TheWayAhead()
    {
        Check(StepsSoon(1.0) == 4 && StepsSoon(0.6) == 3 && StepsSoon(0.2) == 1, "player hand: about four cells a second, fewer when slowed");
        Check(string.Join(" ", Way((0, 0), (6, 2), 0, 4)) == "(1, 1) (2, 2) (3, 2) (4, 2)", "player hand: the straight way to its goal, as far as it gets");
        Check(string.Join(" ", Way((0, 0), (3, 0), 1, 4)) == "(1, 0) (2, 0)" && Way((0, 0), (1, 1), 1, 4).Count == 0 && Way((0, 0), (0, 0), 0, 4).Count == 0,
            "player hand: the way to its enemy ends where the skill reaches it, and one that strikes already goes nowhere");
        Check(Way((421, 130), (429, 131), 0, 5).Contains((425, 131)) && !Way((421, 130), (429, 131), 0, 3).Contains((425, 131)),
            "player hand: a cell on the way counts once it is near enough");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var check = Body("GroupAiPolicy.cs", "private static GroupAiRules.AreaPhase CheckArea(");
        Check(check.IndexOf("allies.AddRange(entering);", StringComparison.Ordinal) is var added and >= 0 && check.IndexOf("AreaPhaseOf(allies.Count", StringComparison.Ordinal) > added,
            "player hand: a steered member about to walk into the area counts as inside, the skill waits as for the others");
        var enters = Body("GroupAiPolicy.cs", "private static List<GroupAiSituation.Figure> EntersSoon(");
        Check(enters.Contains("GroupAiPlayerHand.Steers(ally.Unit)", StringComparison.Ordinal) && enters.Contains("GroupAiPlayerHand.CellsSoon(", StringComparison.Ordinal),
            "player hand: only the members the player steers are looked ahead for");
    }

    static void EveryWayAsks()
    {
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var gather = Body("GroupAiRoleMoves.cs", "TryGather");
        Check(Before(gather, "foes.FirstOrDefault(attacker => Serves(", "foes.FirstOrDefault(attacker => HasWay("),
            "tank: it goes to the first attacker it can do something about, else to the first it has a way to");
        Check(Body("GroupAiRoleMoves.cs", "private static (int X, int Y)? CellFor(").Contains("FreeFrom(") && Body("GroupAiRoleStepIn.cs", "private static Func<int, int, bool> FreeFrom(").Contains("IsSameRegion(from, ") && File.ReadAllText(Path.Combine(core, "GroupAiRoleMoves.cs")).Contains("=> GroupAiOrderReach.CanStepTo(s.Owner, foe."),
            "tank: it is sent to no cell behind a wall");
        Check(Before(Body("GroupAiRoleMoves.cs", "private static UnitEntity FoeOf("), "if (!crowded || GroupAiMoveWatch.Holds(self)) return unit;", "if (free < 0) return own;")
                && Before(Body("GroupAiRoleMoves.cs", "private static UnitEntity FoeOf("), "if (free < 0) return own;", "return foes[free];"),
            "damage: beyond the grid too a free foe comes before its own crowded one, after the walk that runs");
        Check(Before(Body("GroupAiRoleMoves.cs", "private static bool Reaches("), "GroupAiCrowd.HasFreeCell(", "GroupAiOrderReach.CanGetTo(")
                && Body("GroupAiCrowd.cs", "internal static bool HasFreeCell(").Contains("!taken.Contains((x, y)) && inMap.IsSameRegion(", StringComparison.Ordinal),
            "damage: a foe with somebody on every cell around it is not one it gets to, whatever the last answer on the way was");
        Check(Before(Body("GroupAiRoleMoves.cs", "private static UnitEntity FoeOf("), "crowded = !Reaches(self, unit, range);", "if (crowded && !GroupAiCrowd.Crowded("), "damage: it lets its foe go only when it is shut off, not when it is crowded");
        Check(Before(Body("GroupAiRoleMoves.cs", "internal static void Turn("), "!GroupAiCrowd.Crowded(", "roamFoe[member] ="), "damage: it turns only to a foe that is not shut off");
        Check(Before(Body("GroupAiRoleMoves.cs", "internal static void Turn("), "if (outings.ContainsKey(member) || (crowded && (InGrid(to.Unit) || Reaches(s.Owner, from.Unit, strikes)))) return;", "roamFoe[member] ="),
            "damage: gone beyond the grid it does not turn to a crowded foe in the grid, nor from a free one to a crowded one");
        Check(Body("GroupAiCounterTank.cs", "GuardDue").Contains("GroupAiRoleMoves.WalksTo(") && Body("GroupAiRoleMoves.cs", "internal static bool WalksTo(").Contains("GroupAiOrderReach.CanWalk("),
            "tank: its other skills wait for a help only when it can walk there");
        Check(Before(Body("GroupAiPolicyPlayerRoles.cs", "internal static Choice RoleFirst("), "DelversTankOrderRank.Rescue) is { } rescue", "GroupAiRoleMoves.TryGather(")
                && Before(Body("GroupAiPolicyPlayerRoles.cs", "internal static Choice RoleFirst("), "GroupAiRoleMoves.TryGather(", "choice ??= GroupAiCounterTank.Strike("),
            "tank: a mod's help, then the walk to the attacker, then the basic attack that taunts it");
        Check(GroupAiGuardRules.LeavesToAttack(true, false, true) && !GroupAiGuardRules.LeavesToAttack(true, true, true)
                && !GroupAiGuardRules.LeavesToAttack(true, false, false) && !GroupAiGuardRules.LeavesToAttack(false, false, true)
                && Before(Body("GroupAiPolicyPlayerRoles.cs", "internal static Choice RoleFirst("), "GroupAiGuardRules.LeavesToAttack(", "GroupAiRoleMoves.TryGather("),
            "tank: a mod's attack that takes several enemies off others comes before the walk to one and the strike at it, never before a ready taunt");
        Check(Body("GroupAiCounterTank.cs", "internal static GroupAiPolicy.Choice Guard(").Contains(".ThenBy(attacker => Manhattan("), "tank: the attackers come nearest first");
        Check(Before(gather, "!GroupAiOrderReach.CanWalk(", "GroupAiZones.OrderMove("), "tank: one that cannot walk is given no walk, so it keeps choosing its skills");
        bool Before(string body, string first, string second)
        {
            var at = body.IndexOf(first, StringComparison.Ordinal);
            var then = body.IndexOf(second, StringComparison.Ordinal);
            return at >= 0 && then > at;
        }
        Check(Before(Body("GroupAiPatches.cs", "private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)"),
                "GroupAiPlayerHand.TakesSkill(", "GroupAiSettings.Enabled"), "player hand: the skill choice asks it before the group AI and before the roles");
        Check(Before(Body("GroupAiPatches.cs", "private static void Choose(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)"),
                "GroupAiPlayerHand.TakesTarget(", "GroupAiSettings.Enabled"), "player hand: the target choice asks it first");
        Check(Before(Body("GroupAiPlayerHand.cs", "internal static bool TakesTarget("), "!GroupAiRoles.OnItself(skill.Key)", "GroupAiChase.OrderedBuilding("),
            "player hand: a skill the member casts on itself goes neither at the ordered enemy nor at the ordered building");
        Check(Before(Body("GroupAiZones.cs", "private static bool OrderMove("), "GroupAiPlayerHand.MayWalk(", "EnqueueEvent("), "player hand: every walk Core orders asks it");
        Check(Before(Body("GroupAiZoneDodge.cs", "internal static bool TryDodge("), "GroupAiPlayerHand.Steers(", "book.ZoneAt("), "player hand: the dodge asks it");
        Check(Before(Body("GroupAiSummonCast.cs", "private static bool Enqueue("), "GroupAiPlayerHand.Steers(", "Send(") && Before(Body("GroupAiSummonCast.cs", "internal static bool CastOn("), "GroupAiPlayerHand.Steers(", "Send("), "player hand: the summon cast asks it");
        Check(Before(Body("GroupAiChase.cs", "internal static bool Holds("), "GroupAiPlayerHand.Steers(", "GroupAiChaseRules.Hold("), "player hand: the hold at the walk to a target asks it");
    }
}
