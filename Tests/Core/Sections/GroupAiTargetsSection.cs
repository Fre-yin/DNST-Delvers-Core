using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiTargetsSection
{
    internal static void Run()
    {
        FallenAndExcluded();
        PartyFocusOrder();
    }

    static void FallenAndExcluded()
    {
        Check(GroupAiRules.ProtectCandidate(true, false, false) && !GroupAiRules.ProtectCandidate(true, true, false)
                && GroupAiRules.ProtectCandidate(true, true, true) && !GroupAiRules.ProtectCandidate(false, false, false)
                && GroupAiRules.KeepProtect("A", 11.0, 10.5, true) && !GroupAiRules.KeepProtect("A", 11.0, 10.5, false),
            "bandits: a fallen unit is no protect target while fallen units are skipped; a held one that stopped threatening goes");
        Check(GroupAiRules.SkipsFallenNow(true, false, 1, 1) && !GroupAiRules.SkipsFallenNow(true, false, 1, 0)
                && !GroupAiRules.SkipsFallenNow(true, false, 0, 0) && !GroupAiRules.SkipsFallenNow(true, true, 2, 2)
                && !GroupAiRules.SkipsFallenNow(false, false, 2, 2),
            "bandits: a fallen combat target is dropped between decisions while a capable unit stands within reach");
        Check(GroupAiRules.CombatTargetAction(false, false, false) == "keep" && GroupAiRules.CombatTargetAction(false, true, false) == "skip-downed"
                && GroupAiRules.CombatTargetAction(false, true, true) == "finish" && GroupAiRules.CombatTargetAction(true, false, false) == "skip-excluded"
                && GroupAiRules.CombatTargetAction(true, true, true) == "skip-excluded"
                && GroupAiRules.SlowRingCounts(true, false, 5) && !GroupAiRules.SlowRingCounts(true, true, 1)
                && !GroupAiRules.SlowRingCounts(true, false, 6) && !GroupAiRules.SlowRingCounts(false, false, 1),
            "bandits: a test dummy as combat target is turned away from, a fallen one too unless it may be finished; the ring counts only capable players in reach");
    }

    // A chosen target out of the skill's reach: the skill goes at an enemy beside the member.
    static void Beside(Func<string, int, float, int, bool, GroupAiRules.FocusCandidate> c)
    {
        var far = c("far", 1, 1f, 4, false);
        var blade = c("blade", 2, 0.9f, 1, true);
        var weak = c("weak", 2, 0.4f, 1, true);
        var boss = c("boss", 2, 0.1f, 1, true);
        Check(GroupAiRules.BesidePick(new[] { far, blade }, null, null, 1) == "blade" && GroupAiRules.BesidePick(new[] { far }, null, null, 1) == null
                && GroupAiRules.BesidePick(new[] { far, blade, weak }, null, null, 1) == "weak",
            "party skill: with the chosen target out of reach the enemy in reach takes it, by the usual order, and nobody when none is");
        Check(GroupAiRules.BesidePick(new[] { weak, blade }, "blade", null, 1) == "blade" && GroupAiRules.BesidePick(new[] { weak, far }, "far", null, 1) == "weak",
            "party skill: the enemy the role goes for comes first, but only in reach");
        Check(GroupAiRules.BesidePick(new[] { boss, blade }, null, "boss", 1) == "blade" && GroupAiRules.BesidePick(new[] { boss, far }, null, "boss", 1) == "boss",
            "party skill: a boss that waits for its adds is taken only when nothing else is in reach");
        Check(GroupAiRules.StrikesBeside(GroupAiRole.Melee, false, false) && GroupAiRules.StrikesBeside(GroupAiRole.Ranged, false, false)
                && GroupAiRules.StrikesBeside(GroupAiRole.Caster, false, false) && !GroupAiRules.StrikesBeside(GroupAiRole.Melee, true, false)
                && !GroupAiRules.StrikesBeside(GroupAiRole.Ranged, false, true) && !GroupAiRules.StrikesBeside(GroupAiRole.Heal, false, false),
            "party skill: the player's order and a taunt keep the target, the healer keeps its own");
        Check(GroupAiRules.StrikesBeside(GroupAiRole.Shield, false, false) && !GroupAiRules.StrikesBeside(GroupAiRole.Shield, false, false, hunts: true)
                && !GroupAiRules.StrikesBeside(GroupAiRole.Shield, true, false) && !GroupAiRules.StrikesBeside(GroupAiRole.Shield, false, true),
            "party skill: a tank strikes the enemy in reach too, but not while it is after an attacker of somebody else");
        Check(GroupAiRules.KeepsBeside(false, true, false) && !GroupAiRules.KeepsBeside(true, true, false) && !GroupAiRules.KeepsBeside(false, true, true)
                && !GroupAiRules.KeepsBeside(false, false, false),
            "party skill: it stays on the enemy it reaches when it does not reach the one the role goes for; the basic attack does not");
        var source = FindCoreSourceDirectory();
        string body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(source, file)), method) ?? "";
        var beside = body("GroupAiFocus.cs", "internal static GroupAiSituation.Figure Beside(");
        Check(beside.Contains("forced, tank && Hunts(s))", StringComparison.Ordinal) && beside.Contains("if (tank && ", StringComparison.Ordinal)
                && body("GroupAiFocus.cs", "private static bool Hunts(").Contains("GoesToFoe(", StringComparison.Ordinal),
            "party skill: the tank's own exceptions are asked, and it takes nobody who does not fight yet");
        var reaches = body("GroupAiSkillRange.cs", "internal static int Of(");
        Check(reaches.Contains("unit.Faction != FactionType.Player || !Varies(key, data)) return data.Range;", StringComparison.Ordinal) && reaches.Contains("Calculator.GetAdjustedRange(data, owner)", StringComparison.Ordinal)
                && reaches.Contains("if (key != GroupAiRules.RainSkill) range = FalconEyes.ExtendedRange(owner, data, range);", StringComparison.Ordinal),
            "skill range: Close Aim, then Falcon Eyes; the arrow rain and everybody who is no player unit keep the range of the table");
        Check(Directory.GetFiles(FindCoreSourceDirectory(), "GroupAi*.cs").Where(file => Path.GetFileName(file) is var name && !name.Contains("Bandit", StringComparison.Ordinal) && name != "GroupAiSkillRange.cs"
                    && name != "GroupAiLedArea.cs").All(file => File.ReadAllText(file) is var text && !text.Contains(".GetRange(", StringComparison.Ordinal) && !text.Contains("GetSkillData(skill.Key)?.Range", StringComparison.Ordinal)
                    && !text.Contains("Sheet(s.BasicAttack)?.Range ?? 1", StringComparison.Ordinal)),
            "skill range: the group AI and the formation ask one place for it");
        Check(body("GroupAiPolicy.cs", "private static Choice Damage(").Contains("GroupAiFocus.Beside(s, slot.Range)", StringComparison.Ordinal)
                && body("GroupAiPolicy.cs", "private static Choice Redeem(").Contains("GroupAiFocus.Beside(s, slot.Range)", StringComparison.Ordinal)
                && body("GroupAiPolicyRoles.cs", "private static Choice Ranged(").Contains("GroupAiFocus.Beside(s,", StringComparison.Ordinal)
                && body("GroupAiRoleMoves.cs", "private static IEntity Turned(").Contains("GroupAiRules.KeepsBeside(", StringComparison.Ordinal),
            "party skill: every damage choice and the last step of the target know the enemy beside the member");
        Check(GroupAiRules.TakesGridFoe(true, true, true, false, false) && !GroupAiRules.TakesGridFoe(false, true, true, false, false)
                && !GroupAiRules.TakesGridFoe(true, false, true, false, false) && !GroupAiRules.TakesGridFoe(true, true, false, false, false)
                && !GroupAiRules.TakesGridFoe(true, true, true, true, false) && !GroupAiRules.TakesGridFoe(true, true, true, false, true),
            "party target: the attacks take the enemy in the grid the role damage goes for, not outside the formation, in a seed or after a refused way");
        var choose = body("GroupAiFocus.cs", "internal static IEntity Choose(");
        int at(string part) => choose.IndexOf(part, StringComparison.Ordinal);
        Check(at("OrderedFoe(s, range)") >= 0 && at("OrderedFoe(s, range)") < at("if (forced != null)") && at("if (forced != null)") < at("GridFoe(s, range)")
                && at("GridFoe(s, range)") < at("FocusPick("),
            "party target: the player's order and a forced target come before the enemy in the grid, the choice by rank after it");
        var target = body("GroupAiPolicy.cs", "internal static IEntity Target(");
        var onItself = target.IndexOf("!GroupAiRoles.OnItself(skill.Key)", StringComparison.Ordinal);
        Check(onItself > target.IndexOf("planned.Target != null", StringComparison.Ordinal) && onItself >= 0 && onItself < target.IndexOf("GroupAiFocus.Choose(", StringComparison.Ordinal),
            "party target: a skill the member casts on itself is never aimed at the enemy in focus");
        var last = body("GroupAiPatches.cs", "private static void Postfix(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)");
        int then(string part) => last.IndexOf(part, StringComparison.Ordinal);
        Check(then("var game = __result;") >= 0 && then("var game = __result;") < then("Choose(__instance, skill, ref __result);")
                && then("Choose(__instance, skill, ref __result);") < then("GroupAiRoles.OnItself(skill?.Key)") && then("__result = game;") > then("GroupAiRoles.OnItself(skill?.Key)"),
            "party target: whichever choice comes first, with or without the group AI, a skill on the member itself stays on it");
    }

    static void PartyFocusOrder()
    {
        bool Afar(int farthest, bool melee) => GroupAiRules.FightsFromAfar(GroupAiRules.EnemyRoleFrom(null, false, false, farthest), melee);
        Check(!Afar(5, true) && !Afar(10, true) && Afar(5, false) && !Afar(1, true), "tank: the brawler and the chain knight are no ranged enemies, the thrower and the shaman are");
        Check(GroupAiRules.EnemyRoleFrom(null, false, false, 5) == "ranged" && GroupAiRules.FocusRank("ranged", true) == 1
                && !GroupAiRules.FightsFromAfar("heal", false) && !GroupAiRules.FightsFromAfar("guard", false) && GroupAiRules.FightsFromAfar("ranged", false),
            "tank: the order of targets keeps the brawler where it was");
        var c = (Func<string, int, float, int, bool, GroupAiRules.FocusCandidate>)((g, r, sh, d, re) =>
            new GroupAiRules.FocusCandidate { Guid = g, Rank = r, Share = sh, Distance = d, Reachable = re });
        var tieA = GroupAiRules.FocusPick(new[] { c("a", 2, 0.5f, 3, true), c("b", 2, 0.5f, 3, true) }, 42);
        var tieB = GroupAiRules.FocusPick(new[] { c("b", 2, 0.5f, 3, true), c("a", 2, 0.5f, 3, true) }, 42);
        Check(GroupAiRules.FocusRank("heal", true) == 0 && GroupAiRules.FocusRank("ranged", true) == 1 && GroupAiRules.FocusRank("melee", true) == 2
                && GroupAiRules.FocusRank("guard", true) == 3 && GroupAiRules.FocusRank("guard", false) == 2
                && GroupAiRules.EnemyRoleFrom("healer", false, false, 1) == "heal" && GroupAiRules.EnemyRoleFrom("archer", false, false, 1) == "ranged"
                && GroupAiRules.EnemyRoleFrom("guard", false, false, 1) == "guard" && GroupAiRules.EnemyRoleFrom("blade", true, false, 5) == "melee"
                && GroupAiRules.EnemyRoleFrom(null, true, true, 5) == "heal" && GroupAiRules.EnemyRoleFrom(null, false, true, 5) == "guard"
                && GroupAiRules.EnemyRoleFrom(null, false, false, 4) == "ranged" && GroupAiRules.EnemyRoleFrom(null, false, false, 1) == "melee"
                && GroupAiRules.HealsAllies(7, "SKILL_GlothHeal") && GroupAiRules.HealsAllies(8, "SKILL_ResurrectionGoblin")
                && !GroupAiRules.HealsAllies(1, "SKILL_Heal") && !GroupAiRules.HealsAllies(7, "SKILL_Buff")
                && GroupAiRules.HealerPattern("Pattern_FemaleGloth") && GroupAiRules.HealerPattern("GoblinChiefShaman") && !GroupAiRules.HealerPattern("Pattern_GoblinShaman")
                && GroupAiRules.FocusPick(new[] { c("guard", 3, 0.1f, 1, true), c("blade", 2, 0.9f, 2, true), c("healer", 0, 1f, 5, true) }, 1) == "healer"
                && GroupAiRules.FocusPick(new[] { c("healer", 0, 1f, 8, false), c("blade", 2, 0.9f, 2, true) }, 1) == "blade"
                && GroupAiRules.FocusPick(new[] { c("healer", 0, 1f, 8, false), c("guard", 3, 1f, 9, false) }, 1) == "healer"
                && GroupAiRules.FocusPick(new[] { c("x", 2, 0.8f, 2, true), c("y", 2, 0.4f, 4, true) }, 1) == "y"
                && GroupAiRules.FocusPick(new[] { c("x", 2, 0.5f, 2, true), c("y", 2, 0.5f, 4, true) }, 1) == "x"
                && tieA == tieB && tieA != null && GroupAiRules.FocusPick(null, 1) == null,
            "party focus: healer, ranged, melee, guard last for physical attackers; reachable, share, distance, then the fight's seed");
        var roleOf = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFocus.cs")), "internal static string RoleOf(") ?? "";
        Check(roleOf.Contains("if (skill.IsBasicAttackSkill) basicRange = skill.BaseRange;", StringComparison.Ordinal)
                && roleOf.Contains("EnemyRoleFrom(coreRole, heals, shield, basicRange)", StringComparison.Ordinal),
            "party focus: the reach of its basic attack makes an enemy a ranged one, not the farthest of its skills");
        Beside(c);
        Check(GroupAiRules.FocusReachable(false, 4, 4, 1) && !GroupAiRules.FocusReachable(false, 5, 4, 1) && !GroupAiRules.FocusReachable(false, 7, 8, 1)
                && GroupAiRules.FocusReachable(true, 4, 1, 1) && !GroupAiRules.FocusReachable(true, 5, 1, 1)
                && GroupAiRules.MeleeSwitchAllowed(false, 0.5f, false) && !GroupAiRules.MeleeSwitchAllowed(true, 0.5f, true)
                && !GroupAiRules.MeleeSwitchAllowed(false, 0.2f, false) && GroupAiRules.MeleeSwitchAllowed(false, 0.2f, true) && GroupAiRules.MeleeSwitchAllowed(false, null, false)
                && GroupAiRules.CellsBetween(0, 0, 3, 0).SequenceEqual(new[] { (1, 0), (2, 0) }) && GroupAiRules.CellsBetween(0, 0, 1, 1).Count == 0
                && GroupAiRules.FoeOnLine(0, 0, 4, 0, new[] { (2, 1) }) && !GroupAiRules.FoeOnLine(0, 0, 4, 0, new[] { (2, 3) })
                && !GroupAiRules.FoeOnLine(0, 0, 1, 0, new[] { (0, 1) })
                && GroupAiRules.FocusHolds(11.9f, 10f, true, false) && !GroupAiRules.FocusHolds(12f, 10f, true, false)
                && !GroupAiRules.FocusHolds(11f, 10f, false, false) && !GroupAiRules.FocusHolds(11f, 10f, true, true) && !GroupAiRules.FocusHolds(3f, 10f, true, false)
                && GroupAiRules.FocusLine("u", "t", null, 0, "heal", "rank", 5) == "CORE_AI_TARGET unit=u rule=focus rank=0 role=heal target=t previous=- reason=rank tick=5"
                && GroupAiRules.FocusNativeHealersKey == "groupai.focus.native-healers",
            "party focus: exact skill range, melee at most 3 cells further and not past a foe, keeps a target below 25 %, holds 2 game seconds");
    }
}
