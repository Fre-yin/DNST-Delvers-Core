using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiPlayerRolesSection
{
    internal static void Run()
    {
        Mapping();
        TankGuard();
        TankGather();
        DamageRoam();
        SupportSeed();
        TankHealer();
        WaterMage();
        FightStart();
        Lines();
        UnderTac();
    }

    static void UnderTac()
    {
        Check(GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Tank, true, true, false)
                && GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Damage, true, true, false)
                && GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Support, true, true, false)
                && !GroupAiRoleRules.ActsUnderTac(true, true, TacticalRole.Tank, true, true, false)
                && !GroupAiRoleRules.ActsUnderTac(false, false, TacticalRole.Tank, true, true, false)
                && !GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Neutral, true, true, false)
                && !GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Tank, false, true, false)
                && !GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Tank, true, false, false)
                && !GroupAiRoleRules.ActsUnderTac(false, true, TacticalRole.Tank, true, true, true)
                && GroupAiRoleRules.RolesRead(true, false) && GroupAiRoleRules.RolesRead(false, true) && !GroupAiRoleRules.RolesRead(false, false),
            "roles under the formation: they act without the group AI only for a member with a role on auto skill, not holding its position, near a foe, off the cooldown");
    }

    static void FightStart()
    {
        Check(GroupAiFightStartRules.InSight(GroupAiFightStartRules.SightCells, true) && !GroupAiFightStartRules.InSight(GroupAiFightStartRules.SightCells + 1, true)
                && !GroupAiFightStartRules.InSight(2, false),
            "fight start: a foe counts within the sight cells and only when the player can see it");
        Check(GroupAiFightStartRules.Hit(true, 10f, 8f) && !GroupAiFightStartRules.Hit(false, 10f, 8f) && !GroupAiFightStartRules.Hit(true, 10f, 6f)
                && !GroupAiFightStartRules.Hit(true, 10f, float.NegativeInfinity),
            "fight start: a member in combat counts only when a foe has just hit it, aggro alone starts nothing");
        Check(GroupAiFightStartRules.Line("sight", "UNIT_Goblin", 3) == "CORE_AI_FIGHT_START cause=sight foe=UNIT_Goblin members=3"
                && GroupAiFightStartRules.Line("hit", null, 2) == "CORE_AI_FIGHT_START cause=hit foe=- members=2",
            "fight start: the log line");
    }

    static void Mapping()
    {
        Check(GroupAiRoleRules.Effective(GroupAiRole.Melee, TacticalRole.Neutral, false, false) == GroupAiRole.Melee
                && GroupAiRoleRules.Effective(GroupAiRole.Heal, TacticalRole.Neutral, false, true) == GroupAiRole.Heal
                && GroupAiRoleRules.Effective(GroupAiRole.Shield, TacticalRole.Neutral, false, false) == GroupAiRole.Shield,
            "roles: neutral keeps the role read from the kit");
        Check(GroupAiRoleRules.Effective(GroupAiRole.Melee, TacticalRole.Tank, false, false) == GroupAiRole.Shield
                && GroupAiRoleRules.Effective(GroupAiRole.Ranged, TacticalRole.Tank, true, false) == GroupAiRole.Shield
                && GroupAiRoleRules.Effective(GroupAiRole.Heal, TacticalRole.Tank, false, true) == GroupAiRole.Heal,
            "roles: a tank decides by the shield's rules, with a kit of heals by the healer's");
        Check(GroupAiRoleRules.Effective(GroupAiRole.Shield, TacticalRole.Damage, false, false) == GroupAiRole.Melee
                && GroupAiRoleRules.Effective(GroupAiRole.Heal, TacticalRole.Damage, false, true) == GroupAiRole.Caster
                && GroupAiRoleRules.Effective(GroupAiRole.Heal, TacticalRole.Damage, true, false) == GroupAiRole.Ranged
                && GroupAiRoleRules.Effective(GroupAiRole.Ranged, TacticalRole.Damage, true, false) == GroupAiRole.Ranged,
            "roles: a damage dealer decides by its basic attack's damage role, never as healer or shield");
        Check(GroupAiRoleRules.Effective(GroupAiRole.Heal, TacticalRole.Support, false, true) == GroupAiRole.Heal
                && GroupAiRoleRules.Effective(GroupAiRole.Shield, TacticalRole.Support, false, false) == GroupAiRole.Melee
                && GroupAiRoleRules.Effective(GroupAiRole.Caster, TacticalRole.Support, false, true) == GroupAiRole.Caster,
            "roles: a support heals with a kit of heals, otherwise it deals damage");
        Check(GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_GuardiansTaunt", 1f) && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_IronClad", 1f)
                && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_Slay", 1f) && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Neutral, "SKILL_GuardiansTaunt", 1f)
                && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Tank, "SKILL_ShieldUp", 1f) && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, null, 1f),
            "roles: Core's own choice for a damage dealer skips tank skills, other roles keep them");
        Check(GroupAiRoleRules.IronCladSkill == "SKILL_IronClad" && GroupAiRoleRules.IronCladShare == 0.3f
                && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_IronClad", 0.3f)
                && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_IronClad", 0.29f)
                && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_ShieldUp", 0.1f)
                && GroupAiRoleRules.DamageIronClad(TacticalRole.Damage, "SKILL_IronClad", 0.29f)
                && !GroupAiRoleRules.DamageIronClad(TacticalRole.Damage, "SKILL_IronClad", 0.3f)
                && !GroupAiRoleRules.DamageIronClad(TacticalRole.Tank, "SKILL_IronClad", 0.1f)
                && !GroupAiRoleRules.DamageIronClad(TacticalRole.Damage, "SKILL_ShieldUp", 0.1f)
                && GroupAiRoleRules.TankIronClad(0.29f) && !GroupAiRoleRules.TankIronClad(0.3f) && !GroupAiRoleRules.TankIronClad(1f)
                && GroupAiRoleRules.TankKeepsIronClad(TacticalRole.Tank, "SKILL_IronClad", 0.3f)
                && !GroupAiRoleRules.TankKeepsIronClad(TacticalRole.Tank, "SKILL_IronClad", 0.29f)
                && !GroupAiRoleRules.TankKeepsIronClad(TacticalRole.Support, "SKILL_IronClad", 1f)
                && !GroupAiRoleRules.TankKeepsIronClad(TacticalRole.Tank, "SKILL_ShieldUp", 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_IronClad", false, 0.2f)
                && GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_IronClad", false, 0.5f),
            "damage and tank: Iron Clad below 30 % health, kept above it");
        Check(GroupAiRoleRules.ProvokeSkill == "SKILL_VileInsult" && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_VileInsult", 1f)
                && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Tank, "SKILL_VileInsult", 1f) && !GroupAiRoleRules.SkipsForDamage(TacticalRole.Support, "SKILL_VileInsult", 1f)
                && GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_VileInsult", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_VileInsult", true, 1f),
            "roles: Provoke is a tank skill, a damage dealer skips it unless it is a priority cast");
        Check(GroupAiRoleRules.GuardTaunt(true, true, true, true) == GroupAiRoleRules.TankTaunt.Area
                && GroupAiRoleRules.GuardTaunt(true, false, true, true) == GroupAiRoleRules.TankTaunt.Single
                && GroupAiRoleRules.GuardTaunt(false, true, true, true) == GroupAiRoleRules.TankTaunt.Single
                && GroupAiRoleRules.GuardTaunt(false, false, true, false) == GroupAiRoleRules.TankTaunt.None
                && GroupAiRoleRules.GuardTaunt(true, false, false, true) == GroupAiRoleRules.TankTaunt.None,
            "tank: Guardian's Taunt first when it reaches an attacker, else Provoke on one in its range");
        Check(GroupAiRoleRules.TauntsCooling(true, false, false, false) && GroupAiRoleRules.TauntsCooling(true, false, true, false)
                && GroupAiRoleRules.TauntsCooling(false, false, true, false) && !GroupAiRoleRules.TauntsCooling(true, false, true, true)
                && !GroupAiRoleRules.TauntsCooling(true, true, true, false) && !GroupAiRoleRules.TauntsCooling(false, false, false, false),
            "tank: waits only while every taunt it has cools down; a tank with none steps in");
        Check(GroupAiRoleRules.GatherReach(true, 5, true, 5) == 5 && GroupAiRoleRules.GatherReach(false, 5, true, 4) == 4
                && GroupAiRoleRules.GatherReach(false, 0, true, 0) == 1 && GroupAiRoleRules.GatherReach(true, 0, false, 0) == 1,
            "tank: gathers into the reach of the free taunt, Guardian's Taunt first");
        Check(GroupAiRoleRules.Critical(0.29f, false) && GroupAiRoleRules.Critical(0.9f, true) && !GroupAiRoleRules.Critical(0.3f, false)
                && !GroupAiRoleRules.Critical(0.8f, false),
            "roles: the critical range is below 30 % or lying at near-death");
    }

    static void TankGuard()
    {
        var allies = new List<(string Guid, TacticalRole Role, float Share, int Attackers)>
        {
            ("neutral", TacticalRole.Neutral, 0.1f, 2),
            ("tank", TacticalRole.Tank, 0.2f, 1),
            ("damage", TacticalRole.Damage, 0.7f, 1),
            ("support", TacticalRole.Support, 0.5f, 1),
            ("quiet", TacticalRole.Support, 0.05f, 0)
        };
        Check(GroupAiRoleRules.GuardVictim(allies) == "support",
            "tank: guards the lowest attacked damage or support member, not neutral, tank or unattacked members");
        Check(GroupAiRoleRules.GuardVictim(allies.GetRange(0, 2)) == null && GroupAiRoleRules.GuardVictim(null) == null,
            "tank: no guard without an attacked damage or support member");
    }

    static void TankGather()
    {
        Func<int, int, bool> open = (_, _) => true;
        Check(GroupAiRoleRules.GatherCell((0, 0), (6, 0), 2, (0, 0), open) == (4, 0),
            "tank: walks toward the attacker until the taunt reaches it");
        Check(GroupAiRoleRules.GatherCell((0, 0), (9, 0), 2, (-2, 0), open) == (2, 0) && GroupAiRoleRules.GridReach == 4,
            "tank: gathers at most to the edge of the tactical grid measured from the leader");
        Check(GroupAiRoleRules.GatherCell((4, 0), (9, 0), 2, (0, 0), open) == null,
            "tank: no walk when already at the grid's edge");
        Check(GroupAiRoleRules.GatherCell((0, 0), (6, 0), 2, (0, 0), (x, y) => x != 4) == (3, 0),
            "tank: a taken cell in reach leaves it on the last free cell before it");
        Check(GroupAiRoleRules.GatherCell((0, 0), (2, 0), 2, (0, 0), open) == null,
            "tank: no walk when the taunt already reaches");
        // The tank at (448,143), the foe at (447,149), reach 5: the first cell on the way, (447,144), is taken.
        Func<int, int, bool> taken = (x, y) => (x, y) != (447, 144);
        Check(GroupAiRoleRules.GatherCell((448, 143), (447, 149), 5, (448, 143), open) == (447, 144)
                && GroupAiRoleRules.GatherCell((448, 143), (447, 149), 5, (448, 143), taken) == (448, 145),
            "tank: with the first cell in reach taken it goes to the next one from which the taunt reaches");
        Check(GroupAiRoleRules.GatherCell((0, 0), (6, 0), 3, (0, 0), (x, y) => (x, y) != (3, 0)) == (4, 0)
                && GroupAiRoleRules.GatherCell((0, 0), (6, 0), 3, (0, 0), (x, y) => y != 0) == (4, -1),
            "tank: of the cells in reach the one with the fewest steps, then the straighter way");
        Check(GroupAiRoleRules.GatherCell((0, 0), (5, 0), 3, (-2, 0), (x, y) => (x, y) != (2, 0)) == (1, 0)
                && GroupAiRoleRules.GatherCell((0, 0), (5, 0), 3, (-2, 0), (_, _) => false) == null,
            "tank: no cell beyond the grid's edge; with none in reach it comes as near as the straight way allows");
        Check(GroupAiRoleRules.StepInCell((0, 0), (3, 0), (4, 1), (0, 0), open) == (3, 1),
            "tank without taunt: steps in next to the attacker, between it and the attacked member");
        Check(GroupAiRoleRules.StepInCell((0, 0), (3, 0), (4, 1), (0, 0), (x, y) => (x, y) != (3, 1)) == (4, 0),
            "tank without taunt: a taken cell passes to the next one beside the member");
        Check(GroupAiRoleRules.StepInCell((2, 0), (3, 0), (4, 1), (0, 0), open) == null,
            "tank without taunt: no walk when already next to the attacker");
        Check(GroupAiRoleRules.StepInCell((0, 0), (9, 0), (10, 0), (0, 0), open) == (4, 0),
            "tank without taunt: walks to the grid's edge when the attacker stands beyond it");
        Check(GroupAiRoleRules.TankIdleLine("a", "no-victim", 7) == "CORE_AI_ROLE_TANK unit=a action=none why=no-victim tick=7",
            "tank: the line naming why it did nothing");
        Check(!GroupAiRoleRules.GatherEnds(true, 10f, 9f, 8f) && GroupAiRoleRules.GatherEnds(true, 12f, 9f, 8f)
                && !GroupAiRoleRules.GatherEnds(true, 12f, 9f, 10f) && GroupAiRoleRules.GatherEnds(false, 9.1f, 9f, 9f),
            "tank: goes back after 3 s without an attack since it set out, or when the fight ends");
    }

    static void DamageRoam()
    {
        Check(!GroupAiRoleRules.RoamDue(true, 13.4f, 10f) && GroupAiRoleRules.RoamDue(true, 13.5f, 10f) && !GroupAiRoleRules.RoamDue(false, 20f, 10f),
            "damage: leaves its place after 3.5 s without a foe in reach, only in a fight");
        var foes = new List<(int Distance, bool OnNonTank)> { (2, false), (5, true), (4, true) };
        Check(GroupAiRoleRules.RoamTarget(foes) == 2, "damage: goes to the nearest foe that attacks a member who is no tank");
        Check(GroupAiRoleRules.RoamTarget(new List<(int Distance, bool OnNonTank)> { (3, false), (2, false) }) == 1
                && GroupAiRoleRules.RoamTarget(new List<(int Distance, bool OnNonTank)>()) == -1,
            "damage: else the nearest foe; none without foes");
        Check(GroupAiFormationRules.PlacesFollow(false, false) && GroupAiFormationRules.PlacesFollow(true, true) && !GroupAiFormationRules.PlacesFollow(true, false),
            "formation: in a fight the places follow the leader only while a player's order moves it, out of it always");
        Func<int, int, bool> open = (_, _) => true;
        Check(GroupAiRoleRules.ApproachCell((0, 0), (5, 5), 1, open) == (4, 4) && GroupAiRoleRules.ApproachCell((0, 0), (6, 0), 3, open) == (3, 0)
                && GroupAiRoleRules.ApproachCell((0, 0), (1, 1), 1, open) == null,
            "damage: walks until the foe is in its reach, not when it already is");
    }

    static void SupportSeed()
    {
        Check(GroupAiRoleRules.SeedDue(false, false, 0f) && GroupAiRoleRules.SeedDue(true, true, 2f) && !GroupAiRoleRules.SeedDue(true, true, 2.1f)
                && !GroupAiRoleRules.SeedDue(true, false, 0f),
            "support: a new seed when hers is gone or has at most 2 s left, not earlier and not while its time is unknown");
        Check(GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", true, 1f)
                && !GroupAiRoleRules.DropsUnderTac(true, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, false, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Tank, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_BasicSwordAttack", false, 1f),
            "damage under Tac: the game's taunt gives way unless it is a priority cast; not with the group AI, without Tac, for a tank or for other skills");
        Check(GroupAiRoleRules.CriticalSeed(true, 0) && GroupAiRoleRules.CriticalSeed(true, 1) && !GroupAiRoleRules.CriticalSeed(true, 2)
                && !GroupAiRoleRules.CriticalSeed(false, 0) && GroupAiRoleRules.CriticalSeedStack == 2,
            "support without single heal: seeds beside a critical member, a second seed over one already in hers, never a third");
        Check(GroupAiRoleRules.SecondSeedFoe(new[] { (5, 5), (7, 5) }, new[] { (5, 4) }) == 1
                && GroupAiRoleRules.SecondSeedFoe(new[] { (5, 5), (6, 5) }, new[] { (8, 8) }) == 0
                && GroupAiRoleRules.SecondSeedFoe(new[] { (4, 4), (6, 6) }, new[] { (5, 5) }) == 0
                && GroupAiRoleRules.SecondSeedFoe(new (int, int)[0], new[] { (5, 5) }) == -1,
            "support: the second seed goes at the foe beside the member farthest from her first seed, the first on a tie");
        Check(GroupAiRoleRules.SeedRenewal(false, false, 0f, null) == GroupAiRoleRules.SeedStep.Seed
                && GroupAiRoleRules.SeedRenewal(true, true, 5f, 0.2f) == GroupAiRoleRules.SeedStep.None
                && GroupAiRoleRules.SeedRenewal(true, false, 0f, 0.2f) == GroupAiRoleRules.SeedStep.None,
            "support: a seed when none of hers stands, nothing while hers runs");
        Check(GroupAiRoleRules.SeedRenewal(true, true, 1.5f, 0.6f) == GroupAiRoleRules.SeedStep.Upgrade
                && GroupAiRoleRules.SeedRenewal(true, true, 1.5f, 0.7f) == GroupAiRoleRules.SeedStep.Seed
                && GroupAiRoleRules.SeedRenewal(true, true, 1.5f, null) == GroupAiRoleRules.SeedStep.Seed
                && Math.Abs(GroupAiRoleRules.SeedUpgradeShare - 0.675f) < 0.0001f,
            "support: a running out seed is grown while the most hurt in its area is nearer 35 % than full (below 67.5 %), else a new one");
        var foes = new List<(int Hurt, int Members, int Distance)> { (1, 3, 1), (2, 2, 4), (2, 2, 3), (0, 0, 1) };
        Check(GroupAiRoleRules.SeedFoe(foes) == 2, "support: the seed goes where the most hurt stand, the nearer foe on a tie");
        Check(GroupAiRoleRules.SeedFoe(new List<(int Hurt, int Members, int Distance)> { (0, 2, 3), (0, 3, 5) }) == 1
                && GroupAiRoleRules.SeedFoe(new List<(int Hurt, int Members, int Distance)> { (0, 0, 1) }) == -1,
            "support: with as many hurt the most members count; no foe with no member beside it");
    }

    static void TankHealer()
    {
        Check(GroupAiRoleRules.TankHealAllows(TacticalRole.Tank, false, false) && GroupAiRoleRules.TankHealAllows(TacticalRole.Neutral, true, false)
                && GroupAiRoleRules.TankHealAllows(TacticalRole.Damage, false, true) && GroupAiRoleRules.TankHealAllows(TacticalRole.Support, false, true)
                && !GroupAiRoleRules.TankHealAllows(TacticalRole.Damage, false, false) && !GroupAiRoleRules.TankHealAllows(TacticalRole.Neutral, false, false),
            "tank healer: heals the tanks and itself, the others only in the critical range");
    }

    static void WaterMage()
    {
        Check(GroupAiWaterRules.IsWaterMage(new[] { "SKILL_Slay", "SKILL_SummonBubbling" }) && GroupAiWaterRules.IsWaterMage(new[] { "SKILL_EmbracingWave" })
                && !GroupAiWaterRules.IsWaterMage(new[] { "SKILL_TidalMark", "SKILL_StrangeSeed" }) && !GroupAiWaterRules.IsWaterMage(null),
            "water mage: a member with the bubbleling's summon or the embracing wave");
        Check(GroupAiWaterRules.Support(true, true, 1, true) == GroupAiWaterRules.Step.Wave
                && GroupAiWaterRules.Support(true, true, 0, true) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Support(false, true, 2, true) == GroupAiWaterRules.Step.None
                && GroupAiWaterRules.Support(true, false, 1, true) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Support(true, false, 2, true) == GroupAiWaterRules.Step.None
                && GroupAiWaterRules.Support(true, false, 1, false) == GroupAiWaterRules.Step.None,
            "water mage, support: the wave sacrifices a bubbleling for a member below 50 %, else it keeps two bubblelings");
        Check(GroupAiWaterRules.Damage(1, 0, true, true, true, true, true, 3) == GroupAiWaterRules.Step.Toad
                && GroupAiWaterRules.Damage(0, 0, true, true, true, true, true, 3) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Damage(1, 0, false, true, true, true, false, 0) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Damage(2, 0, false, true, true, true, false, 0) == GroupAiWaterRules.Step.Glacier
                && GroupAiWaterRules.Damage(1, 1, true, true, true, true, false, 0) == GroupAiWaterRules.Step.Glacier
                && GroupAiWaterRules.Damage(2, 1, true, true, false, true, false, 0) == GroupAiWaterRules.Step.None
                && GroupAiWaterRules.Damage(1, 1, true, true, true, false, false, 0) == GroupAiWaterRules.Step.Bubbling,
            "water mage, damage: the toad first, Glacier Drop on the focus with a bubbleling left over (one held for a missing toad), then two bubblelings");
        Check(GroupAiWaterRules.Damage(2, 1, true, true, true, true, true, 2) == GroupAiWaterRules.Step.Dive
                && GroupAiWaterRules.Damage(2, 1, true, true, true, true, true, 1) == GroupAiWaterRules.Step.Glacier
                && GroupAiWaterRules.Damage(2, 0, false, true, true, true, true, 3) == GroupAiWaterRules.Step.Glacier,
            "water mage, damage: Water Dive only with the toad standing and two foes on or next to the tile; never the wave");
        Check(GroupAiWaterRules.Guards(0.69f) && !GroupAiWaterRules.Guards(0.7f) && GroupAiWaterRules.SacrificeShare == 0.5f,
            "water mage, support: the bubblelings guard the most hurt below 70 %, the sacrifice line is 50 %");
        Check(GroupAiWaterRules.Refill(true, 1, 0, true, true) == GroupAiWaterRules.Step.Toad && GroupAiWaterRules.Refill(true, 0, 1, true, true) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Refill(true, 2, 1, true, true) == GroupAiWaterRules.Step.None && GroupAiWaterRules.Refill(false, 1, 0, true, true) == GroupAiWaterRules.Step.Bubbling
                && GroupAiWaterRules.Refill(false, 2, 0, true, true) == GroupAiWaterRules.Step.None && GroupAiWaterRules.Refill(true, 1, 0, false, false) == GroupAiWaterRules.Step.None,
            "water mage: out of a fight it summons up to a toad and two bubblelings (damage) or two bubblelings (support)");
        Check(GroupAiWaterRules.Line("u", "support", "wave", "t", 0.42f, 1, 0, 5) == "CORE_AI_ROLE_WATER unit=u role=support action=wave target=t share=0.42 bubblings=1 toads=0 tick=5",
            "water mage: the log line");
    }

    static void Lines()
    {
        Check(GroupAiRoleRules.RoleLine("u1", TacticalRole.Damage, GroupAiRole.Shield, GroupAiRole.Melee) == "CORE_AI_PLAYER_ROLE unit=u1 role=damage kit=Shield acts=Melee"
                && GroupAiRoleRules.TankLine("u1", "gather", "v", "a", (3, -1), 7) == "CORE_AI_ROLE_TANK unit=u1 action=gather victim=v attacker=a cell=3,-1 tick=7"
                && GroupAiRoleRules.TankLine("u1", "back", null, null, null, 8) == "CORE_AI_ROLE_TANK unit=u1 action=back victim=- attacker=- cell=- tick=8"
                && GroupAiRoleRules.DamageLine("u2", "roam", "f", true, 3.5f, 9) == "CORE_AI_ROLE_DAMAGE unit=u2 action=roam foe=f nontank=1 idle=3.5 tick=9"
                && GroupAiRoleRules.HealLine("u3", "support", "seed", "SKILL_StrangeSeed", "f", 0f, 2, 10)
                == "CORE_AI_ROLE_HEAL unit=u3 role=support action=seed skill=StrangeSeed target=f share=0.00 hurt=2 tick=10",
            "roles: the log lines of the roles");
    }
}
