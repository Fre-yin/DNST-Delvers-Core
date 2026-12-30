using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiBandagesSection
{
    internal static void Run()
    {
        QuickSlotBandages();
        ShiftTwins();
        KitOnOtherWatch();
        UnusedComesBack();
        Aftercare();
        Formation();
        Priority();
        HotbarReader();
        GroupAiTexts();
    }

    static void ShiftTwins()
    {
        const int q = 113, e = 101, z = 122, item = 60, rotate = 57, extra = 12101, other = 42;
        var slots = new HashSet<int> { item, 12101, 12102 };
        var index = new List<ShiftTwinRules.Entry>
        {
            new(q, true, 0, new[] { rotate, item }),
            new(e, true, 0, new[] { extra }),
            new(e, true, ShiftTwinRules.LeftShift, new[] { other }),
            new(z, true, 0, new[] { other }),
            new(q, true, 306, new[] { other })
        };
        var twins = ShiftTwinRules.Plan(index, slots);
        Check(twins.Count == 3
                && twins.Any(t => t.Key == q && t.Modifier == ShiftTwinRules.LeftShift && t.Down && t.Types.SequenceEqual(new[] { item }))
                && twins.Any(t => t.Key == q && t.Modifier == ShiftTwinRules.RightShift && t.Types.SequenceEqual(new[] { item }))
                && twins.Any(t => t.Key == e && t.Modifier == ShiftTwinRules.RightShift && t.Types.SequenceEqual(new[] { extra }))
                && !twins.Any(t => t.Key == e && t.Modifier == ShiftTwinRules.LeftShift) && !twins.Any(t => t.Key == z),
            "shift twin: the quick slot key and the hotbar's extra item key gain Shift for the item slot only; a player's Shift binding stays, other keys none");
        Check(ShiftTwinRules.Plan(new List<ShiftTwinRules.Entry> { new(ShiftTwinRules.LeftShift, true, 0, new[] { item }) }, slots).Count == 0
                && ShiftTwinRules.Plan(null, slots).Count == 0 && ShiftTwinRules.Plan(index, new HashSet<int>()).Count == 0
                && ShiftTwinRules.Plan(index.Concat(twins).ToList(), slots).Count == 0,
            "shift twin: a Shift key gets no twin, nothing without slots, and a second rebuild adds nothing twice");
        Check(ShiftTwinRules.Line(twins) == "CORE_SHIFT_TWIN added=3 keys=113+101" && ShiftTwinRules.Line(new List<ShiftTwinRules.Entry>()) == "CORE_SHIFT_TWIN added=0 keys=-",
            "shift twin: the log line");
    }

    static void QuickSlotBandages()
    {
        var salveOnQ = new[] { "salve", null, null };
        var herbalOnExtra = new[] { null, null, "herbal" };
        var both = new[] { "herbal", "salve", null };
        var none = new string[3];
        Check(GroupAiBandageRules.FromBagKey == "groupai.bandagesfrombag"
                && GroupAiBandageRules.Want(true, 0.9f) == "salve" && GroupAiBandageRules.Want(false, 0.49f) == "salve"
                && GroupAiBandageRules.Want(false, 0.5f) == "herbal" && GroupAiBandageRules.Want(false, 0.8f) == "herbal",
            "bandages: the kind follows the situation");
        Check(GroupAiBandageRules.Ready("salve", salveOnQ, 1, false) && !GroupAiBandageRules.Ready("salve", salveOnQ, 0, false)
                && !GroupAiBandageRules.Ready("herbal", salveOnQ, 3, false) && GroupAiBandageRules.Ready("herbal", salveOnQ, 3, true)
                && GroupAiBandageRules.Ready("herbal", herbalOnExtra, 1, false) && !GroupAiBandageRules.Ready("salve", null, 2, false)
                && GroupAiBandageRules.Ready("salve", null, 2, true),
            "bandages: a bandage is ready on a quick slot, from the bag only with the option");
        Check(Pick("salve", true, "salve", "herbal") == "salve" && Pick("herbal", true, "salve", "herbal") == "herbal"
                && Pick("salve", true, "herbal") == "herbal" && Pick("herbal", true, "salve") == "salve"
                && Pick("salve", true) == null && Pick("herbal", true) == null
            && GroupAiBandageRules.Want(true, 0.9f, true) == "aidkit" && GroupAiBandageRules.Want(true, 0.9f, false) == "salve"
            && GroupAiBandageRules.Want(false, 0.8f, false) == "herbal"
            && Pick("aidkit", true, "aidkit", "salve", "herbal") == "aidkit" && Pick("aidkit", true, "salve", "herbal") == "salve"
            && Pick("aidkit", true, "herbal") == "herbal" && Pick("aidkit", true) == null
            && Pick("salve", true, "aidkit") == null && Pick("herbal", true, "aidkit", "herbal") == "herbal"
            && GroupAiBandageRules.KindOf("ITEM_AidKit") == "aidkit" && GroupAiBandageRules.KindOf(BandageText.SalveItemKey) == "salve"
            && GroupAiBandageRules.Line("u", "aidkit", "lethal", 0.2f, "lethal", false, 3, false, "use", "q", "q:aidkit", false,
                new GroupAiBandageRules.BagCounts(1, 0, 0, 0, 2), 9, true).EndsWith(" tick=9 kits=2"),
            "bandages: the other kind stands in, both ways");
        Check(Pick("salve", true, "heavy", "light") == "heavy" && Pick("herbal", true, "light") == "light"
                && Pick("aidkit", true, "heavy") == "heavy" && Pick("salve", true, "herbal", "heavy") == "herbal"
                && Pick("salve", false, "heavy", "light") == null
                && GroupAiBandageRules.KindOf(BandageText.HeavyItemKey) == "heavy" && GroupAiBandageRules.KindOf(BandageText.LightItemKey) == "light",
            "bandages: heavy before light as the last stand-in, only on an open wound");
        Check(GroupAiBandageRules.Pick(GroupAiBandageRules.Want(false, 0.8f),
                    kind => GroupAiBandageRules.Ready(kind, salveOnQ, kind == "salve" ? 1 : 2, false), true) == "salve",
            "bandages: no salve is kept back");
        Check(GroupAiBandageRules.From("salve", salveOnQ) == "q" && GroupAiBandageRules.From("herbal", herbalOnExtra) == "extra2"
                && GroupAiBandageRules.From("salve", both) == "extra1" && GroupAiBandageRules.From("salve", none) == "bag"
                && GroupAiBandageRules.From("herbal", null) == "bag"
                && GroupAiBandageRules.Slots(both) == "q:herbal,e1:salve,e2:-" && GroupAiBandageRules.Slots(null) == "q:-,e1:-,e2:-"
                && GroupAiBandageRules.NoneReason(1, false) == "none:noslot" && GroupAiBandageRules.NoneReason(0, false) == "none"
                && GroupAiBandageRules.NoneReason(3, true) == "none"
                && GroupAiBandageRules.KindOf(BandageText.HerbalItemKey) == "herbal"
                && GroupAiBandageRules.KindOf("ITEM_Ointment") == null && GroupAiBandageRules.KindOf("") == null
                && GroupAiBandageRules.KindOf(null) == null
                && new GroupAiBandageRules.BagCounts(1, 2, 3, 4, 5).Bandages == 10,
            "bandages: where the bandage comes from, the slots in the log, why none");
    }

    static void Aftercare()
    {
        const double life = 200;
        string Care(WoundRules.Stage stage, double buffer, bool stacks, params string[] ready)
            => GroupAiAftercareRules.Pick(stage, buffer, life, stacks, kind => Array.IndexOf(ready, kind) >= 0);
        var all = new[] { "aidkit", "salve", "herbal", "heavy", "light" };
        Check(Care(WoundRules.Stage.Light, 20, false, all) == "light" && Care(WoundRules.Stage.Deep, 21, false, all) == "heavy"
                && Care(WoundRules.Stage.Deep, 40, false, all) == "heavy" && Care(WoundRules.Stage.Deep, 41, false, all) == "herbal"
                && Care(WoundRules.Stage.Light, 20, false, "salve", "herbal") == "herbal" && Care(WoundRules.Stage.Heavy, 60, false, "light") == "light",
            "aftercare: the smallest bandage that covers the blood loss (light to 10 %, heavy to 20 % of the whole health), then the next");
        Check(Care(WoundRules.Stage.Fatal, 300, false, all) == "aidkit" && Care(WoundRules.Stage.Fatal, 300, false, "herbal", "salve") == "salve"
                && Care(WoundRules.Stage.Light, 5, true, all) == "herbal" && Care(WoundRules.Stage.Light, 5, true, "light") == "light"
                && Care(WoundRules.Stage.Light, 5, false) == null && GroupAiAftercareRules.Pick(WoundRules.Stage.Light, 5, 0, false, _ => true) == "herbal",
            "aftercare: a lethal wound wants the aid kit, else the salve; running stacks a bandage of first aid; no health known, the two of first aid");
        Check(Care(WoundRules.Stage.Heavy, 60, false, all) == "salve" && Care(WoundRules.Stage.Heavy, 60, true, all) == "salve"
                && Care(WoundRules.Stage.Heavy, 60, false, "light", "heavy", "herbal") == "herbal" && Care(WoundRules.Stage.Heavy, 60, true, "heavy", "herbal") == "herbal"
                && Care(WoundRules.Stage.Heavy, 60, false, "light", "heavy") == "heavy" && Care(WoundRules.Stage.Heavy, 60, false, "aidkit") == null,
            "aftercare: a heavy wound wants the salve, which closes it, else the herbal bandage");
        var lost = 90.0;
        var used = new List<string>();
        while (lost > 0 && used.Count < 5)
        {
            var stageNow = WoundRules.StageOf(lost, life);
            used.Add(Care(stageNow, lost, false, "herbal"));
            lost = BandageRules.BufferAfter(stageNow, BandageRules.Kind.Herbal, lost, life, false);
        }
        Check(used.SequenceEqual(new[] { "herbal", "herbal" }), "aftercare: without a salve two herbal bandages one after the other close a heavy wound");
        var units = new List<(WoundRules.Stage Stage, double Buffer)>
            { (WoundRules.Stage.Light, 30), (WoundRules.Stage.Fatal, 10), (WoundRules.Stage.Light, 50), (WoundRules.Stage.Heavy, 5) };
        units.Sort(GroupAiAftercareRules.Urgency);
        Check(units.SequenceEqual(new[] { (WoundRules.Stage.Fatal, 10.0), (WoundRules.Stage.Heavy, 5.0), (WoundRules.Stage.Light, 50.0), (WoundRules.Stage.Light, 30.0) })
                && GroupAiAftercareRules.Quiet(13f, 10f) && !GroupAiAftercareRules.Quiet(12.9f, 10f),
            "aftercare: the higher stage first, then the greater blood loss; only 3 s after the last combat");
        Check(GroupAiAftercareRules.Line("u", "light", "light", 12.04, 0.8f, "use", "q", 7)
                    == "CORE_AI_AFTERCARE unit=u item=light stage=light buffer=12.0 pool=0.80 result=use from=q tick=7"
                && GroupAiAftercareRules.Line("u", null, "deep", 3, 0.5f, "none:noslot", null, 8).Contains(" item=- ")
                && GroupAiAftercareRules.DoneLine(12.5f, 3) == "CORE_AI_AFTERCARE_DONE seconds=12.5 used=3",
            "aftercare: one line per order or reason, one when no party unit bleeds any more");
        bool Closes(WoundRules.Stage stage, double buffer, bool bleeding = false) => GroupAiBandageRules.ClosesByItself(stage, buffer, bleeding);
        Check(Closes(WoundRules.Stage.Light, 0.5) && Closes(WoundRules.Stage.Light, 1) && !Closes(WoundRules.Stage.Light, 1.1) && !Closes(WoundRules.Stage.Light, 0.5, bleeding: true)
                && !Closes(WoundRules.Stage.Deep, 0.5) && !Closes(WoundRules.Stage.Heavy, 0.5) && !Closes(WoundRules.Stage.Fatal, 0.5) && !Closes(WoundRules.Stage.None, 0),
            "aftercare: it leaves a light wound with its last point to close by itself, never a running bleeding and never a lethal wound");
        var rest = 0.0;
        Check(WoundRules.Drain(WoundRules.Stage.Light, false, 3.0, ref rest) >= GroupAiBandageRules.LastPoint, "aftercare: that last point is gone after three seconds");
        bool Heals(WoundRules.Stage stage, double buffer, double missing, double left, bool bleeding = false)
            => GroupAiAftercareRules.HealCloses(stage, buffer, 380, missing, left, bleeding);
        Check(Heals(WoundRules.Stage.Light, 3.5, 0, 75.9) && Heals(WoundRules.Stage.Light, 90, 0, 100) && !Heals(WoundRules.Stage.Light, 91, 0, 100)
                && Heals(WoundRules.Stage.Deep, 80, 0, 100) && !Heals(WoundRules.Stage.Deep, 81, 0, 100) && !Heals(WoundRules.Stage.Heavy, 71, 0, 100),
            "aftercare: no second bandage while the running heal, weakened by the wound's stage, closes the wound");
        Check(Heals(WoundRules.Stage.Light, 40, 50, 100) && !Heals(WoundRules.Stage.Light, 40, 51, 100) && Heals(WoundRules.Stage.Light, 90, -1, 100),
            "aftercare: the heal fills the missing health first, only the rest takes the blood loss");
        Check(!Heals(WoundRules.Stage.Light, 3.5, 0, 0) && !Heals(WoundRules.Stage.Light, 3.5, 0, 75.9, bleeding: true) && !Heals(WoundRules.Stage.Fatal, 3.5, 0, 400)
                && !Heals(WoundRules.Stage.None, 0, 0, 100),
            "aftercare: without a running heal, with a running bleeding or a lethal wound it dresses as before");
        var (blood, open, heal) = (65.0, 6.0, 151.8);
        for (var second = 0; second < 12 && blood > 0; second++)
        {
            var (healed, taken) = WoundRules.Heal(WoundRules.StageOf(blood, 380), WoundRules.HealKind.Sourced, heal / 12, 380 - open, 380, WoundRules.HealFactor(WoundRules.StageOf(blood, 380)));
            open = Math.Max(0, open - healed);
            blood -= taken;
        }
        Check(Heals(WoundRules.StageOf(65, 380), 65, 6, heal) && blood <= 0, "aftercare: the heal it waits for closes the wound second by second");
        Check(GroupAiAftercareRules.HealingLine("u", "light", 3.5, 1f, 75.9, -1, 7)
                    == "CORE_AI_AFTERCARE unit=u item=- stage=light buffer=3.5 pool=1.00 result=none:healing from=- tick=7 heal-left=75.9 missing=0.0"
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiAftercare.cs")).Contains("if (leftToHeal.Add(guid))", StringComparison.Ordinal)
                && !File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiBandageUse.cs")).Contains("HealCloses", StringComparison.Ordinal),
            "aftercare: one line per wound names the heal it waits for, and neither a fight nor the player's own bandage asks for it");
        string Source(string file, string head) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), head) ?? "";
        Check(Source("GroupAiAftercare.cs", "private static bool TryDress(").Contains("Closes(unit, stage, buffer) ? GroupAiBandageRules.Closing", StringComparison.Ordinal)
                && !File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiBandageUse.cs")).Contains("ClosesByItself", StringComparison.Ordinal),
            "aftercare: the line names the reason, and neither a fight nor the player's own bandage asks for it");
        var core = FindCoreSourceDirectory();
        var hold = File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs"));
        Check(File.ReadAllText(Path.Combine(core, "GroupAiAftercare.cs")).Contains("if (GroupAiMoveWatch.OnWay(unit, GroupAiPlayerHandRules.FormationWalk)) return false;", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiMoveWatch.cs")).Contains("o.Reason == reason && !Unmoved(unit)", StringComparison.Ordinal),
            "aftercare: no bandage is ordered while the unit walks to its place in the formation; stuck on its cell it is no walk");
        var own = hold.IndexOf("if (GroupAiBandageUse.DressesItself(owner, task)) return null;", StringComparison.Ordinal);
        Check(own >= 0 && own < hold.IndexOf("GroupAiMoveWatch.Stops(owner)) return \"order\";", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiBandageUse.cs")).Contains("task.TargetEntity.Guid == unit.Guid && IsBandage(task.Skill?.Key)", StringComparison.Ordinal),
            "aftercare: a bandage on the unit itself is not cancelled as a step beside Core's walk");
    }

    static void Formation()
    {
        Check(GroupAiFormationRules.Why(false, false, 5f, 4.9f) == GroupAiFormationRules.Reason.Follow
                && GroupAiFormationRules.Why(true, true, 5f, 4.9f) == GroupAiFormationRules.Reason.Start
                && GroupAiFormationRules.Why(true, false, 5f, 4f) == null
                && GroupAiFormationRules.Why(true, false, 6.5f, 4f) == GroupAiFormationRules.Reason.Return
                && GroupAiFormationRules.Why(true, false, 3f, float.NegativeInfinity) == GroupAiFormationRules.Reason.Return,
            "formation: follow out of combat, take the place when the fight starts, back only 2.5 s after the last hit");
        Check(GroupAiFormationRules.NeedsOrder((1, 1), (2, 1), null, false, 0f) && !GroupAiFormationRules.NeedsOrder((2, 1), (2, 1), null, false, 9f)
                && !GroupAiFormationRules.NeedsOrder((1, 1), (2, 1), (2, 1), false, 1.9f) && GroupAiFormationRules.NeedsOrder((1, 1), (2, 1), (3, 1), true, 0f)
                && GroupAiFormationRules.NeedsOrder((1, 1), (2, 1), (2, 1), false, 2f) && !GroupAiFormationRules.NeedsOrder((1, 1), (2, 1), (2, 1), true, 5f)
                && GroupAiFormationRules.InReach(0, 0, 3, -2, 3) && !GroupAiFormationRules.InReach(0, 0, 4, 0, 3)
                && GroupAiFormationRules.InReach(0, 0, 1, 1, 0)
                && GroupAiFormationRules.IsWalk(0, -2) && GroupAiFormationRules.IsWalk(2, 1) && !GroupAiFormationRules.IsWalk(1, -1) && !GroupAiFormationRules.IsWalk(0, 0)
                && GroupAiFormationRules.Line("u", GroupAiFormationRules.Reason.Return, 4, 7, "north") == "CORE_AI_FORMATION unit=u reason=return cell=4,7 facing=north",
            "formation: one order per new place, again 2 s after an order that did not arrive; reach counts diagonal steps as one, at least 1");
        LargeEnemies();
        Check(GroupAiFormationRules.Keeps(true, true, false) && !GroupAiFormationRules.Keeps(true, false, false) && !GroupAiFormationRules.Keeps(false, true, false)
                && GroupAiFormationRules.FreesCell(false, true, false) && !GroupAiFormationRules.FreesCell(false, false, false)
                && !GroupAiFormationRules.FreesCell(true, true, false) && !GroupAiFormationRules.FreesCell(false, false, true),
            "formation: a member switched off neither follows nor holds, and its cell stays taken like the leader's");
        Check(GroupAiFormationRules.FreesCell(true, true, true) && GroupAiFormationRules.FreesCell(true, false, true),
            "formation: the leader's cell counts as free while it walks to a group order's goal");
        Check(GroupAiFormationRules.GoalDone((5, 5), (5, 5), (0, 0), 0, 0f) && GroupAiFormationRules.GoalDone((3, 3), (5, 5), (0, 0), 3, 0f)
                && !GroupAiFormationRules.GoalDone((3, 3), (5, 5), (0, 0), 2, 9f) && !GroupAiFormationRules.GoalDone((0, 0), (5, 5), (0, 0), 9, 2f)
                && GroupAiFormationRules.GoalDone((0, 0), (5, 5), (0, 0), 0, 2.1f),
            "formation: the goal is done on it, after the leader moved and stood 3 looks, or after 2 s when it never moved");
        var south = TacticalFormationRules.Facing.South;
        var sent = ((10, 10), south, (11, 12));
        Func<int, int, bool> open = (_, _) => true;
        Check(GroupAiFormationRules.HoldAside((10, 12), (11, 11), (10, 10), south, sent, open) == (11, 12)
                && GroupAiFormationRules.HoldAside((11, 12), (11, 11), (10, 10), south, sent, (_, _) => false) == (11, 12),
            "formation: a member whose slot is taken keeps the place aside it was sent to");
        Check(GroupAiFormationRules.HoldAside((11, 11), (11, 11), (10, 10), south, sent, open) == null
                && GroupAiFormationRules.HoldAside((10, 12), (11, 11), (10, 9), south, sent, open) == null
                && GroupAiFormationRules.HoldAside((10, 12), (11, 11), (10, 10), TacticalFormationRules.Facing.North, sent, open) == null
                && GroupAiFormationRules.HoldAside((10, 12), (11, 11), (10, 10), south, sent, (_, _) => false) == null,
            "formation: a free slot, a new anchor or direction, or a place aside no longer open lets the new place go");
        Check(SlowWalkTurns() && WiggleAndStepDoNot(),
            "formation: the walk counts from where the leader last stood, so a slow leader turns it; a wiggle or one step does not");
        Func<int, int, bool> freeButLeft = (x, y) => x >= 0;
        Check(GroupAiFormationRules.Unmoved(1, true, (2, 3), (2, 3)) == 2 && GroupAiFormationRules.Unmoved(1, true, (2, 4), (2, 3)) == 0
                && GroupAiFormationRules.Unmoved(3, false, (2, 3), (2, 3)) == 0 && GroupAiFormationRules.Unmoved(0, true, (2, 3), null) == 0
                && GroupAiFormationRules.Aside((0, 0), (0, 2), (_, _) => true) == (0, 1)
                && GroupAiFormationRules.Aside((0, 0), (-3, 0), freeButLeft) == (0, -1)
                && GroupAiFormationRules.Aside((0, 0), (0, 2), (_, _) => false) == null
                && GroupAiFormationRules.Aside((0, 0), (0, 1), (_, _) => true) == null && GroupAiFormationRules.Aside((1, 1), (0, 0), (_, _) => true) == null
                && GroupAiFormationRules.Aside((0, 0), (1, 2), (_, _) => true) != (1, 2)
                && GroupAiFormationRules.AsideLine("u", (1, 2), (1, 3), (1, 4), 2) == "CORE_AI_FORMATION_ASIDE unit=u from=1,2 to=1,3 place=1,4 unmoved=2",
            "formation: after two orders without a step from the same cell the member steps aside to the free neighbour nearest its place");
        Check(GroupAiFormationRules.StaysStill(true, true) && !GroupAiFormationRules.StaysStill(true, false) && !GroupAiFormationRules.StaysStill(false, true)
                && GroupAiFormationRules.IdleLine("u", 4, 7) == "CORE_AI_FORMATION_IDLE unit=u cell=4,7",
            "formation: an idle member of the formation does not wander, one switched off or outside it does");
        Check(GroupAiFormationRules.IdleActionAllowed(true, GroupAiFormationRules.HangAround) && GroupAiFormationRules.IdleActionAllowed(true, GroupAiFormationRules.NoIdle)
                && Enumerable.Range(2, 8).All(type => !GroupAiFormationRules.IdleActionAllowed(true, type) && GroupAiFormationRules.IdleActionAllowed(false, type)),
            "formation: a member that holds its place may only hang around; the game's idle actions that walk away are shut for it alone");
        Check(!GroupAiFormationRules.Keeps(true, true, true) && !GroupAiFormationRules.FreesCell(false, GroupAiFormationRules.Keeps(true, true, true), false),
            "formation: a member lying at near-death gets no order and keeps its cell taken until it stands again");
        Check(GroupAiFormationRules.OpenToFollow(false) && !GroupAiFormationRules.OpenToFollow(true)
                && GroupAiFormationRules.Keeps(GroupAiFormationRules.OpenToFollow(false), true, false)
                && !GroupAiFormationRules.Keeps(GroupAiFormationRules.OpenToFollow(true), true, false),
            "formation: a member with auto attack off follows the leader; one waiting for orders stays where it is");
        const bool autoAttackOff = false, notWaiting = false;
        var kept = GroupAiFormationRules.Keeps(GroupAiFormationRules.OpenToFollow(notWaiting), true, false);
        Check(kept && !GroupAiFormationRules.CoreActs(kept, autoAttackOff) && GroupAiFormationRules.CoreActs(kept, true)
                && !GroupAiFormationRules.CoreActs(false, true),
            "formation: a member with auto attack off follows, but Core neither sends it roaming nor summons again for it");
        Check(GroupAiFormationRules.SummonStep(false, false) == GroupAiFormationRules.SummonDo.Place
                && GroupAiFormationRules.SummonStep(false, true) == GroupAiFormationRules.SummonDo.Place
                && GroupAiFormationRules.SummonStep(true, true) == GroupAiFormationRules.SummonDo.Guard
                && GroupAiFormationRules.SummonStep(true, false) == GroupAiFormationRules.SummonDo.Game,
            "formation: summons take their places out of a fight with or without the group AI; in a fight only the group AI steers them");
        var again = GroupAiFormationRules.ReorderSeconds;
        Check(GroupAiFormationRules.SummonSends(false, (447, 142), (450, 145), true, 0f)
                && !GroupAiFormationRules.SummonSends(true, (450, 145), (450, 145), false, again)
                && !GroupAiFormationRules.SummonSends(true, (447, 142), (450, 145), true, again)
                && !GroupAiFormationRules.SummonSends(true, (447, 142), (450, 145), false, again - 0.5f)
                && GroupAiFormationRules.SummonSends(true, (447, 142), (450, 145), false, again),
            "formation: a summon short of its place is sent again once its order is over and the wait passed; a new cell at once");
        var plan = GroupAiFormationRules.PlanSeconds;
        Check(GroupAiFormationRules.BusyWithOrder(true, 0, false) && GroupAiFormationRules.BusyWithOrder(true, plan, false)
                && GroupAiFormationRules.BusyWithOrder(true, 30, true) && !GroupAiFormationRules.BusyWithOrder(true, plan + 1, false)
                && !GroupAiFormationRules.BusyWithOrder(false, 0, true),
            "formation: a member busy with the player's ordered task (feeding, an item, a cast) stays until it ends, then follows");
        var free = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")), "private static string NotFree(");
        int At(string text) => free.IndexOf(text, StringComparison.Ordinal);
        Check(GroupAiFormationRules.FinishesFeeding(false, true) && !GroupAiFormationRules.FinishesFeeding(true, true) && !GroupAiFormationRules.FinishesFeeding(false, false)
                && At("return \"feeding\"") > At("return \"hand\"") && At("return \"feeding\"") < At("groupOrdered.Contains(guid)") && At("return \"hand\"") > 0,
            "formation: a member the game sent to feed somebody finishes that out of a fight, the player's orders come first");
        var use = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiBandageUse.cs"));
        var puts = PatchPlanSection.MethodBody(use, "internal static bool Puts(") ?? "";
        Check(GroupAiFormationRules.FinishesBandage(false, true) && !GroupAiFormationRules.FinishesBandage(true, true) && !GroupAiFormationRules.FinishesBandage(false, false)
                && At("return \"bandage\"") > At("return \"hand\"") && At("return \"bandage\"") < At("groupOrdered.Contains(guid)")
                && puts.Contains("pending.ContainsKey(", StringComparison.Ordinal) && puts.Contains("IsBandage(", StringComparison.Ordinal)
                && use.Contains("(skill == GroupAiBandageRules.AidKitSkillKey || Bandages.IsOurSkill(skill))", StringComparison.Ordinal),
            "formation: a begun bandage is put on before the member follows, out of a fight only, the player's orders come first");
        Check(new[] { 101, 110, 111, 112, 150, 151, 152, 153 }.All(GroupAiFormationWorkRules.IsWork)
                && !new[] { -1, 0, 1, 7, 10, 15, 16, 102, 103, 113, 120, 130, 140, 154, 160 }.Any(GroupAiFormationWorkRules.IsWork),
            "formation: harvesting, gathering, logging, mining, building and picking up are work, nothing else");
        var pause = GroupAiFormationWorkRules.IdleSeconds;
        Check(GroupAiFormationWorkRules.Stays(false, false, 0) && GroupAiFormationWorkRules.Stays(false, false, pause)
                && !GroupAiFormationWorkRules.Stays(false, false, pause + 0.1f) && !GroupAiFormationWorkRules.Stays(false, false, null)
                && !GroupAiFormationWorkRules.Stays(true, false, 0) && !GroupAiFormationWorkRules.Stays(false, true, 0),
            "formation: a member stays at its work and through the pause after it, not in a fight and not once the leader is sent on");
        Check(At("return GroupAiFormationWorkRules.Why") > At("return \"busy\"") && At("return GroupAiFormationWorkRules.Why") > At("return \"bandage\"")
                && At("return GroupAiFormationWorkRules.Why") < At("groupOrdered.Contains(guid)"),
            "formation: the player's single order comes before the work, an old order of the group after it");
        Check(GroupAiFormationRules.FinishesNeed(false, false, 5) == "eat" && GroupAiFormationRules.FinishesNeed(false, false, 4) == "sleep"
                && new int?[] { null, -1, 0, 1, 3, 6, 15, 101, 150 }.All(type => GroupAiFormationRules.FinishesNeed(false, false, type) == null),
            "formation: a member finishes eating and sleeping before it goes to its place, no other task of the game");
        Check(new[] { 4, 5 }.All(type => GroupAiFormationRules.FinishesNeed(true, false, type) == null && GroupAiFormationRules.FinishesNeed(false, true, type) == null),
            "formation: a fight and the leader sent on call a member away from its meal and its sleep");
        Check(GroupAiFormationRules.LingersAfterNeed(false, false, "eat", 0f) == "eat" && GroupAiFormationRules.LingersAfterNeed(false, false, "sleep", 3f) == "sleep"
                && GroupAiFormationRules.LingersAfterNeed(false, false, "eat", 3.1f) == null && GroupAiFormationRules.LingersAfterNeed(false, false, null, null) == null,
            "formation: after a meal or its sleep a member stays three seconds, for the next one");
        Check(GroupAiFormationRules.LingersAfterNeed(true, false, "eat", 1f) == null && GroupAiFormationRules.LingersAfterNeed(false, true, "eat", 1f) == null,
            "formation: a fight and the leader sent on end that stay at once");
        Check(At("FinishesNeed(fight, leaderLed,") > At("return \"hand\"") && At("FinishesNeed(fight, leaderLed,") > At("return \"busy\"")
                && At("FinishesNeed(fight, leaderLed,") < At("groupOrdered.Contains(guid)"),
            "formation: the player's single order comes before the meal and the sleep, an old order of the group after them");
        Check(GroupAiFormationWorkRules.EndReason(null, false, false, true) == "idle" && GroupAiFormationWorkRules.EndReason("walk", false, false, false) == "walk"
                && GroupAiFormationWorkRules.EndReason(null, true, false, true) == "fight" && GroupAiFormationWorkRules.EndReason(null, false, true, false) == "leader"
                && GroupAiFormationWorkRules.Line("u", false, 151, null, (1, 2), (3, 4), 5) == "CORE_AI_FORMATION_WORK unit=u role=member state=stays type=151 at=1,2 center=3,4 tick=5"
                && GroupAiFormationWorkRules.Line("u", true, null, "idle", (1, 2), (3, 4), 5) == "CORE_AI_FORMATION_WORK unit=u role=leader state=ends why=idle at=1,2 center=3,4 tick=5",
            "formation: staying at work and its end are written with the reason");
        var look = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")), "internal static void OnGameTick(") ?? "";
        Check(look.Contains("fightAnchor?.Cell ?? gatherFrom ?? workAnchor?.Cell ?? follow", StringComparison.Ordinal)
                && look.Contains("fightAnchor = (follow, followFacing)", StringComparison.Ordinal) && look.Contains("fightAnchor ??= (gatherFrom ?? follow, followFacing)", StringComparison.Ordinal)
                && look.Contains("if (fight) GroupAiRoleMoves.BackTo(leaderGuid, anchor)", StringComparison.Ordinal) && look.Contains("LookAtWork(party, leaderGuid, (at.x, at.y), playerLeads, now)", StringComparison.Ordinal),
            "formation: the places stay while the leader works, a fight takes them to the leader and keeps them there when a leading tank steps in");
        Check(!GroupAiFormationRules.BusyWithOrder(true, plan + 1, GroupAiFormationRules.SameTask(false, true))
                && !GroupAiFormationRules.BusyWithOrder(true, plan + 1, GroupAiFormationRules.SameTask(true, false))
                && GroupAiFormationRules.BusyWithOrder(true, plan + 1, GroupAiFormationRules.SameTask(true, true)),
            "formation: after the ordered feeding the member is free again, also while the game runs a later task of the same kind");
        Check(!GroupAiFormationRules.BusyOrder(false, true) && !GroupAiFormationRules.BusyOrder(true, false)
                && GroupAiFormationRules.BusyOrder(false, false),
            "formation: an attack order on a foe makes nobody busy (it holds through the attack order); a walk neither");
        Check(GroupAiFormationRules.SkipLine("u", "wait") == "CORE_AI_FORMATION_SKIP unit=u why=wait"
                && GroupAiFormationRules.LogsSkip(null, "wait") && !GroupAiFormationRules.LogsSkip("wait", "wait")
                && GroupAiFormationRules.LogsSkip("wait", "off") && !GroupAiFormationRules.LogsSkip("wait", null),
            "formation: a skipped follower is written once per reason, again when the reason changes");
        Check(GroupAiFormationRules.DecidesFirst(true, true, true) && !GroupAiFormationRules.DecidesFirst(false, true, true)
                && !GroupAiFormationRules.DecidesFirst(true, false, true) && !GroupAiFormationRules.DecidesFirst(true, true, false),
            "formation: after an order of the player a member in a fight chooses once for itself before it is sent back");
        var core = FindCoreSourceDirectory();
        var formation = File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs"));
        var stance = File.ReadAllText(Path.Combine(core, "GroupAiStance.cs"));
        int Place(string text) => formation.IndexOf(text, StringComparison.Ordinal);
        Check(Place("held.Add(guid);") < Place("var waits = DecidesFirst(unit, guid);") && Place("var waits = DecidesFirst(unit, guid);") < Place("if (places[i] == null || waits || steps || kites || heals) continue;")
                && Place("if (places[i] == null || waits || steps || kites || heals) continue;") < Place("GroupAiPlayerHandRules.FormationWalk)")
                && formation.Contains("&& FoeInReach(unit, GroupAiRoleMoves.ReachOf(guid));", StringComparison.Ordinal),
            "formation: the member stays held while it chooses, and only with an enemy in reach");
        Check(stance.Contains("state.Undecided = !state.OnlyNoted;", StringComparison.Ordinal) && stance.Contains("state.Undecided && !PlayerQuiet(guid)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiPatches.cs")).Contains("GroupAiStance.NoteDecision(__instance._owner);", StringComparison.Ordinal),
            "formation: each order of the player asks for one choice, made at the first one past the player's hand");
        Check(!GroupAiFormationRules.CountsAsChoice(true, true) && GroupAiFormationRules.CountsAsChoice(true, false) && GroupAiFormationRules.CountsAsChoice(false, true)
                && File.ReadAllText(Path.Combine(core, "GroupAiPatches.cs")).Contains("if (GroupAiFormationRules.CountsAsChoice(GroupAiSettings.Enabled, __instance._skillReader?.HasGlobalCooldown() == true))", StringComparison.Ordinal),
            "formation: the choice of any member counts only once its role could choose, not during the global cooldown");
        Check(GroupAiGuardRules.StandsBeside(true, 0, 1, (443, 142), (445, 143)) && !GroupAiGuardRules.StandsBeside(false, 0, 1, (443, 142), (445, 143))
                && !GroupAiGuardRules.StandsBeside(true, 3, 1, (443, 142), (445, 143)) && !GroupAiGuardRules.StandsBeside(true, 0, 2, (443, 142), (445, 143))
                && !GroupAiGuardRules.StandsBeside(true, 0, 1, (440, 142), (445, 143))
                && stance.Contains("state.First = state.Undecided;", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiRoleMoves.cs")).Contains("if (g == null && StandsBeside(s, foe, tauntReach))", StringComparison.Ordinal),
            "tank without taunt: beside the attacker at the end of an order it stays there, within the grid only");
    }

    // A member in its place at (0, 0) and an enemy three cells wide and two high that stands on the middle of its lower row, or a small one.
    static void LargeEnemies()
    {
        (int X, int Y)[] Large(int x, int y) => new[] { (x - 1, y), (x, y), (x + 1, y), (x - 1, y + 1), (x, y + 1), (x + 1, y + 1) };
        bool Stays(int[] ofTask, int[] ofBehaviour)
            => GroupAiFormationRules.StepTarget(ofTask, ofBehaviour) is { } at && !GroupAiFormationRules.InReach(0, 0, at[0], at[1], 1);
        Check(Stays(null, new[] { 2, -1 }) && !Stays(null, new[] { 1, -1 }) && !Stays(new[] { 1, 0 }, new[] { 2, 0 }) && Stays(new[] { 2, 0 }, new[] { 1, 0 }) && !Stays(null, null),
            "in its place: a basic attack that has no target in its task yet is measured to the enemy of the combat behaviour");
        (int X, int Y) Cell(int x, int y) => GroupAiFormationRules.StrikeCell((0, 0), (x, y), Large(x, y));
        bool Reaches(int x, int y, int range = 1) => GroupAiFormationRules.InReach(0, 0, Cell(x, y).X, Cell(x, y).Y, range);
        Check(Reaches(2, 0) && Reaches(-2, 0) && Reaches(0, 1) && Reaches(0, -2) && Reaches(2, 1) && Reaches(-2, -2),
            "in its place: a large enemy beside it is in reach from all four sides and across a corner");
        Check(!Reaches(3, 0) && !Reaches(-3, 0) && !Reaches(0, 2) && !Reaches(0, -3) && Reaches(3, 0, 2) && !Reaches(4, 0, 2),
            "in its place: a large enemy one cell too far away stays out of reach, for a longer reach too");
        var same = true;
        for (var x = -4; x <= 4; x++)
            for (var y = -4; y <= 4; y++)
                same &= GroupAiFormationRules.StrikeCell((0, 0), (x, y), new[] { (x, y) }) == (x, y) && GroupAiFormationRules.StrikeCell((0, 0), (x, y), new[] { (0, 1) }) == (x, y)
                    && GroupAiFormationRules.StrikeCell((0, 0), (x, y), null) == (x, y);
        Check(same, "in its place: an enemy that holds one cell is measured to the cell it stands on, as before");
        Check(GroupAiZoneRules.NearestInReach(0, 0, 1, new[] { Cell(5, 0), Cell(-2, 0) }) == 1, "in its place: the large enemy beside it before one far off");
    }

    static TacticalFormationRules.Facing FacingAfter(TacticalFormationRules.Facing start, params (int X, int Y)[] cells)
    {
        var turn = new TacticalFormationRules.Turn(start);
        var walk = default(GroupAiFormationRules.Walk);
        (int X, int Y)? last = null;
        for (var i = 0; i < cells.Length; i++)
        {
            var (next, moved) = GroupAiFormationRules.Track(walk, cells[i], last);
            walk = next;
            if (moved is { } step)
            {
                var facing = turn.Facing;
                turn = TacticalFormationRules.Next(turn, step.Dx, step.Dy, i * GroupAiFormationRules.LookSeconds);
                if (turn.Facing != facing) walk = GroupAiFormationRules.Restart(cells[i]);
            }
            last = cells[i];
        }
        return turn.Facing;
    }

    static bool SlowWalkTurns()
    {
        var back = TacticalFormationRules.FacingOf(0, -1).Value;
        var ahead = TacticalFormationRules.FacingOf(0, 1).Value;
        return FacingAfter(back, (0, 0), (0, 0), (0, 0), (0, 0), (0, 1), (0, 1), (0, 2), (0, 2), (0, 3), (0, 3), (0, 4), (0, 4)) == ahead
            && FacingAfter(back, (0, 0), (0, 2), (0, 4), (0, 6)) == ahead
            && FacingAfter(ahead, (0, 0), (0, 2), (0, 4), (0, 6), (0, 4), (0, 2)) == back
            && FacingAfter(back, (0, 0), (0, 0), (0, 0), (0, 0), (0, -1), (0, -1), (0, 0), (0, 1), (0, 1), (0, 2), (0, 2), (0, 2)) == ahead
            && FacingAfter(back, (2, 0), (2, 0), (2, 0), (2, 0), (1, 0), (0, 0), (0, 1), (0, 2), (0, 3), (0, 4)) == ahead
            && FacingAfter(ahead, (0, 0), (0, 0), (0, 0), (0, 0), (1, -1), (0, -2), (1, -3), (0, -4)) == back
            && FacingAfter(back, (0, 0), (0, 0), (0, 0), (0, 0), (0, 1), (0, 2), (0, 3), (0, 3)) == ahead
            && FacingAfter(back, (0, 0), (0, 0), (0, 0), (0, 0), (0, 1), (0, 2), (0, 2), (0, 2)) == back;
    }

    static bool WiggleAndStepDoNot()
    {
        var north = TacticalFormationRules.FacingOf(0, -1).Value;
        return FacingAfter(north, (0, 0), (0, 0), (0, 0), (0, 0), (1, 0), (1, 0), (1, 0), (1, 0)) == north
            && FacingAfter(north, (0, 0), (1, 0), (0, 0), (1, 0), (0, 0), (1, 0)) == north
            && FacingAfter(north, (0, 0), (0, -2), (0, -4), (0, -6), (1, -6), (1, -6)) == north;
    }

    static void Priority()
    {
        var places = new[] { "SKILL_A", "", GroupAiHealerSeedRules.SeedSkill };
        Check(GroupAiPriorityRules.Order(places, false).SequenceEqual(new[] { 0, 2 })
                && GroupAiPriorityRules.Order(places, true).SequenceEqual(new[] { 2, 0 })
                && GroupAiPriorityRules.Order(new[] { LifebloomRules.SkillKey, GroupAiHealerSeedRules.SeedSkill, "SKILL_B" }, true).SequenceEqual(new[] { 0, 1, 2 })
                && GroupAiPriorityRules.Order(new[] { "", "", "" }, true).Count == 0 && GroupAiPriorityRules.Order(null, false).Count == 0
                && GroupAiPriorityRules.Order(new[] { "SKILL_A", "", "SKILL_C", "SKILL_D", LifebloomRules.SkillKey }, true).SequenceEqual(new[] { 4, 0, 2, 3 })
                && GroupAiPriorityRules.Line("u", 4, "SKILL_E", "cast", false).Contains(" slot=5 ")
                && GroupAiPriorityRules.Line("u", 2, "SKILL_A", "autooff", false) == "CORE_AI_PRIORITY unit=u slot=3 skill=SKILL_A result=autooff"
                && GroupAiPriorityRules.Line("u", 0, "SKILL_A", "cast", true).EndsWith(" emergency=1"),
            "priority casts: the places in their order, empty ones skipped; the healer's emergency casts first in an emergency");
    }

    static string Pick(string want, bool woundOpen, params string[] ready)
        => GroupAiBandageRules.Pick(want, kind => Array.IndexOf(ready, kind) >= 0, woundOpen);

    static void HotbarReader()
    {
        var method = GroupAiBandageSlotReader.FindIn(typeof(TestHotbarSlots).Assembly);
        Check(GroupAiBandageSlotReader.IsHotbarAssembly("DungeonSettlersHotbar.BepInEx") && GroupAiBandageSlotReader.IsHotbarAssembly("DungeonSettlers10Slots")
                && !GroupAiBandageSlotReader.IsHotbarAssembly("DungeonSettlersDelvers.Core") && !GroupAiBandageSlotReader.IsHotbarAssembly(null)
                && GroupAiBandageSlotReader.Find(new[] { typeof(TestHotbarSlots).Assembly }) == null
                && method != null && method.DeclaringType == typeof(TestHotbarSlots) && method.GetParameters()[0].ParameterType == typeof(string)
                && GroupAiBandageSlotReader.Read(typeof(TestHotbarSlots).GetMethod("ExtraItemKeys", new[] { typeof(Guid) }), "00000000-0000-0000-0000-000000000001").SequenceEqual(new[] { null, BandageText.HerbalItemKey })
                && GroupAiBandageSlotReader.Read(typeof(TestHotbarSlots).GetMethod("ExtraItemKeys", new[] { typeof(Guid) }), "not-a-guid").SequenceEqual(new string[2])
                && GroupAiBandageSlotReader.Read(method, "u1").SequenceEqual(new[] { BandageText.SalveItemKey, null })
                && GroupAiBandageSlotReader.Read(method, "u2").SequenceEqual(new string[2])
                && GroupAiBandageSlotReader.Read(method, "throw").SequenceEqual(new string[2])
                && GroupAiBandageSlotReader.Read(null, "u1").SequenceEqual(new string[2])
                && !GroupAiBandageSlotReader.Fits(typeof(TestHotbarSlots).GetMethod(nameof(TestHotbarSlots.ExtraItemCount))),
            "bandages: the hotbar's extra slots are read through a public method, softly, the string overload first");
    }

    static void GroupAiTexts()
    {
        Check(!GroupAiLockRules.Locked(0) && !GroupAiLockRules.Locked(2) && GroupAiLockRules.Locked(3) && GroupAiLockRules.Locked(4) && GroupAiLockRules.Locked(5)
                && GroupAiLockRules.Locked((int)ReviveRules.Level.VeryHard) && !GroupAiLockRules.Locked((int)ReviveRules.Level.Hard)
                && GroupAiLockRules.Line(true, 3) == "CORE_AI_GROUP_LOCK locked=1 difficulty=VeryHard"
                && GroupAiLockRules.Line(false, 1) == "CORE_AI_GROUP_LOCK locked=0 difficulty=Normal"
                && GroupAiLockRules.Name(5) == "Apocalypse",
            "Group AI: locked from Very Hard up");
        Check(GroupAiText.All.All(entry => entry.Text.AllLanguages.Count == 10 && entry.Text.AllLanguages.All(t => !string.IsNullOrWhiteSpace(t) && !t.Contains('—')))
                && GroupAiText.NoticeKey == "TEXTKEY_DelversCore_GroupAiNotice"
                && GroupAiText.MenuBandagesFromBag.German == "KI darf Verbände und Verbandkästen aus der Tasche benutzen"
                && GroupAiText.Notice.German.Contains(GroupAiText.MenuBandagesFromBag.German) && GroupAiText.Notice.English.Contains(GroupAiText.MenuBandagesFromBag.English)
                && GroupAiText.MenuHint.German.Contains("Barrierefreiheit") && GroupAiText.MenuHint.English.Contains("accessibility"),
            "Group AI: menu texts and notice");
    }

    static void UnusedComesBack()
    {
        foreach (var kind in new[] { BandageRules.Kind.Light, BandageRules.Kind.Heavy, BandageRules.Kind.Herbal, BandageRules.Kind.Salve })
            Check(BandageRules.DidNothing(kind, false, 0, false) && !BandageRules.DidNothing(kind, true, 0, false),
                $"bandage back: {kind} on a wound that has closed did nothing, on an open one it is used up");
        Check(BandageRules.DidNothing(BandageRules.Kind.Light, false, 3, true) && BandageRules.DidNothing(BandageRules.Kind.Heavy, false, 3, true)
                && !BandageRules.DidNothing(BandageRules.Kind.Herbal, false, 3, false) && !BandageRules.DidNothing(BandageRules.Kind.Salve, false, 3, false),
            "bandage back: the bleeding that is left counts only for those that take a share of it");
        Check(!BandageRules.DidNothing(BandageRules.Kind.Salve, false, 0, true) && BandageRules.DidNothing(BandageRules.Kind.Herbal, false, 0, true)
                && !BandageRules.DidNothing(null, false, 0, true) && !BandageRules.DidNothing(null, false, 1, false) && BandageRules.DidNothing(null, false, 0, false),
            "bandage back: the salve and the game's ointment are used up while they heal");

        var wait = BandageRules.UnusedWaitSeconds;
        Check(BandageRules.UnusedNext(false, true, true, 0) == BandageRules.UnusedStep.Wait
                && BandageRules.UnusedNext(false, false, true, 0) == BandageRules.UnusedStep.Give
                && BandageRules.UnusedNext(false, false, false, 0) == BandageRules.UnusedStep.Give
                && BandageRules.UnusedNext(false, true, true, wait) == BandageRules.UnusedStep.FromHand,
            "bandage back: never a second one while the first is still in the hand");
        Check(BandageRules.UnusedNext(true, false, true, 0) == BandageRules.UnusedStep.Dropped
                && BandageRules.UnusedNext(true, false, false, 0) == BandageRules.UnusedStep.Give,
            "bandage back: a helper that died with it in the hand dropped it, else it lies where it was used");
        Check(BandageRules.StillUsing(BandageRules.OintmentSkillKey, "ActCombatBehaviourTask", BandageRules.OintmentSkillKey)
                && !BandageRules.StillUsing("SKILL_Slay", "ActCombatBehaviourTask", BandageRules.OintmentSkillKey) && !BandageRules.StillUsing(null, "IdleTask", null),
            "bandage back: only the skill it was aimed with keeps it in the hand");

        Check(BandageRules.DidNothing(BandageRules.Kind.Kit, false, 0, true) && !BandageRules.DidNothing(BandageRules.Kind.Kit, true, 0, false)
                && !BandageRules.DidNothing(BandageRules.Kind.Kit, false, 1, false) && !BandageRules.DidNothing(BandageRules.Kind.Kit, false, 0, false, true),
            "aid kit back: only one that closed nothing, took no bleeding and rescued nobody");
        Check(!BandageRules.DidNothing(BandageRules.Kind.Kit, true, 0, false, false) && !BandageRules.DidNothing(BandageRules.Kind.Kit, false, 2, false, false)
                && BandageRules.DidNothing(BandageRules.Kind.Kit, false, 0, false, false),
            "aid kit back: a second helper who comes too late uses it up only on a wound or a bleeding that is left");
        Check(!BandageRules.WatchedFromBag(BandageRules.AidKitSkillKey) && BandageRules.WatchedFromBag(BandageRules.OintmentSkillKey)
                && BandageRules.AidKitSkillKey == GroupAiBandageRules.AidKitSkillKey,
            "aid kit back: a rescue that breaks off is left to the game, so it is not put back twice");

        var core = FindCoreSourceDirectory();
        var watch = File.ReadAllText(Path.Combine(core, "BandageOnOther.cs"));
        var bandages = File.ReadAllText(Path.Combine(core, "Bandages.cs"));
        string Of(string text, string method) => PatchPlanSection.MethodBody(text, method) ?? "";
        var reset = Of(watch[watch.IndexOf("class BandageOtherWatch", StringComparison.Ordinal)..], "internal static void ResetLifecycle(");
        Check(new[] { "ledger.Clear();", "aimed.Clear();", "spent.Clear();", "unused.Clear();" }.All(text => reset.Contains(text, StringComparison.Ordinal)),
            "bandage back: loading a save clears what was still to come back, so nothing is doubled");
        Check(Of(watch, "internal static bool OnUnused(").Contains("!spent.Remove(guid, out var use) || use.Item != item", StringComparison.Ordinal),
            "bandage back: only one the game used up comes back, and once");
        var unusedKit = Of(watch, "internal static bool OnUnused(");
        Check(unusedKit.IndexOf("if (!ledger.Dressed(guid)) return false;", StringComparison.Ordinal) is > 0 and var closed
                && unusedKit.IndexOf("CoreGame.TryMapOfUnit(", StringComparison.Ordinal) < closed && closed < unusedKit.IndexOf("unused.Add(", StringComparison.Ordinal),
            "aid kit back: put on another unit its open entry closes first, so it never comes back twice");
        var ownKit = Of(bandages, "internal static bool ReturnsUnusedKit(");
        Check(Of(bandages, "internal static bool AllowUse(").Contains("BandageRules.WatchedFromBag(skillKey)", StringComparison.Ordinal)
                && ownKit.Contains("ReturnsUnused(context, BandageRules.Kind.Kit, IsFallen(target))", StringComparison.Ordinal) && !ownKit.Contains("helper", StringComparison.Ordinal),
            "aid kit back: on oneself and on a comrade, never one that brings a unit back from near death");
        Check(unusedKit.Contains("if (skill == Bandages.AidKitOtherSkillKey)", StringComparison.Ordinal)
                && Of(bandages, "private static bool ReturnsUnused(").Contains("context.Publisher?.TryCast<ActiveSkill_Base>()?.Key)", StringComparison.Ordinal),
            "aid kit back: only Core's own skill has an entry to close, the game's rescue has none");
        var takeOver = Of(bandages, "internal static bool TakeOver(");
        Check(takeOver.IndexOf("if (ReturnsUnused(context, known))", StringComparison.Ordinal) is > 0 and var asked
                && asked < takeOver.IndexOf("BandageOtherWatch.OnDressed(helper)", StringComparison.Ordinal),
            "aid kit back: asked for the kit on another unit too, before it counts as put on");
        var aidRoutine = File.ReadAllText(Path.Combine(core, "WoundAidPatches.cs"));
        Check(aidRoutine.IndexOf("Bandages.ReturnsUnusedKit(__instance.context)", StringComparison.Ordinal) is > 0 and var kitAsked
                && kitAsked < aidRoutine.IndexOf("Wounds.ClearAll(target, \"firstaid\")", StringComparison.Ordinal),
            "aid kit back: asked before the wound is cleared");
        Check(bandages.Contains("|| skillKey == BandageRules.AidKitSkillKey;", StringComparison.Ordinal),
            "aid kit back: a use on itself that broke off is watched");
        Check(Of(watch, "internal static void OnUsedUp(").Contains("aim.Bled || skill != BandageRules.OintmentSkillKey", StringComparison.Ordinal),
            "bandage back: only the game's ointment taken without a wound stays used");
        var tick = Of(watch, "internal static void OnGameTick(");
        Check(tick.IndexOf("unused.RemoveAt(i);", StringComparison.Ordinal) is > 0 and var removed && removed < tick.IndexOf("GiveBack(", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiBanditPatches.cs")).Contains("BandageOtherWatch.OnGameTick();", StringComparison.Ordinal),
            "bandage back: taken out of the list before it is given");
        Check(Of(bandages, "internal static bool AllowUse(").Contains("BandageOtherWatch.OnAim(user, skillKey, item.Key)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiBandageUse.cs")).Contains("BandageOtherWatch.OnAim(entity.TryCast<UnitEntity>(), skill.Key, item.Key)", StringComparison.Ordinal),
            "bandage back: the player's own use and the group AI's are watched");
    }

    static void KitOnOtherWatch()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var wait = BandageRules.RefundAfterSeconds;

        var ledger = new BandageRules.KitLedger<int>();
        ledger.UsedUp(a, 1, 10);
        var early = ledger.Due(10 + wait - 0.1).Count;
        var due = ledger.Due(10 + wait);
        var again = ledger.Due(10 + wait * 10).Count;
        Check(early == 0 && due.Count == 1 && due[0].Helper == a && due[0].Where == 1 && again == 0 && ledger.Count == 0,
            "aid kit on a comrade: used up, then one thrown away, no dressing: exactly one kit comes back, once");

        ledger.UsedUp(a, 2, 20);
        ledger.Dressed(a);
        Check(ledger.Due(20 + wait * 10).Count == 0, "aid kit on a comrade: used up and dressed, it stays used");

        ledger.UsedUp(a, 3, 30);
        ledger.UsedUp(a, 4, 31);
        ledger.Dressed(a);
        var closedByOther = ledger.Dressed(b);
        var first = ledger.Due(31 + wait);
        Check(!closedByOther && first.Count == 1 && first[0].Where == 3,
            "aid kit on a comrade: two uses, the second dressed: the first kit still comes back; another helper's dressing closes nothing");

        ledger.UsedUp(a, 5, 40);
        ledger.Clear();
        Check(ledger.Count == 0 && ledger.Due(1000).Count == 0, "aid kit on a comrade: a load clears the open kits");

        var soon = BandageRules.HandBackAfterSeconds;
        Check(BandageRules.HandBack(false, false, true, soon) == BandageRules.HandStep.Back
                && BandageRules.HandBack(false, false, true, soon - 0.1) == BandageRules.HandStep.Wait
                && BandageRules.HandBack(false, true, true, soon) == BandageRules.HandStep.Wait
                && BandageRules.HandBack(false, true, true, BandageRules.HandWatchSeconds) == BandageRules.HandStep.Done
                && BandageRules.HandBack(false, false, false, soon) == BandageRules.HandStep.Done,
            "aid kit on a comrade: a use that broke off puts the kit from the hand back into the bag, once the helper stopped using it");
        Check(BandageRules.HandBack(true, false, true, soon) == BandageRules.HandStep.Done
                && BandageRules.HandBack(true, false, true, BandageRules.HandWatchSeconds) == BandageRules.HandStep.Done,
            "aid kit on a comrade: a kit used up never comes back from the hand as well, so it is never doubled");
        var walking = BandageRules.StillUsing(BandageRules.AidKitOtherSkillKey, "ActCombatBehaviourTask", BandageRules.AidKitOtherSkillKey);
        Check(walking && BandageRules.HandBack(false, walking, true, soon * 4) == BandageRules.HandStep.Wait
                && BandageRules.StillUsing(null, "UseItemToOther", BandageRules.AidKitOtherSkillKey) && !BandageRules.StillUsing("SKILL_Ointment", "ActCombatBehaviourTask", BandageRules.AidKitOtherSkillKey)
                && !BandageRules.StillUsing(null, "IdleTask", BandageRules.AidKitOtherSkillKey) && !BandageRules.StillUsing(null, null, null),
            "aid kit on a comrade: on a long way to the target the kit stays in the hand; only another task or none ends the use");
        Check(BandageRules.ClosesKitEntry(true, BandageRules.Kind.Kit) && !BandageRules.ClosesKitEntry(false, BandageRules.Kind.Kit)
                && !BandageRules.ClosesKitEntry(true, BandageRules.Kind.Salve) && !BandageRules.ClosesKitEntry(false, BandageRules.Kind.Light)
                && !BandageRules.ClosesKitEntry(true, BandageRules.Kind.Herbal),
            "aid kit on a comrade: only the kit's own dressing closes its entry, a bandage or salve of the same helper leaves it open");
    }
}
