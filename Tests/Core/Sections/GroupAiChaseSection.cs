using DungeonSettlersDelvers.Core;
using static DungeonSettlersDelvers.Core.GroupAiChaseRules;
using static TestKit;

internal static class GroupAiChaseSection
{
    internal static void Run()
    {
        Check(Cells(null, ChaseDefault) == 6 && Cells(null, GatherDefault) == 4 && Cells(0, ChaseDefault) == 1 && Cells(99, GatherDefault) == 20,
            "chase: 6 cells of chase and 4 of gather by default, settings within 1 to 20");
        LargeEnemyFarFromTheGroup();
        Check(Hold(GroupAiRole.Melee, true, 1, 6, 6, false) == null && Hold(GroupAiRole.Shield, true, 1, 7, 6, false) == "far"
                && Hold(GroupAiRole.Melee, true, 1, 7, 6, false) == "far",
            "chase: melee and shield walk to a foe up to 6 cells from the group's middle, not farther");
        Check(Hold(GroupAiRole.Ranged, true, 5, 3, 6, false) == null && Hold(GroupAiRole.Caster, true, 1, 2, 6, false) == "ranged-melee"
                && Hold(GroupAiRole.Ranged, true, 5, 8, 6, false) == "far",
            "chase: ranged and casters walk only into reach of a ranged skill, never into melee, and not beyond the chase cells");
        Check(Hold(GroupAiRole.Heal, true, 1, 1, 6, false) == "healer-melee" && Hold(GroupAiRole.Heal, true, 5, 3, 6, false) == null
                && Hold(GroupAiRole.Heal, true, 5, 8, 6, false) == "far" && Hold(GroupAiRole.Heal, false, 5, 9, 6, false) == null
                && Hold(GroupAiRole.Melee, false, 1, 9, 6, false) == null,
            "chase: a heal role walks toward a foe only into reach of a ranged skill, never into melee; a walk to a comrade stays as before");
        Check(Hold(GroupAiRole.Melee, true, 1, 14, 6, true) == null && Hold(GroupAiRole.Shield, true, 1, 14, 6, true) == null
                && Hold(GroupAiRole.Ranged, true, 7, 14, 6, true) == null && Hold(GroupAiRole.Caster, true, 5, 14, 6, true) == null
                && Hold(GroupAiRole.Heal, true, 5, 14, 6, true) == null,
            "chase: a target in the skill's reach is never held, however far from the group's middle");
        Check(Hold(GroupAiRole.Shield, true, 1, 13, 6, false, true) == null && Hold(GroupAiRole.Caster, true, 1, 2, 6, false, true) == null
                && Hold(GroupAiRole.Heal, true, 1, 1, 6, false, true) == null && Hold(GroupAiRole.Ranged, true, 7, 13, 6, false, true) == null
                && Hold(GroupAiRole.Shield, true, 1, 13, 6, false, false) == "far" && Hold(GroupAiRole.Caster, true, 1, 2, 6, false, false) == "ranged-melee",
            "chase: the player's order lifts far, ranged-melee and healer-melee");
        var order = NextOrder(null, true, OrderTarget(true, true, true, "foe"), false, false, false);
        Check(Ordered(order, "foe") && !Ordered(order, "other") && !Ordered(null, "foe"), "chase: only the ordered target is let through, another stays held");
        Check(OrderTarget(true, true, true, "foe") == "foe" && OrderTarget(true, false, true, "foe") == null && OrderTarget(true, true, false, "ally") == null,
            "chase: an order is the player's attack task on a foe; a move or a task on a comrade is none");
        Check(OrderTarget(false, true, true, "foe") == null, "chase: a taunt's forced target is no order");
        Check(NextOrder(Ordering(), true, null, false, false, false) == null && NextOrder(Ordering(), true, "other", false, false, false)?.Target == "other",
            "chase: a new attack order replaces the old, before the fight a move ends it");
        Check(NextOrder(Ordering(), true, null, false, true, false)?.Target == "foe", "chase: a move right after the attack order of a running fight leaves it, in the pause too");
        var inFight = NextOrder(Ordering(), false, null, false, true, false);
        Check(NextOrder(inFight, true, null, false, false, false)?.Target == "foe" && NextOrder(inFight, true, "other", false, false, false)?.Target == "other"
                && NextOrder(NextOrder(inFight, true, null, false, false, false), false, null, false, false, true) == null
                && NextOrder(null, true, null, false, true, false) == null,
            "chase: in a fight a move, an item or a heal leaves the ordered target, until it dies, another is ordered or the fight ends");
        Check(NextOrder(Ordering(), false, null, true, false, false) == null, "chase: the order ends with its target's death");
        Buildings();
        var fought = NextOrder(Ordering(), false, null, false, true, false);
        Check(fought.Fought && NextOrder(fought, false, null, false, false, true) == null && NextOrder(Ordering(), false, null, false, false, true)?.Target == "foe",
            "chase: the order ends with the end of a fight the member fought, not before its fight began");
        Check(OrderedFirst(order, false, new[] { "other", "foe" }) == "foe" && OrderedFirst(null, false, new[] { "foe" }) == null,
            "target: the enemy the player ordered comes before the choice of the group AI, without an order the choice stays");
        Check(OrderedFirst(order, true, new[] { "other", "foe" }) == null && OrderedFirst(order, false, new[] { "other" }) == null,
            "target: a taunt comes before the order, and an ordered enemy that is gone leaves the choice as it is");
        Check(AddFirst("boss", "boss", false) && !AddFirst("boss", "boss", true) && !AddFirst("add", "boss", false),
            "target: an add comes before the boss unless the player ordered the boss");
        Check(GroupAiChaseRules.MayAim("foe", "foe") && !GroupAiChaseRules.MayAim("foe", "other") && GroupAiChaseRules.MayAim(null, "other"),
            "target: while an order stands the tank turns to no other enemy to help");
        Check(GroupAiChaseRules.HelpsInPlace(false, false) && GroupAiChaseRules.HelpsInPlace(false, true) && GroupAiChaseRules.HelpsInPlace(true, true) && !GroupAiChaseRules.HelpsInPlace(true, false),
            "target: help from where the tank stands follows the one switch, only while an order stands");
        Check(GroupAiFormationRules.IdleHandRelease(true, false, 60f) == null && GroupAiFormationRules.IdleHandRelease(true, true, 0f) == null
                && GroupAiFormationRules.IdleHandRelease(false, true, 0f) == "foe-gone" && GroupAiFormationRules.IdleHandRelease(false, false, 5f) == "no-fight"
                && GroupAiFormationRules.IdleHandRelease(false, false, 4.9f) == null,
            "chase: out of a fight a standing order keeps the hand; without one it goes with its foe or after 5 s as before");
        Check(GroupAiFormationRules.HeldByPlayer(false, true) && GroupAiFormationRules.HeldByPlayer(true, false) && !GroupAiFormationRules.HeldByPlayer(false, false),
            "chase: a member with a standing order is not free for the formation, as one placed by hand");
        Check(GroupAiRoleRules.GathersBack(true, false, false) && !GroupAiRoleRules.GathersBack(true, false, true) && !GroupAiRoleRules.GathersBack(true, true, false)
                && !GroupAiRoleRules.GathersBack(false, false, false),
            "chase: a gathering leader is not sent back while the player's order of it stands");
        Check(GroupAiRoleRules.BackWaits(true, true, false) && !GroupAiRoleRules.BackWaits(true, false, false)
                && !GroupAiRoleRules.BackWaits(false, true, false) && !GroupAiRoleRules.BackWaits(true, true, true),
            "chase: a leader held in place waits with its walk back until it can walk, an order of the player ends that");
        var own = new OwnTasks();
        bool Take(IntPtr task, float now) => own.Take(task, now, out _);
        own.Add(new IntPtr(11), "a", 5f);
        own.Add(new IntPtr(12), "a", 5f);
        Check(Take(new IntPtr(11), 5f) && Take(new IntPtr(12), 5.02f) && !Take(new IntPtr(11), 5.02f) && !Take(new IntPtr(13), 5.02f)
                && !Take(IntPtr.Zero, 5.02f),
            "chase: both of Core's orders in one tick are Core's; each is taken out once it passed, a later task is the player's");
        for (var i = 1; i <= OwnTasks.Cap + 1; i++) own.Add(new IntPtr(100 + i), "a", 6f);
        Check(own.Count == OwnTasks.Cap && !Take(new IntPtr(101), 6f) && Take(new IntPtr(102), 6f) && Take(new IntPtr(100 + OwnTasks.Cap + 1), 6f),
            "chase: Core's own tasks keep at most their cap, the oldest goes first");
        own.Clear();
        own.Add(new IntPtr(21), "a", 7f);
        own.Add(new IntPtr(22), "a", 7f);
        Check(Take(new IntPtr(21), 8f) && !Take(new IntPtr(22), 8.1f) && own.Count == 0,
            "chase: Core's own task that never passed is forgotten after a second");
        Check(Hold(GroupAiRole.Caster, true, 1, 2, 6, true) == null && Hold(GroupAiRole.Heal, true, 1, 1, 6, true) == null,
            "chase: the walk into melee is held only as a walk");
        Check(InReach(7, 7) && !InReach(8, 7) && InReach(1, 0) && !InReach(2, 1)
                && Hold(GroupAiRole.Ranged, true, 7, 8, 6, InReach(7, 7)) == null && Hold(GroupAiRole.Ranged, true, 7, 8, 6, InReach(8, 7)) == "far",
            "chase: the reach is the game's, one cell beyond it is a walk, held like any other");
        var refused = new CastRefusal { Skill = "rain", Target = "foe", At = 10f };
        Check(SkillRefused(refused, "rain", 13f) && !SkillRefused(refused, "rain", 13.1f) && !SkillRefused(refused, "shot", 11f)
                && !SkillRefused(refused, "rain", 9f) && !SkillRefused(null, "rain", 11f),
            "chase: a refused skill counts for the cancel seconds, for that skill alone");
        Check(Blocks(refused, "foe", false, 12f) && !Blocks(refused, "foe", true, 12f) && !Blocks(refused, "other", false, 12f) && !Blocks(refused, "foe", false, 14f),
            "chase: a held cast blocks its target while the skill does not reach it");
        Check(Blocks(new CastRefusal { Skill = "rain", Target = "foe", At = 10f, Stuck = true }, "foe", true, 12f),
            "chase: a stuck cast blocks its target even in reach");
        var foes = new[] { ("foe", 3), ("other", 9) };
        Check(SlotRefused(refused, "rain", 7, foes, 11f) && !SlotRefused(refused, "shot", 7, foes, 11f) && !SlotRefused(refused, "rain", 7, foes, 14f),
            "chase: a refused skill with no other foe in reach leaves the choice");
        Check(!SlotRefused(refused, "rain", 9, foes, 11f), "chase: a refused skill stays free for another foe it reaches");
        Check(Stuck(Watching()) && Watching().Decisions == 13, "chase: one choice coming back for 2 seconds without a cast is stuck");
        Check(!Stuck(Step(null, "rain", "foe", (1, 1), 0f)), "chase: a first choice is not stuck");
        CastWatch quick = null;
        for (var i = 0; i < 20; i++) quick = Step(quick, "rain", "foe", (1, 1), i * 0.05f);
        Check(!Stuck(quick), "chase: many decisions within less than 2 seconds are not stuck yet");
        CastWatch slow = null;
        for (var i = 0; i < 4; i++) slow = Step(slow, "rain", "foe", (1, 1), i * 0.9f);
        Check(!Stuck(slow) && slow.Last - slow.Since >= StuckSeconds, "chase: a few decisions over 2 seconds are not stuck");
        Check(!Stuck(Step(Watching(), "rain", "foe", (1, 2), 3.2f)) && !Stuck(Step(Watching(), "rain", "other", (1, 1), 3.2f)) && !Stuck(Step(Watching(), "shot", "foe", (1, 1), 3.2f)),
            "chase: a step, another target or another skill starts the count over");
        Check(!Stuck(Step(Watching(), "rain", "foe", (1, 1), 4.1f)), "chase: a long cast between two choices starts the count over");
        Check(RefusalLine("u", "Ranged", "SKILL_ArrowRain", "foe", "far", 5, 7, 9, 4, 12)
                == "CORE_AI_CAST_REJECTED unit=u role=Ranged skill=SKILL_ArrowRain target=foe reason=far distance=5 range=7 fromMiddle=9 count=4 tick=12",
            "chase: the refused cast's line names skill, target, reason, cells and count");
        Check(Gather((10, 10), (14, 10), 4) == null && Gather((10, 10), (15, 10), 4) == (15, 10),
            "chase: idle without a formation the member stands within 4 cells of the middle, farther it walks back to it");
        Check(Middle(new[] { (0, 0), (4, 2), (2, 7) }) == (2, 3) && Middle(System.Array.Empty<(int, int)>()) == null,
            "chase: the middle is the members' mean cell, none without members");
        Check(ChaseLine("u", "Melee", "hold", "far", 7, 9) == "CORE_AI_CHASE unit=u role=Melee step=hold reason=far fromMiddle=7 tick=9"
                && GatherLine("u", (1, 2), (5, 6), 9) == "CORE_AI_IDLE_GATHER unit=u from=1,2 to=5,6 tick=9",
            "chase: the lines name unit, role, step, reason and cells");
        own.Clear();
        own.Add(new IntPtr(31), "a", 9f);
        own.Add(new IntPtr(32), "b", 9f);
        Check(own.Displace("a") && !own.Displace("c"), "chase: the player's order displaces what Core sent the same unit and has not passed yet");
        own.Add(new IntPtr(33), "a", 9f);
        Check(own.Take(new IntPtr(31), 9f, out var gone) && gone && own.Take(new IntPtr(32), 9f, out var other) && !other
                && own.Take(new IntPtr(33), 9f, out var later) && !later,
            "chase: a displaced order does not pass, one of another unit and one sent after the player's order do");
    }

    // The player's order at a hostile building.
    private static void Buildings()
    {
        string Read(string file) => File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file));
        string Body(string file, string method) => PatchPlanSection.MethodBody(Read(file), method) ?? "";
        Check(GroupAiChaseRules.StrikesBuilding(false, false) && !GroupAiChaseRules.StrikesBuilding(true, false) && !GroupAiChaseRules.StrikesBuilding(false, true),
            "building: the member goes for the ordered one, not under a taunt and not while it does not get there");
        Check(GroupAiBuildingRules.StrikesOnly(GroupAiRole.Melee, true) && GroupAiBuildingRules.StrikesOnly(GroupAiRole.Ranged, true) && GroupAiBuildingRules.StrikesOnly(GroupAiRole.Caster, true)
                && !GroupAiBuildingRules.StrikesOnly(GroupAiRole.Shield, true) && !GroupAiBuildingRules.StrikesOnly(GroupAiRole.Heal, true) && !GroupAiBuildingRules.StrikesOnly(GroupAiRole.Melee, false),
            "building: a damage dealer uses the basic attack alone, a tank and a healer keep their tasks");
        Check(Body("GroupAiChase.cs", "internal static void NoteOrder(").Contains("IsFoe(target) || GroupAiBuildings.IsHostile(target)", StringComparison.Ordinal)
                && Body("GroupAiChase.cs", "private static IEntity FoeOf(").Contains("GroupAiBuildings.Find(target)", StringComparison.Ordinal)
                && Body("GroupAiChase.cs", "internal static IEntity OrderedTarget(").Contains("foe == null || GroupAiBuildings.IsGone(foe)", StringComparison.Ordinal),
            "building: the attack order on a hostile building stands until the building is gone");
        var target = Body("GroupAiPatches.cs", "private static void Choose(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)");
        Check(target.IndexOf("GroupAiBuildings.Target(owner, skill)", StringComparison.Ordinal) > target.IndexOf("GroupAiZoneLock.RetargetFromOwn(", StringComparison.Ordinal)
                && Body("GroupAiPlayerHand.cs", "internal static bool TakesTarget(").Contains("GroupAiChase.OrderedBuilding(owner,", StringComparison.Ordinal),
            "building: the order comes after every other choice of the target, and in the player's hand too");
        Check(target.IndexOf("GroupAiBuildings.Ordered(__instance, skill, byRole) ?? GroupAiBuildings.Rock(", StringComparison.Ordinal) is var last && last > target.IndexOf("GroupAiTacRoles.Target(", StringComparison.Ordinal)
                && last < target.IndexOf("GroupAiPolicy.SituationFor(__instance)", StringComparison.Ordinal),
            "building: without the group AI the order comes last too, before a rock the member chose by itself");
        var ordered = Body("GroupAiBuildings.cs", "internal static IEntity Ordered(");
        Check(new[] { "GroupAiFormation.Leads(", "GroupAiGate.Open(decide)", "GroupAiPolicy.KeepsSeed(owner, skill)", "!OnFoes(skill)", "GroupAiChase.OrderedFoe(" }.All(part => ordered.Contains(part, StringComparison.Ordinal)),
            "building: without the group AI only for the formation's member, for a skill on enemies, and a planned seed stays with the hurt one");
        var noRoom = Body("GroupAiBuildings.cs", "internal static bool NoRoom(");
        Check(Read("GroupAiBuildings.cs").Contains("Builds(skill) && target != null && CoreGame.InMap is { } inMap && IsHostile(target)", StringComparison.Ordinal)
                && Read("GroupAiPatches.cs").Contains("if (GroupAiBuildings.Refuses(skill, __result) && GroupAiBuildings.Turns(__instance._owner)) __result = GroupAiBuildings.Instead(__instance, skill);", StringComparison.Ordinal),
            "building: a skill that puts up a building goes to the nearest enemy it reaches, never to the cell of another building");
        Check(noRoom.Contains("Refuses(skill, target) && Instead(decide, skill) == null", StringComparison.Ordinal)
                && Read("GroupAiLedArea.cs").Contains("GroupAiBuildings.NoRoom(decide, skill)) return null;", StringComparison.Ordinal)
                && Read("GroupAiPriority.cs").Contains("GroupAiBuildings.NoRoom(decide, CombatDataManager.Instance?.GetActiveSkillData(key))) result = \"building\"", StringComparison.Ordinal),
            "building: with no enemy in reach such a skill gives way to the next one, on the bar and on a priority place");
        Check(GroupAiChaseRules.LooksAtOrder(true, false) && GroupAiChaseRules.LooksAtOrder(false, true) && !GroupAiChaseRules.LooksAtOrder(false, false),
            "order: without the group AI the way to the ordered target is looked at for a member of the formation only");
        Check(GroupAiChaseRules.BackToOrdered(false, false, false) && !GroupAiChaseRules.BackToOrdered(false, true, false) && !GroupAiChaseRules.BackToOrdered(false, false, true)
                && GroupAiChaseRules.BackToOrdered(true, true, true),
            "order: without the group AI a member goes back to the ordered enemy, after its role's own target and the enemies beside its cell");
        Check(ordered.IndexOf("GroupAiChase.OrderedTarget(owner)", StringComparison.Ordinal) is var asked && asked > 0
                && asked < ordered.IndexOf("GroupAiChaseRules.BackToOrdered(", StringComparison.Ordinal) && !ordered.Contains("PlayerOf", StringComparison.Ordinal)
                && target.IndexOf("GroupAiPolicy.Plans(", StringComparison.Ordinal) is var plan && plan > 0 && plan < target.IndexOf("GroupAiTacRoles.Target(", StringComparison.Ordinal),
            "order: that holds without a role too, and the role's target is asked for before it is used up");
    }

    private static PlayerOrder Ordering() => NextOrder(null, true, "foe", false, false, false);

    private static CastWatch Watching()
    {
        CastWatch watch = null;
        for (var i = 0; i <= 12; i++) watch = Step(watch, "rain", "foe", (1, 1), 1f + i * 2f / 12f);
        return watch;
    }

    // An enemy three cells wide and two high; the member stands at its edge, two cells from the one the enemy stands on.
    static void LargeEnemyFarFromTheGroup()
    {
        var at = (X: 451, Y: 143);
        var holds = new[] { (450, 143), (451, 143), (452, 143), (450, 144), (451, 144), (452, 144) };
        string Why((int X, int Y) from)
        {
            var cell = GroupAiFormationRules.StrikeCell(from, at, holds);
            return Hold(GroupAiRole.Melee, true, 1, 10, 6, InReach(GroupAiRules.Distance(from.X, from.Y, cell.X, cell.Y), 1));
        }
        Check(Why((449, 143)) == null && Why((453, 144)) == null && Why((449, 145)) == null,
            "chase: a member at the edge of a large enemy strikes, however far the group is");
        Check(Why((448, 143)) == "far", "chase: one cell off that edge it does not walk there far from the group");
    }
}
