using DungeonSettlersDelvers.Core;
using static TestKit;
using Rules = DungeonSettlersDelvers.Core.GroupAiMainTankRules;
using Second = DungeonSettlersDelvers.Core.GroupAiSecondTankRules;

// One main tank for each fight (GroupAiMainTankRules) and what a second one does (GroupAiSecondTankRules).
internal static class GroupAiMainTankSection
{
    internal static void Run()
    {
        Check(Next(null, false, 0f, T("a", 0, 1), T("b", 0, 3)) == "b|open|skills" && Next(null, false, 0f, T("a", 0, 2), T("b", 0, 2, true)) == "b|open|skills"
                && Next(null, false, 0f, T("a", 0, 2), T("b", 0, 2)) == "a|open|skills" && Next(null, false, 0f) == "-|open|-",
            "main tank: at first the one with the most taunts, then the leader, then the first of the group");
        Check(Next("b", false, 1f, T("a", 2, 0), T("b", 1, 3)) == "a|settled|holds" && Next("b", false, 1f, T("a", 1, 0), T("b", 1, 3)) == "b|open|-"
                && Next("b", false, 1f, T("a", 2, 0), T("b", 2, 3), T("c", 3, 0)) == "c|settled|holds" && Next("a", false, 1f, T("a", 0, 2), T("b", 0, 3)) == "a|open|-",
            "main tank: whoever has more enemies on it than every other settles it, a tie does not");
        Check(Next("b", false, Rules.SettleSeconds, T("a", 1, 0), T("b", 1, 3)) == "b|settled|time" && Next("b", false, Rules.SettleSeconds - 0.1f, T("a", 0, 0), T("b", 0, 3)) == "b|open|-",
            "main tank: it stands at the latest when the time is over");
        Check(Next("a", true, 20f, T("a", 0, 0), T("b", 5, 3)) == "a|settled|-" && Next("a", true, 20f, T("b", 0, 3), T("c", 2, 0)) == "c|settled|gone"
                && Next("a", true, 20f, T("b", 0, 3), T("c", 0, 0)) == "b|settled|gone" && Next("b", true, 30f, T("a", 4, 5), T("b", 0, 1)) == "b|settled|-",
            "main tank: settled it changes only when it is gone, and one that gets up again does not take it back");
        Check(Rules.Line("a", "holds", new[] { T("a", 2, 1), T("b", 0, 3) }, 7) == "CORE_AI_MAIN_TANK main=a why=holds tanks=a:foes=2:taunts=1|b:foes=0:taunts=3 tick=7",
            "main tank: the line names the reason and what every tank had");

        Check(GroupAiRoleRules.Acting(TacticalRole.Tank, false, true, true) == TacticalRole.Damage && GroupAiRoleRules.Acting(TacticalRole.Tank, true, false, true) == TacticalRole.Damage
                && GroupAiRoleRules.Acting(TacticalRole.Tank, false, false, true) == TacticalRole.Neutral && GroupAiRoleRules.Acting(TacticalRole.Support, true, true, true) == TacticalRole.Support
                && GroupAiRoleRules.Acting(TacticalRole.Tank, true, true) == TacticalRole.Tank,
            "second tank: it acts by the role damage, switched off and without the group AI by none");
        Check(new[] { "SKILL_GuardiansTaunt", "SKILL_VileInsult", "SKILL_DualRequest" }.All(skill => GroupAiRoleRules.IsTaunt(skill) && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, skill, 1f))
                && !GroupAiRoleRules.IsTaunt("SKILL_ShieldUp") && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Tank, "SKILL_DualRequest", 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_DualRequest", true, 1f),
            "role damage: no taunt by itself, one on a priority place stays");
        var asked = 0;
        bool Up(string skill, bool second, float share, bool attacked) => Second.ShieldsUp(skill, second, share, () => { asked++; return attacked; });
        Check(!Up(Second.ShieldUpSkill, false, 0.2f, true) && !Up(Second.ShieldUpSkill, true, 0.3f, true) && !Up("SKILL_GuardBarrier", true, 0.2f, true) && asked == 0,
            "second tank: nobody looks for its attackers before Shield Up, its place and its health fit");
        Check(Up(Second.ShieldUpSkill, true, 0.29f, true) && !Up(Second.ShieldUpSkill, true, 0.2f, false)
                && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, Second.ShieldUpSkill, 0.2f, true) && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, Second.ShieldUpSkill, 0.2f)
                && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_GuardBarrier", 0.2f, true) && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_GuardiansTaunt", 0.2f, true),
            "second tank: Shield Up only in need and with an enemy on it, the other tank skills not");
        Check(Second.Pick(new[] { A("x", 0.5f, 2), A("y", 0.4f, 6), A("z", 0.4f, 3) }, null)?.Foe == "z" && Second.Pick(new[] { A("x", 0.5f, 2), A("y", 0.4f, 6) }, "x")?.Foe == "x"
                && Second.Pick(new[] { A("x", 0.1f, 1, true), A("y", 0.9f, 6) }, "x")?.Foe == "y" && Second.Pick(new[] { A("x", 0.1f, 1, true) }, null) == null,
            "second tank: it takes the enemy off the weakest member, goes on with it, and leaves those the main tank can taunt");
        Check(Second.Rescue(true, true, false) == Second.Step.Single && Second.Rescue(false, true, false) == Second.Step.Area && Second.Rescue(false, true, true) == Second.Step.Walk
                && Second.Rescue(false, false, false) == Second.Step.Walk,
            "second tank: the taunt on one enemy first, the one on all only without an enemy of the main tank, else on foot");
        Check(Second.MainTaunts(true, true, Second.MainTauntSeconds) && !Second.MainTaunts(true, true, Second.MainTauntSeconds + 0.1f) && !Second.MainTaunts(false, true, 0f)
                && !Second.MainTaunts(true, false, 0f),
            "second tank: it waits for a taunt of the main tank that comes within a second");
        Check(Second.MayTaunt(false, false, false) && !Second.MayTaunt(true, false, false) && Second.MayTaunt(true, true, false) && Second.MayTaunt(true, false, true),
            "second tank: a basic attack taunts only the enemy of its rescue or of the player's order");
        TheRescueGoesFirst();
        ItHeals();
        var roles = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs"));
        Check(roles.IndexOf("GroupAiMainTank.Look(", StringComparison.Ordinal) is > 0 and var at && at < roles.IndexOf("GroupAiSecondTank.Look(", StringComparison.Ordinal)
                && roles.IndexOf("GroupAiSecondTank.Look(", StringComparison.Ordinal) < roles.IndexOf("GroupAiRoleMoves.Look(", StringComparison.Ordinal),
            "main tank: known before the ways of the tanks and the damage dealers are read");
    }

    // What a second tank keeps back while it is to taunt an enemy off a member.
    static void TheRescueGoesFirst()
    {
        Check(Second.TauntSoon(true, true, 0f) && Second.TauntSoon(true, true, 5f) && !Second.TauntSoon(true, true, 5.1f) && !Second.TauntSoon(false, true, 0f) && !Second.TauntSoon(true, false, 0f),
            "second tank: its skills wait for a taunt that is ready within five seconds, not for one switched off or refused by the game");
        Check(Second.WaitsForRescue("SKILL_StunCharge", false, 0.1f) && Second.WaitsForRescue("SKILL_IronClad", true, 0.3f) && !Second.WaitsForRescue("SKILL_IronClad", false, 0.29f)
                && !Second.WaitsForRescue(Second.ShieldUpSkill, true, 0.29f)
                && Second.WaitsForRescue(Second.ShieldUpSkill, false, 0.29f) && !Second.WaitsForRescue(LifebloomRules.SkillKey, false, 1f),
            "second tank: Shield Up and Iron Clad in need and a skill without the global cooldown never wait");
        var asked = 0;
        bool Drops(bool groupAi, bool formation, bool inPriority, string skill) => Second.DropsForRescue(groupAi, formation, inPriority, skill, "SKILL_BasicClubAttack", false, 1f, () => { asked++; return true; });
        Check(Drops(false, true, false, "SKILL_StunCharge") && asked == 1 && !Drops(true, true, false, "SKILL_StunCharge") && !Drops(false, false, false, "SKILL_StunCharge")
                && !Drops(false, true, true, "SKILL_StunCharge") && !Drops(false, true, false, "SKILL_BasicClubAttack") && asked == 1,
            "second tank: without the group AI the game's own pick waits too, a priority place and the basic attack do not");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var holds = Body("GroupAiSecondTank.cs", "internal static bool HoldsSkills(");
        Check(holds.Contains("GroupAiStance.PlayerQuiet(", StringComparison.Ordinal) && holds.Contains("GroupAiChase.HasOrder(", StringComparison.Ordinal) && holds.Contains("!Endangers(foe)", StringComparison.Ordinal)
                && holds.Contains("GroupAiMainTank.BarOf(unit)", StringComparison.Ordinal),
            "second tank: nothing waits after a click or an order, once the enemy has turned away from the member, or without a taunt in the bar");
        Check(Body("TankAdvice.cs", "internal static GroupAiPolicy.Choice ForDamage(").Contains("if (GroupAiSecondTank.HoldsSkills(s.Owner)) return null;", StringComparison.Ordinal),
            "second tank: a mod's strikes wait for the rescue too, with and without the group AI");
        Check(Body("GroupAiSecondTank.cs", "internal static GroupAiPolicy.Choice Taunt(").Contains("!Endangers(foe.Unit)", StringComparison.Ordinal),
            "second tank: it does not taunt an enemy that has turned to it or to the main tank since the last look");
        var start = Body("GroupAiSecondTank.cs", "internal static bool HoldsStart(");
        int At(string part) => start.IndexOf(part, StringComparison.Ordinal);
        Check(At("before == id") > 0 && At("IsTaunt(skill.Key)") > 0 && At("brain.HasInputTask()") > 0 && At("GroupAiStance.PlayerQuiet(") > 0 && At("GroupAiChase.HasOrder(") > 0
                && At("!TauntsNow(") > At("!Endangers(foe)") && At("gaveWay[guid] = id;") > At("!TauntsNow("),
            "second tank: a strike chosen before the rescue gives way to a taunt that is ready, once in a rescue and never when the player ordered it");
        Check(Body("GroupAiPolicyPlayerRoles.cs", "internal static void MarkRoleSkips(") is var marks && marks.IndexOf("\"role\"", StringComparison.Ordinal) is > 0 and var role
                && role < marks.IndexOf("slot.State = GroupAiSecondTankRules.Rescuing;", StringComparison.Ordinal)
                && Body("GroupAiPolicy.cs", "private static Choice Damage(").Contains("GroupAiRules.PassedText(slot.Key, GroupAiSecondTankRules.Rescuing)", StringComparison.Ordinal),
            "second tank: Shield Up without need is left out first, and the log names what waits");
    }

    // A second tank with heals in its kit.
    static void ItHeals()
    {
        Check(Second.Heals(true, GroupAiRole.Heal) && !Second.Heals(false, GroupAiRole.Heal) && !Second.Heals(true, GroupAiRole.Shield) && !Second.Heals(true, GroupAiRole.Melee) && !Second.Heals(true, null)
                && !Second.WaitsForRescue(LifebloomRules.SkillKey, false, 1f),
            "second tank: it heals with heals in its kit, during a rescue too, and without them stays as it was");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var first = Body("GroupAiPolicyPlayerRoles.cs", "internal static Choice RoleFirst(");
        var heals = first.IndexOf("GroupAiSecondTank.Heals(s.Guid)) choice = RoleHeal(s, TacticalRole.Tank);", StringComparison.Ordinal);
        Check(heals > first.IndexOf("GroupAiSecondTank.Taunt(s)", StringComparison.Ordinal) && heals < first.IndexOf("Water(s, player)", StringComparison.Ordinal),
            "second tank: the taunt of a rescue, then the heal of a critical member, then its damage");
        var decide = Body("GroupAiPolicy.cs", "internal static Choice Decide(");
        Check(decide.IndexOf("SecondHeal(s)", StringComparison.Ordinal) is > 0 and var tanks && tanks < decide.IndexOf("s.Role switch", StringComparison.Ordinal) && tanks < decide.IndexOf("TankAdvice.ForDamage(s)", StringComparison.Ordinal)
                && Body("GroupAiPolicyHealer.cs", "private static Choice Bloom(").Contains("!HealReaches(", StringComparison.Ordinal)
                && Body("GroupAiPolicyHealer.cs", "private static Choice Seed(").Contains("!HealReaches(", StringComparison.Ordinal),
            "second tank: the tanks before its damage, and only from where it stands");
        var patch = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPatches.cs"));
        Check(patch.Contains("GroupAiPolicy.SecondHealFirst(__instance) ?? onRock;", StringComparison.Ordinal) && patch.Contains("GroupAiPolicy.SecondHealFirst(__instance, situation) ?? strike;", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiTacRoles.cs")).Contains("GroupAiPolicy.SecondHealFirst(decide, criticalOnly: true) ?? strike;", StringComparison.Ordinal),
            "second tank: at a rock or a building it heals first too");
        Check(patch.Contains("if (!GroupAiPolicy.KeepsSeed(owner, skill) && GroupAiBuildings.Target(", StringComparison.Ordinal)
                && Body("GroupAiRoleMoves.cs", "private static IEntity Turned(").Contains("if (GroupAiPolicy.KeepsSeed(owner, skill)) return null;", StringComparison.Ordinal)
                && Body("GroupAiRoleStepIn.cs", "internal static IEntity AtItsFoe(").Contains("|| GroupAiPolicy.KeepsSeed(owner, skill)) return null;", StringComparison.Ordinal)
                && Body("GroupAiFormation.cs", "internal static IEntity Retarget(").Contains("|| GroupAiPolicy.KeepsSeed(owner, skill)) return null;", StringComparison.Ordinal)
                && Body("GroupAiZoneLock.cs", "internal static IEntity Retarget(").Contains("|| GroupAiPolicy.KeepsSeed(owner.TryCast<UnitEntity>(), skill) ? null", StringComparison.Ordinal)
                && Body("GroupAiZoneLock.cs", "internal static IEntity RetargetFromOwn(").Contains("|| GroupAiPolicy.KeepsSeed(owner, skill)) return null;", StringComparison.Ordinal),
            "seed for a hurt member: no later choice of a target turns it away from the member, for any role");
        var plans = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicyHealer.cs")) + File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicyPlayerRoles.cs"))
            + File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicySeedCell.cs"));
        foreach (var rule in new[] { "tankheal-seed", "support-seed", "support-seed-critical", "support-seed-critical-second", "heal-seed", "heal-emergency-seed", "heal-emergency-place-seed" })
            Check(GroupAiSeedCellRules.ForMember(rule, 0f) && !GroupAiSeedCellRules.ForMember(rule, 1f) && plans.Contains('"' + rule + '"', StringComparison.Ordinal),
                "seed for a hurt member: it stays beside the member while the player ordered a building (" + rule + ")");
        Check(!GroupAiSeedCellRules.ForMember("heal-seed-upkeep", 0f) && !GroupAiSeedCellRules.ForMember("heal-damage", 0f) && !GroupAiSeedCellRules.ForMember(null, 0f),
            "seed for a hurt member: one kept up without anybody hurt goes where the order leads");
        Check(GroupAiBandageRules.SecondTankHeals(false, true, true, 1, 0) && GroupAiBandageRules.SecondTankHeals(false, true, true, 0, 2) && !GroupAiBandageRules.SecondTankHeals(false, true, true, 0, 1)
                && !GroupAiBandageRules.SecondTankHeals(true, true, true, 2, 2) && !GroupAiBandageRules.SecondTankHeals(false, false, true, 2, 2) && !GroupAiBandageRules.SecondTankHeals(false, true, false, 2, 2),
            "second tank: it spares a member without bleeding the bandage only when it may heal it, reaches it and has Lifebloom for it");
    }

    static Rules.Tank T(string guid, int foes, int taunts, bool leader = false) => new(guid, foes, taunts, leader);

    static Second.Attack A(string foe, float share, int distance, bool main = false) => new() { Foe = foe, VictimShare = share, Distance = distance, MainTaunts = main };

    static string Next(string main, bool settled, float since, params Rules.Tank[] tanks)
    {
        var next = Rules.Next(tanks, main, settled, since);
        return $"{next.Main ?? "-"}|{(next.Settled ? "settled" : "open")}|{next.Why ?? "-"}";
    }
}
