using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiStanceSection
{
    internal static void Run()
    {
        HealerStance();
        StanceUnderTaunt();
        StepForSeed();
        HealsFirst();
        PlacedInTheFight();
        MeleePlacedInTheFight();
        MeleePlacedWithTheFormationAlone();
        WalksToTheTank();
        PlayerOrderQuiet();
        ConeTurn();
        ShieldDefence();
        WaysThatAreShut();
        CounterTauntAndVines();
        BandageAtLethalWound();
    }

    // A healer or a ranged member the player sent to a cell in the fight.
    static void WalksToTheTank()
    {
        Check(GroupAiKiteRules.Kites(TacticalRole.Support, true, false) && GroupAiKiteRules.Kites(TacticalRole.Support, false, true) && GroupAiKiteRules.Kites(TacticalRole.Neutral, true, true)
                && !GroupAiKiteRules.Kites(TacticalRole.Neutral, false, true) && !GroupAiKiteRules.Kites(TacticalRole.Neutral, true, false) && !GroupAiKiteRules.Kites(TacticalRole.Damage, true, true),
            "to the tank: a support, and with the group AI a healer without a role too");
        Check(GroupAiKiteRules.Strikes(true, 1, 1, 2f) && !GroupAiKiteRules.Strikes(true, 1, 1, 2.1f) && !GroupAiKiteRules.Strikes(true, 2, 1, 0f) && !GroupAiKiteRules.Strikes(true, 1, 5, 0f)
                && !GroupAiKiteRules.Strikes(false, 1, 1, 0f),
            "to the tank: only from an enemy beside it that fights in melee and strikes it now");
        Check(GroupAiKiteRules.Stays(false, true, true, false, false, false, false) == null && GroupAiKiteRules.Stays(true, true, true, false, false, false, false) == "once"
                && GroupAiKiteRules.Stays(false, false, false, false, false, false, false) == "no-tank" && GroupAiKiteRules.Stays(false, true, false, false, false, false, false) == "no-taunt"
                && GroupAiKiteRules.Stays(false, true, true, true, false, false, false) == "beside" && GroupAiKiteRules.Stays(false, true, true, false, true, false, false) == "taunt"
                && GroupAiKiteRules.Stays(false, true, true, false, false, true, false) == "coming" && GroupAiKiteRules.Stays(false, true, true, false, false, false, true) == "second",
            "to the tank: not without a tank that can taunt, not when it takes the enemy anyway, and once for each enemy");
        string Cell((int X, int Y) from, (int X, int Y) tank, (int X, int Y)[] others, Func<int, int, bool> free = null, Func<int, int, bool> passes = null, Func<int, int, bool> place = null)
            => GroupAiKiteRules.Cell(from, tank, (0, 0), others, passes ?? ((_, _) => true), free ?? ((_, _) => true), place ?? ((_, _) => false)) is { } cell ? cell.X + "," + cell.Y : "-";
        var none = Array.Empty<(int X, int Y)>();
        Check(Cell((-4, 0), (0, 0), new[] { (1, 0) }) == "-1,0" && Cell((-4, 0), (0, 0), new[] { (1, 0) }, place: (x, y) => (x, y) == (-1, 0)) is "-1,-1" or "-1,1",
            "to the tank: the nearest cell beside it that borders no other enemy, nobody's place first");
        Check(Cell((-4, 0), (0, 0), new[] { (0, 1), (0, -1) }) == "-2,0"
                && Cell((-4, 0), (0, 0), none, free: (_, _) => false) == "-",
            "to the tank: two cells from it when every cell beside it borders another enemy, else nowhere");
        Check(Cell((-4, 0), (4, 0), none) == "3,0" && Cell((-4, 0), (6, 0), none) == "4,0" && Cell((-4, 0), (8, 0), none) == "-" && Cell((-4, 0), (0, 0), none, passes: (x, _) => x != -2) == "-"
                && Cell((-2, 0), (0, 0), new[] { (0, 1), (0, -1) }) == "-",
            "to the tank: only within the grid and with a way, and not from a cell that will do already");
        Check(GroupAiKiteRules.GoesBack(true, 10f, 5f, 7f, false) && !GroupAiKiteRules.GoesBack(true, 10f, 5f, 7.1f, false) && !GroupAiKiteRules.GoesBack(true, 10f, 7.1f, 0f, false)
                && !GroupAiKiteRules.GoesBack(true, 10f, 5f, 7f, true),
            "to the tank: back after three seconds without an attack from beside it, once it neither walks nor casts");
        Check(GroupAiKiteRules.StillHome(true, false, false, 10f, 5f) && !GroupAiKiteRules.StillHome(true, false, false, 10f, 11f) && !GroupAiKiteRules.StillHome(true, false, true, 10f, 5f)
                && !GroupAiKiteRules.StillHome(true, true, false, 10f, 5f) && !GroupAiKiteRules.StillHome(false, false, false, 10f, 5f)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")).Contains("|| GroupAiKite.GoesHome(guid));", StringComparison.Ordinal),
            "to the tank: shots do not hold up the way back to its place");
        string Read(string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiKite.cs")), method);
        var may = Read("private static bool MayRun(");
        Check(new[] { "GroupAiFormation.Holds(unit)", "GroupAiGate.WaitsForOrder(unit)", "GroupAiChase.HasOrder(guid)", "GroupAiPlayerHand.Steers(unit)", "GroupAiOrderReach.CanWalk(unit)" }.All(part => may.Contains(part, StringComparison.Ordinal)),
            "to the tank: only from its place, free to walk, and never against the player");
        var goes = Read("private static void TryRun(");
        Check(goes.IndexOf("HealsFirst(", StringComparison.Ordinal) is > 0 and var heals && heals < goes.IndexOf("GroupAiZones.OrderMove(", StringComparison.Ordinal),
            "to the tank: an emergency heal that is ready goes first");
    }

    static void HealsFirst()
    {
        Check(GroupAiHealFirstRules.Waits("back", true, false) && !GroupAiHealFirstRules.Waits("back", true, true) && !GroupAiHealFirstRules.Waits("back", false, false)
                && !GroupAiHealFirstRules.Waits("emergency", true, false) && !GroupAiHealFirstRules.Waits("taunt", true, false),
            "heals first: only the step back from an enemy waits, and once in a decision");
        Check(GroupAiHealFirstRules.Rescues("SKILL_StrangeSeed", false) && GroupAiHealFirstRules.Rescues("SKILL_DelversLifebloom", false) && !GroupAiHealFirstRules.Rescues("SKILL_BasicMagicMissile", false)
                && !GroupAiHealFirstRules.Rescues("", false) && !GroupAiHealFirstRules.Rescues(null, false) && GroupAiHealFirstRules.Rescues("SKILL_TidalMark", true),
            "heals first: without a heal in the choice the healer steps back after all");
        bool Gives(bool led = true, bool ordered = false, bool begun = false, string skill = "SKILL_BasicMagicMissile", bool hostile = true)
            => GroupAiHealFirstRules.GivesWay(led, ordered, begun, skill, hostile);
        Check(Gives() && !Gives(led: false) && !Gives(ordered: true) && !Gives(begun: true) && !Gives(skill: "SKILL_StrangeSeed") && !Gives(skill: null) && !Gives(hostile: false),
            "heals first: a strike gives way before it begins, never one of the player and never a heal");
        var turns = new HealFirstTurns();
        bool Goes(bool underWay, float now, string where)
        {
            var at = turns.At("u", underWay, now);
            if (at != null) turns.Took("u", at, now);
            return at == where;
        }
        Check(Goes(true, 10f, "under-way") && Goes(false, 10.02f, "resumed") && Goes(false, 10.04f, null) && Goes(true, 11f, null) && Goes(false, 12f, null)
                && Goes(true, 12.1f, "under-way"),
            "heals first: a walk that goes on after its end is refused once, then the healer walks on for two seconds whatever comes of the choice");
        turns.Clear();
        Check(Goes(false, 10f, "start") && Goes(false, 10.02f, null) && Goes(true, 11.9f, null) && Goes(false, 12f, "start"),
            "heals first: at the start of a walk or a strike it is refused once in two seconds");
        turns.Clear();
        Check(Goes(true, 10f, "under-way") && Chooses() && Goes(false, 10.02f, null) && turns.At("other", false, 10.02f) == "start",
            "heals first: after a new choice the walk is no longer the one that ended, and each healer has its own pause");
        bool Chooses()
        {
            turns.Chose("u");
            return true;
        }
        var refused = 0;
        for (var tick = 0; tick < 600; tick++)
            if (turns.At("stands", tick % 2 == 0, tick / 60f) is { } at)
            {
                turns.Took("stands", at, tick / 60f);
                refused++;
            }
        Check(refused <= 10, "heals first: without a heal in ten seconds a walk is stopped twice in two seconds at most");
        Check(GroupAiHealFirstRules.Line("u", "walk", "m", 0.156f, "SKILL_X", "resumed", 9) == "CORE_AI_HEAL_FIRST unit=u gave=walk for=m share=0.16 skill=SKILL_X at=resumed tick=9"
                && GroupAiHealFirstRules.Line("u", "back", null, 0f, "", null, 9) == "CORE_AI_HEAL_FIRST unit=u gave=back for=- share=0.00 skill=- at=- tick=9",
            "heals first: the log line");
        string Body(string file, string head) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), head) ?? "";
        var gives = Body("GroupAiHealFirst.cs", "private static bool GiveWay(");
        Check(new[] { "GroupAiGate.OpenFor(unit)", "GroupAiExcluded.Has(guid)", "GroupAiPlayerHand.Steers(unit)", "GroupAiChase.HasOrder(", "GroupAiChase.OrderedBuilding(unit)", "GetForceAttackTarget()" }
                .All(part => gives.Contains(part, StringComparison.Ordinal))
                && Body("GroupAiHealFirst.cs", "internal static void OnGameTick(").Contains("GroupAiMoveWatch.Holds(unit)", StringComparison.Ordinal),
            "heals first: not on hold, not against the player and not during a walk of the AI's own, such as out of an area");
        var ends = Body("GroupAiHealFirst.cs", "internal static bool EndsWalk(");
        var why = Body("GroupAiFormation.cs", "private static string Why(");
        Check(ends.Contains("!brain.HasActiveExecution()", StringComparison.Ordinal) && ends.Contains("brain.HasInputTask()", StringComparison.Ordinal)
                && why.IndexOf("GroupAiMoveWatch.Stops(owner)", StringComparison.Ordinal) < why.IndexOf("if (GroupAiHealFirst.EndsWalk(owner, task)) return \"heal\";", StringComparison.Ordinal),
            "heals first: the walk is refused at the game's step toward the target, never for a click and never for a strike that has begun");
        var decide = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPatches.cs"));
        Check(decide.Split("GroupAiHealFirst.StepsBack(").Length == 4
                && decide.IndexOf("GroupAiPolicy.TryDodge(__instance)", StringComparison.Ordinal) < decide.IndexOf("GroupAiHealFirst.Begin(guid)", StringComparison.Ordinal),
            "heals first: every way a choice is made looks back at the step, and the way out of an area comes before");
        Check(Body("GroupAiKite.cs", "private static bool HealsFirst(").Contains("GroupAiHealFirst.Member(unit, party, at, inMap, inNeed: false)", StringComparison.Ordinal),
            "heals first: the walk to the main tank waits for the same heal");
    }

    static void PlacedInTheFight()
    {
        string Ends(bool ai = true, bool down = false, bool fight = true, bool away = false, float idle = 0f) => GroupAiHandPlaceRules.Ends(ai, down, fight, away, idle) ?? "-";
        Check(Ends() == "-" && Ends(idle: 0.9f) == "-" && Ends(idle: 1f) == "nothing-to-do" && Ends(fight: false) == "fight-end" && Ends(down: true) == "down" && Ends(away: true) == "away"
                && Ends(ai: false) == "off",
            "placed in the fight: the cell counts until a second without anything to do, the fight's end or the member's fall, and only with the group AI");
        Check(GroupAiHandPlaceRules.HasWork(true, false, false) && GroupAiHandPlaceRules.HasWork(false, true, true) && !GroupAiHandPlaceRules.HasWork(false, false, true) && !GroupAiHandPlaceRules.HasWork(false, true, false),
            "placed in the fight: an enemy in reach is enough, for a healer a hurt member in reach too");
        bool Back(bool on = false, bool busy = false, bool walks = true, bool left = false, float stands = 0.5f, float sent = 2f) => GroupAiHandPlaceRules.GoesBack(on, busy, walks, left, stands, sent);
        Check(Back() && !Back(on: true) && !Back(busy: true) && !Back(walks: false) && !Back(stands: 0.4f) && !Back(sent: 1.9f) && !Back(left: true, stands: 4.9f) && Back(left: true, stands: 5f),
            "placed in the fight: back to the cell after a step out of an area, and after a heal in an emergency");
        Check(GroupAiAreaWaitRules.Waits(GroupAiHandPlaceRules.BackWalk, true, false) && GroupAiHandPlaceRules.Line("u", (3, 4), "ends", "order", 7) == "CORE_AI_HAND_PLACE unit=u cell=3,4 step=ends reason=order tick=7",
            "placed in the fight: the way back waits outside an enemy area; its line");
        string Read(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(GroupAiRockRules.Cells(true) == 0 && GroupAiRockRules.Cells(false) == GroupAiRockRules.FreeCells
                && GroupAiRockRules.For(new[] { new GroupAiRockRules.Rock { Guid = "a", Distance = 6, Left = 60f }, new GroupAiRockRules.Rock { Guid = "b", Distance = 5, Left = 60f } }, "a", 5, GroupAiRockRules.Cells(true)).Select(rock => rock.Guid).SequenceEqual(new[] { "b" }),
            "placed in the fight: it leaves the cell for no rock, one in reach it strikes from there");
        Check(PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiChase.cs")), "internal static (int X, int Y)? IdleTarget(") is var idles
                && idles.IndexOf("GroupAiHandPlace.IdleCell(owner, self, inMap)", StringComparison.Ordinal) is > 0 and var keeps && keeps < idles.IndexOf("GroupAiChaseRules.Gather(", StringComparison.Ordinal),
            "placed in the fight: an idle one is not called back to the group");
        Check(GroupAiHandPlaceRules.Begins(true, false, false, true) == false && GroupAiHandPlaceRules.Begins(true, true, false, true) == null
                && GroupAiHandPlaceRules.Begins(false, true, false, true) == true && GroupAiHandPlaceRules.Begins(false, false, false, true) == true
                && GroupAiHandPlaceRules.Begins(false, false, true, true) == null && GroupAiHandPlaceRules.Begins(false, false, false, false) == null,
            "sent ahead: out of a fight every member without a formation waits where it was sent, in a dungeon only");
        Check(GroupAiHandPlaceRules.WaitEnds(true, false, false, false, true) == null && GroupAiHandPlaceRules.WaitEnds(true, false, true, false, true) == "fight"
                && GroupAiHandPlaceRules.WaitEnds(true, false, false, true, true) == "away" && GroupAiHandPlaceRules.WaitEnds(true, false, false, false, false) == "map"
                && GroupAiHandPlaceRules.WaitEnds(false, false, false, false, true) == "off" && GroupAiHandPlaceRules.WaitEnds(true, true, false, false, true) == "down",
            "sent ahead: it waits until a fight begins, a formation takes it or the map changes");
        var work = Read("GroupAiHandPlace.cs", "private static void LookAtWork(");
        Check(work.Contains("GroupAiFormation.WorkOf(task) is { } kind", StringComparison.Ordinal) && work.Contains("GroupAiPlayerAction.AtTarget(unit, task, at)", StringComparison.Ordinal) && work.Contains("GroupAiFormation.Leads(guid)", StringComparison.Ordinal)
                && work.IndexOf("if (works) place.Cell = (at.x, at.y);", StringComparison.Ordinal) is > 0 and var moved && moved < work.IndexOf("place.Works = works;", StringComparison.Ordinal),
            "at work without a formation: the cell it waits on goes along with the work it got to");
        Check(GroupAiHandPlaceRules.WorkCounts(151, true, false) && GroupAiHandPlaceRules.WorkCounts(101, false, false) && GroupAiHandPlaceRules.WorkCounts(101, true, true)
                && !GroupAiHandPlaceRules.WorkCounts(101, true, false),
            "at work without a formation: with the automatic pick-up on only an item ordered from the member keeps it there");
        var noted = Read("GroupAiHandPlace.cs", "internal static void NoteOrder(");
        var begins = Read("GroupAiHandPlace.cs", "private static void Begin(");
        var fightRoles = Read("GroupAiRoles.cs", "internal static void OnGameTick(");
        Check(fightRoles.Contains("!readInFight.Contains(unit.Guid.ToString()) && Read(unit) != null", StringComparison.Ordinal) && fightRoles.Contains("TacticalFormation.MapMembers()", StringComparison.Ordinal)
                && !fightRoles.Contains("GroupAiGate", StringComparison.Ordinal) && Read("GroupAiRoles.cs", "internal static void Reset(").Contains("readInFight.Clear();", StringComparison.Ordinal),
            "roles: every member's role is read once in a fight, also for one that joins it or whose automatic attack is off");
        Check(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRoles.cs")).Contains("private static bool Counts => GroupAiSettings.Enabled || GroupAiFormation.LeadsAny;", StringComparison.Ordinal)
                && Read("GroupAiRoles.cs", "internal static GroupAiRole? Read(").Contains("!Counts", StringComparison.Ordinal) && fightRoles.Contains("Counts ?", StringComparison.Ordinal),
            "roles: with the group AI off and every member's formation switched off no role is read");
        Check(noted.IndexOf("GroupAiRoles.Read(unit);", StringComparison.Ordinal) is var asked and > 0 && asked < noted.IndexOf("Keeps(unit, guid, false)", StringComparison.Ordinal)
                && begins.IndexOf("GroupAiRoles.Read(unit);", StringComparison.Ordinal) is var again and > 0 && again < begins.IndexOf("Keeps(unit, guid, false)", StringComparison.Ordinal)
                && again < begins.IndexOf("Away(unit, guid)", StringComparison.Ordinal),
            "hand place: the role is read at the order and where the walk ends, so a member that never chose anything has one");
        Check(noted.IndexOf("End(guid, \"order\");", StringComparison.Ordinal) is > 0 and var ended && ended < noted.IndexOf("walking[guid] = unit;", StringComparison.Ordinal)
                && Read("GroupAiPlayerOrder.cs", "internal static void Take(").Contains("GroupAiHandPlace.NoteOrder(unit, task);", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")).Contains("|| GroupAiHandPlace.Holds(unit));", StringComparison.Ordinal),
            "placed in the fight: every order of the player ends the old cell, and the member is held like one on its place in the formation");
    }

    static void MeleePlacedInTheFight()
    {
        Check(GroupAiHandPlaceRules.Suits(GroupAiRole.Heal, 5, false) && GroupAiHandPlaceRules.Suits(GroupAiRole.Ranged, 5, false) && GroupAiHandPlaceRules.Suits(GroupAiRole.Melee, 1, false)
                && GroupAiHandPlaceRules.Suits(GroupAiRole.Shield, 1, false) && !GroupAiHandPlaceRules.Suits(GroupAiRole.Melee, 1, true) && !GroupAiHandPlaceRules.Suits(GroupAiRole.Shield, 1, true)
                && !GroupAiHandPlaceRules.Suits(null, 1, false),
            "placed in the fight: a melee member and a shield stay on their cell too, the main tank does not");
        Check(GroupAiHandPlaceRules.Suits(GroupAiRole.Caster, 1, false) && !GroupAiHandPlaceRules.Suits(GroupAiRole.Caster, 5, false),
            "placed in the fight: with magic damage only one that strikes the next cell");
        Check(GroupAiHandPlaceRules.Turns(false, false, true) && GroupAiHandPlaceRules.Turns(false, true, false) && !GroupAiHandPlaceRules.Turns(false, true, true) && !GroupAiHandPlaceRules.Turns(true, true, false)
                && !GroupAiHandPlaceRules.Turns(true, false, false),
            "placed in the fight: a taunt keeps its enemy, a shield the one it chose beside it, and nothing else leads it away");
        GroupAiGridTargetRules.Foe Near(string guid, float share = 1f, bool heals = false, bool onNonTank = false)
            => new() { Guid = guid, Distance = 1, Struck = true, Finishable = true, FinishKept = true, Share = share, Heals = heals, OnNonTank = onNonTank };
        string Strikes(string ordered, string begun, params GroupAiGridTargetRules.Foe[] beside) => GroupAiHandPlaceRules.Strikes(beside, ordered, begun, false, false)?.Guid ?? "-";
        Check(Strikes(null, "far", Near("a")) == "a" && Strikes("far", "far", Near("a")) == "a" && Strikes(null, null) == "-",
            "placed in the fight: an enemy begun or clicked elsewhere does not lead a melee member away from the one beside it");
        Check(Strikes(null, "a", Near("a"), Near("b", 0.1f)) == "b" && Strikes(null, "a", Near("a"), Near("b", heals: true)) == "b" && Strikes(null, null, Near("a"), Near("b", onNonTank: true)) == "b"
                && Strikes(null, "a", Near("a"), Near("b")) == "a" && Strikes("a", "b", Near("a"), Near("b", 0.1f)) == "a",
            "placed in the fight: among those beside it the ordered one, then the usual choice");
        string Read(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var focus = Read("GroupAiFocus.cs", "internal static IEntity Choose(");
        Check(focus.IndexOf("GroupAiHandPlace.FoeBeside(s.Owner)", StringComparison.Ordinal) is > 0 and var first && first < focus.IndexOf("GroupAiChase.OrderedFoe(s, range)", StringComparison.Ordinal)
                && Read("GroupAiRoleMoves.cs", "internal static IEntity Retarget(").Contains("if (GroupAiHandPlace.StrikesBeside(owner)) return GroupAiHandPlace.Turns(owner, target, skill);", StringComparison.Ordinal),
            "placed in the fight: skills and basic attack take the same enemy beside it, no role turns them away");
        var roams = Read("GroupAiRoleMoves.cs", "internal static bool Roams(");
        Check(roams.IndexOf("if (Rescues(unit, guid, range, now)) return true;", StringComparison.Ordinal) is > 0 and var rescue
                && roams.IndexOf("GroupAiHandPlace.StrikesBeside(unit)", StringComparison.Ordinal) is var stays && stays > rescue && stays < roams.IndexOf("RoamsInGrid(", StringComparison.Ordinal)
                && Read("GroupAiHandPlace.cs", "private static void Look(").Contains("GroupAiRoleMoves.GoesToRescue(unit, guid, now)", StringComparison.Ordinal)
                && Read("GroupAiSecondTank.cs", "private static void Read(").Contains("|| GroupAiHandPlace.MayRescue(unit)", StringComparison.Ordinal),
            "placed in the fight: a second tank still goes to a member's help, before it stays");
    }

    static void MeleePlacedWithTheFormationAlone()
    {
        bool Keeps(bool ai = false, bool waits = false, bool led = true, bool damage = true, bool melee = true) => GroupAiHandPlaceRules.Keeps(ai, waits, led, damage, melee);
        Check(Keeps() && !Keeps(waits: true) && !Keeps(led: false) && !Keeps(damage: false) && !Keeps(melee: false),
            "placed in the fight, the formation alone: only a melee member with the role damage keeps its cell, and none waits out of a fight");
        Check(Keeps(ai: true, waits: true, led: false, damage: false, melee: false), "placed in the fight: with the group AI nothing else is asked");
        Check(GroupAiRoleRules.Acting(TacticalRole.Tank, false, true, secondTank: true) == TacticalRole.Damage && GroupAiRoleRules.Acting(TacticalRole.Tank, false, true) == TacticalRole.Tank
                && GroupAiRoleRules.Acting(TacticalRole.Damage, false, false) == TacticalRole.Neutral,
            "placed in the fight, the formation alone: a second tank counts as damage, the main tank and one switched off do not");
        bool Then(bool ai = false, string ended = GroupAiHandPlaceRules.NothingLeft, bool struck = true, bool ordered = true) => GroupAiHandPlaceRules.ThenOrdered(ai, ended, struck, ordered);
        Check(Then() && !Then(ai: true) && !Then(ended: "fight-end") && !Then(struck: false) && !Then(ordered: false),
            "placed in the fight, the formation alone: the enemy ordered before comes after those beside the cell");
        string Read(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(Read("GroupAiTacRoles.cs", "internal static IEntity Target(").Contains("GroupAiHandPlace.Onward(owner, target, skill) ?? GroupAiRoleMoves.Retarget(owner, target, skill)", StringComparison.Ordinal)
                && Read("GroupAiHandPlace.cs", "internal static void NoteOrder(").Contains("onward.Remove(guid);", StringComparison.Ordinal)
                && Read("GroupAiHandPlace.cs", "internal static void OnGameTick(").Contains("if (!fight && GroupAiSettings.Enabled && TacticalFormation.InDungeon) crew.AddRange(", StringComparison.Ordinal),
            "placed in the fight, the formation alone: a new order ends the way to the earlier enemy, and work keeps no cell");
    }

    // A support on its place whose seed does not quite reach a critical member.
    static void StepForSeed()
    {
        var none = Array.Empty<(int X, int Y)>();
        string Cell(Func<(int X, int Y), bool> reaches, Func<int, int, bool> free, Func<int, int, bool> place = null, IReadOnlyList<(int X, int Y)> foes = null)
            => GroupAiRules.SeedStepCell((0, 0), reaches, free, place ?? ((_, _) => false), foes ?? none) is { } cell ? cell.X + "," + cell.Y : "-";
        Check(Cell(c => c.X >= 1 && c.Y == 0, (_, _) => true) == "1,0" && Cell(c => c.X >= 2 && c.Y == 0, (_, _) => true) == "2,0" && Cell(c => c.X >= 3, (_, _) => true) == "-",
            "healer step: one or two cells until the seed reaches the member, never more");
        Check(Cell(c => c.X >= 1, (_, _) => true, foes: new[] { (2, 2) }) == "1,-1" && Cell(c => c.X >= 1, (_, _) => true, (x, y) => (x, y) != (1, 1), new[] { (2, 2) }) == "1,1",
            "healer step: of the nearest cells nobody's place comes first, then the one farther from the enemy");
        Check(Cell(c => c.X == 2, (x, y) => x != 1) == "-" && Cell(c => c == (1, 1), (x, y) => (x, y) == (1, 1)) == "-" && Cell(c => c == (1, 1), (x, y) => (x, y) != (1, 0)) == "1,1",
            "healer step: no way through taken cells nor between two taken corners");
        Check(GroupAiRules.SeedStepWaits(false, 1.9f, false) && !GroupAiRules.SeedStepWaits(false, 2f, false) && GroupAiRules.SeedStepWaits(true, 0.4f, false)
                && GroupAiRules.SeedStepWaits(true, 3f, true) && !GroupAiRules.SeedStepWaits(true, 0.5f, false),
            "healer step: it stays out until the cast is over, and goes back when none came");
        var core = FindCoreSourceDirectory();
        var steps = File.ReadAllText(Path.Combine(core, "GroupAiStanceStep.cs"));
        var stance = File.ReadAllText(Path.Combine(core, "GroupAiStance.cs"));
        var stays = PatchPlanSection.MethodBody(stance, "internal static bool OutForEmergency(");
        Check(stays.Contains("!PlayerQuiet(guid)", StringComparison.Ordinal) && stays.Contains("== EmergencyWalk", StringComparison.Ordinal) && stays.Contains("GroupAiRules.SeedStepWaits(healed", StringComparison.Ordinal)
                && stance.Contains("const string EmergencyWalk = \"stance-emergency\"", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs")).Contains("fight && !CarriesOrder && GroupAiStance.OutForEmergency(unit, now)", StringComparison.Ordinal),
            "healer in an emergency: the formation does not call it back before the heal, or a short while without one");
        var takes = PatchPlanSection.MethodBody(steps, "internal static bool StepToSeed(");
        Check(new[] { "GroupAiFormation.Holds(s.Owner)", "GroupAiFormation.Lying(member.Unit)", "GroupAiChase.HasOrder(guid)", "GroupAiOrderReach.CanWalk(s.Owner)", "GroupAiGuardRules.InGrid((x, y), center, 0)",
                "!GroupAiZones.InEnemyAreaCell(x, y)", "GroupAiAreaRules.WalkEntersZone(" }.All(part => takes.Contains(part, StringComparison.Ordinal))
                && PatchPlanSection.MethodBody(steps, "internal static void LookAtSeedSteps(").Contains("PlayerQuiet(unit.Guid.ToString())", StringComparison.Ordinal),
            "healer step: only within the grid, into no enemy area, for nobody lying down, and never against an order of the player");
        var heals = File.ReadAllText(Path.Combine(core, "GroupAiPolicyPlayerRoles.cs"));
        var bursts = PatchPlanSection.MethodBody(heals, "private static Choice RoleHeal(");
        var seeds = PatchPlanSection.MethodBody(heals, "private static Choice CriticalSeed(");
        Check(seeds.IndexOf("StepForSeed(s, member, over)", StringComparison.Ordinal) is var step and > 0 && step > seeds.IndexOf("SeedBeside(s, member, over)", StringComparison.Ordinal)
                && bursts.IndexOf("CriticalSeed(s, member, word)", StringComparison.Ordinal) is var tried and > 0 && tried > bursts.IndexOf("Bloom(s, critical", StringComparison.Ordinal),
            "healer step: only after every heal from its place");
        string Order(string criticals, string lying = "", string stepped = null)
            => GroupAiRoleRules.SeedMember(criticals.Length == 0 ? Array.Empty<string>() : criticals.Split(','), lying.Contains, stepped, member => member) ?? "-";
        Check(Order("a,b,c") == "a" && Order("") == "-" && Order("b,a", "a", "b") == "b" && Order("a,b", "", "b") == "b" && Order("a,b", "b", "b") == "a" && Order("a", "", "b") == "a",
            "critical seed: the first critical member, or the one it stepped out for as long as that one stands");
        Check(GroupAiRoleRules.CompareCritical(true, 0.05f, false, 0.29f) > 0 && GroupAiRoleRules.CompareCritical(false, 0.29f, true, 0.05f) < 0
                && GroupAiRoleRules.CompareCritical(false, 0.1f, false, 0.2f) < 0 && GroupAiRoleRules.CompareCritical(true, 0.2f, true, 0.1f) > 0,
            "critical members: those that still stand before those lying down, then the lower share");
    }

    static void HealerStance()
    {
        Check(GroupAiRules.HealerStance(7, 7, false, false, false, false) == "hold" && GroupAiRules.HealerStance(6, 7, false, false, false, false) == "hold"
                && GroupAiRules.HealerStance(8, 7, false, false, false, false) == "hold" && GroupAiRules.HealerStance(5, 7, false, false, false, false) == "back"
                && GroupAiRules.HealerStance(4, 7, false, false, false, false) == "back"
                && GroupAiRules.HealerStance(9, 7, true, false, false, false) == "in" && GroupAiRules.HealerStance(9, 7, true, true, false, false) == "in"
                && GroupAiRules.HealerStance(5, 7, false, true, false, false) == "return"
                && GroupAiRules.HealerStance(5, 7, false, false, false, false, waitsToCast: true) == "hold"
                && GroupAiRules.HealerStance(5, 7, false, true, false, false, waitsToCast: true) == "return"
                && GroupAiRules.HealerStance(5, 7, true, false, true, false) == "emergency"
                && GroupAiRules.HealerStance(2, 7, true, true, true, true) == "none"
                && GroupAiRules.StanceMovesHeld(true, "emergency") && !GroupAiRules.StanceMovesHeld(true, "back")
                && !GroupAiRules.StanceMovesHeld(true, "in") && GroupAiRules.StanceMovesHeld(false, "back")
                && GroupAiRules.StanceApproach(false, 5) == (8, 0, 5) && GroupAiRules.StanceApproach(true, 5) == (12, 1, 1)
                && GroupAiRules.HealerEmergency(0, 80, 100, 0, 300) && GroupAiRules.HealerEmergency(50, 30, 100, 0, 300)
                && !GroupAiRules.HealerEmergency(50, 31, 100, 0, 300) && GroupAiRules.HealerEmergency(200, 100, 100, 210, 300)
                && !GroupAiRules.HealerEmergency(200, 100, 100, 209, 300)
                && GroupAiRules.StanceCells(null, 7) == 7 && GroupAiRules.StanceCells(9, 7) == 9 && GroupAiRules.StanceCells(2, 7) == 7
                && GroupAiRules.StanceCells(11, 5) == 5 && GroupAiRules.StanceCells(double.NaN, 5) == 5
                && GroupAiRules.StanceQuietSeconds == 3f && GroupAiRules.StanceDistanceDefault == 7 && GroupAiRules.StanceCastDistanceDefault == 5
                && GroupAiRules.StanceLine("f", "in", 9, "3,4", "approach", 12) == "CORE_AI_STANCE unit=f mode=in nearest=9 to=3,4 reason=approach tick=12"
                && GroupAiRules.StanceLine("f", "hold", int.MaxValue, null, null, 1) == "CORE_AI_STANCE unit=f mode=hold nearest=-1 to=- reason=- tick=1",
            "party healer: about 7 cells from the nearest foe, in to 5 for a heal out of reach and back, danger only in an emergency");
    }

    static void StanceUnderTaunt()
    {
        Check(GroupAiRules.StanceTauntApproach(true, 9, 8) && !GroupAiRules.StanceTauntApproach(true, 8, 8) && !GroupAiRules.StanceTauntApproach(false, 9, 8)
                && !GroupAiRules.StanceTauntApproach(true, 9, 0) && GroupAiRules.StanceTauntMinDistance == 3
                && GroupAiRules.HealerStance(7, 7, false, false, false, false, true) == "taunt"
                && GroupAiRules.HealerStance(7, 7, false, false, true, false, true) == "emergency"
                && GroupAiRules.InRangeExact(5, 5) && !GroupAiRules.InRangeExact(6, 5) && GroupAiRules.InRange(6, 5) && GroupAiRules.InRangeExact(9, 0)
                && GroupAiRules.StanceFightOver(true, true, 0f) && GroupAiRules.StanceFightOver(false, false, 3f) && !GroupAiRules.StanceFightOver(false, false, 2.9f)
                && !GroupAiRules.StanceFightOver(false, true, 9f),
            "party healer: an enemy's taunt keeps the target but not her place; out of reach she closes in, never nearer than 3");
        ExactRange();
    }

    static void ExactRange()
    {
        var others = new[] { GroupAiRole.Shield, GroupAiRole.Melee, GroupAiRole.Ranged, GroupAiRole.Caster };
        Check(others.All(role => GroupAiRules.NeedsExactRange(role, false, false) && !GroupAiRules.NeedsExactRange(role, true, false)),
            "exact range: a member that cannot walk chooses only what it reaches from where it stands, the tank too; one that walks keeps the extra cell");
        Check(others.All(role => !GroupAiRules.NeedsExactRange(role, false, true)), "exact range: the player's attack order is not held to it");
        Check(GroupAiRules.NeedsExactRange(GroupAiRole.Heal, true, false) && GroupAiRules.NeedsExactRange(GroupAiRole.Heal, true, true), "exact range: the healer's as before");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicy.cs")).Contains("=> s.ExactRange ? GroupAiRules.InRangeExact(distance, range) : GroupAiRules.InRange(distance, range);", StringComparison.Ordinal)
                && Body("GroupAiRoleMoves.cs", "internal static IEntity Retarget(").Contains("NoteTurned(owner, skill, target, foe);", StringComparison.Ordinal)
                && GroupAiRoleRules.TurnedLine("u", "s", "a", "b") == "CORE_AI_OWN_TARGET unit=u skill=s target=a was=b why=role",
            "exact range: every choice asks for it, and a strike turned to the enemy of the role is logged");
    }

    static void PlayerOrderQuiet()
    {
        Check(GroupAiRules.StancePlayerQuiet(10f, 8f) && !GroupAiRules.StancePlayerQuiet(11f, 8f) && !GroupAiRules.StancePlayerQuiet(5f, float.MinValue)
                && GroupAiRules.StancePlayerQuiet(5f, 9f) == false
                && GroupAiRules.StanceOrderLine("f", "player", "MoveTask", null, 7) == "CORE_AI_ORDER unit=f source=player task=MoveTask forced=- tick=7"
                && GroupAiRules.StanceOrderLine("f", "click", null, "k", 8) == "CORE_AI_ORDER unit=f source=click task=- forced=k tick=8"
                && GroupAiRules.StanceLine("f", "in", 9, "3,4", "approach", 12, 0.5f) == "CORE_AI_STANCE unit=f mode=in nearest=9 to=3,4 reason=approach hp=0.50 tick=12",
            "party stance: 3 s quiet after a player's order");
    }

    static void ConeTurn()
    {
        Check(BanditConeRules.ConeBasic("BasicGreatswordAttack") && !BanditConeRules.ConeBasic("BasicClubAttack")
                && BanditConeRules.ConePick(false, new[] { ("darius", true), ("korgas", false) }) == ("switch", "korgas")
                && BanditConeRules.ConePick(false, new[] { ("darius", true) }) == ("none", "darius")
                && BanditConeRules.ConePick(false, new[] { ("darius", false), ("korgas", false) }) == ("keep", "darius")
                && BanditConeRules.ConePick(true, new[] { ("darius", true), ("korgas", false) }) == ("keep", "darius")
                && BanditConeRules.ConePick(false, new (string, bool)[0]) == ("keep", null)
                && BanditConeRules.ConeLine("b", "BasicGreatswordAttack", "switch", "d", "k", 1, 26953)
                    == "CORE_AI_BANDIT_AREA_DOWNED unit=b skill=BasicGreatswordAttack downed=1 action=switch from=d to=k tick=26953",
            "bandit greatsword: the basic attack's cone spares a fallen unit while another foe in reach has a clear cone");
        Check(BanditConeRules.ConeMayTurn(false) && !BanditConeRules.ConeMayTurn(true),
            "taunt: a taunted bandit stays on its taunter despite a fallen unit in the cone");
    }

    static void ShieldDefence()
    {
        Check(GroupAiReachRules.CounterVictim("h", new[] { ("p", 0.2f, 1), ("h", 0.9f, 1) }) == "h"
                && GroupAiReachRules.CounterVictim("h", new[] { ("p", 0.2f, 1), ("q", 0.3f, 2), ("h", 0.9f, 0) }) == "p"
                && GroupAiReachRules.CounterVictim("h", new[] { ("p", 0.5f, 1), ("h", 0.9f, 0) }) == null
                && GroupAiReachRules.CounterVictim(null, new[] { ("p", 0.2f, 0) }) == null
                && GroupAiReachRules.CounterAction(true, true, true, 0f, false, false) == ("taunt", "taunt")
                && GroupAiReachRules.CounterSeconds(null) == 8f && GroupAiReachRules.CounterSeconds(12) == 12f && GroupAiReachRules.CounterSeconds(0) == 8f
                && GroupAiReachRules.RangedReachable(8, 5, 6) && !GroupAiReachRules.RangedReachable(8, 5, 3) && GroupAiReachRules.RangedReachable(5, 5, 1)
                && !GroupAiReachRules.RangedReachable(9, 9, 9)
                && GroupAiReachRules.ReachAction(true, 7, 5, 7) == "walk" && GroupAiReachRules.ReachAction(true, 7, 5, 3) == "blocked"
                && GroupAiReachRules.ReachAction(true, 5, 5, 5) == "none" && GroupAiReachRules.ReachAction(false, 9, 5, 9) == "none"
                && GroupAiReachRules.ReachStep(0, 0, 10, 4, 5) == (2, 2) && GroupAiReachRules.ReachStep(0, 0, 6, 0, 5) == (1, 0)
                && GroupAiReachRules.ReachStep(0, 0, 3, 0, 5) == (0, 0)
                && GroupAiReachRules.CounterLine("d", "h", "a", "taunt", "healer", "taunt", 5) == "CORE_AI_COUNTERTANK unit=d victim=h attacker=a action=taunt reason=healer why=taunt tick=5"
                && GroupAiReachRules.ReachLine("k", "walk", "t", "2,2", 7, 5, int.MaxValue, 6) == "CORE_AI_REACH unit=k action=walk target=t to=2,2 distance=7 range=5 nearest=-1 tick=6",
            "counter tank: for for the healer and the low, ranged focus reach 8 and walking in while no foe is within 3");
        Check(GroupAiReachRules.BeforeWalk("retarget", false, false, true, true) && GroupAiReachRules.BeforeWalk("wait", true, false, true, true)
                && !GroupAiReachRules.BeforeWalk("wait", true, true, true, true) && !GroupAiReachRules.BeforeWalk("wait", false, false, true, true)
                && !GroupAiReachRules.BeforeWalk("taunt", false, false, true, true) && !GroupAiReachRules.BeforeWalk("retarget", false, false, false, true)
                && !GroupAiReachRules.BeforeWalk("retarget", false, false, true, false),
            "counter tank: a ready single taunt of the main tank comes before its walk to the attacker, for nobody else");
        Check(GroupAiReachRules.CounterAction(false, false, false, 0f, false, false) == ("retarget", "free")
                && GroupAiReachRules.CounterAction(false, false, false, 0.5f, true, false) == ("wait", "on-attacker")
                && GroupAiReachRules.CounterAction(false, false, false, 0.5f, false, true) == ("wait", "hold")
                && GroupAiReachRules.CounterAction(false, false, false, 1.5f, false, true) == ("retarget", "switch")
                && GroupAiReachRules.RangedReachable(7, 5, 2, keep: true) && !GroupAiReachRules.RangedReachable(7, 5, 2) && !GroupAiReachRules.RangedReachable(9, 5, 9, keep: true)
                && GroupAiReachRules.RangedInterim(7, 5, 3) && !GroupAiReachRules.RangedInterim(7, 5, 4) && !GroupAiReachRules.RangedInterim(5, 5, 1)
                && GroupAiReachRules.KiteAllowed(1) && !GroupAiReachRules.KiteAllowed(0),
            "shield: the shield turns at once, the ranged focus holds with a shot in range meanwhile, no kiting after the wipe");
    }

    static void WaysThatAreShut()
    {
        var way = new WayTries();
        way.Look((5, 5), false, 10f);
        way.Sent("a", (5, 5));
        way.Look((5, 5), true, 10.1f);
        Check(way.Closed("a") && !way.Closed("b") && !way.Closed(null), "way in: a walk that ended without a step closes that enemy, not the others");
        way.Look((5, 5), true, 11f);
        Check(way.Closed("a") && !way.Closed("b"), "way in: an unmoved walk counts once, for the enemy it led to");
        way.Look((5, 5), true, 10.1f + WayTries.ClosedSeconds);
        Check(!way.Closed("a"), "way in: after a while the enemy is tried again");
        way.Close("a", 20f);
        way.Look((5, 6), false, 20.1f);
        Check(!way.Closed("a"), "way in: from another cell at once");
        way.Sent("a", (5, 6));
        way.Look((6, 6), true, 21f);
        Check(!way.Closed("a"), "way in: a member that moved on closes nothing");
        way.Sent("a", (6, 6));
        way.Look((6, 6), false, 22f);
        Check(!way.Closed("a"), "way in: a walk that moved the member closes nothing");

        bool Free(int x, int y) => (x, y) != (3, 0) && y >= 0;
        Check(GroupAiReachRules.FreeStep((5, 0), (4, 0), (0, 0), Free) == (4, 0) && GroupAiReachRules.FreeStep((5, 0), (3, 0), (0, 0), Free) == (3, 1)
                && GroupAiReachRules.FreeStep((5, 0), (3, 0), (0, 0), (_, _) => false) == null,
            "way in: with somebody on the cell the free one beside it, no farther from the target");
        var move = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRangedReach.cs")), "internal static bool TryMove(") ?? "";
        Check(move.Contains("way.Look(from, GroupAiMoveWatch.LastUnmoved(s.Guid)", StringComparison.Ordinal)
                && move.IndexOf("GroupAiOrderReach.CanGetTo(", StringComparison.Ordinal) is > 0 and var asks
                && asks < move.IndexOf("GroupAiZones.OrderMove(", StringComparison.Ordinal) && move.Contains("way.Sent(target.Guid, from)", StringComparison.Ordinal),
            "way in: the game is asked for a way before the walk, and a walk without a step is remembered");
    }

    static void CounterTauntAndVines()
    {
        Check(GroupAiReachRules.CounterDue(true, true, 2f, 1f, 8f) && !GroupAiReachRules.CounterDue(false, true, 2f, 1f, 8f)
                && GroupAiReachRules.CounterDue(false, true, 10f, 1f, 8f) && GroupAiReachRules.CounterDue(false, false, 2f, 0f, 8f),
            "counter taunt: the healer's waits for no time limit");
        Check(GroupAiRules.VinesNoneReason(true, true) == "friend" && GroupAiRules.VinesNoneReason(false, true) == "blocked" && GroupAiRules.VinesNoneReason(false, false) == "no-hit"
                && GroupAiRules.RecentHit(5f, 3.5f, 2f) && !GroupAiRules.RecentHit(5f, 2.9f, 2f) && !GroupAiRules.RecentHit(3f, 4f, 2f),
            "vines: none reasons and recent hits");
    }

    static void BandageAtLethalWound()
    {
        Check(GroupAiBandageRules.Trigger("heavy", false, true, 0.9f, false) == "heavy"
                && GroupAiBandageRules.Trigger(null, true, false, 0.45f, false) == "cd" && GroupAiBandageRules.Trigger(null, true, false, 0.55f, false) == null
                && GroupAiBandageRules.Trigger(null, true, false, 0.55f, true) == "cd" && GroupAiBandageRules.Trigger(null, true, true, 0.2f, false) == null
                && GroupAiBandageRules.Trigger(null, false, false, 0.2f, false) == null
                && GroupAiBandageRules.Safety(2, false, 0.4f) == "use" && GroupAiBandageRules.Safety(1, false, 0.4f) == "wait:nearest"
                && GroupAiBandageRules.Safety(1, true, 0.4f) == "use" && GroupAiBandageRules.Safety(1, false, 0.2f) == "use"
                && GroupAiBandageRules.Line("f", "salve", "lethal", 0.42f, "lethal", true, 1, false, "use", "extra1", "q:-,e1:salve,e2:-", false,
                        new GroupAiBandageRules.BagCounts(2, 1, 0, 3, 0), 9, false)
                    == "CORE_AI_BANDAGE unit=f item=salve trigger=lethal pool=0.42 stage=lethal bleeding=1 nearest=1 taunted=0 result=use from=extra1 slots=q:-,e1:salve,e2:- bagopt=0 salves=2 herbals=1 heavies=0 lights=3 tick=9"
                && GroupAiBandageRules.Line("f", null, "cd", 0.4f, "light", true, int.MaxValue, false, "none:noslot", null, null, false,
                        new GroupAiBandageRules.BagCounts(0, 2, 1, 0, 0), 3, false)
                    == "CORE_AI_BANDAGE unit=f item=- trigger=cd pool=0.40 stage=light bleeding=1 nearest=-1 taunted=0 result=none:noslot from=- slots=- bagopt=0 salves=0 herbals=2 heavies=1 lights=0 tick=3"
                && GroupAiBandageRules.LostSeconds == 4f && GroupAiBandageRules.LostSecondsFor(GroupAiBandageRules.AidKit) > 7f
                && GroupAiBandageRules.LostSecondsFor("light") == 4f && GroupAiBandageRules.LostReason(true, true, true) == "dead"
                && GroupAiBandageRules.LostReason(false, true, true) == "down" && GroupAiBandageRules.LostReason(false, false, true) == "stun"
                && GroupAiBandageRules.LostReason(false, false, false) == "unknown"
                && GroupAiBandageRules.LostLine("k", "salve", 4.02f, "unknown", "AttackBehaviour", 41340)
                    == "CORE_AI_BANDAGE_LOST unit=k item=salve waited=4.0 reason=unknown behaviour=AttackBehaviour tick=41340",
            "bandages: the party puts a bandage on when nothing else heals or the wound is lethal");
    }
}
