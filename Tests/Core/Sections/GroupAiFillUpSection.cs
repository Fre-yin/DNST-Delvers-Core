using DungeonSettlersDelvers.Core;
using static TestKit;
using Can = DungeonSettlersDelvers.Core.GroupAiFillUpRules.Can;
using Kind = DungeonSettlersDelvers.Core.BandageRules.Kind;

// Filling the party up after a fight (GroupAiFillUpRules): who and how far, the healer's skill and walk, the bandage that stands in.
internal static class GroupAiFillUpSection
{
    internal static void Run()
    {
        Check(GroupAiFillUpRules.Fills(false, 0.749) && !GroupAiFillUpRules.Fills(false, 0.75) && GroupAiFillUpRules.Fills(true, 0.75)
                && GroupAiFillUpRules.Fills(true, 0.899) && !GroupAiFillUpRules.Fills(true, 0.90),
            "fill up: it begins below 75 percent of the whole health and goes on to 90 percent");
        Check(GroupAiFillUpRules.Covered(600, 1000, 300) && !GroupAiFillUpRules.Covered(600, 1000, 299) && !GroupAiFillUpRules.Covered(950, 1000, 0)
                && !GroupAiFillUpRules.Covered(0, 0, 10),
            "fill up: a heal under way that reaches the end is waited for");
        Check(GroupAiFillUpRules.Order.SequenceEqual(new[] { "SKILL_HealingTouchAttack", LifebloomRules.SkillKey, "SKILL_StrangeSeed" })
                && GroupAiRules.HasReserve(0f, 40f, 0f, GroupAiFillUpRules.Reserve) && GroupAiRules.HasReserve(15f, 40f, 3f, GroupAiFillUpRules.Reserve)
                && !GroupAiRules.HasReserve(14f, 40f, 3f, GroupAiFillUpRules.Reserve),
            "fill up: the skill without a cost comes first and is not bound to the 30 percent of the energy that are left");
        Check(Choose((Can.Cast, null), (Can.Cast, null)) == "Cast:0:" && Choose((Can.No, "reach"), (Can.Walk, "reach")) == "Walk:1:reach"
                && Choose((Can.Later, "cooldown"), (Can.Cast, null)) == "Cast:1:" && Choose((Can.No, "reserve"), (Can.Later, "cooldown")) == "Later:1:cooldown",
            "fill up: the first skill that goes now, a cooldown is waited for and is no missing healer");
        Check(Choose((Can.No, "reach"), (Can.No, "reserve"), (Can.No, "nocell")) == "No:-1:reserve" && Choose((Can.No, "reach"), (Can.No, "nocell")) == "No:-1:reach"
                && Choose() == "No:-1:noskill",
            "fill up: without a skill the reason names the energy kept for the fight first");
        OnHerself();
        OrderedByThePlayer();
        Check(GroupAiFillUpRules.WhileHeld("healer-hold", Can.Cast, null) == (Can.Later, "healer-hold") && GroupAiFillUpRules.WhileHeld("healer-hold", Can.Later, "cooldown") == (Can.Later, "healer-hold")
                && GroupAiFillUpRules.WhileHeld("healer-hold", Can.No, "reserve") == (Can.No, "reserve") && GroupAiFillUpRules.WhileHeld("healer-hold", Can.No, "reach") == (Can.No, "reach")
                && GroupAiFillUpRules.WhileHeld("work", Can.No, "reach") == (Can.Later, "work") && GroupAiFillUpRules.WhileHeld("work", Can.No, "reserve") == (Can.No, "reserve"),
            "fill up: a healer the player holds back is waited for when it could heal, one without the energy or a way is not");
        Check(GroupAiFillUpRules.ArrivesOnly("walks") && GroupAiFillUpRules.ArrivesOnly("casts") && !GroupAiFillUpRules.ArrivesOnly("order") && !GroupAiFillUpRules.ArrivesOnly("healer-hold")
                && !GroupAiFillUpRules.ArrivesOnly("work") && !GroupAiFillUpRules.ArrivesOnly(null),
            "fill-up: a healer that only ends its step or cast stays beside the member it went to");
        Check(GroupAiFillUpRules.GameHeals(10f, 11.5f) && !GroupAiFillUpRules.GameHeals(10f, 11.6f) && !GroupAiFillUpRules.GameHeals(null, 10f) && !GroupAiFillUpRules.GameHeals(10f, 9f),
            "fill up: a member the game heals with the touch gets no order, the moment between two touches included");
        Func<int, int, bool> open = (x, y) => x is >= 0 and <= 6 && y is >= 0 and <= 2 && (x, y) != (2, 1);
        Check(GroupAiFillUpRules.WalkCell((0, 1), 8, open, (x, y) => GroupAiRules.Distance(x, y, 6, 1) <= 1) is { X: 5 }
                && GroupAiFillUpRules.WalkCell((0, 1), 4, open, (x, y) => GroupAiRules.Distance(x, y, 6, 1) <= 1) == null
                && GroupAiFillUpRules.WalkCell((0, 1), 0, open, (_, _) => true) == null
                && GroupAiFillUpRules.WalkCell((0, 0), 1, (x, y) => (x, y) == (1, 1), (_, _) => true) == null,
            "fill up: the nearest free cell the healer reaches the member from, within its steps and not between two corners");
        // Along a wall (nothing above y 137): the healer at (437,137), the leader at (439,137), a summon at (438,138), the hurt member at
        // (440,137), another one at (441,137) and a dead enemy at (438,137).
        var stood = new HashSet<(int X, int Y)> { (437, 137), (439, 137), (438, 138), (440, 137), (441, 137) };
        Func<int, int, bool> floor = (x, y) => x is >= 435 and <= 442 && y is 137 or 138;
        Func<int, int, bool> beside = (x, y) => GroupAiRules.Distance(x, y, 440, 137) <= 1 && !stood.Contains((x, y));
        Check(GroupAiFillUpRules.WalkCell((437, 137), 8, floor, beside) == (439, 138)
                && GroupAiFillUpRules.WalkCell((437, 137), 8, (x, y) => floor(x, y) && !stood.Contains((x, y)), beside) == null,
            "fill up: the way leads past the own side and the dead, and ends on a free cell");
        Func<Kind, bool> all = _ => true;
        Check(GroupAiFillUpRules.Bandage(600, 1000, all) == Kind.Light && GroupAiFillUpRules.Bandage(590, 1000, all) == Kind.Heavy
                && GroupAiFillUpRules.Bandage(490, 1000, all) == Kind.Herbal && GroupAiFillUpRules.Bandage(340, 1000, all) == Kind.Salve
                && GroupAiFillUpRules.Bandage(590, 1000, kind => kind is Kind.Light or Kind.Salve) == Kind.Salve
                && GroupAiFillUpRules.Bandage(100, 1000, kind => kind is Kind.Light or Kind.Heavy) == Kind.Heavy && GroupAiFillUpRules.Bandage(100, 1000, _ => false) == null,
            "fill up: the smallest bandage that brings the member to 75 percent, else the largest there is");
        Check(new int?[] { null, -1, 0, 1, 15 }.All(type => GroupAiFillUpRules.BusyWith(type) == null) && GroupAiFillUpRules.BusyWith(4) == "sleeps"
                && new int?[] { 5, 10, 16, 101, 102, 110, 130, 151, 153, 1001 }.All(type => GroupAiFillUpRules.BusyWith(type) == "work"),
            "fill up: who works, eats, feeds or rescues goes on with it");
        Check(GroupAiFillUpRules.Line("h", "t", 0.623, "cast", "SKILL_DelversLifebloom", 21f, 40f, null, 7)
                    == "CORE_AI_FILLUP healer=h target=t life=0.62 result=cast with=SKILL_DelversLifebloom energy=21/40 why=- tick=7"
                && GroupAiFillUpRules.Line(null, "t", 0.5, "none", null, 0f, 0f, "nohealer", 8) == "CORE_AI_FILLUP healer=- target=t life=0.50 result=none with=- energy=- why=nohealer tick=8"
                && GroupAiFillUpRules.EndLine("full", 3, 1, 9) == "CORE_AI_FILLUP_END why=full casts=3 bandages=1 tick=9",
            "fill up: every decision is written with the healer, the member, its health, the skill or bandage, the energy and the reason");
        Wiring();
    }

    static void Wiring()
    {
        var core = FindCoreSourceDirectory();
        string Body(string file, string head) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), head) ?? "";
        bool InOrder(string text, params string[] parts)
        {
            var at = -1;
            foreach (var part in parts)
                if ((at = text.IndexOf(part, at + 1, StringComparison.Ordinal)) < 0) return false;
            return true;
        }
        Check(InOrder(Body("GroupAiFillUp.cs", "internal static void OnGameTick("), "party.Exists(InCombat)", "due = true", "return;", "if (!due ||", "!GroupAiFormation.Rests", "Fill("),
            "fill up: it needs a fight before it, a new one ends it, and it waits while the leader walks");
        Check(InOrder(Body("GroupAiFillUp.cs", "private static void Fill("), "Lies(target)", "GroupAiAftercare.Dresses(", "GroupAiFillUpRules.Covered(", "later is { }", "Bandage("),
            "fill up: an open wound is dressed first, and a bandage only stands in when no healer can and none is worth waiting for");
        Check(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiAftercare.cs")) is var care && InOrder(care, "internal static bool Dresses(", "Wounds.IsOpen(guid)", "GroupAiBandageUse.Puts(unit,", "&& Pick("),
            "fill up: an open wound counts as dressed next until the bandage is on, also when it was the last one");
        Check(InOrder(Body("GroupAiFillUp.cs", "private static (string Why, bool Passes)? Held("), "GroupAiGate.OpenFor(healer)", "GroupAiStance.PlayerQuiet(", "GroupAiFormation.HeldBack(", "Busy(healer)"),
            "fill up: a healer that waits for orders, has its automatic attack off, follows the player's order or works does not heal");
        Check(InOrder(Body("GroupAiFillUp.cs", "private static void Fill("), "GroupAiFillUpRules.GameHeals(", "StayBeside(seen.Healer)", "GroupAiFillUpRules.ArrivesOnly(why)", "StayBeside(healer.Unit)")
                && InOrder(Body("GroupAiFillUp.cs", "private static void StayBeside("), "OffPlace(healer)", "GroupAiGate.OpenFor(healer)", "!GroupAiStance.PlayerQuiet(", "waitsThere.Add(")
                && Body("GroupAiFillUp.cs", "internal static void Displace(").Contains("lastTarget.Remove(healer)", StringComparison.Ordinal),
            "fill-up: the formation does not call a healer back while the game's healing touch comes from beside the member");
        Check(InOrder(Body("GroupAiFillUp.cs", "private static (Can Can, string Skill, string Why, Vector2Int? Cell) Ask("), "GroupAiFillUpRules.Choose(", "GroupAiFillUpRules.WhileHeld(", "return (can, null, why, null);"),
            "fill up: a healer that is held up never casts, whatever its skills say");
        Check(Body("GroupAiFillUp.cs", "private static void Bandage(").Contains("if (!GroupAiSettings.Enabled ||", StringComparison.Ordinal)
                && Body("GroupAiFillUp.cs", "private static Vector2Int? WalkTo(").Contains("GroupAiFormation.Leader == guid", StringComparison.Ordinal)
                && Body("GroupAiFormation.cs", "private static void SendToPlaces(").Contains("GroupAiFillUp.Out(unit)", StringComparison.Ordinal),
            "fill up: with the formation alone nobody takes a bandage, its leader does not walk, and it leaves the healer to it");
        Check(GroupAiFillUpRules.BeginsBelow == 0.75 && GroupAiFillUpRules.UsesForHeal(null, 700, 700) && GroupAiFillUpRules.UsesForHeal(null, 100, 700)
                && GroupAiFillUpRules.UsesForHeal(true, 524.9, 700) && !GroupAiFillUpRules.UsesForHeal(true, 525, 700) && !GroupAiFillUpRules.UsesForHeal(true, 0, 0)
                && !GroupAiFillUpRules.UsesForHeal(true, double.NaN, 700) && !GroupAiFillUpRules.UsesForHeal(false, 100, 700),
            "fill up: the player's bandage is used up at any health, the AI's for the heal only below 75 %, and its one against a closed wound comes back");
        Check(Body("GroupAiFormation.cs", "private static string NotKept(").Contains("!on && notFree == GroupAiFormationWorkRules.Why ? \"off\"", StringComparison.Ordinal),
            "formation: a member whose formation is off is written as off, not as kept at its work");
    }

    // The player orders the same heal on the same member: Core's note of its own cast would have cancelled the walk to it.
    static void OrderedByThePlayer()
    {
        var core = FindCoreSourceDirectory();
        Check(PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, "GroupAiPlayerOrder.cs")), "internal static void Take(")
                .Contains("GroupAiFillUp.Displace(CoreGame.GuidOf(unit));", StringComparison.Ordinal)
                && PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, "GroupAiFillUp.cs")), "internal static void Displace(")
                    .Contains("acts.Remove(healer);", StringComparison.Ordinal),
            "fill up: an order of the player drops what the healer was sent to do, so the walk of the ordered heal stays free");
    }

    // The hurt one is the healer herself: a skill its caster cannot take is no answer, so it is never tried and nothing is lost by it.
    static void OnHerself()
    {
        var asked = 0;
        bool Never() { asked++; return false; }
        bool Takes() { asked++; return true; }
        Check(!GroupAiFillUpRules.Refuses(false, Never) && asked == 0, "fill up: for another member nobody asks whether the skill takes its caster");
        Check(GroupAiFillUpRules.Refuses(true, Never) && !GroupAiFillUpRules.Refuses(true, Takes) && asked == 2,
            "fill up: the healer herself is out for the healing touch and stays in for Lifebloom");
        var tried = new List<string>();
        (Can Can, string Why) Answer(string skill, Func<bool> takes, Can otherwise)
        {
            if (GroupAiFillUpRules.Refuses(true, takes)) return (Can.No, GroupAiFillUpRules.CasterWhy);
            tried.Add(skill);
            return (otherwise, otherwise == Can.Later ? "cooldown" : null);
        }
        Check(Choose(Answer("touch", Never, Can.Cast), Answer("lifebloom", Takes, Can.Cast), Answer("seed", Takes, Can.Cast)) == "Cast:1:"
                && Choose(Answer("touch", Never, Can.Cast), Answer("lifebloom", Takes, Can.Later), Answer("seed", Takes, Can.Cast)) == "Cast:2:"
                && Choose(Answer("touch", Never, Can.Cast), Answer("lifebloom", Takes, Can.Later)) == "Later:1:cooldown" && !tried.Contains("touch"),
            "fill up: she takes Lifebloom first and then the seed, or waits for it, the touch on herself is never tried");
        Check(Choose(Answer("touch", Never, Can.Cast)) == "No:-1:caster", "fill up: with the touch alone she cannot heal herself, which is no lost try");
        var ask = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFillUp.cs")),
            "private static (Can Can, string Why, Vector2Int? Cell) AskSkill(");
        Check(ask.IndexOf("GroupAiPolicy.TakesCaster(inMap, healer, skill)", StringComparison.Ordinal) is > 0 and var refused
                && refused < ask.IndexOf("lost.TryGetValue(", StringComparison.Ordinal),
            "fill up: it asks the same question as the choice in a fight, before the lost tries");
    }

    static string Choose(params (Can Can, string Why)[] skills)
    {
        var (can, index, why) = GroupAiFillUpRules.Choose(skills);
        return can + ":" + index + ":" + why;
    }
}
