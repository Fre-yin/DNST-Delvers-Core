using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class WoundHealingSection
{
    internal static void Run()
    {
        HealSources();
        BandageDecisions();
        BandageHealing();
        AidKitOnStandingUnit();
        BandageTexts();
        BandColours();
    }

    private static void BandColours()
    {
        static double Luminance(string hex)
        {
            double Channel(int at)
            {
                var c = Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
        }
        static double Ratio(string a, string b)
        {
            var (x, y) = (Luminance(a), Luminance(b));
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }
        var stages = new[] { WoundRules.Stage.Light, WoundRules.Stage.Deep, WoundRules.Stage.Heavy, WoundRules.Stage.Fatal };
        var steps = true;
        for (var i = 1; i < stages.Length; i++)
            steps &= Luminance(WoundText.Colour(stages[i])) < Luminance(WoundText.Colour(stages[i - 1]))
                && Ratio(WoundText.Colour(stages[i]), WoundText.Colour(stages[i - 1])) >= 1.25;
        Check(steps && WoundText.Colours.Count == 4 && stages.All(stage => WoundText.Colour(stage) == WoundText.Colours[stage])
                && Luminance(WoundText.LethalDarkColour) < Luminance(WoundText.Colour(WoundRules.Stage.Fatal)),
            "Wound band colours: light to dark, each step at least 1.25 in contrast, one table");
        Check(Math.Abs(WoundRules.FillTo(-35f, 70f, -35f, 70f, 0.4f) - 0.4f) < 1e-5f
                && Math.Abs(WoundRules.FillTo(-35.4f, 70.4f, -14f, 49f, 0.5f) - (-35.4f + 35.2f + 14f) / 49f) < 1e-5f
                && WoundRules.FillTo(0f, 70f, 10f, 0f, 0.5f) == 0f && WoundRules.FillTo(0f, 70f, 50f, 20f, 0.5f) == 0f
                && WoundRules.FillTo(0f, 70f, 0f, 70f, 1.2f) == 1f,
            "Wound band: its fill ends on the bar's fill end, measured on the drawn rectangles");
        Check(Ratio(WoundText.HudColour, "#6C9C41") >= 2.0 && Ratio(WoundText.HudColour, "#28262D") >= 2.0,
            "Wound band over the head: one red, readable on the bar's green and on its empty part");
    }

    static void HealSources()
    {
        {
            var (deepHeal, deepTaken) = WoundRules.Heal(WoundRules.Stage.Deep, WoundRules.HealKind.Sourced, 100, 60, 134, WoundRules.HealFactor(WoundRules.Stage.Deep));
            var (lightHeal, lightTaken) = WoundRules.Heal(WoundRules.Stage.Light, WoundRules.HealKind.Sourced, 100, 0, 134, WoundRules.HealFactor(WoundRules.Stage.Light));
            var (lethalHeal, lethalTaken) = WoundRules.Heal(WoundRules.Stage.Heavy, WoundRules.HealKind.Sourced, 100, 134, 134, WoundRules.HealFactor(WoundRules.Stage.Heavy));
            Check(Math.Abs(deepHeal - 80) < 1e-9 && Math.Abs(deepTaken - 6) < 1e-9 && Math.Abs(lightHeal - 90) < 1e-9 && lightTaken == 0
                    && Math.Abs(lethalHeal - 70) < 1e-9 && Math.Abs(lethalTaken - 70) < 1e-9,
                "wound: heals with a source are 10, 20 or 30 % weaker, and what goes beyond full health takes the buffer");
        Check(WoundRules.KindOf(true, false, false) == WoundRules.HealKind.Sourced && WoundRules.KindOf(false, true, false) == WoundRules.HealKind.Sourced
                && WoundRules.KindOf(false, true, true) == WoundRules.HealKind.Sourced
                && WoundRules.KindOf(false, false, false) == WoundRules.HealKind.Regeneration && WoundRules.KindOf(false, false, true) == WoundRules.HealKind.Portal
                && WoundRules.Heal(WoundRules.Stage.Light, WoundRules.KindOf(false, false, false), 100, 300, 500, WoundRules.HealFactor(WoundRules.Stage.Light)) == (0, 0)
                && Math.Abs(WoundRules.Heal(WoundRules.Stage.Light, WoundRules.KindOf(false, true, false), 100, 300, 500, WoundRules.HealFactor(WoundRules.Stage.Light)).Heal - 90) < 1e-9
                && WoundRules.Heal(WoundRules.Stage.Deep, WoundRules.KindOf(false, false, true), 100, 300, 500, WoundRules.HealFactor(WoundRules.Stage.Deep)) == (100, 100),
            "wound: a heal of the game's heal execution counts as one with a source; regeneration and portal stay");
        Check(!LifebloomRules.HealsThroughGame(0, 0) && !LifebloomRules.HealsThroughGame(-2, 0.005) && LifebloomRules.HealsThroughGame(0, 1)
                && Math.Abs(WoundRules.Heal(WoundRules.Stage.Light, WoundRules.HealKind.Sourced, 100, 500, 500, WoundRules.HealFactor(WoundRules.Stage.Light)).Buffer - 90) < 1e-9
                && Math.Abs(WoundRules.Heal(WoundRules.Stage.Heavy, WoundRules.HealKind.Sourced, 40, 500, 500, WoundRules.HealFactor(WoundRules.Stage.Heavy)).Heal - 28) < 1e-9
                && Math.Abs(WoundRules.Heal(WoundRules.Stage.Heavy, WoundRules.HealKind.Sourced, 40, 500, 500, WoundRules.HealFactor(WoundRules.Stage.Heavy)).Buffer - 28) < 1e-9
                && WoundRules.HealLine("u", "over", "lifebloom", WoundRules.HealKind.Sourced, WoundRules.Stage.Light, 100, 0, 0, 95, 7)
                    == "CORE_WOUND_HEAL unit=u stat=over src=lifebloom kind=sourced tier=light in=100.0 out=0.0 room=0.0 buffer=95.0 tick=7"
                && WoundRules.HealLine("u", "body", "exec", WoundRules.HealKind.Sourced, WoundRules.Stage.Light, 10, 9.5, 1, 8.5, 8).Contains(" room=1.0 buffer=8.5 ")
                && WoundRules.Room(-0.25) == 0 && WoundRules.Room(double.NaN) == 0 && WoundRules.Room(3.5) == 3.5,
            "lifebloom: at full health with an open bleeding wound no heal number, the buffer drops as before");
        }
        Check(Math.Abs(WoundRules.Bandage(250, WoundRules.LightBandageShare, 700) - 180) < 1e-9
                && WoundRules.Bandage(60, WoundRules.LightBandageShare, 700) == 0
                && Math.Abs(WoundRules.Bandage(250, WoundRules.HeavyBandageShare, 700) - 110) < 1e-9
                && Math.Abs(WoundRules.Bandage(250, WoundRules.HeavyBandageShare, 1000) - 50) < 1e-9
                && WoundRules.Bandage(250, WoundRules.ClosesWound, 700) == 0,
            "wound: a light bandage takes 10 % of the unit's whole health, a heavy one 20 %, herbal and salve close the wound");
    }

    static void BandageDecisions()
    {
        var light = BandageRules.KindOf(BandageText.LightItemKey).Value;
        var heavy = BandageRules.KindOf(BandageText.HeavyItemKey).Value;
        var herbal = BandageRules.KindOf(BandageText.HerbalItemKey).Value;
        var salve = BandageRules.KindOf(BandageText.SalveItemKey).Value;
        Check(light == BandageRules.Kind.Light && heavy == BandageRules.Kind.Heavy && herbal == BandageRules.Kind.Herbal && salve == BandageRules.Kind.Salve
                && BandageRules.KindOf("ITEM_AidKit") == null && BandageRules.KindOf("ITEM_Textile") == null && BandageRules.KindOf("") == null && BandageRules.KindOf(null) == null,
            "bandages: the four item keys name the four kinds, every other item is none");
        Check(DelversResearchTree.Place(0, 0) == (0, 21) && DelversResearchTree.Row > DelversResearchTree.GameLastRow + 1
                && DelversResearchTree.Place(2, 1) == (2, 22) && DelversResearchTree.NoPrerequisites.SequenceEqual(new[] { "NULL" }),
            "research: the Delvers tree's root stands in column 0 one empty row below the game's last, later nodes to its right and below, a root without prerequisites as the game writes it");
        Check(DelversResearchTree.ContentGrowth(-1000f, -1100f, 50f) == 150f && DelversResearchTree.ContentGrowth(-1300f, -1100f, 50f) == 0f
                && DelversResearchTree.SizeFor(150f, 1f) == 150f && DelversResearchTree.SizeFor(150f, 0.5f) == 300f,
            "research: the content reaches down to the lowest node and half a node more, growing around its pivot, and not again once it reaches");
        var kit = BandageRules.Kind.Kit;
        Check(BandageRules.KindOnOther(BandageText.SalveItemKey) == salve && BandageRules.KindOnOther("ITEM_WildHerb") == light
                && BandageRules.KindOnOther("ITEM_Ointment") == null && BandageRules.KindOnOther("ITEM_AidKit") == kit
                && BandageRules.KindOnOther("ITEM_Textile") == null && BandageRules.KindOnOther(null) == null
                && BandageRules.CutsBleeding(kit) && BandageRules.BleedingCutShare(kit) == 1.0 && BandageRules.ShareOf(kit) == WoundRules.ClosesWound
                && BandageRules.BufferAfter(WoundRules.Stage.Fatal, kit, 900, 700, false) == 0 && !BandageRules.TakesFatalShare(WoundRules.Stage.Fatal, kit),
            "use on another: raw herbs like a light bandage, the aid kit closes every wound with all stacks, the game's ointment heals as in the game");
        Check(!BandageRules.TakesOnOther(light, false, 4) && !BandageRules.TakesOnOther(heavy, false, 4)
                && !BandageRules.TakesOnOther(BandageRules.KindOnOther("ITEM_WildHerb"), false, 4)
                && BandageRules.TakesOnOther(herbal, false, 4) && BandageRules.TakesOnOther(salve, false, 4) && BandageRules.TakesOnOther(kit, false, 4)
                && BandageRules.TakesOnOther(light, true, 0) && !BandageRules.TakesOnOther(herbal, false, 0)
                && BandageRules.TakesOnOther(BandageRules.KindOnOther("ITEM_Ointment"), false, 2) && !BandageRules.TakesOnOther(null, false, 0),
            "use on another: a target with only the game's bleeding takes the bandages of first aid and the kit, never a light or heavy bandage or raw herbs");
        Check(!BandageRules.TakesOnOther(kit, true, 4, fallen: true) && BandageRules.TakesOnOther(kit, true, 4, fallen: false)
                && BandageRules.TakesOnOther(salve, true, 4, fallen: true) && BandageRules.TakesOnOther(light, true, 0, fallen: true),
            "use on another: the aid kit takes no fallen unit, which stays the game's own rescue; the bandages still go on a fallen one");
        Check(BandageRules.BufferAfter(WoundRules.Stage.Deep, light, 200, 700, false) == 130
                && BandageRules.BufferAfter(WoundRules.Stage.Heavy, heavy, 300, 700, false) == 160
                && BandageRules.BleedingCutShare(light) == 0 && BandageRules.BleedingCutShare(herbal) == WoundRules.HerbalBleedingCut,
            "use on another: on a fallen unit every item works at its own strength, as standing (the light one takes 10 %, the heavy 20 %, stacks stay)");
        Check(!BandageRules.CutsBleeding(light) && !BandageRules.CutsBleeding(heavy) && BandageRules.CutsBleeding(herbal) && BandageRules.CutsBleeding(salve)
                && BandageRules.BleedingCutShare(herbal) == WoundRules.HerbalBleedingCut && BandageRules.BleedingCutShare(salve) == WoundRules.SalveBleedingCut
                && BandageRules.BleedingCutShare(light) == 0 && BandageRules.BleedingCutShare(heavy) == 0
                && BandageRules.UsedForItsHeal(salve) && !BandageRules.UsedForItsHeal(herbal)
                && !BandageRules.UsedForItsHeal(light) && !BandageRules.UsedForItsHeal(heavy),
            "bandages: only herbal and salve cut the game's bleeding (a third, a half); only the salve is a remedy without a wound at any missing health");
        Check(BandageRules.ShareOf(light) == WoundRules.LightBandageShare && BandageRules.ShareOf(heavy) == WoundRules.HeavyBandageShare
                && BandageRules.ShareOf(herbal) == WoundRules.ClosesWound && BandageRules.ShareOf(salve) == WoundRules.ClosesWound,
            "bandages: light takes 10 % and heavy 20 % of the whole health, herbal and salve close the wound");
        Check(BandageRules.AllowsUse(true, light, 0) && BandageRules.AllowsUse(true, heavy, 0) && !BandageRules.AllowsUse(false, light, 5)
                && !BandageRules.AllowsUse(false, heavy, 5) && BandageRules.AllowsUse(false, herbal, 1) && BandageRules.AllowsUse(false, salve, 3)
                && !BandageRules.AllowsUse(false, herbal, 0) && !BandageRules.AllowsUse(false, salve, 0),
            "bandages: refused without a wound and without a heal; herbal and salve are also allowed with the game's bleeding alone, light and heavy are not");
        foreach (var kind in new[] { light, heavy, herbal, salve })
            Check(BandageRules.AllowsUse(false, kind, 0, healsAlone: true) && BandageRules.PassesGate(false, false, kind, 0, healsAlone: true)
                    && BandageRules.TakesOnOther(kind, false, 0, healsAlone: true) && !BandageRules.DidNothing(kind, false, 0, true, healsAlone: true),
                $"bandages: {kind} may be put on for its heal alone, on oneself and on another unit, and is then used up");
        string Refusal(bool heals = true, bool fallen = false, bool takesOver = true) => BandageRules.HealRefusal(heals, fallen, takesOver);
        Check(Refusal() == null && !BandageRules.DidNothing(light, false, 0, healthMissing: false, healsAlone: true),
            "bandages: the player's are put on for the heal alone at any health, full health included, and are then used up");
        Check(Refusal(heals: false) == BandageRules.RefusalNoHeal && Refusal(fallen: true) == BandageRules.RefusalFallen
                && Refusal(takesOver: false) == BandageRules.RefusalStrongerHeal,
            "bandages: never for the heal of an item without one, on a fallen unit or beside a stronger running heal");
        var sources = FindCoreSourceDirectory();
        var onOther = File.ReadAllText(Path.Combine(sources, "BandageOnOther.cs"));
        var use = File.ReadAllText(Path.Combine(sources, "Bandages.cs"));
        Check(use.Contains("if (unit == null || !IsOurs(itemKey)) return BandageRules.RefusalNoHeal;", StringComparison.Ordinal)
                && onOther.Contains("Bandages.HealRefusal(unit, item) == null", StringComparison.Ordinal),
            "bandages: raw herbs, ointment and the aid kit on another unit never count for a heal, and the target's health is asked");
        Check(use.Contains("var healsAlone = GroupAiFillUpRules.UsesForHeal(order, life, max) && HealRefusal(target, context.UseItem.Key) == null;", StringComparison.Ordinal)
                && use.Contains("if (IsOurs(item.Key) && !IsOtherSkill(skillKey)) GroupAiBandageUse.OnPlayerUse(guid.ToString(\"D\"));", StringComparison.Ordinal),
            "bandages: whose order it was decides whether the heal alone uses one up, and the player's use ends Core's");
        Check(BandageRules.PassesGate(true, false, light, 0) && BandageRules.PassesGate(true, false, heavy, 0)
                && BandageRules.PassesGate(true, false, herbal, 0) && BandageRules.PassesGate(true, false, salve, 0)
                && !BandageRules.PassesGate(false, false, light, 0) && !BandageRules.PassesGate(false, false, salve, 0)
                && BandageRules.PassesGate(false, true, light, 0) && BandageRules.PassesGate(false, false, herbal, 1)
                && !BandageRules.TakesOnOther(light, false, 0) && !BandageRules.TakesOnOther(heavy, false, 0) && !BandageRules.TakesOnOther(salve, false, 0),
            "use on another: a helper without a wound may put a bandage on, a target without one still takes none; on oneself the own wound counts");
        const double maxLife = 700;
        Check(Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Light, light, 60, maxLife, false)) < 1e-9
                && Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Deep, light, 250, maxLife, false) - 180) < 1e-9
                && Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Heavy, heavy, 250, maxLife, false) - 110) < 1e-9
                && BandageRules.BufferAfter(WoundRules.Stage.Light, herbal, 60, maxLife, false) == 0
                && BandageRules.BufferAfter(WoundRules.Stage.Deep, herbal, 150, maxLife, false) == 0
                && BandageRules.BufferAfter(WoundRules.Stage.Heavy, salve, 250, maxLife, false) == 0,
            "bandages: below lethal the light one takes 10 %, the heavy one 20 %, herbal and salve close the wound");
        double Herbal(double lost) => BandageRules.BufferAfter(WoundRules.StageOf(lost, maxLife), herbal, lost, maxLife, false);
        Check(WoundRules.StageOf(174, maxLife) == WoundRules.Stage.Deep && Herbal(174) == 0 && WoundRules.StageOf(175, maxLife) == WoundRules.Stage.Heavy
                && Math.Abs(Herbal(175) - 87.5) < 1e-9 && Math.Abs(Herbal(600) - 300) < 1e-9 && Herbal(Herbal(300)) == 0
                && BandageRules.BufferAfter(WoundRules.Stage.Heavy, salve, 600, maxLife, false) == 0,
            "bandages: the herbal one takes half of a heavy wound's blood loss and closes what is no longer heavy; the salve closes a heavy one");
        Check(WoundRules.StageOf(Herbal(200), maxLife, false) != WoundRules.Stage.Heavy && WoundRules.StageOf(Herbal(600), maxLife, false) == WoundRules.Stage.Heavy,
            "bandages: after the herbal one the stage follows the blood loss that is left");
        Check(Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Fatal, herbal, 600, maxLife, false) - 390) < 1e-9
                && Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Fatal, salve, 600, maxLife, false) - 320) < 1e-9
                && BandageRules.BufferAfter(WoundRules.Stage.Fatal, salve, 200, maxLife, false) == 0
                && BandageRules.BufferAfter(WoundRules.Stage.Fatal, herbal, 600, maxLife, true) == 0
                && BandageRules.BufferAfter(WoundRules.Stage.Fatal, salve, 600, maxLife, true) == 0,
            "lethal wound: the herbal bandage at T4 takes 30 % of the whole health, the salve 40 %, closing only with the setting");
        var chain = new[] { (salve, 720.0), (herbal, 510.0), (heavy, 370.0), (light, 300.0), (light, 230.0) };
        var buffer = 1000.0;
        var ends = new List<bool>();
        foreach (var (kind, expected) in chain)
        {
            buffer = BandageRules.BufferAfter(WoundRules.Stage.Fatal, kind, buffer, maxLife, false);
            ends.Add(Math.Abs(buffer - expected) < 1e-9 && WoundRules.LeavesFatal(buffer, 300));
        }
        Check(ends.SequenceEqual(new[] { false, false, false, false, true })
                && WoundRules.StageOf(buffer, maxLife, false) == WoundRules.Stage.Heavy
                && WoundRules.StageOf(buffer, maxLife, true) == WoundRules.Stage.Fatal,
            "lethal wound: bandages one after the other; exactly at the health left it stays lethal, below it the stage follows the thresholds");
        Check(WoundRules.LeavesFatal(99.9, 100) && !WoundRules.LeavesFatal(100, 100) && !WoundRules.LeavesFatal(150, 100)
                && WoundRules.LeavesFatal(0.1, 0.5) && !WoundRules.LeavesFatal(5, double.NaN)
                && WoundRules.LeavesFatal(30, -5) == false,
            "lethal wound: it ends below the health left, not at it; unknown health keeps it");
        Check(WoundRules.EndsAtDeath(0.5, 0, 0) && WoundRules.EndsAtDeath(0, 3, 0) && WoundRules.EndsAtDeath(0, 0, 20)
                && !WoundRules.EndsAtDeath(0, 0, 0) && !WoundRules.EndsAtDeath(-1, 0, 0)
                && WoundRules.DeathLine("u", "load", true, 200, 4, 20) == "CORE_WOUND_DEATH unit=u source=load party=1 buffer=200.0->0 bleeding=4->0 effect=20->0"
                && WoundRules.DeathLine("n", "death", false, 0, 2, 0) == "CORE_WOUND_DEATH unit=n source=death party=0 buffer=0.0->0 bleeding=2->0 effect=0->0",
            "death: a buffer, the game's bleeding or a stage effect left on a corpse ends, logged once per death or load");
        Check(Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Fatal, light, 600, maxLife, false) - 530) < 1e-9
                && Math.Abs(BandageRules.BufferAfter(WoundRules.Stage.Fatal, heavy, 600, maxLife, false) - 460) < 1e-9
                && BandageRules.BufferAfter(WoundRules.Stage.Fatal, light, 40, maxLife, false) == 0,
            "lethal wound: the light and the heavy bandage take their share of the whole health at T4 as on any stage");
    }

    static void BandageHealing()
    {
        const BandageRules.Kind light = BandageRules.Kind.Light, heavy = BandageRules.Kind.Heavy, herbal = BandageRules.Kind.Herbal, salve = BandageRules.Kind.Salve;
        bool Total(BandageRules.Kind kind, double life, double expected) => Math.Abs(BandageHealRules.Total(kind, life) - expected) < 1e-9;
        Check(Total(light, 200, 30) && Total(heavy, 200, 50) && Total(herbal, 200, 80) && Total(salve, 200, 400)
                && Total(light, 1000, 150) && Total(heavy, 1000, 250) && Total(herbal, 1000, 400) && Total(salve, 1000, 600)
                && Total(BandageRules.Kind.Kit, 1000, 0) && Total(light, double.NaN, 0) && Total(salve, 0, 400),
            "bandage heal: 15, 25 and 40 % of the whole health, the salve 60 % and never below 400, the aid kit none");
        const double ointment = 300.0 / 10.0;
        Check(Enumerable.Range(0, 60).All(i => BandageHealRules.Total(salve, i * 50) > 300 && BandageHealRules.Begin(salve, i * 50, 0).PerSecond > ointment),
            "bandage heal: on every unit the salve gives more and gives it faster than the game's ointment");
        foreach (var step in new[] { 1.0 / 60, 0.25, 1.0, 2.5, 7.0, 30.0 })
        {
            var run = BandageHealRules.Begin(herbal, 700, 50);
            var given = 0.0;
            var most = 0.0;
            for (var now = 50.0; !run.Done; now += step)
            {
                var (amount, after) = BandageHealRules.Step(run, now);
                given += amount;
                if (amount > 0) most = Math.Max(most, Math.Abs(amount - (after.Last - run.Last) * 280.0 / 12));
                run = after;
            }
            Check(Math.Abs(given - 280) < 1e-6 && most < 1e-6 && Math.Abs(run.Last - 62) < 1e-9,
                "bandage heal: the whole amount, evenly over 12 seconds, whatever the game's speed (step " + step.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }
        var begun = BandageHealRules.Begin(herbal, 1200, 10);
        Check(BandageHealRules.Step(begun, 10.5) == (0, begun) && BandageHealRules.Step(begun, 9) == (0, begun)
                && Math.Abs(BandageHealRules.Step(begun, 10.5, atOnce: true).Amount - 20) < 1e-9 && Math.Abs(BandageHealRules.Step(begun, 11).Amount - 40) < 1e-9,
            "bandage heal: once a second, before that only when another bandage takes over");
        BandageHealRules.Running Of(BandageRules.Kind kind, double now) => BandageHealRules.Begin(kind, 1000, now);
        BandageHealRules.Running After(BandageRules.Kind kind, double seconds) => BandageHealRules.Step(Of(kind, 0), seconds).After;
        Check(BandageHealRules.TakesOver(null, Of(light, 0)) && BandageHealRules.TakesOver(Of(light, 0), Of(heavy, 3)) && BandageHealRules.TakesOver(Of(herbal, 0), Of(salve, 3))
                && !BandageHealRules.TakesOver(After(herbal, 3), Of(heavy, 3)) && BandageHealRules.TakesOver(After(herbal, 3), Of(herbal, 3))
                && BandageHealRules.TakesOver(Of(herbal, 0), Of(herbal, 0)) && !BandageHealRules.TakesOver(After(salve, 3), Of(light, 3))
                && !BandageHealRules.TakesOver(After(salve, 3), Of(herbal, 3)) && BandageHealRules.TakesOver(After(salve, 10), Of(herbal, 10))
                && !BandageHealRules.TakesOver(BandageHealRules.FromSave(BandageHealRules.ToSave(After(salve, 3)), 500), Of(herbal, 500))
                && BandageHealRules.TakesOver(BandageHealRules.FromSave(BandageHealRules.ToSave(After(salve, 10)), 500), Of(herbal, 500))
                && BandageHealRules.TakesOver(Of(salve, 0) with { Last = 12 }, Of(light, 12)) && !BandageHealRules.TakesOver(null, BandageHealRules.Begin(light, 0, 0)),
            "bandage heal: a new bandage takes over when it heals at least as much as the running one has left, after a load too, else the running one goes on");
        var half = BandageHealRules.Step(Of(salve, 100), 105).After;
        var loaded = BandageHealRules.FromSave(BandageHealRules.ToSave(half), 9000);
        Check(Math.Abs(half.Left - 7) < 1e-9 && Math.Abs(BandageHealRules.Step(loaded, 9999).Amount - 350) < 1e-6 && BandageHealRules.Step(loaded, 9000).Amount == 0,
            "bandage heal: after a load exactly what was left, nothing twice");
        Check(!new BandageHealRules.Saved(light, double.NaN, 3).Usable && !new BandageHealRules.Saved(light, 3, 0).Usable && !new BandageHealRules.Saved(light, -1, 3).Usable
                && BandageHealRules.FromSave(new BandageHealRules.Saved(light, 3, 500), 0).Until == BandageHealRules.Seconds,
            "bandage heal: a damaged entry is dropped, and no heal lasts longer than a bandage gives");
        var bandages = File.ReadAllText(Path.Combine(SourceTree.Current.Root, "Core", "Bandages.cs"));
        var runner = File.ReadAllText(Path.Combine(SourceTree.Current.Root, "Core", "BandageHeal.cs"));
        Check(bandages.Contains("if (IsOurs(item.Key)) BandageHeal.Start(user, kind, IsFallen(user));", StringComparison.Ordinal)
                && runner.Contains("if (fallen) result = \"fallen\";", StringComparison.Ordinal)
                && runner.Contains("if (unit.IsDead || Bandages.IsFallen(unit))", StringComparison.Ordinal),
            "bandage heal: only Core's bandages heal, not the raw herbs or the kit; no heal starts or goes on with a fallen unit");
    }

    static void AidKitOnStandingUnit()
    {
        Check(BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 0)) == null
                && BandageRules.AidKitRefusal(Facts(woundOpen: false, bleeding: 4)) == null
                && BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 7)) == null
                && BandageRules.AidKitRefusal(Facts(woundsRule: false, woundOpen: true, bleeding: 2)) == null,
            "aid kit: a standing, bleeding unit gets the kit ordered on itself, with Core's wound, with the game's bleeding or with both");
        Check(BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 3, down: true)) == BandageRules.RefusalDown
                && BandageRules.AidKitRefusal(Facts(woundOpen: false, bleeding: 0)) == BandageRules.RefusalNoWound
                && BandageRules.AidKitRefusal(Facts(woundOpen: false, bleeding: -1)) == BandageRules.RefusalNoWound
                && BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 3, party: false)) == BandageRules.RefusalNotParty
                && BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 3, affecters: false)) == BandageRules.RefusalNoAffecters
                && BandageRules.AidKitRefusal(Facts(woundOpen: true, bleeding: 3, item: false)) == BandageRules.RefusalNoItem,
            "aid kit: a fallen unit, a unit without a wound, a stranger or a missing kit stay with the game's own handler");
        Check(BandageRules.AidKitRefusal(Facts(woundsRule: false, woundOpen: false, bleeding: 5)) == BandageRules.RefusalNoRule
                && BandageRules.AidKitRefusal(Facts(woundsRule: true, woundOpen: false, bleeding: 5)) == null
                && BandageRules.AidKitRefusal(Facts(item: false, woundsRule: false, woundOpen: false, bleeding: 0)) == BandageRules.RefusalNoItem
                && new[] { "native:noitem", "native:norule", "native:notparty", "native:noaffecters", "native:down", "native:nowound" }
                    .SequenceEqual(new[] { BandageRules.RefusalNoItem, BandageRules.RefusalNoRule, BandageRules.RefusalNotParty,
                        BandageRules.RefusalNoAffecters, BandageRules.RefusalDown, BandageRules.RefusalNoWound }),
            "aid kit: without the wound rule an open wound still counts, the game's bleeding alone does not; the log words stay");
    }

    static BandageRules.AidKitFacts Facts(bool item = true, bool woundsRule = true, bool woundOpen = false, bool party = true,
        bool affecters = true, bool down = false, int bleeding = 0)
        => new(item, woundsRule, woundOpen, party, affecters, down, bleeding);

    static void BandageTexts()
    {
        Check(BandageText.All.All(entry => entry.Text.AllLanguages.Count == 10
                && entry.Text.AllLanguages.All(text => !string.IsNullOrWhiteSpace(text) && text.IndexOf('–') < 0 && text.IndexOf('—') < 0
                    && text.IndexOf('-') < 0))
                && BandageText.LightItemKey == "ITEM_DelversCoreLightBandage" && BandageText.HeavyItemKey == "ITEM_DelversCoreHeavyBandage"
                && BandageText.LightDescription.German == "Lindert eine Blutung. Heilt 15 % des ganzen Lebens in 12 Sekunden."
                && BandageText.HeavyDescription.German == "Lindert eine Blutung stark. Heilt 25 % des ganzen Lebens in 12 Sekunden."
                && BandageText.HeavyDescription.English == "Greatly eases bleeding. Heals 25% of the whole health over 12 seconds."
                && BandageText.HerbalItemKey == "ITEM_DelversCoreHerbalBandage" && BandageText.SalveItemKey == "ITEM_DelversCoreSalveBandage"
                && BandageText.FirstAidResearchKey == "RESEARCH_DelversCoreFirstAid"
                && BandageText.ResearchNameKey(BandageText.FirstAidResearchKey) == "TEXTKEY_RESEARCH_DelversCoreFirstAid_NAME"
                && BandageText.HerbalFlavor.German == "Mit Wildkräutern versetzt, stillt er Blut, wo Leinen allein versagt."
                && BandageText.All.Count() == 14 && BandageText.All.Select(entry => entry.Name).Distinct().Count() == 14
                && BandageText.All.All(entry => CoreTextRows.Registered.Any(row => row.Key == entry.Name))
                && BandageText.UseOnOtherName.German == "Auf andere Figur anwenden" && BandageText.UseOnOtherName.English == "Use on another character",
            "bandages: words in all ten languages, item keys under Core's prefix, so saves write them as cloth; the inventory's option to use one on another character");

        // The numbers the player reads are the ones of the rules, in every language.
        var guide = GuideTopicText.Topics.Single(topic => topic.Id == 9002).Text.AllLanguages.Select(text => text.Split(GuideTopicText.Paragraph)).ToList();
        var kinds = new[]
        {
            (Kind: BandageRules.Kind.Light, Text: BandageText.LightDescription, Takes: WoundRules.LightBandageShare),
            (Kind: BandageRules.Kind.Heavy, Text: BandageText.HeavyDescription, Takes: WoundRules.HeavyBandageShare),
            (Kind: BandageRules.Kind.Herbal, Text: BandageText.HerbalDescription, Takes: WoundRules.HerbalFatalShare),
            (Kind: BandageRules.Kind.Salve, Text: BandageText.SalveDescription, Takes: WoundRules.SalveFatalShare)
        };
        static bool Says(string text, double share) => text.Replace(" ", "").Contains(Math.Round(share * 100) + "%");
        for (var i = 0; i < kinds.Length; i++)
        {
            var (kind, text, takes) = kinds[i];
            var line = i;
            var heals = BandageHealRules.Total(kind, 100000) / 100000;
            Check(text.AllLanguages.All(words => Says(words, heals) && words.Contains("12"))
                    && guide.All(lines => lines.Length == 9 && Says(lines[line], heals) && Says(lines[line], takes))
                    && (kind != BandageRules.Kind.Salve || (text.AllLanguages.All(words => words.Contains("400")) && guide.All(lines => lines[line].Contains("400")))),
                "bandages: the item and the guide name what the " + kind + " bandage heals and takes, in ten languages");
        }
        Check(BandageHealRules.Seconds == 12 && BandageHealRules.SalveLeast == 400
                && guide.All(lines => lines[5].Contains("12") && Says(lines[6], GroupAiFillUpRules.BeginsBelow)),
            "bandages: the guide names how long the heal runs and from which health on the group AI takes one without bleeding");

        // The guide calls the bandages, the aid kit and the research what the game shows the player.
        var bleeding = GuideTopicText.Topics.Single(topic => topic.Id == 9001).Text.AllLanguages;
        var names = new[] { BandageText.LightName, BandageText.HeavyName, BandageText.HerbalName, BandageText.SalveName };
        var kit = new[] { "Aid Kit", "응급 처치 도구", "Trousse de secours", "Verbandkasten", "Аптечка", "急救箱", "急救箱", "救急箱", "Botiquín", "Kit de primeiros socorros" };
        var serum = new[] { "Dark Serum", "검은 혈청", "Sérum noir", "Dunkle Serum", "Тёмная сыворотка", "黑色血清", "黑暗血清", "黒い血清", "Suero oscuro", "Soro sombrio" };
        static bool Names(string text, string name) => text.Contains(name, StringComparison.OrdinalIgnoreCase);
        Check(Enumerable.Range(0, 10).All(language => names.Select((name, line) => guide[language][line].StartsWith(name.AllLanguages[language], StringComparison.OrdinalIgnoreCase)).All(ok => ok)
                && guide[language][4].StartsWith(kit[language], StringComparison.OrdinalIgnoreCase) && Names(guide[language][8], BandageText.FirstAidName.AllLanguages[language])
                && Names(bleeding[language], BandageText.HerbalName.AllLanguages[language]) && Names(bleeding[language], BandageText.SalveName.AllLanguages[language])
                && Names(bleeding[language], kit[language]) && Names(bleeding[language], serum[language])),
            "bandages: the guide uses the names of the items and of the research, in ten languages");
        var herb = new[] { "Wild Herb", "야생 약초", "Herbe sauvage", "Wildkraut", "Дикая лечебная трава", "野生草药", "野生藥草", "野生の薬草", "Hierba silvestre", "Erva selvagem" };
        var basic = new[] { "Basic Workstation", "기초 제작대", "Station de travail de base", "Grundlegende Arbeitsstation", "Базовая рабочая станция", "基础工作台", "基礎工作台", "基本作業台", "Estación de trabajo básica", "Bancada Básica" };
        var alchemist = new[] { "Alchemist Workstation", "연금술 작업대", "Atelier d'alchimiste", "Alchemisten Arbeitsstation", "Рабочая станция алхимика", "魔法工作台", "煉金工作台", "錬金術作業台", "Estación de trabajo de alquimista", "Bancada de Alquimista" };
        Check(Enumerable.Range(0, 10).All(language => Names(guide[language][7], herb[language]) && Names(guide[language][8], basic[language]) && Names(guide[language][8], alchemist[language])),
            "bandages: the guide calls the wild herb and the two workstations what the game calls them, in ten languages");
        // The group AI's menu names them in the plural.
        var kits = new[] { "aid kits", "응급 처치 도구", "trousses de secours", "Verbandkästen", "аптечки", "急救箱", "急救箱", "救急箱", "botiquines", "kits de primeiros socorros" };
        var bandages = new[] { "bandages", "붕대", "bandages", "Verbände", "повязки", "绷带", "繃帶", "包帯", "vendas", "bandagens" };
        Check(new[] { GroupAiText.MenuBandagesFromBag, GroupAiText.Notice }.All(text => Enumerable.Range(0, 10)
                .All(language => Names(text.AllLanguages[language], kits[language]) && Names(text.AllLanguages[language], bandages[language]))),
            "bandages: the group AI's menu text uses the names of the items, in ten languages");
    }
}
