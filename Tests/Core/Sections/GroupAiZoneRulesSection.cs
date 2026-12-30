using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiZoneRulesSection
{
    const string Players = "players";
    const string Bandits = "bandits";
    static readonly IntPtr ExecA = new(101);
    static readonly IntPtr ExecB = new(102);
    static readonly IntPtr ExecC = new(103);

    internal static void Run()
    {
        Marking();
        Joining();
        HoldEnd();
        Lookup();
        Counting();
        Ending();
        Queries();
        Cells();
        Overlaps();
        Lock();
        OwnAreas();
        TakenCells();
        BesideThePlace();
        AreaStarts();
        SkillsRunThrough();
        Leaps();
        AroundItself();
        ProtectsFromOutside();
        AttackWay();
        BanditAreas();
        Announced();
    }

    static void OwnAreas()
    {
        var book = new GroupAiZoneRules.Book();
        Check(book.OnWay(Players, "healer", (3, 1), (1, 0), 1f) == null, "own area: without one every walk is free");
        var whirl = book.Mark(Players, "blade", "SKILL_WhirlwindSlash", "F0", Square(0, 0, 1), 5f);
        Check(book.OnWay(Players, "healer", (2, 1), (1, 0), 4.9f) == whirl && book.OnWay(Players, "healer", (2, 1), (1, 0), 5f) == null,
            "own area: a walk into it waits while it runs and goes once it is over");
        Check(book.OnWay(Players, "healer", (-3, 0), (3, 0), 1f) == whirl && book.OnWay(Players, "healer", (-3, 2), (3, 2), 1f) == null,
            "own area: a walk straight through it waits, one along its edge does not");
        Check(book.OnWay(Players, "healer", (1, 1), (4, 1), 1f) == null && book.OnWay(Players, "healer", (1, 1), (0, 1), 1f) == whirl,
            "own area: who stands in it may leave it, but not go to another cell of it");
        Check(book.OnWay(Players, "blade", (2, 0), (1, 0), 1f) == null && book.OnWay(Bandits, "guard", (2, 0), (1, 0), 1f) == null,
            "own area: it holds back neither its caster nor the other side");
        Check(book.OwnZone(Players, "healer", 1, 1, 1f) == whirl && book.OwnZone(Players, "healer", 2, 1, 1f) == null && book.OwnZone(Players, "blade", 1, 1, 1f) == null,
            "own area: its cells are known to the others of the side");
        var enemy = new GroupAiZoneRules.Book();
        enemy.MarkArea(Players, ExecA, "boss", Area("SKILL_PhantomChain"), Square(0, 0, 1), 1f, null, null, "e");
        Check(enemy.OnWay(Players, "healer", (2, 0), (1, 0), 1f) == null, "own area: an enemy's area is not one");
        Check(GroupAiZoneRules.WaitsForZone("roam") && GroupAiZoneRules.WaitsForZone("gather") && GroupAiZoneRules.WaitsForZone("gather-back") && GroupAiZoneRules.WaitsForZone("stance-emergency")
                && !GroupAiZoneRules.WaitsForZone(GroupAiZoneRules.DodgeWalk) && !GroupAiZoneRules.WaitsForZone(GroupAiPlayerHandRules.FormationWalk)
                && !GroupAiZoneRules.WaitsForZone(GroupAiPlayerHandRules.FormationAside),
            "own area: every walk waits but the way out; the formation, which also carries out the player's order, asks for itself");

        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        bool Before(string body, string first, string second)
            => body.IndexOf(first, StringComparison.Ordinal) is var at and >= 0 && body.IndexOf(second, StringComparison.Ordinal) > at;
        Check(Before(Body("GroupAiZones.cs", "private static bool OrderMove("), "if (!intoZone && GroupAiZoneRules.WaitsForZone(reason) && MustWait(unit, to)) return false;", "EnqueueEvent("),
            "own area: every walk Core orders asks for it");
        Check(Before(Body("GroupAiFormation.cs", "private static void SendToPlaces("), "if (!CarriesOrder && GroupAiZones.MustWait(", "orderedFrom[guid] = from;"),
            "own area: the formation waits before it counts a try, and not with an order of the player for the group");
        Check(Before(Body("GroupAiRoleGrid.cs", "private static bool StepsToShoot("), "GroupAiZones.MustWait(", "GroupAiZones.OrderMove("),
            "own area: a ranged damage dealer waits for its cell instead of going home");
        Check(Before(Body("GroupAiZones.cs", "private static bool OrderMove("), "if (GroupAiAreaWait.Holds(unit, to, reason)) return false;", "EnqueueEvent(")
                && Before(Body("GroupAiFormation.cs", "private static void SendToPlaces("), "if (GroupAiAreaWait.Holds(", "orderedFrom[guid] = from;")
                && Before(Body("GroupAiRoleGrid.cs", "private static bool StepsToShoot("), "GroupAiAreaWait.Holds(", "GroupAiZones.OrderMove(")
                && Before(Body("GroupAiRoleMoves.cs", "internal static void Look("), "GroupAiAreaWait.Holds(", "var sent = goes && GroupAiZones.OrderMove(")
                && Before(Body("GroupAiRangedReach.cs", "internal static bool TryMove("), "GroupAiAreaWait.Holds(", "GroupAiZones.OrderMove("),
            "area wait: every walk Core orders asks for it, and the formation before it counts a try");
        Check(Body("GroupAiRoleMoves.cs", "internal static void Look(").Contains("CanWalk(unit) || GroupAiZones.MustWait(", StringComparison.Ordinal),
            "own area: the way back of a tank waits and is not lost");
        Check(Body("GroupAiSeedStay.cs", "private static bool WalkWaits(").Contains("GroupAiZones.MustWait(", StringComparison.Ordinal),
            "own area: the walk to the seed or the healer waits and is not lost");
        var turn = Body("GroupAiZoneDodge.cs", "internal static void TurnAway(");
        Check(Before(turn, "GroupAiPlayerHand.Steers(unit)", "OrderMove(") && Before(turn, "GroupAiFormation.CarriesOrder", "OrderMove(") && Before(turn, "OrderMove(", "GroupAiMoveWatch.HeldUp("),
            "own area: a walk under way into a new one is turned away, never one of the player's");
        var check = Body("GroupAiPolicy.cs", "private static GroupAiRules.AreaPhase CheckArea(");
        Check(check.Split("GroupAiZones.Mark(").Length == 3 && check.Split("GroupAiZones.TurnAway(").Length == 3, "own area: walks under way are looked at with each announcement and each cast");
    }

    // A walk to a taken cell ends on a free one near it, and one around an obstacle leaves the straight line.
    static void TakenCells()
    {
        var whirlCells = Square(446, 144, 1);
        var taken = new HashSet<(int, int)> { (447, 146), (446, 146), (446, 144) };
        bool Free(int x, int y) => !taken.Contains((x, y));
        var ends = GroupAiWayRules.Ends((448, 146), (447, 146), Free);
        Check(ends.Count == 6 && ends.Contains((447, 145)) && !ends.Contains((448, 146)) && ends.TrueForAll(c => Math.Max(Math.Abs(c.X - 447), Math.Abs(c.Y - 146)) == 1),
            "taken cell: the walk may end on every free cell beside it, not on the one it starts from");
        Check(GroupAiWayRules.Ends((448, 146), (447, 145), Free) is { Count: 1 } single && single[0] == (447, 145), "taken cell: a free one is the end itself");
        var ring = GroupAiWayRules.Ends((9, 9), (0, 0), (x, y) => Math.Max(Math.Abs(x), Math.Abs(y)) >= 2);
        Check(ring.Count == 16 && GroupAiWayRules.Ends((9, 9), (0, 0), (_, _) => false).Count == 0, "taken cell: the nearest ring with a free cell counts, none without one");

        var book = new GroupAiZoneRules.Book();
        Check(!book.AnyOwn(Players, 1f) && book.OnPath(Players, "healer", (0, 0), new[] { (1, 0) }, 1f) == null, "taken cell: without an area every path is free");
        var whirl = book.Mark(Players, "blade", "SKILL_WhirlwindSlash", "F0", whirlCells, 5f);
        Check(book.OnWay(Players, "healer", (448, 146), (447, 146), 1f) == null && ends.Exists(end => book.OnWay(Players, "healer", (448, 146), end, 1f) == whirl),
            "taken cell: the ordered cell lies outside the area, the one the walk may end on inside");
        Check(book.OnPath(Players, "healer", (448, 146), new[] { (447, 145) }, 1f) == whirl && book.OnPath(Players, "healer", (448, 142), new[] { (447, 143), (447, 142) }, 1f) == whirl
                && book.OnPath(Players, "healer", (448, 146), new[] { (448, 145), (448, 144) }, 1f) == null && book.OnPath(Players, "healer", (448, 146), new[] { (447, 145) }, 5f) == null,
            "path: one that ends in the area or leads through it waits while it runs");
        Check(book.OnPath(Players, "healer", (447, 145), new[] { (447, 145), (448, 146) }, 1f) == null && book.OnPath(Players, "blade", (448, 146), new[] { (447, 145) }, 1f) == null
                && book.OnPath(Bandits, "guard", (448, 146), new[] { (447, 145) }, 1f) == null,
            "path: the way out is free, and so are the caster and the other side");
        // The step under way is off the path already: from 448,146 onto 447,145, with only cells outside the area left on the path.
        var left = new[] { (448, 147), (448, 148) };
        Check(book.OnPath(Players, "healer", (448, 146), left, 1f) == null
                && book.OnPath(Players, "healer", (448, 146), GroupAiWayRules.Ahead((448, 146), (447, 145), left), 1f) == whirl
                && GroupAiWayRules.Ahead((448, 146), null, left).SequenceEqual(left) && GroupAiWayRules.Ahead((447, 145), (447, 145), left).SequenceEqual(left)
                && GroupAiWayRules.Ahead((448, 149), (447, 145), left).SequenceEqual(left),
            "path: the cell a unit steps on now counts too, a cell it stands on or one farther off does not");
        Check(book.AnyOwn(Players, 1f) && !book.AnyOwn(Players, 5f) && !book.AnyOwn(Bandits, 1f) && book.OwnOf(Players, "blade", "SKILL_WhirlwindSlash", 1f) == whirl
                && book.OwnOf(Players, "blade", "SKILL_Slay", 1f) == null && book.OwnOf(Players, "blade", "SKILL_WhirlwindSlash", 5f) == null,
            "path: a running area is found by its caster and skill");
        Check(GroupAiZoneRules.MayCross("gather", true, false) && !GroupAiZoneRules.MayCross("gather", false, true) && GroupAiZoneRules.MayCross(GroupAiZoneRules.DodgeWalk, false, false)
                && GroupAiZoneRules.MayCross(GroupAiPlayerHandRules.FormationWalk, false, true) && !GroupAiZoneRules.MayCross(GroupAiPlayerHandRules.FormationWalk, false, false),
            "path: the way out, a tank's walk on purpose and the player's order for the group go on");

        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        Check(Body("GroupAiZones.cs", "private static GroupAiZoneRules.Zone ZoneOnWay(").Contains("TurnedZone(side, guid, to) ?? AsideZone(unit, side, guid, at, to)", StringComparison.Ordinal)
                && Body("GroupAiFormation.cs", "private static bool StepAside(").Contains("GroupAiZones.WayCrosses(unit, cell)", StringComparison.Ordinal),
            "taken cell: every walk that asks for the own areas asks for its real end");
        var turn = Body("GroupAiZoneDodge.cs", "internal static void TurnAway(");
        Check(turn.Contains("crossed == null && (underWay || !MustWait(unit, goal.To))", StringComparison.Ordinal) && turn.Contains("NoteTurned(guid, goal.To, crossed);", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiBanditPatches.cs")).Contains("GroupAiZones.WatchWays(", StringComparison.Ordinal),
            "path: a walk under way is looked at by the path the game has found, and is not sent there again while the area runs");
    }

    // A member whose place another one holds stays beside it.
    static void BesideThePlace()
    {
        bool Arrived(int self, (int, int)[] at, params (int, int)?[] goals) => GroupAiFormationRules.ArrivedBeside(self, at, goals);
        Check(Arrived(0, new[] { (447, 145), (447, 146) }, (447, 146), null) && Arrived(0, new[] { (448, 147), (447, 146) }, (447, 146), (447, 146)),
            "beside: next to a place another member stays on, the member has arrived");
        Check(!Arrived(0, new[] { (447, 144), (447, 146) }, (447, 146), null), "beside: from further away it still walks there");
        Check(!Arrived(0, new[] { (447, 145), (450, 150) }, (447, 146), null), "beside: a free place is walked to");
        Check(!Arrived(0, new[] { (447, 145), (447, 146) }, (447, 146), (444, 146)) && !Arrived(0, new[] { (0, 0), (1, 0) }, (1, 0), (0, 0)),
            "beside: a member about to leave holds no place, and two on each other's places both go");
        Check(Arrived(0, new[] { (0, 0), (1, 0), (2, 0) }, (1, 0), (2, 0), null) && !Arrived(0, new[] { (0, 0), (1, 0), (2, 0) }, (1, 0), (2, 0), (3, 0)),
            "beside: one that itself waits beside a held place stays too");
        Check(GroupAiFormationRules.BesideLine("u", (1, 2), (3, 4), "v") == "CORE_AI_FORMATION_BESIDE unit=u at=1,2 place=3,4 by=v", "beside: the line names who holds the place");
        var send = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")), "private static void SendToPlaces(") ?? "";
        Check(send.IndexOf("if (!CarriesOrder && StaysBeside(", StringComparison.Ordinal) is var asks and >= 0 && send.IndexOf("GroupAiFormationRules.NeedsOrder(", StringComparison.Ordinal) < asks
                && send.IndexOf("StepAside(", StringComparison.Ordinal) > asks && send.IndexOf("OrderMove(", StringComparison.Ordinal) > asks,
            "beside: asked before each order, and not with an order of the player for the group");
    }

    static void Leaps()
    {
        (int X, int Y)? Land(string skill, (int X, int Y) from, (int X, int Y) to, bool blocked = false) => GroupAiLeapRules.Landing(skill, from, to, _ => blocked);
        Check(GroupAiLeapRules.CellBefore((0, 0), (3, 0)) == (2, 0) && GroupAiLeapRules.CellBefore((0, 0), (-3, 3)) == (-2, 2) && GroupAiLeapRules.CellBefore((0, 0), (1, 1)) == (0, 0)
                && GroupAiLeapRules.CellBefore((0, 0), (3, 1)) == (2, 1) && GroupAiLeapRules.CellBefore((0, 0), (1, 3)) == (1, 2) && GroupAiLeapRules.CellBefore((5, 5), (5, 5)) == (5, 5),
            "leap: the last cell before the enemy on the game's line");
        Check(Land("SKILL_StunCharge", (437, 131), (433, 131)) == (434, 131) && Land("SKILL_ChargeAttack", (0, 0), (0, 4)) == (0, 3) && Land("SKILL_StunCharge", (0, 0), (3, 0), blocked: true) == (3, 0),
            "leap: a charge ends before the enemy, on its cell when that one is blocked");
        Check(Land("SKILL_QuickDash", (0, 0), (3, 0)) == (3, 0) && Land("SKILL_EmergencyEscape", (0, 0), (2, 2)) == (2, 2) && Land("SKILL_ChargingWhirlwind", (0, 0), (0, 5)) == (0, 5),
            "leap: a dash ends on its cell");
        Check(Land("SKILL_Slay", (0, 0), (1, 0)) == null && Land("SKILL_WaterDive", (0, 0), (3, 0)) == null && Land("SKILL_QuickRetreat", (0, 0), (2, 0)) == null && Land(null, (0, 0), (1, 0)) == null,
            "leap: the others leave their user where it stands");

        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var damage = Body("GroupAiPolicy.cs", "private static Choice Damage(");
        Check(damage.IndexOf("if (LandsInOwnZone(s, slot.Key, target))", StringComparison.Ordinal) is var asked and >= 0 && damage.IndexOf("switch (CheckArea(", StringComparison.Ordinal) > asked
                && damage.Contains("PassedText(slot.Key, \"zone\")", StringComparison.Ordinal),
            "leap: one that lands in another member's area is left out for the next free skill");
        Check(Body("GroupAiPolicy.cs", "private static Choice Redeem(").Contains("LandsInOwnZone(s, skill, target) ? \"zone\"", StringComparison.Ordinal)
                && Body("GroupAiPolicy.cs", "internal static IEntity Target(").Contains("AddBefore(s, target, skill?.Key)", StringComparison.Ordinal)
                && Body("GroupAiPolicy.cs", "internal static IEntity AddBefore(").Contains("LandsInOwnZone(s, skill, add", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiPatches.cs")).Contains("if (target != null && GroupAiPolicy.LandsInOwnZone(s, skill?.Key, __result)", StringComparison.Ordinal),
            "leap: an announced one is dropped then, and no later change of the target leads into the area");
        var lands = Body("GroupAiPolicy.cs", "internal static bool LandsInOwnZone(");
        Check(Body("SkillStarts.cs", "public static bool LandsInOwnArea(").Contains("GroupAiZoneRules.WaitsToAttack(", StringComparison.Ordinal),
            "leap: a mod's skill asks the same, for a member the group AI leads");
        Check(lands.Contains("GroupAiChase.Ordered(s.Owner, target)", StringComparison.Ordinal) && lands.Contains("GroupAiZones.InOwnZone(s.Guid,", StringComparison.Ordinal),
            "leap: the way to the enemy the player ordered stays free");
    }

    static void SkillsRunThrough()
    {
        Check(GroupAiZoneRules.RunsThrough(false, 1) && GroupAiZoneRules.RunsThrough(false, 2) && !GroupAiZoneRules.RunsThrough(false, 3) && !GroupAiZoneRules.RunsThrough(false, 0)
                && !GroupAiZoneRules.RunsThrough(true, 1) && !GroupAiZoneRules.RunsThrough(true, 2),
            "own area: a skill in preparation or effect runs through before the step out, a basic attack and the recovery do not");
        Check(GroupAiZoneRules.WalkEndsSkill(true, 1) && !GroupAiZoneRules.WalkEndsSkill(true, 2) && GroupAiZoneRules.WalkEndsSkill(false, 1) && GroupAiZoneRules.WalkEndsSkill(false, 2),
            "own area: a walk ends a member's skill only in preparation, a bandit's at any time");
        var book = new GroupAiZoneRules.Book();
        book.Mark(Players, "caster", "SKILL_WhirlwindSlash", "x", new[] { (0, 0) }, 9f);
        Check(book.ZoneAt(Players, "me", 0, 0, 1f) != null && book.ZoneAt(Players, "me", 0, 0, 1f, enemyOnly: true) == null, "own area: the question for enemy areas alone passes it by");
        var source = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiZoneDodge.cs"));
        var dodge = PatchPlanSection.MethodBody(source, "internal static bool TryDodge(") ?? "";
        var turn = PatchPlanSection.MethodBody(source, "internal static void TurnAway(") ?? "";
        var asks = dodge.IndexOf("zone is { Area: null } && SkillUnderWay.RunsThrough(unit, out _)", StringComparison.Ordinal);
        var enemy = dodge.IndexOf("enemyOnly: true", StringComparison.Ordinal);
        Check(asks >= 0 && enemy > asks && dodge.IndexOf("OrderMove(", StringComparison.Ordinal) > enemy, "own area: the step out waits for the running skill, one out of an enemy area does not");
        Check(turn.IndexOf("GroupAiZoneRules.WalkEndsSkill(side == Players, phase)", StringComparison.Ordinal) is var at and >= 0 && turn.IndexOf("OrderMove(", StringComparison.Ordinal) > at,
            "own area: turning a walk away does not end a skill either");
    }

    static void AreaStarts()
    {
        Check(GroupAiZoneRules.AsksAtStart(true, true, true, false) && GroupAiZoneRules.AsksAtStart(true, false, false, false) && !GroupAiZoneRules.AsksAtStart(true, true, true, true)
                && !GroupAiZoneRules.AsksAtStart(true, true, false, false) && !GroupAiZoneRules.AsksAtStart(false, false, true, false),
            "area start: an automatic choice is looked at again, never the player's click, nor the party's without the group AI, nor that of a held or taunted bandit");
        Check(GroupAiZoneRules.AnnouncesFor(true, true, false) == Players && GroupAiZoneRules.AnnouncesFor(true, false, false) == null
                && GroupAiZoneRules.AnnouncesFor(false, false, true) == Bandits && GroupAiZoneRules.AnnouncesFor(false, true, false) == null,
            "area start: a begun one is announced to its own side, to the party only with the group AI");
        Check(GroupAiZoneRules.AreaStartLine("u", "SKILL_DestructiveSplit", (432, 163), (431, 162), 1, "blocked", Players, 9)
                == "CORE_AI_AREA_START unit=u skill=DestructiveSplit from=432,163 target=431,162 allies=1 result=blocked side=players tick=9",
            "area start: the line names the cell the unit stands on");
        Check(!GroupAiGuardRules.MayEnterArea("tank", "tank", true, true) && !GroupAiGuardRules.MayEnterArea("tank", null, true, true) && GroupAiGuardRules.MayEnterArea("tank", "bow", true, true)
                && !GroupAiGuardRules.MayEnterArea("tank", "bow", false, true) && !GroupAiGuardRules.MayEnterArea("tank", "bow", true, false),
            "own area: a tank enters one only to protect another, attacked itself it waits");

        var core = FindCoreSourceDirectory();
        string Text(string file) => File.ReadAllText(Path.Combine(core, file));
        string Body(string file, string method) => PatchPlanSection.MethodBody(Text(file), method) ?? "";
        bool Before(string body, string first, string second)
            => body.IndexOf(first, StringComparison.Ordinal) is var at and >= 0 && body.IndexOf(second, StringComparison.Ordinal) > at;
        Check(Body("GroupAiRoleMoves.cs", "internal static bool TryGather(").Contains("intoZone: GroupAiGuardRules.MayEnterArea(s.Guid, attacked?.Guid ?? victim,", StringComparison.Ordinal)
                && Body("GroupAiRoleStepIn.cs", "private static void StepAlongEdge(").Contains("intoZone: GroupAiGuardRules.MayEnterArea(guid, TargetOf(UnitOf(g.Foe)),", StringComparison.Ordinal),
            "own area: both steps of the tank ask whom it protects");
        var holds = Body("GroupAiAreaStart.cs", "internal static bool HoldsStart(");
        Check(Before(holds, "GroupAiZoneRules.AsksAtStart(side != null, side == GroupAiZones.Players, GroupAiSettings.Enabled, brain.HasInputTask())", "Look(owner, side, skill, context, inMap)")
                && Before(holds, "Inside.Count: > 0", "GroupAiPolicy.RestAtStart(guid, key);") && holds.Contains("GroupAiBandits.RestAtStart(guid, key);", StringComparison.Ordinal)
                && Before(holds, "use._context = context;", "return true;") && Before(holds, "use._inMapData = inMap;", "return true;"),
            "area start: with a comrade in it the skill does not begin and rests");
        var look = Body("GroupAiAreaStart.cs", "private static Area? Look(");
        Check(look.Contains("var from = inMap.GetLogicalPosition(owner.Guid);", StringComparison.Ordinal) && look.Contains("context.TargetGrid is { } grid ? grid.Position", StringComparison.Ordinal)
                && look.Contains("GroupAiZones.AreaCells(data, from, at)", StringComparison.Ordinal) && look.Contains("GetAffectTargets(inMap, owner.Cast<IEntity>(), at)", StringComparison.Ordinal),
            "area start: the area lies as the game will strike it, from the unit's own cell to the kept target cell");
        var announce = Body("GroupAiAreaStart.cs", "internal static void Announce(");
        Check(Before(announce, "brain.HasActiveExecution()", "GroupAiZones.Mark(") && Before(announce, "GroupAiZones.Mark(", "GroupAiPolicy.StepsOut(ally, inMap, guid, skill.Key);")
                && Before(announce, "GroupAiPolicy.StepsOut(ally, inMap, guid, skill.Key);", "GroupAiZones.TurnAway(inMap, side);") && !announce.Contains("Steers(", StringComparison.Ordinal)
                && !announce.Contains("chosen", StringComparison.Ordinal),
            "area start: every begun one is announced, whoever had it cast, and the comrades step out or turn away");
        Check(GroupAiZoneRules.StaysWhy(false, true, true, true, false) == "hold" && GroupAiZoneRules.StaysWhy(false, false, false, true, false) == "no-autoattack"
                && GroupAiZoneRules.StaysWhy(true, false, true, true, false) == "led" && GroupAiZoneRules.StaysWhy(true, false, false, false, false) == "no-zone"
                && GroupAiZoneRules.StaysWhy(true, false, false, true, true) == "sent" && GroupAiZoneRules.StaysWhy(true, false, false, true, false) == null,
            "own area: the log names why a comrade got no order to step out");
        Check(Before(Body("GroupAiPolicy.cs", "internal static void StepsOut("), "GroupAiZones.TryDodge(", "else GroupAiZones.NoteStays(unit, inMap, caster, skill);")
                && Before(Body("GroupAiPolicy.cs", "private static GroupAiRules.AreaPhase CheckArea("), "GroupAiZones.Mark(", "foreach (var ally in allies) StepsOut(ally.Unit, s.InMap, s.Guid, slot.Key);"),
            "own area: nobody stays in an announced or begun one without a line");
        Check(Before(Body("GroupAiPolicy.cs", "internal static void StepsOut("), "GroupAiGate.OpenFor(unit)", "GroupAiZones.TryDodge(")
                && !Body("GroupAiPolicy.cs", "private static GroupAiRules.AreaPhase CheckArea(").Contains("TryDodge(", StringComparison.Ordinal),
            "own area: a member that waits for orders stays, at the announcement too");
        Check(Before(Body("GroupAiRoleMoves.cs", "internal static void Look("), "|| GroupAiGate.WaitsForOrder(unit))", "ReturnToEdge(")
                && Before(Body("GroupAiRoleMoves.cs", "internal static void Look("), "|| GroupAiGate.WaitsForOrder(unit))", "var sent = goes && GroupAiZones.OrderMove(")
                && Text("GroupAiFormation.cs").Contains("=> GroupAiGate.OpenFor(unit) && GroupAiRoleMoves.Roams(", StringComparison.Ordinal),
            "roles: neither a tank nor a damage dealer that waits for orders is sent anywhere");
        Check(Before(Body("GroupAiPolicy.cs", "private static GroupAiRules.AreaPhase CheckArea("), "== GroupAiRules.AreaPhase.Cast) GroupAiAreaStart.Chosen(s.Guid, slot.Key);", "return phase;")
                && Before(Body("BanditAnnounce.cs", "private static GroupAiRules.AreaPhase CheckArea("), "== GroupAiRules.AreaPhase.Cast) GroupAiAreaStart.Chosen(s.Guid, slot.Key);", "return phase;")
                && Body("GroupAiPolicy.cs", "internal static void Forget(").Contains("GroupAiAreaStart.Forget(guid);", StringComparison.Ordinal)
                && Body("GroupAiPolicy.cs", " static Choice Record(").Contains("GroupAiAreaStart.Keep(s.Guid, choice.Skill);", StringComparison.Ordinal),
            "area start: only what the group AI chose and found free is asked again, not a skill from the player's places");
        Check(Before(Body("GroupAiBandits.cs", "private static Choice Damage("), "PassesAtTarget(s, slot)", "switch (CheckArea("), "area start: a bandit takes the next free skill meanwhile");
        Check(Body("GroupAiChase.cs", "internal static (int X, int Y)? IdleTarget(").Contains("!GroupAiZones.WayCrosses(owner,", StringComparison.Ordinal), "own area: a member without a fight does not walk through one back to the group");
    }

    static void ProtectsFromOutside()
    {
        (int X, int Y)? StepIn(Func<int, int, bool> free) => GroupAiRoleRules.StepInCell((3, 0), (0, 0), (-1, -1), (0, 0), free);
        bool Free(int x, int y) => (x, y) != (-1, -1);
        (int X, int Y)? Pick(Func<int, int, bool> inArea) => GroupAiGuardRules.OutsideFirst(StepIn, Free, inArea, (0, 0), 0);
        var plain = Pick((_, _) => false);
        var outside = Pick((x, y) => x <= 0);
        Check(plain is { X: <= 0 } && outside is { X: 1 }, "own area: a tank steps in to a cell outside of it");
        Check(Pick((x, y) => Math.Abs(x) <= 1 && Math.Abs(y) <= 1) == plain, "own area: with no cell outside to protect from, protecting comes first");
        (int X, int Y)? Taunt(Func<int, int, bool> free) => GroupAiRoleRules.GatherCell((8, 0), (0, 0), 5, (4, 0), free);
        Check(GroupAiGuardRules.OutsideFirst(Taunt, (_, _) => true, (x, y) => (x, y) == (5, 0), (0, 0), 5) is { } taunts && taunts != (5, 0) && GroupAiGuardRules.Serves(taunts, (0, 0), 5),
            "own area: a tank with its taunt ready takes another cell the taunt reaches from");
    }

    static void AttackWay()
    {
        var book = new GroupAiZoneRules.Book();
        var whirl = book.Mark(Players, "blade", "SKILL_WhirlwindSlash", "F0", Square(0, 0, 1), 5f);
        Check(book.OnAttackWay(Players, "tank", (4, 0), (1, 0), 1, 1f) == null && book.OnAttackWay(Players, "tank", (4, 0), (0, 0), 1, 1f) == whirl,
            "own area on the way to an enemy: only the cells up to the skill's reach count");
        Check(book.OnAttackWay(Players, "bow", (4, 0), (0, 0), 6, 1f) == null && book.OnAttackWay(Players, "tank", (-4, 0), (4, 0), 1, 1f) == whirl
                && book.OnAttackWay(Players, "tank", (4, 0), (0, 0), 1, 5f) == null,
            "own area on the way to an enemy: who reaches it shoots on, a way straight through waits until it is over");
        Check(book.OnAttackWay(Players, "tank", (1, 1), (4, 1), 1, 1f) == null && book.OnAttackWay(Players, "blade", (4, 0), (0, 0), 1, 1f) == null,
            "own area on the way to an enemy: neither its caster nor who stands in it is held");
        Check(GroupAiZoneRules.WaitsToAttack(true, true, false, false, false) && !GroupAiZoneRules.WaitsToAttack(true, true, false, true, false)
                && !GroupAiZoneRules.WaitsToAttack(true, true, false, false, true) && !GroupAiZoneRules.WaitsToAttack(false, true, false, false, false)
                && !GroupAiZoneRules.WaitsToAttack(true, false, false, false, false) && !GroupAiZoneRules.WaitsToAttack(true, true, true, false, false),
            "own area on the way to an enemy: the way the player gave stays free");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var patches = File.ReadAllText(Path.Combine(core, "GroupAiPatches.cs"));
        Check(Body("GroupAiZoneLock.cs", "private static bool WaitsForOwn(").Contains("GroupAiPlayerHand.Steers(owner), GroupAiChase.Ordered(owner, target)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiZoneLock.cs")).Contains("|| GroupAiZoneLock.HoldsBeforeOwn(", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "CoreUnitPatches.cs")).Contains("GroupAiZoneLock.StandsBeforeOwn(", StringComparison.Ordinal)
                && patches.IndexOf("GroupAiZoneLock.RetargetFromOwn(", StringComparison.Ordinal) is > 0 and var last
                && last > patches.IndexOf("GroupAiRoleMoves.AtItsFoe(", StringComparison.Ordinal),
            "own area on the way to an enemy: asked at the choice of the target and at both of the game's walks");
    }

    static void BanditAreas()
    {
        Check(GroupAiZoneRules.BanditMinds(true, false, false, false) && !GroupAiZoneRules.BanditMinds(true, false, true, false) && !GroupAiZoneRules.BanditMinds(true, false, false, true)
                && !GroupAiZoneRules.BanditMinds(true, true, false, false) && !GroupAiZoneRules.BanditMinds(false, false, false, false),
            "bandit areas: a held or taunted bandit does not wait for its own side");
        var book = new GroupAiZoneRules.Book();
        var whirl = book.Mark(Bandits, "blade", "SKILL_WhirlwindSlash", "F0", Square(0, 0, 1), 5f);
        Check(book.OnWay(Bandits, "guard", (4, 0), (1, 0), 1f) == whirl && book.OnAttackWay(Bandits, "guard", (4, 0), (0, 0), 1, 1f) == whirl
                && book.OnWay(Players, "tank", (4, 0), (1, 0), 1f) == null && book.OnWay(Bandits, "guard", (4, 0), (1, 0), 5f) == null,
            "bandit areas: a comrade waits before a running one, the party does not");
        Check(GroupAiZoneRules.BanditPassedLine("u", "StunCharge", "zone", 7) == "CORE_AI_BANDIT_PASSED unit=u skill=StunCharge why=zone side=bandits tick=7", "bandit areas: a skill left out names why");

        var core = FindCoreSourceDirectory();
        string Text(string file) => File.ReadAllText(Path.Combine(core, file));
        string Body(string file, string method) => PatchPlanSection.MethodBody(Text(file), method) ?? "";
        bool Before(string body, string first, string second)
            => body.IndexOf(first, StringComparison.Ordinal) is var at and >= 0 && body.IndexOf(second, StringComparison.Ordinal) > at;
        Check(Before(Body("GroupAiBandits.cs", "private static Choice Damage("), "PassesAround(s, slot, waitingOn)", "switch (CheckArea(")
                && Before(Body("GroupAiBandits.cs", "private static Choice Redeem("), "hasTarget = inRange = !DropsAround(s, slot);", "switch (CheckArea("),
            "bandit areas: a skill around the bandit needs a foe in its area, at the choice and at the end of its hold");
        var ownAreas = Text("BanditOwnAreas.cs");
        string Slice(string method) => ownAreas.IndexOf(method, StringComparison.Ordinal) is var from and >= 0 ? ownAreas[from..ownAreas.IndexOf(';', from)] : "";
        var passes = Body("BanditOwnAreas.cs", "private static bool PassesAround(");
        Check(passes.Contains("var why = RestsAfterBlock(s, slot) ? \"allies\"", StringComparison.Ordinal) && Slice("private static bool RestsAfterBlock(").Contains("MindsAreas(s) && areaBlockedAt.TryGetValue(", StringComparison.Ordinal)
                && Slice("private static bool RestsAfterBlock(").Contains("GroupAiRules.BlockedRests(blocked, GameClock.Now)", StringComparison.Ordinal)
                && passes.Contains("slot.Key != waitingOn && !HitsFoeAround(s, slot)", StringComparison.Ordinal),
            "bandit areas: after comrades stayed in the way the skill rests");
        var drops = Slice("private static bool DropsAround(");
        Check(passes.Contains("if (!StrikesAround(slot)) return false;", StringComparison.Ordinal) && !passes.Contains("MindsAreas(", StringComparison.Ordinal)
                && drops.Contains("HitsFoeAround(s, slot)", StringComparison.Ordinal) && !drops.Contains("MindsAreas(", StringComparison.Ordinal),
            "bandit areas: a held or taunted bandit needs a foe in the area of a skill around itself too");
        var check = Body("BanditAnnounce.cs", "private static GroupAiRules.AreaPhase CheckArea(");
        Check(check.Contains("RestAfterBlock(s, slot, now);", StringComparison.Ordinal) && check.Split("GroupAiZones.TurnAway(s.InMap, GroupAiZones.Bandits);").Length == 3,
            "bandit areas: walks under way are looked at with each announcement and each cast");
        var turn = Body("GroupAiZoneDodge.cs", "internal static void TurnAway(");
        Check(Before(turn, "SideOf(unit) != side", "OrderMove(") && Before(turn, "OrderMove(", "GroupAiBandits.WalkTurned("), "bandit areas: only who minds them is turned away, and a walk to the seed is given anew");
        var side = Body("GroupAiZones.cs", "internal static string SideOf(");
        Check(side.Contains("GroupAiBandits.HeedsTaunt(guid)", StringComparison.Ordinal) && side.Contains("GroupAiMoveWatch.IsHeld(unit)", StringComparison.Ordinal)
                && Body("GroupAiZones.cs", "internal static bool AttackMustWait(").Contains("SideOf(unit) is not { } side", StringComparison.Ordinal)
                && Text("GroupAiZoneLock.cs").Contains("GroupAiZones.Any && owner != null && !GroupAiMoveWatch.Holds(owner)", StringComparison.Ordinal),
            "bandit areas: the game's walk to an enemy waits too");
        Check(Body("GroupAiZoneLock.cs", "internal static IEntity RetargetFromOwn(").Contains("owner?.Faction != FactionType.Player", StringComparison.Ordinal),
            "bandit areas: a waiting bandit keeps its target");
        Check(Before(Body("BanditSeedStay.cs", "private static Choice SeedStay("), "GroupAiZones.MustWait(s.Unit, tile)", "stay.Ordered = true;")
                && Before(Body("BanditCampHome.cs", "internal static void OnGameTick("), "GroupAiZones.MustWait(", "ordered.Add(guid);")
                && Text("BanditHealerMoves.cs").Split("&& StepsOn(s, x, y)").Length == 4,
            "bandit areas: a walk that waits is not lost, and the healer looks for a cell with a free way");
        var charges = new[] { ("BanditFighters.cs", 1), ("BanditWeakClasses.cs", 1), ("BanditProtect.cs", 2), ("BanditOffensive.cs", 1), ("BanditCombos.cs", 1) };
        Check(charges.All(c => Text(c.Item1).Split("LandsInOwnArea(s, ").Length == c.Item2 + 1)
                && Body("BanditOwnAreas.cs", "private static bool LandsInOwnArea(").Contains("GroupAiZones.InOwnZone(s.Guid, landing.X, landing.Y, GroupAiZones.Bandits)", StringComparison.Ordinal),
            "bandit areas: each choice of a charge asks where it ends");
        Check(Body("BanditProtect.cs", "private static Choice StunAfterPull(") is var stun && stun.IndexOf("LandsInOwnArea(", StringComparison.Ordinal) < stun.LastIndexOf("stunnedAfterPull[", StringComparison.Ordinal),
            "bandit areas: the stun after the pull stays open while its cell is not");
        Check(Text("GroupAiBanditPatches.cs").Contains("GroupAiBandits.DropAnnouncements();", StringComparison.Ordinal)
                && Body("BanditOwnAreas.cs", "internal static void DropAnnouncements(").Contains("GroupAiRules.ForgetsAnnouncement(gone, fights, false)", StringComparison.Ordinal),
            "bandit areas: an announcement does not outlive its fight");
    }

    static void Announced()
    {
        Check(GroupAiRules.BlockedRests(10f, 10f) && GroupAiRules.BlockedRests(10f, 14.9f) && !GroupAiRules.BlockedRests(10f, 15f) && !GroupAiRules.BlockedRests(10f, 3f),
            "announced: one that was blocked rests five seconds, an earlier time after loading ends that");
        Check(!GroupAiRules.ForgetsAnnouncement(false, true, false) && GroupAiRules.ForgetsAnnouncement(false, false, false) && GroupAiRules.ForgetsAnnouncement(true, false, false)
                && GroupAiRules.ForgetsAnnouncement(false, true, true),
            "announced: it goes with its fight, with its caster and when the player orders it");
        var core = FindCoreSourceDirectory();
        var policy = File.ReadAllText(Path.Combine(core, "GroupAiPolicy.cs"));
        int At(string text) => policy.IndexOf(text, StringComparison.Ordinal);
        Check(At("LeftOut(s, slot, reserve, waitingOn) is { } reason") is > 0 and var rests && rests < At("switch (CheckArea(s, slot, at))")
                && At("RestsAfterBlock(s.Guid, slot.Key)) return \"allies\";") > 0 && At("blockedAt[key] = now;") > 0,
            "announced: while one rests, the next free skill is taken");
        var reset = PatchPlanSection.MethodBody(policy, "internal static void ResetWindow(") ?? "";
        Check(reset.Contains("announced.Clear();", StringComparison.Ordinal) && reset.Contains("blockedAt.Clear();", StringComparison.Ordinal) && reset.Contains("GroupAiZones.Reset();", StringComparison.Ordinal)
                && (PatchPlanSection.MethodBody(policy, "internal static void ResetCampaign(") ?? "").Contains("ResetWindow();", StringComparison.Ordinal),
            "announced: loading a save clears the announcements and the areas");
        Check(File.ReadAllText(Path.Combine(core, "GroupAiBanditPatches.cs")).Contains("GroupAiPolicy.DropAnnouncements();", StringComparison.Ordinal), "announced: every tick asks whether the fight is over");
    }

    static void AroundItself()
    {
        Check(GroupAiRules.StrikesAround(3, true, 5) && GroupAiRules.StrikesAround(3, true, 3), "around itself: the whirlwind and the stomp strike what stands around the caster");
        Check(!GroupAiRules.StrikesAround(3, false, 3) && !GroupAiRules.StrikesAround(3, true, 6) && !GroupAiRules.StrikesAround(3, false, 6),
            "around itself: a taunt, a buff with a damage type and a shield need no enemy there");
        Check(!GroupAiRules.StrikesAround(1, true, 5) && !GroupAiRules.StrikesAround(2, true, 5), "around itself: a skill with a target has its own question");
        Check(GroupAiRules.DropsAround(true, false, 0) && !GroupAiRules.DropsAround(true, true, 0), "around itself: once the allies are out it is cast on an enemy and dropped without one");
        Check(!GroupAiRules.DropsAround(true, false, 1) && !GroupAiRules.DropsAround(false, false, 0), "around itself: the question comes at the end of the hold, and only for damage");
        var policy = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicy.cs"));
        int At(string text) => policy.IndexOf(text, StringComparison.Ordinal);
        Check(At("LeftOut(s, slot, reserve, waitingOn) is { } reason") is > 0 and var first && first < At("switch (CheckArea(s, slot, at))")
                && At("return slot.Key != waitingOn && StrikesAround(slot) && !s.HitsFoeAround(slot) ? \"nobody\" : null;") > 0,
            "around itself: nothing is announced without an enemy in the area");
        Check(At("GroupAiRules.DropsAround(true, s.HitsFoeAround(slot), s.AlliesInArea(slot, at).Count)") is > 0 and var last && last < At("GroupAiRules.RedeemBlocker("),
            "around itself: the announced one is asked again before it is cast");
    }

    static GroupAiAreaRules.Area Area(string source) => GroupAiAreaRules.BySource(source);

    static List<(int X, int Y)> Square(int x, int y, int radius) => GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, radius, x, y);

    static bool Near(float a, float b) => Math.Abs(a - b) < 0.001f;

    static void Marking()
    {
        var book = new GroupAiZoneRules.Book();
        var first = book.Mark(Players, "a", "S1", "F0", Square(0, 0, 1), 5f);
        var again = book.Mark(Players, "a", "S1", "F0", Square(10, 10, 1), 6f);
        var other = book.Mark(Players, "a", "S2", "F0", Square(0, 0, 1), 7f);
        Check(first.Id == 1 && again.Id == 2 && other.Id == 3 && book.Zones.Count == 2 && book.Zones[0] == again && book.Zones[1] == other
                && again.Holds(10, 10) && !again.Holds(0, 0) && again.Side == Players && again.Until == 6f && book.AreaZones == 0,
            "zone book: marking replaces the caster's earlier zone of the same skill, the ids count up, Core's own zones are no enemy areas");
        book.Reset();
        var after = book.Mark(Bandits, "b", "S1", "F0", Square(0, 0, 1), 5f);
        Check(book.Zones.Count == 1 && after.Id == 4 && book.AreaZones == 0,
            "zone book: a reset empties the book, the ids keep counting");
    }

    static void Joining()
    {
        var rain = Area("SKILL_ArrowRain");
        var chain = Area("SKILL_PhantomChain");
        var book = new GroupAiZoneRules.Book();
        var created = book.MarkArea(Players, ExecA, "boss", rain, Square(0, 0, 1), 10f, null, null, "e1");
        var zone = book.Zones[0];
        Check(created && book.AreaZones == 1 && zone.Side == Players && zone.Skill == rain.Source && zone.Flag == "F8" && zone.Caster == "boss"
                && zone.ExecId == "e1" && zone.StartedAt == 10f && zone.LastHit == rain.LastHit && zone.Lane == null && zone.Execs.Count == 1
                && Near(zone.Until, GroupAiAreaRules.HoldUntil(10f, rain.LastHit)) && Near(GroupAiAreaRules.HoldUntil(10f, 3f), 13.3f),
            "zone book: an enemy area is a zone of the party's side held to its last query plus 0.3 s, and counts as one enemy area");
        var joined = book.MarkArea(Players, ExecB, "boss", rain, Square(5, 5, 1), 11f, null, 4.9f, "e2");
        var untilAfterJoin = zone.Until;
        var shorter = book.MarkArea(Players, ExecC, "boss", rain, Square(8, 8, 1), 11.5f, null, 0.5f, "e3");
        Check(!joined && !shorter && book.Zones.Count == 1 && book.AreaZones == 1 && zone.Execs.Count == 3 && zone.Holds(0, 0) && zone.Holds(5, 5) && zone.Holds(8, 8)
                && Near(untilAfterJoin, GroupAiAreaRules.HoldUntil(11f, 4.9f)) && zone.Until == untilAfterJoin && zone.ExecId == "e1" && zone.StartedAt == 10f,
            "zone book: a later execution of the caster's area joins its zone, adds its cells and execution, and the zone's end never moves earlier");
        var otherCaster = book.MarkArea(Players, ExecA, "boss2", rain, Square(0, 0, 1), 11f, null, null, "e4");
        var otherArea = book.MarkArea(Players, ExecA, "boss", chain, Square(0, 0, 1), 11f, (1, 0), null, null);
        Check(otherCaster && otherArea && book.Zones.Count == 3 && book.AreaZones == 3 && book.Zones[2].ExecId == "-" && book.Zones[2].Lane == (1, 0)
                && book.Zones[2].LastHit == chain.LastHit,
            "zone book: another caster or another area gets a zone of its own; without an execution id it is \"-\", the last query comes from the rule");
        var late = book.MarkArea(Players, ExecB, "boss", rain, Square(0, 0, 1), untilAfterJoin, null, null, "e5");
        Check(late && book.Zones.Count == 4 && book.AreaZones == 4,
            "zone book: an execution that starts when the caster's zone has ended opens a new zone");
    }

    static void HoldEnd()
    {
        var chain = Area("SKILL_PhantomChain");
        float startedAt = 0f, last = 0f, expected = 0f, other = 0f;
        var found = false;
        for (var i = 1; i <= 20000 && !found; i++)
        {
            startedAt = i * 0.37f;
            foreach (var area in GroupAiAreaRules.Areas)
            {
                last = area.LastHit;
                float sum = startedAt + last;
                expected = sum + 0.3f;
                float margin = last + 0.3f;
                other = startedAt + margin;
                found = BitConverter.SingleToInt32Bits(expected) != BitConverter.SingleToInt32Bits(other);
                if (found) break;
            }
        }
        var book = new GroupAiZoneRules.Book();
        book.MarkArea(Players, ExecA, "boss", chain, Square(0, 0, 1), startedAt, null, last, "e1");
        Check(found && BitConverter.SingleToInt32Bits(GroupAiAreaRules.HoldUntil(startedAt, last)) == BitConverter.SingleToInt32Bits(expected)
                && BitConverter.SingleToInt32Bits(GroupAiAreaRules.HoldUntil(startedAt, last)) != BitConverter.SingleToInt32Bits(other)
                && BitConverter.SingleToInt32Bits(book.Zones[0].Until) == BitConverter.SingleToInt32Bits(expected)
                && GroupAiAreaRules.HoldMargin == 0.3f,
            "zone end: HoldUntil adds start, last hit and margin in this order, and a zone's until is exactly that sum, also for a pair where the other order differs in the last bit");
    }

    static void Lookup()
    {
        var book = new GroupAiZoneRules.Book();
        var early = book.Mark(Players, "k", "S1", "F1", Square(0, 0, 1), 5f);
        var late = book.Mark(Players, "m", "S2", "F2", Square(0, 0, 2), 9f);
        Check(book.ZoneAt(Players, "me", 0, 0, 1f) == early && book.ZoneAt(Players, "me", 2, 2, 1f) == late,
            "zone book: ZoneAt returns the first zone marked that holds the cell, not the later one or the one that ends later");
        Check(book.ZoneAt(Players, "k", 0, 0, 1f) == late && book.ZoneAt(Players, "m", 0, 0, 1f) == early && book.ZoneAt(Bandits, "me", 0, 0, 1f) == null
                && book.ZoneAt(Players, "me", 5, 5, 1f) == null,
            "zone book: ZoneAt skips the unit's own zones, other sides and cells outside");
        Check(book.ZoneAt(Players, "me", 0, 0, 5f) == late && book.Zones.Count == 1 && book.ZoneAt(Players, "me", 0, 0, 9f) == null && book.Zones.Count == 0,
            "zone book: ZoneAt drops the zones that have ended, a zone ends at its Until");
        var chain = Area("SKILL_PhantomChain");
        book.MarkArea(Players, ExecA, "boss", chain, Square(0, 0, 1), 10f, null, null, "e");
        Check(book.AreaZones == 1 && book.ZoneAt(Players, "me", 0, 0, 20f) == null && book.AreaZones == 0 && book.Zones.Count == 0,
            "zone book: an enemy area that has ended is dropped by ZoneAt and leaves the count");
    }

    static void Counting()
    {
        var rain = Area("SKILL_ArrowRain");
        var book = new GroupAiZoneRules.Book();
        book.MarkArea(Players, ExecA, "boss", rain, Square(0, 0, 1), 10f, null, null, "e");
        book.Clear("boss", "SKILL_Other");
        book.Clear("other", rain.Source);
        Check(book.Zones.Count == 1 && book.AreaZones == 1,
            "zone book: Clear keeps the zones of another caster or skill");
        book.Clear("boss", rain.Source);
        var endedLater = book.EndExecution(ExecA);
        Check(book.Zones.Count == 0 && book.AreaZones == 1 && !endedLater && book.AreaZones == 1,
            "zone book: Clear removes an enemy area but leaves the count of enemy areas as it was, and no later end lowers it");
        book.Reset();
        Check(book.AreaZones == 0, "zone book: a reset sets the count of enemy areas to 0");
    }

    static void Ending()
    {
        var rain = Area("SKILL_ArrowRain");
        var book = new GroupAiZoneRules.Book();
        book.Mark(Players, "k", "S1", "F1", Square(0, 0, 1), 9f);
        book.MarkArea(Players, ExecA, "boss", rain, Square(0, 0, 1), 10f, null, null, "e");
        book.MarkArea(Players, ExecB, "boss", rain, Square(1, 1, 1), 11f, null, null, "e2");
        Check(book.IsAreaExecution(ExecA) && book.IsAreaExecution(ExecB) && !book.IsAreaExecution(ExecC),
            "zone book: the executions of an enemy area are known, Core's own zones have none");
        var first = book.EndExecution(ExecA);
        var stillHeld = book.Zones.Count == 2 && book.AreaZones == 1 && !book.IsAreaExecution(ExecA) && book.IsAreaExecution(ExecB);
        var unknown = book.EndExecution(ExecC);
        var last = book.EndExecution(ExecB);
        Check(!first && stillHeld && !unknown && last && book.Zones.Count == 1 && book.Zones[0].Caster == "k" && book.AreaZones == 0,
            "zone book: an enemy area's zone goes with its last execution and leaves the count; other zones stay");
    }

    static void Queries()
    {
        var chain = Area("SKILL_PhantomChain");
        var rain = Area("SKILL_ArrowRain");
        var book = new GroupAiZoneRules.Book();
        book.Mark(Players, "k", "S1", "F1", Square(50, 50, 1), 99f);
        Check(!book.InEnemyAreaCell(50, 50, 1f) && book.UntilCrossed(new List<(int X, int Y)> { (50, 50) }, 1f) == 0f && book.ZoneExecOf("k", 1f) == null,
            "zone book: no enemy area held, no cell is in one, nothing is crossed (Core's own zones do not count)");
        book.MarkArea(Players, ExecA, "boss", chain, Square(0, 0, 1), 10f, null, null, "e1");
        book.MarkArea(Players, ExecB, "boss2", rain, Square(5, 5, 1), 10f, null, null, "e2");
        var chainEnd = book.Zones[1].Until;
        var rainEnd = book.Zones[2].Until;
        Check(book.InEnemyAreaCell(0, 0, 11f) && !book.InEnemyAreaCell(50, 50, 11f) && !book.InEnemyAreaCell(20, 20, 11f)
                && book.InEnemyAreaCell(0, 0, chainEnd - 0.01f) && !book.InEnemyAreaCell(0, 0, chainEnd),
            "zone book: a cell is in an enemy area only while that zone holds, not at its end");
        Check(Near(book.UntilCrossed(new List<(int X, int Y)> { (0, 0), (5, 5) }, 11f), Math.Max(chainEnd, rainEnd))
                && Near(book.UntilCrossed(new List<(int X, int Y)> { (20, 20), (5, 5) }, 11f), rainEnd)
                && book.UntilCrossed(new List<(int X, int Y)> { (20, 20) }, 11f) == 0f && book.UntilCrossed(new List<(int X, int Y)>(), 11f) == 0f
                && book.UntilCrossed(null, 11f) == 0f && book.UntilCrossed(new List<(int X, int Y)> { (0, 0) }, chainEnd) == 0f,
            "zone book: the cells' crossing ends at the latest end of the enemy areas they touch, 0 when none holds them");
        Check(book.ZoneExecOf("k", 11f) == null && book.UntilCrossed(new List<(int X, int Y)> { (50, 50) }, 11f) == 0f,
            "zone book: with enemy areas held, Core's own zone of a caster still names no execution and crosses nothing");
        Check(book.ZoneExecOf("boss", 11f) == "e1" && book.ZoneExecOf("boss2", 11f) == "e2" && book.ZoneExecOf("boss", chainEnd) == null
                && book.ZoneExecOf("nobody", 11f) == null && book.ZoneExecOf("", 11f) == null && book.ZoneExecOf(null, 11f) == null,
            "zone book: the execution of a caster's held enemy area is named by the zone, null once it has ended or for no caster");
        Check(book.InAnyZone(Players, 0, 0) && !book.InAnyZone(Bandits, 0, 0) && !book.InAnyZone(Players, 30, 30)
                && !book.EntersZone(Players, 0, 0, (0, 0)) && book.EntersZone(Players, 0, 0, (5, 5)),
            "zone book: a cell is in a zone of a side, or in one the unit does not stand in yet");
    }

    static void Overlaps()
    {
        var throws = Area("SKILL_StoneThrow");
        var book = new GroupAiZoneRules.Book();
        book.MarkArea(Players, ExecA, "golem", throws, Square(0, 0, 1), 0f, null, null, "a");
        book.MarkArea(Players, ExecB, "golem", throws, Square(1, 0, 1), 0f, null, null, "b");
        bool Usable(int x, int y) => !book.InAnyZone(Players, x, y);
        bool Out(int x, int y, out int tx, out int ty)
            => GroupAiAreaRules.PickCell(x, y, false, false, 0, 0, null, Usable, (cx, cy) => book.EntersZone(Players, cx, cy, (x, y)), (_, _) => false, 3, out tx, out ty);
        Check(Out(1, 0, out var ax, out var ay) && !book.InAnyZone(Players, ax, ay) && GroupAiRules.Distance(1, 0, ax, ay) == 2
                && Out(0, 0, out var bx, out var by) && !book.InAnyZone(Players, bx, by),
            "overlap: a unit in two areas gets out through both and lands in neither");
        book.MarkArea(Players, new IntPtr(77), "golem2", throws, Square(5, 0, 1), 0f, null, null, "c");
        Check(book.EntersZone(Players, 4, 0, (1, 0)) && !book.EntersZone(Players, 2, 0, (1, 0)), "overlap: a third area it does not stand in stays closed to its way");
        var first = book.Zones[0];
        Check(book.OpenArea(Players, 0, 0, 0.1f, z => z != first) == book.Zones[1] && book.OpenArea(Players, 0, 0, 0.1f, _ => false) == null
                && book.OpenArea(Players, -1, 0, 0.1f, z => z != first) == null && book.OpenArea(Players, 0, 0, 9f, _ => true) == null,
            "overlap: an area it was sent out of already does not hide one shown since");
        var core = FindCoreSourceDirectory();
        var dodge = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, "GroupAiZoneDodge.cs")), "internal static bool TryDodge(") ?? "";
        Check(dodge.Contains("goal.x, goal.y, GameClock.Now, enemyOnly: true) is { } covered) zone = covered;", StringComparison.Ordinal)
                && dodge.Contains("else if (zone is { Area: not null }) return false;", StringComparison.Ordinal) && dodge.Contains("NoteSent(guid, side, position, zone);", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiAreaDodge.cs")).Contains("!GroupAiZones.DodgesInto(unit, keys)) continue;", StringComparison.Ordinal),
            "overlap: a unit on its way out walks on to a free cell and is sent elsewhere when a new area covers it");
        OnlyWithGroupAi(core, dodge);
    }

    // A party member steps out of an area only while the group AI runs. Every order out of one is given behind that question.
    static void OnlyWithGroupAi(string core, string dodge)
    {
        Check(GroupAiZoneRules.SendsOut(false, true) && !GroupAiZoneRules.SendsOut(false, false) && GroupAiZoneRules.SendsOut(true, false) && GroupAiZoneRules.SendsOut(true, true),
            "dodge: a party member only with the group AI, a bandit always");
        var asks = dodge.IndexOf("if (!GroupAiZoneRules.SendsOut(side == Bandits, GroupAiSettings.Enabled)) return false;", StringComparison.Ordinal);
        Check(asks >= 0 && asks < dodge.IndexOf("Log(", StringComparison.Ordinal) && asks < dodge.IndexOf("OrderMove(", StringComparison.Ordinal),
            "dodge: the switch is asked before a line is written or an order given");
        var senders = Directory.GetFiles(core, "*.cs").Where(file => File.ReadAllText(file).Contains("GroupAiZoneRules.DodgeWalk))", StringComparison.Ordinal)).Select(Path.GetFileName).ToArray();
        var orders = File.ReadAllText(Path.Combine(core, "GroupAiZoneDodge.cs")).Split("GroupAiZoneRules.DodgeWalk))").Length - 1;
        Check(senders.Length == 1 && senders[0] == "GroupAiZoneDodge.cs" && orders == 2, "dodge: only the step out and the turned walk give such an order");
        Check(File.ReadAllText(Path.Combine(core, "GroupAiSettings.cs")).Contains("if (testOverride.HasValue) return testOverride.Value;", StringComparison.Ordinal),
            "dodge: the test switch turns it on as well");
    }

    static void Cells()
    {
        var charge = Area("SKILL_ElderGlothCharge");
        var lane = GroupAiZoneRules.LaneKeys(charge, 0, 0, 3, 0, 6);
        var longLane = GroupAiZoneRules.LaneKeys(charge, 0, 0, 3, 0, GroupAiZoneRules.DefaultLaneRange);
        Check(lane.Count == 24 && lane.Contains((7, 1)) && lane.Contains((0, -1)) && !lane.Contains((8, 0)) && !lane.Contains((-1, 0))
                && longLane.Count == 42 && longLane.Contains((13, 0)) && !longLane.Contains((14, 0)) && GroupAiZoneRules.DefaultLaneRange == 12
                && GroupAiZoneRules.LaneDirection(0, 0, 3, 1) == (1, 1) && GroupAiZoneRules.LaneDirection(5, 5, 2, 5) == (-1, 0)
                && GroupAiZoneRules.LaneDirection(4, 4, 4, 4) == (0, 0),
            "zone cells: a charge covers its range along the line through its target, three wide; the default range is 12, the direction is the sign of the way");
        var stomp = Area("SKILL_StoneStomp");
        var crash = Area("SKILL_EarthCrash");
        var stompCells = GroupAiZoneRules.CenterKeys(stomp, 10, 10, 1, 1);
        var bigStomp = GroupAiZoneRules.CenterKeys(stomp, 10, 10, 2, 2);
        var crashCells = GroupAiZoneRules.CenterKeys(crash, 10, 10, 1, 1);
        Check(stompCells.Count == 9 && stompCells.Contains((11, 11)) && !stompCells.Contains((12, 10))
                && bigStomp.Count == 25 && bigStomp.Contains((8, 8)) && bigStomp.Contains((12, 12)) && !bigStomp.Contains((13, 10))
                && crashCells.Count == 25 && crashCells.Contains((10, 14)) && crashCells.Contains((10, 8)) && !crashCells.Contains((10, 7)) && !crashCells.Contains((10, 15)),
            "zone cells: an area centred on the user covers every cell the user's size may cover; the crash's centre is one row down");
        var corpse = Area("AFFECTER_ExplosiveCorpse");
        var withoutRow = GroupAiZoneRules.ShapeKeys(corpse, false, 3, 3, 8, 8, null);
        var withRow = GroupAiZoneRules.ShapeKeys(corpse, true, 3, 3, 8, 8, null);
        var fromGame = GroupAiZoneRules.ShapeKeys(corpse, true, 3, 3, 8, 8, new List<(int X, int Y)> { (1, 1), (2, 2), (1, 1) });
        Check(withoutRow.Count == 9 && withoutRow.Contains((2, 2)) && !withoutRow.Contains((9, 9))
                && withRow.Count == 9 && withRow.Contains((9, 9)) && !withRow.Contains((3, 3))
                && fromGame.Count == 2 && fromGame.Contains((1, 1)) && fromGame.Contains((2, 2)) && !fromGame.Contains((8, 8)),
            "zone cells: the game's cells win; else the rule's shape around the target, or around the user when the skill has no row");
    }

    static void Lock()
    {
        var spots = new List<(int X, int Y)> { (10, 14), (13, 10), (11, 10), (10, 8) };
        Check(GroupAiZoneRules.NearestInReach(10, 10, 1, spots) == 2 && GroupAiZoneRules.NearestInReach(10, 10, 0, spots) == 2
                && GroupAiZoneRules.NearestInReach(10, 10, 1, new List<(int X, int Y)> { (10, 12), (12, 10), (10, 13) }) == 0
                && GroupAiZoneRules.NearestInReach(10, 10, 1, new List<(int X, int Y)> { (10, 13), (13, 10) }) == -1
                && GroupAiZoneRules.NearestInReach(10, 10, 1, new List<(int X, int Y)>()) == -1
                && GroupAiZoneRules.NearestInReach(10, 10, 0, new List<(int X, int Y)> { (10, 40) }) == 0,
            "zone lock: the nearest unit within the skill's range plus one cell, the first of equals; none when all are out of reach; no range, any");
        var chain = Area("SKILL_PhantomChain");
        var book = new GroupAiZoneRules.Book();
        book.MarkArea(Players, ExecA, "knight", chain, GroupAiZoneRules.CenterKeys(chain, 449, 154, 1, 1), 20f, null, null, "e");
        var until = book.Zones[0].Until;
        var now = 22f;
        Check(!book.InEnemyAreaCell(445, 150, now) && book.InEnemyAreaCell(447, 152, now),
            "zone lock: the unit stands outside the chain area and the way to the knight leads into it");
        bool InArea(int x, int y) => book.InEnemyAreaCell(x, y, now);
        var approach = GroupAiAreaRules.Approach(445, 150, 449, 154, 1);
        var enters = GroupAiAreaRules.ApproachEntersZone(445, 150, 449, 154, 1, InArea);
        var crossedUntil = book.UntilCrossed(approach, now);
        var nobodyInReach = GroupAiZoneRules.NearestInReach(445, 150, 1, new List<(int X, int Y)> { (449, 154), (449, 156) });
        var swap = GroupAiZoneRules.NearestInReach(445, 150, 1, new List<(int X, int Y)> { (449, 154), (446, 150) });
        Check(enters && Near(crossedUntil, until) && nobodyInReach == -1 && swap == 1
                && GroupAiAreaRules.HoldApplies(true, now, crossedUntil, enters) && !GroupAiZoneRules.HoldExpired(now, crossedUntil)
                && GroupAiZoneRules.HoldExpired(crossedUntil, crossedUntil) && !GroupAiAreaRules.HoldApplies(true, crossedUntil, crossedUntil, enters),
            "zone lock: a target across the area is swapped for one in reach, or the choice is skipped and held to the area's end, no longer");
        Check(GroupAiZoneRules.MayHold(true, false, true, false) && !GroupAiZoneRules.MayHold(false, false, true, false)
                && !GroupAiZoneRules.MayHold(true, true, true, false) && !GroupAiZoneRules.MayHold(true, false, false, false)
                && !GroupAiZoneRules.MayHold(true, false, true, true),
            "zone lock: a hold needs a party unit in Core's AI with open behaviour and no player's order within the quiet time");
    }
}
