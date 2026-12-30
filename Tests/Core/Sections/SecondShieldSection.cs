using DungeonSettlersDelvers.Core;
using static TestKit;

// A second shield in the weapon hand: attack speed, wear in turn, the player's drop, and the basic attack in a save.
internal static class SecondShieldSection
{
    const string Attack = "SKILL_DelversTestAttack";

    internal static void Run()
    {
        Speed();
        Wear();
        Wish();
        BasicAttack();
        Save();
        Flight();
    }

    static void Flight()
    {
        Check(ShieldFlightRules.TicksOf(0.2f) == 12 && ShieldFlightRules.TicksOf(0.15f) == 9 && ShieldFlightRules.TicksOf(0f) == 1,
            "thrown shield: a leg lasts its seconds of the game's clock");
        Check(ShieldFlightRules.Progress(100, 100, 12) == 0f && ShieldFlightRules.Progress(106, 100, 12) == 0.5f && ShieldFlightRules.Progress(112, 100, 12) == 1f
            && ShieldFlightRules.Progress(130, 100, 12) == 1f && ShieldFlightRules.Progress(90, 100, 12) == 0f, "thrown shield: it arrives at the end of the leg and waits there");
        Check(!ShieldFlightRules.TurnsBack(112, 100, 12) && !ShieldFlightRules.TurnsBack(120, 100, 12) && ShieldFlightRules.TurnsBack(121, 100, 12),
            "thrown shield: sent on by nobody it turns back soon");
        Check(ShieldFlightRules.BackTicks(0f) == 5 && ShieldFlightRules.BackTicks(6f) == 12 && ShieldFlightRules.BackTicks(100f) == 18, "thrown shield: the way back is short from everywhere");
        Check(ShieldFlightRules.Overdue(99, 100) && !ShieldFlightRules.Overdue(400, 100) && ShieldFlightRules.Overdue(401, 100),
            "thrown shield: no flight lasts longer than five seconds or into an earlier save");
    }

    static void Speed()
    {
        Check(SecondShieldRules.Slows(new[] { "AttackSpeedPerModifier_-30", "PhysicalResistance_8", null, "GuardChance_10" }) == 30
            && SecondShieldRules.Slows(new[] { "PhysicalResistance_8" }) == 0 && SecondShieldRules.Slows(new[] { "AttackSpeedPerModifier_x" }) == 0,
            "second shield: only the attack speed a shield takes counts");
        Check(SecondShieldRules.Slows(new[] { "AttackSpeedPerModifier_15" }) == 0, "second shield: an item that speeds up slows nothing");
        Check(SecondShieldRules.SpeedBack(30) == 30 && SecondShieldRules.SpeedBack(60) == 60, "second shield: who has the skill is slowed by no shield, one or two");
        Check(SecondShieldRules.SpeedBack(0) == 0 && SecondShieldRules.SpeedBack(300) == SecondShieldRules.SpeedMost, "second shield: without a shield nothing is given back, and never more than the most");
    }

    static void Wear()
    {
        var hands = new List<int?>();
        int? last = null;
        for (var i = 0; i < 4; i++) hands.Add(last = SecondShieldRules.Wears(true, true, last));
        Check(hands.SequenceEqual(new int?[] { 1, 0, 1, 0 }), "second shield: two shields wear in turn, the shield hand first");
        Check(SecondShieldRules.Wears(true, false, 0) == 0 && SecondShieldRules.Wears(false, true, 1) == 1 && SecondShieldRules.Wears(false, false, 0) == null,
            "second shield: a single shield wears wherever it is");
        Check(SecondShieldRules.Drawn("a", "b", false) == "b" && SecondShieldRules.Drawn(null, "b", false) == "b" && SecondShieldRules.Drawn("a", null, true) == "a",
            "second shield: the shield hand's own shield is the one drawn there, else the one in the weapon hand");
        Check(SecondShieldRules.Drawn("a", null, false) == null && SecondShieldRules.Drawn(null, null, true) == null,
            "second shield: with a torch on the shield hand's place no shield is drawn there");
    }

    static void Wish()
    {
        var wish = new SecondShieldWish();
        Check(!wish.Take("u", "i", 0f), "second shield: nothing dropped, nothing wished");
        wish.Note("u", "i", 5f);
        Check(!wish.Take("other", "i", 5f) && !wish.Take("u", "other", 5f) && wish.Take("u", "i", 5.5f) && !wish.Take("u", "i", 5.5f),
            "second shield: a drop counts once, for its unit and item");
        wish.Note("u", "i", 5f);
        Check(!wish.Take("u", "i", 6.5f), "second shield: a drop the game never carried out is forgotten");
    }

    static DelversTreeSkill Definition() => new()
    {
        Key = Attack, BasicAttack = true, Template = "SKILL_BasicClubAttack", Names = new Dictionary<string, string> { ["en"] = "Strike" },
        Descriptions = new Dictionary<string, string> { ["en"] = "Strikes." }
    };

    static void BasicAttack()
    {
        var placed = Definition();
        placed.Tree = "Shield";
        var passive = Definition();
        passive.Passive = true;
        Check(TreeSkillRules.Problem(Definition()) == null && TreeSkillRules.Problem(placed) != null && TreeSkillRules.Problem(passive) != null,
            "basic attack: active and in no tree");
        var registry = new TreeSkillRegistry();
        registry.Register("test-pack", Definition(), new object());
        var second = Definition();
        second.Key += "B";
        registry.Register("test-pack", second, new object());
        Check(registry.Find(Attack)?.BasicAttack == true && registry.Find(second.Key) != null, "basic attack: takes no place from another");
    }

    static void Save()
    {
        const string unit = "00000000-0000-4000-8000-000000000002";
        var text = "{\"EntityComponents\":{\"" + unit + "\":[{\"Type\":8,\"Data\":{\"$type\":\"Refactor.SkillComponentSaveData, Assembly-CSharp\","
            + "\"BasicSkills\":[\"SKILL_BasicPunchAttack\",\"" + Attack + "\"],\"ActiveSkills\":[],\"PassiveSkills\":[],\"Cooldowns\":{},\"SkillDurations\":{},\"AutoUse\":{}}}]}}";
        var kept = new List<CoreSaveSkills.Entry>();
        var native = CoreSaveSkills.ToNative(text, kept);
        Check(!native.Contains(Attack) && native.Contains("SKILL_BasicPunchAttack"), "basic attack: the game's part of a save never names it");
        Check(kept.Count == 0, "basic attack: nothing is kept for it, loading chooses the basic attack anew");
    }
}
