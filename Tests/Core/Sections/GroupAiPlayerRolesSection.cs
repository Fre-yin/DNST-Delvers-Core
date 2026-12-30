using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiPlayerRolesSection
{
    // Whether the parts stand in the text one after the other.
    private static bool InOrder(string text, params string[] parts)
    {
        var at = 0;
        foreach (var part in parts)
        {
            var next = text.IndexOf(part, at, StringComparison.Ordinal);
            if (next < 0) return false;
            at = next + part.Length;
        }
        return true;
    }

    // The choice of the main tank at the very beginning of a fight.
    static void EarlyMainTank()
    {
        string Body(string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiMainTank.cs")), method) ?? "";
        var source = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiMainTank.cs"));
        Check(source.Contains("IsSecond(string unit) => unit != null && (GroupAiFormation.Fights || Begun(unit)) && seconds.Contains(unit);", StringComparison.Ordinal)
                && InOrder(Body("private static bool Begun("), "if (!GroupAiFormation.Active) return false;", "if (early) return true;", "!= TacticalRole.Tank) return false;",
                    "tick == askedAt) return false;", "party.Exists(GroupAiFormation.InCombat)) return false;", "Look(party, GroupAiFormation.Leader, true, true, GameClock.Now);", "early = true;"),
            "main tank: the first tank that decides in a fight has the choice made, before the formation looks; out of a fight nobody is second");
        Check(InOrder(Body("internal static void Look("), "if (!fight)", "Reset();", "if (starts && !early)", "since = now;", "early = false;", "GroupAiMainTankRules.Next(")
                && InOrder(Body("internal static void Reset("), "early = false;", "main = null;"),
            "main tank: the formation's first look keeps the choice made before it, and a look without a fight forgets it");
        var pair = new[] { new GroupAiMainTankRules.Tank("a", 0, 2, true), new GroupAiMainTankRules.Tank("b", 0, 2, false) };
        var (main, settled, _) = GroupAiMainTankRules.Next(pair, null, false, 0f);
        var kept = GroupAiMainTankRules.Next(pair, main, settled, 0.3f);
        Check(main == "a" && kept.Main == "a" && kept.Why == null, "main tank: two looks at the same beginning choose the same tank, the second says nothing");
        var single = GroupAiMainTankRules.Next(new[] { pair[1] }, null, false, 0f);
        Check(single.Main == "b", "main tank: a single tank is the main tank from the first moment");
        Check(GroupAiRoleRules.Acting(TacticalRole.Tank, true, true, true) == TacticalRole.Damage && GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_GuardiansTaunt", 1f)
                && !GroupAiSecondTankRules.MayTaunt(true, false, false),
            "second tank: as damage it leaves out the area taunt, and its basic attack taunts nobody");
    }

    // The leading main tank and the grid after a walk order of the player.
    static void LedTank()
    {
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(GroupAiLedTankRules.Applies(true, true, false, false, false, false, false) && !GroupAiLedTankRules.Applies(false, true, false, false, false, false, false)
                && !GroupAiLedTankRules.Applies(true, false, false, false, false, false, false) && !GroupAiLedTankRules.Applies(true, true, true, false, false, false, false)
                && !GroupAiLedTankRules.Applies(true, true, false, true, false, false, false) && !GroupAiLedTankRules.Applies(true, true, false, false, true, false, false)
                && !GroupAiLedTankRules.Applies(true, true, false, false, false, true, false) && !GroupAiLedTankRules.Applies(true, true, false, false, false, false, true),
            "led tank: only the leading main tank is kept, not under an order, waiting for one, in a seed or out by its own rules");
        Check(GroupAiLedTankRules.EndsWalk((454, 140), (440, 136), (454, 140), 1) && !GroupAiLedTankRules.EndsWalk((454, 140), (449, 140), (454, 140), 1)
                && GroupAiLedTankRules.EndsWalk((454, 140), (448, 140), (454, 140), 1) && !GroupAiLedTankRules.EndsWalk((454, 140), (448, 140), (454, 140), 2)
                && !GroupAiLedTankRules.EndsWalk((441, 137), (440, 136), (454, 140), 1),
            "led tank: the game's walk to an enemy ends when no cell of the grid reaches it, an enemy in reach is struck");
        Check(GroupAiLedTankRules.GoesBack(false, false, false, false, true) && !GroupAiLedTankRules.GoesBack(true, false, false, false, true)
                && !GroupAiLedTankRules.GoesBack(false, true, false, false, true) && !GroupAiLedTankRules.GoesBack(false, false, true, false, true)
                && !GroupAiLedTankRules.GoesBack(false, false, false, true, true) && !GroupAiLedTankRules.GoesBack(false, false, false, false, false),
            "led tank: beyond the grid it goes back once the player's quiet is over, a begun skill runs through");
        Check(!GroupAiLedTankRules.OrderOver(10f, 10f) && !GroupAiLedTankRules.OrderOver(10f, 12.9f) && GroupAiLedTankRules.OrderOver(10f, 13f)
                && GroupAiLedTankRules.OrderOver(float.NegativeInfinity, 0f) && GroupAiLedTankRules.OrderOver(10f, 9f),
            "led tank: after an attack order it stays three seconds from its end, however long the attack went on");
        var source = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRoleLedTank.cs"));
        Check(!source.Contains("GroupAiGate.OpenFor(", StringComparison.Ordinal) && source.Contains("GroupAiMainTank.Current ==", StringComparison.Ordinal)
                && source.Contains("SkillUnderWay.Of(leader", StringComparison.Ordinal),
            "led tank: it counts with the automatic attack off too");
        var look = Body("GroupAiRoleLedTank.cs", "internal static void LookAtLedTank(");
        Check(InOrder(look, "GroupAiLedTankRules.OrderOver(ledOrderedAt, now)", "!LedTankKeeps(leader, guid)) return;", "GroupAiFormation.OrderOver(guid);",
                "GroupAiFormation.Keeps(leader)", "GroupAiLedTankRules.GoesBack("),
            "led tank: three seconds after its attack order the hand lets go in the running fight, before the way back is asked");
        Check(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")).Split("OrderOver(").Length == 2
                && Directory.GetFiles(FindCoreSourceDirectory(), "*.cs").Count(file => File.ReadAllText(file).Contains("GroupAiFormation.OrderOver(", StringComparison.Ordinal)) == 1,
            "led tank: for every other member the hand holds until the fight ends");
        Check(Body("GroupAiFormation.cs", "internal static void OnPlayerOrder(") is var order && InOrder(order, "if (guid == lastLeaderGuid)", "return;", "placedByHand.Add(guid)"),
            "led tank: a walk order alone never places the leader by hand");
    }

    internal static void Run()
    {
        Mapping();
        TankGuard();
        TankHelpsFirst();
        TankGather();
        DamageRoam();
        DamageGridTarget();
        Rocks();
        DamageGridShots();
        SupportSeed();
        SeedCell();
        NarrowPlaces();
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
                && GroupAiRoleRules.Acting(TacticalRole.Tank, false, true) == TacticalRole.Tank && GroupAiRoleRules.Acting(TacticalRole.Tank, true, false) == TacticalRole.Tank
                && GroupAiRoleRules.Acting(TacticalRole.Tank, false, false) == TacticalRole.Neutral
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
        Check(GroupAiRoleRules.StaysBecause(false, true, false, true, false) == null && GroupAiRoleRules.StaysBecause(false, true, false, false, true) == null
                && GroupAiRoleRules.StaysBecause(false, true, false, false, false) == "not-holding" && GroupAiRoleRules.StaysBecause(false, true, true, true, true) == "seed-stay"
                && GroupAiRoleRules.StaysBecause(false, false, false, true, true) == "no-formation"
                && GroupAiRoleRules.StaysBecause(true, true, false, true, true) == "player-order",
            "roles: a tank already out goes on to the next attacker, one staying in a seed does not");
        static bool Helps(bool hasTaunt, bool walks, params (bool Breaks, bool Reached, int Distance)[] on) => GroupAiRoleRules.GuardHelps(hasTaunt, walks, on);
        Check(!Helps(false, true, (false, false, 4), (false, false, 1)) && Helps(false, true, (false, false, 2)) && !Helps(false, false, (false, false, 2)) && !Helps(false, true),
            "roles: a tank without a taunt has nobody to step in for once it stands next to an attacker, or when it cannot walk");
        Check(Helps(true, false, (false, true, 2)) && !Helps(true, false, (false, false, 6)) && Helps(true, true, (false, false, 6))
                && !Helps(true, true, (true, true, 1)) && Helps(true, false, (true, true, 1), (false, true, 2)),
            "roles: a taunt helps when it lasts and reaches, or the tank can walk there");
        Check(GroupAiRoleRules.GatherReach(true, 5, true, 5) == 5 && GroupAiRoleRules.GatherReach(false, 5, true, 4) == 4
                && GroupAiRoleRules.GatherReach(false, 0, true, 0) == 1 && GroupAiRoleRules.GatherReach(true, 0, false, 0) == 1,
            "tank: gathers into the reach of the free taunt, Guardian's Taunt first");
        Check(GroupAiRoleRules.GatherReach(false, 5, false, 5) == 0 && GroupAiRoleRules.GatherReach(false, 0, false, 0) == 0
                && GroupAiGuardRules.Serves((1, 0), (0, 0), GroupAiRoleRules.GatherReach(false, 5, false, 5)) && !GroupAiGuardRules.Serves((3, 0), (0, 0), GroupAiRoleRules.GatherReach(false, 5, false, 5)),
            "tank: while every taunt cools down it steps in next to the attacker, as one without a taunt");
        var guard = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiCounterTank.cs"));
        Check(guard.Contains("if (!areaFree && !singleFree)", StringComparison.Ordinal) && !guard.Contains("taunt-cooldown", StringComparison.Ordinal)
                && guard.Contains("if (cooling && target == s.Guid) continue;", StringComparison.Ordinal),
            "tank: helps on foot with its taunts cooling down, but not against an enemy that already turned to it");
        Check(GroupAiRoleRules.Critical(0.29f, false) && GroupAiRoleRules.Critical(0.9f, true) && !GroupAiRoleRules.Critical(0.3f, false)
                && !GroupAiRoleRules.Critical(0.8f, false),
            "roles: the critical range is below 30 % or lying at near-death");
        Check(!GroupAiRoleRules.Critical(1f, true) && !GroupAiRoleRules.Critical(0.99999f, true) && GroupAiRoleRules.Critical(0.99f, true),
            "roles: a member that lies at full health needs no emergency heal and no seed");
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

    static void TankHelpsFirst()
    {
        GroupAiGuardRules.Attack On(string member, string attacker, int distance, float share, bool onTank = false)
            => new() { Member = member, Attacker = attacker, Distance = distance, Share = share, OnTank = onTank };
        var far = On("weak", "far", 5, 0.2f);
        var near = On("second", "near", 3, 0.6f);
        var nearer = On("third", "nearer", 2, 0.9f);
        string Goes(GroupAiGuardRules.Attack[] attacks, string begun, string taunted, params string[] reached)
            => GroupAiGuardRules.Instead("weak", attacks, begun, attack => attack.Attacker == taunted, attack => Array.IndexOf(reached, attack.Attacker) >= 0)?.Attacker;
        var both = new[] { far, near };
        Check(Goes(both, null, null, "near") == "near" && Goes(both, null, "near") == "near",
            "tank: with no way to the weakest member's attacker it first helps the member whose attacker it gets to");
        Check(Goes(both, null, null, "far", "near") == null && Goes(both, null, "far", "near") == null,
            "tank: the weakest member comes first while the tank gets to its attacker, on foot or by a taunt");
        Check(Goes(new[] { far, near, nearer }, null, null, "near", "nearer") == "nearer" && Goes(new[] { far, near, nearer }, null, null, "near") == "near",
            "tank: of several members the one whose attacker is nearest, of those it gets to");
        Check(Goes(new[] { far, On("second", "near", 3, 0.6f, onTank: true) }, "near", null, "near") == null && Goes(new[] { far }, "near", null) == null,
            "tank: once that attacker turned to it or is dead it is free for the weakest member again");
        Check(Goes(both, "near", null, "far", "near") == "near" && Goes(both, "near", "far", "near") == null && Goes(both, "near", null, "far") == null
                && Goes(new[] { far, near, nearer }, "near", null, "near", "nearer") == "near",
            "tank: it stays with the attacker it went to first, so it does not walk to and fro; only a taunt that reaches the weakest member's goes before");
        Check(Goes(both, null, null) == null && GroupAiGuardRules.Instead(null, both, null, _ => true, _ => true) == null,
            "tank: when it gets to nobody's attacker the weakest member stays its own");
        string Fetches(GroupAiGuardRules.Attack[] attacks, params string[] reached)
            => GroupAiGuardRules.Unreached("weak", attacks, attack => Array.IndexOf(reached, attack.Attacker) >= 0)?.Attacker;
        Check(Fetches(both, "near") == null && Fetches(new[] { far, On("second", "near", 3, 0.6f, onTank: true) }, "near") == "far" && Fetches(new[] { far }) == "far"
                && Fetches(both, "far") == null && Fetches(both) == "far" && Fetches(new[] { near, nearer }) == "nearer",
            "tank: a mod's skill fetches an attacker nothing else gets to, once the tank turned every one it gets to");
        Check(GroupAiGuardRules.StrikeHelps(false, null, "a") && GroupAiGuardRules.StrikeHelps(false, "b", "a")
                && !GroupAiGuardRules.StrikeHelps(true, null, "a") && !GroupAiGuardRules.StrikeHelps(false, "a", "a"),
            "tank: no strike to taunt an enemy that is taunted already, and after one without effect the other skills get a turn");
        var counter = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiCounterTank.cs")), "internal static GroupAiPolicy.Choice Choose(") ?? "";
        var attack = counter.IndexOf("TankAdvice.TurnsSeveral(s)", StringComparison.Ordinal);
        var provokes = counter.IndexOf("if (Provoked(", StringComparison.Ordinal);
        Check(attack > 0 && attack < provokes && provokes < counter.IndexOf("\"shield-counter-taunt\"", StringComparison.Ordinal)
                && counter.IndexOf("GroupAiReachRules.BeforeWalk(", StringComparison.Ordinal) is var asked && asked > 0 && asked < attack,
            "counter tank: instead of the walk an attack on several enemies comes first, then the single taunt");
        var strike = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiCounterTank.cs")), "internal static GroupAiPolicy.Choice Strike(") ?? "";
        Check(strike.IndexOf("struck.Remove(s.Guid, out var last);", StringComparison.Ordinal) is var forgets and >= 0 && forgets < strike.IndexOf("return null;", StringComparison.Ordinal)
                && strike.Contains("StrikeHelps(TauntedBy(attacker, s.Guid), last, attacker.Guid)", StringComparison.Ordinal) && strike.Contains("struck[s.Guid] = foe.Guid;", StringComparison.Ordinal),
            "tank: each choice asks for the taunt on the enemy and remembers the strike for one turn only");
        Check(GroupAiGuardRules.StrikesToTaunt(true, 1, 1, false, false, true) && !GroupAiGuardRules.StrikesToTaunt(false, 1, 1, false, false, true)
                && !GroupAiGuardRules.StrikesToTaunt(true, 2, 1, false, false, true) && !GroupAiGuardRules.StrikesToTaunt(true, 1, 1, true, false, true)
                && !GroupAiGuardRules.StrikesToTaunt(true, 1, 1, false, true, true) && !GroupAiGuardRules.StrikesToTaunt(true, 1, 1, false, false, false),
            "tank: with a basic attack that taunts it strikes the attacker beside it until that one turns, never against an order of the player");
        Check(GroupAiGuardRules.Serves((0, 0), (2, 2), 4) && !GroupAiGuardRules.Serves((0, 0), (3, 2), 4)
                && GroupAiGuardRules.Serves((0, 0), (1, 1), 0) && !GroupAiGuardRules.Serves((0, 0), (2, 0), 0),
            "tank: a cell counts when the taunt reaches from it, without a taunt the next cell");
        bool Before(int x, int y) => x < 4;
        Check(GroupAiRoleRules.GatherCell((0, 0), (6, 0), 2, (0, 0), Before) is { } stop && !GroupAiGuardRules.Serves(stop, (6, 0), 2)
                && GroupAiRoleRules.GatherCell((0, 0), (6, 0), 3, (0, 0), Before) is { } serves && GroupAiGuardRules.Serves(serves, (6, 0), 3),
            "tank: behind a wall an attacker counts only when the taunt reaches it from this side");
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
        // The dead lie on every cell beside the attacker and on the way there; one enemy still stands between the tank and the member.
        Func<int, int, bool> Among(ISet<(int X, int Y)> living, Func<int, int, bool> building = null) => (x, y)
            => GroupAiSeedCellRules.CanStand(false, () => GroupAiSeedCellRules.GroundOf(false, building?.Invoke(x, y) == true, false), () => living.Contains((x, y)));
        var onFeet = new HashSet<(int X, int Y)> { (-4, 3), (-4, 4), (2, 2) };
        Check(GroupAiRoleRules.StepInCell((2, 2), (-4, 3), (-4, 4), (0, 0), Among(onFeet)) == (-3, 3)
                && GroupAiRoleRules.StepInCell((2, 2), (-4, 10), (-3, 10), (0, 0), Among(onFeet)) == (0, 4),
            "tank without taunt: the dead on the cells do not keep it from the attacker nor from the grid's edge");
        onFeet.Add((-3, 3));
        Check(GroupAiRoleRules.StepInCell((2, 2), (-4, 3), (-4, 4), (0, 0), Among(onFeet)) == (-3, 4)
                && GroupAiRoleRules.StepInCell((2, 2), (-4, 3), (-4, 4), (0, 0), Among(onFeet, (_, _) => true)) == null,
            "tank without taunt: no cell a living unit or a building stands on");
        Check(GroupAiSeedCellRules.CanStand(true, () => throw new InvalidOperationException(), () => throw new InvalidOperationException())
                && !GroupAiSeedCellRules.CanStand(false, () => GroupAiSeedCellRules.Ground.Shut, () => throw new InvalidOperationException()),
            "ground: a cell the game finds free is taken without another question, a shut one never");
        Check(GroupAiRoleRules.TankIdleLine("a", "no-victim", 7) == "CORE_AI_ROLE_TANK unit=a action=none why=no-victim tick=7",
            "tank: the line naming why it did nothing");
        Check(GroupAiRoleRules.StaysBecause(true, true, false, false, true) == "player-order" && GroupAiRoleRules.StaysBecause(false, false, false, false, true) == "no-formation"
                && GroupAiRoleRules.StaysBecause(false, true, true, true, true) == "seed-stay" && GroupAiRoleRules.StaysBecause(false, true, false, false, false) == "not-holding"
                && GroupAiRoleRules.StaysBecause(false, true, false, true, false) == null && GroupAiRoleRules.StaysBecause(false, true, false, false, true) == null,
            "tank: it goes out from its place or on from where it is out, never against an order of the player");
        Check(GroupAiRoleRules.TankIdleLine("a", GroupAiRoleRules.NoWay, 7, "f") == "CORE_AI_ROLE_TANK unit=a action=none why=unreachable attacker=f tick=7",
            "tank: the line of an attacker it has no way to names the attacker");
        Check(!GroupAiRoleRules.GatherEnds(true, 10f, 9f, 8f) && GroupAiRoleRules.GatherEnds(true, 12f, 9f, 8f)
                && !GroupAiRoleRules.GatherEnds(true, 12f, 9f, 10f) && GroupAiRoleRules.GatherEnds(false, 9.1f, 9f, 9f),
            "tank: goes back after 3 s without an attack since it set out, or when the fight ends");
        Check(GroupAiRoleRules.LastDeed(9f, float.NegativeInfinity, float.NegativeInfinity) == 9f && GroupAiRoleRules.LastDeed(9f, float.NegativeInfinity, 11f) == 11f
                && !GroupAiRoleRules.GatherEnds(true, 12.5f, GroupAiRoleRules.LastDeed(9f, 10f, 11f), 8f) && GroupAiRoleRules.GatherEnds(true, 14f, GroupAiRoleRules.LastDeed(9f, 10f, 11f), 8f),
            "tank: its own last blow or taunt counts for the 3 s, as an attack on it does");
        TankStaysAtFoe();
        TankWaitsAtEdge();
    }

    static void TankStaysAtFoe()
    {
        Check(GroupAiGuardRules.StaysAt(true, true, true, true) && !GroupAiGuardRules.StaysAt(false, true, true, true) && !GroupAiGuardRules.StaysAt(true, false, true, true)
                && !GroupAiGuardRules.StaysAt(true, true, false, true) && !GroupAiGuardRules.StaysAt(true, true, true, false),
            "tank without taunt: stays at the attacker while it lives, attacks the group, stands in the grid and is reached");
        Check(GroupAiGuardRules.InGrid((5, 0), (0, 0), 1) && !GroupAiGuardRules.InGrid((6, 0), (0, 0), 1) && GroupAiGuardRules.InGrid((6, 2), (0, 0), 2),
            "tank without taunt: follows an attacker to the edge of the grid and no farther");
        Check(GroupAiGuardRules.TurnsToOwn(true, true) && GroupAiGuardRules.TurnsToOwn(false, false) && !GroupAiGuardRules.TurnsToOwn(false, true)
                && !GroupAiGuardRules.TurnsToOwn(true, true, taunts: true) && GroupAiGuardRules.TurnsToOwn(true, false, taunts: true),
            "tank without taunt: strikes the attacker it stays at, a skill whose target is in reach keeps it");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method);
        var look = Body("GroupAiRoleMoves.cs", "internal static void Look(");
        Check(look.IndexOf("LookAtFoe(", StringComparison.Ordinal) is var at and >= 0 && look.IndexOf("LastDeed(g.Since, g.Stood, g.Acted)", StringComparison.Ordinal) > at
                && look.Contains("GroupAiStance.PlayerQuiet(", StringComparison.Ordinal),
            "tank without taunt: the quiet runs from the last moment at the attacker, an order of the player ends the stay");
        Check(Body("GroupAiFormation.cs", "internal static bool CancelsMove(").Contains("GroupAiRoleMoves.LeavesGrid(owner, task)", StringComparison.Ordinal)
                && Body("GroupAiPatches.cs", "private static void Choose(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)").Contains("GroupAiRoleMoves.AtItsFoe(", StringComparison.Ordinal)
                && Body("GroupAiTacRoles.cs", "internal static IEntity Target(").Contains("GroupAiRoleMoves.AtItsFoe(", StringComparison.Ordinal)
                && Body("GroupAiStance.cs", "internal static bool TryMove(").Contains("GroupAiRoleMoves.StaysAtFoe(", StringComparison.Ordinal),
            "tank without taunt: its target, its walk and a healer's distance keep it at the attacker, with and without the group AI");
    }

    static void TankWaitsAtEdge()
    {
        Check(GroupAiGuardRules.WaitsAtEdge(true, true, false, true, false) && !GroupAiGuardRules.WaitsAtEdge(false, true, false, true, false)
                && !GroupAiGuardRules.WaitsAtEdge(true, false, false, true, false) && !GroupAiGuardRules.WaitsAtEdge(true, true, false, false, false),
            "tank without taunt: waits at the edge while an attacker beyond the grid lives, attacks the group and has a way to it");
        Check(!GroupAiGuardRules.WaitsAtEdge(true, true, true, true, false) && !GroupAiGuardRules.WaitsAtEdge(true, true, false, true, true),
            "tank: no wait at the edge for an attacker within the grid or with a taunt ready that gets to it");
        Check(GroupAiGuardRules.TauntServes(true, false) && !GroupAiGuardRules.TauntServes(true, true) && !GroupAiGuardRules.TauntServes(false, false)
                && GroupAiGuardRules.WaitsAtEdge(true, true, false, true, GroupAiGuardRules.TauntServes(true, true)),
            "tank with a taunt ready: waits at the edge too when the taunt gets to the attacker from no cell of the grid");
        Check(GroupAiRoleRules.GatherCell((442, 138), (437, 137), 3, (446, 142), (_, _) => true) == null
                && !GroupAiGuardRules.InGrid((437, 137), (446, 142), 1) && GroupAiLedTankRules.EndsWalk((442, 138), (437, 137), (446, 142), 1)
                && !GroupAiLedTankRules.EndsWalk((442, 138), (441, 137), (446, 142), 1),
            "tank with a taunt ready: at the corner of the grid it stands, an attacker it strikes from there it still strikes");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        Check(File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs")).Contains("|| GroupAiRoleMoves.WaitsAtEdge(unit) || ", StringComparison.Ordinal)
                && Body("GroupAiRoleStepIn.cs", "private static void LookAtFoe(").Contains("if (!g.Stays && !g.Edge) return;", StringComparison.Ordinal),
            "tank without taunt: held at the edge as on its place, and the quiet begins afterwards");
        LedTank();
        EarlyMainTank();
        Check(GroupAiGuardRules.EdgeCell((439, 142), (438, 141), (445, 143), (_, _) => true) == (441, 142)
                && GroupAiGuardRules.EdgeCell((439, 142), (438, 141), (445, 143), (x, _) => x > 441) == (442, 142)
                && GroupAiGuardRules.EdgeCell((441, 142), (438, 141), (445, 143), (_, _) => true) == null
                && GroupAiGuardRules.EdgeCell((439, 142), (438, 141), (445, 143), (_, _) => false) == null,
            "tank: beyond the grid it goes back to the nearest free cell of the edge, within the grid it stays");
        Check(GroupAiGuardRules.WalkMayLeave((440, 146), (445, 143)) && GroupAiGuardRules.WalkMayLeave((441, 145), (445, 143))
                && !GroupAiGuardRules.WalkMayLeave((442, 145), (445, 143)),
            "tank: the game's own walk is taken over for an enemy on the outermost cells or beyond, not for one farther in");
        Check(GroupAiGuardRules.StrikeCell((443, 142), (440, 146), (445, 143), 1, (_, _) => true) == (441, 145)
                && GroupAiGuardRules.StrikeCell((443, 142), (440, 146), (445, 143), 1, (x, y) => (x, y) != (441, 145)) == (441, 146)
                && GroupAiGuardRules.StrikeCell((443, 142), (439, 146), (445, 143), 1, (_, _) => true) == null
                && GroupAiGuardRules.StrikeCell((443, 142), (440, 146), (445, 143), 1, (_, _) => false) == null,
            "tank: an enemy one cell beyond the edge is struck from the nearest free cell of the grid, without one it stands");
        // Every walk of the group and of the bandits asks the one question; summons keep the game's search.
        var searching = Directory.GetFiles(core, "*.cs").Where(file => File.ReadAllText(file).Contains("GetNearMovablePosition(", StringComparison.Ordinal))
            .Select(Path.GetFileName).OrderBy(file => file, StringComparer.Ordinal);
        Check(searching.SequenceEqual(new[] { "BanditSummons.cs", "GroupAiChase.cs", "GroupAiGround.cs", "GroupAiSummonCast.cs", "GroupAiSummonWalk.cs" }),
            "ground: only summons search with the game alone");
        Check(new[] { ("GroupAiFormation.cs", 2), ("GroupAiChase.cs", 1), ("GroupAiFillUp.cs", 1), ("GroupAiSeedStay.cs", 1), ("GroupAiStance.cs", 1),
                    ("BanditHealerMoves.cs", 1), ("BanditSeedStay.cs", 1), ("GroupAiBandits.cs", 1) }
                .All(use => File.ReadAllText(Path.Combine(core, use.Item1)).Split("GroupAiGround.Takes(").Length == use.Item2 + 1)
                && File.ReadAllText(Path.Combine(core, "GroupAiGround.cs")).Contains("unit.IsDead) continue;", StringComparison.Ordinal),
            "ground: places, steps, stance, fill-up, the way to a seed, the way back and the bandits' walks ask for the living; one lying unconscious counts as living");
        var ground = File.ReadAllText(Path.Combine(core, "GroupAiGround.cs"));
        Check(ground.Contains("inMap.GetAliveUnitsOnMap()", StringComparison.Ordinal) && ground.Contains("inMap.Pointer == stoodMap", StringComparison.Ordinal)
                && Body("GroupAiBanditMoves.cs", "internal static bool TryOrder(").Contains("overDead ? \" body=true\"", StringComparison.Ordinal),
            "ground: the living are read on the map asked for, and a bandit's walk names a cell only the dead lie on");
        var leaves = Body("GroupAiRoleStepIn.cs", "internal static bool LeavesGrid(");
        Check(leaves.IndexOf("StepAlongEdge(", StringComparison.Ordinal) > leaves.IndexOf("KeepsToGrid(owner, guid)", StringComparison.Ordinal)
                && leaves.Contains("GroupAiGuardRules.WalkMayLeave(", StringComparison.Ordinal),
            "tank: the game's walk to an enemy at the edge ends, the tank is sent to a cell of the grid instead");
        Check(leaves.Contains("if (!GroupAiGuardRules.InGrid((at.x, at.y), center, range)) return true;", StringComparison.Ordinal)
                && Body("GroupAiRoleMoves.cs", "internal static void Look(").Contains("ReturnToEdge(unit, g, now);", StringComparison.Ordinal),
            "tank: does not run after an enemy that leaves the grid without attacking anybody, and is fetched back while it is still struck out there");
        var asks = Body("GroupAiOrderReach.cs", "internal static bool CanGetTo(");
        Check(asks.IndexOf("if (OnItsWay(unit, brain)) return", StringComparison.Ordinal) is var walking and >= 0
                && asks.IndexOf("HasWay(brain, foe, range)", StringComparison.Ordinal) > walking,
            "tank: the look whether it reaches its enemy never changes the way it walks");
        var looks = Body("GroupAiRoleMoves.cs", "internal static void Look(");
        var waits = looks.LastIndexOf("BackWaits(goes, goes && Held(), quiet)", StringComparison.Ordinal);
        Check(waits >= 0 && looks.IndexOf("var sent = goes && GroupAiZones.OrderMove(", StringComparison.Ordinal) > waits && looks.IndexOf("BackWaits(", StringComparison.Ordinal) < waits
                && looks.Contains("var goes = GoesBack(g, guid, atStart, ordered);", StringComparison.Ordinal),
            "tank: the walk back asks first whether the leader is held, before it starts and on its way, and an order ends the wait");
        Check(GroupAiRoleRules.OrderEndsGather(true, false) && GroupAiRoleRules.OrderEndsGather(false, true) && !GroupAiRoleRules.OrderEndsGather(false, false)
                && looks.Contains("var ordered = GroupAiRoleRules.OrderEndsGather(GroupAiChase.HasOrder(guid), quiet);", StringComparison.Ordinal)
                && !GroupAiRoleRules.GathersBack(true, false, ordered: true),
            "tank: any order of the player ends its way out, also with a taunt ready, and it is not sent back to where it set out");
        var gather = Body("GroupAiRoleMoves.cs", "internal static bool TryGather(");
        Check(gather.IndexOf("Serves(s, attacker, attacked, tauntReach)", StringComparison.Ordinal) is var served and >= 0
                && gather.IndexOf("g is { Edge: true }", StringComparison.Ordinal) > served && gather.Contains("WaitsFor(s, g, foe)", StringComparison.Ordinal),
            "tank without taunt: an attacker it gets to within the grid comes before the one it waits for");
        Check(Body("GroupAiRoleMoves.cs", "internal static bool WalksTo(").Contains("(!waits && HasWay(s, foe, tauntReach))", StringComparison.Ordinal),
            "tank without taunt: the wait at the edge holds back no skill of a mod for a walk that does not come");
        var leavesGrid = Body("GroupAiRoleStepIn.cs", "internal static bool LeavesGrid(");
        Check(gather.IndexOf("g.NoCell = cell == null && tauntReach > 0", StringComparison.Ordinal) is var noCell and >= 0 && gather.IndexOf("WaitsFor(s, g, foe)", StringComparison.Ordinal) > noCell
                && Body("GroupAiRoleStepIn.cs", "private static (bool Stays, bool Edge) StandsFor(").Contains("inGrid, reached, g.TauntServes)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiRoleStepIn.cs")).Contains("&& !g.TauntServes", StringComparison.Ordinal)
                && leavesGrid.Contains("if (g.Foe == null) return KeepsToGrid(owner, guid) && GroupAiLedTankRules.EndsWalk(", StringComparison.Ordinal),
            "tank with a taunt ready: held at the edge like one without, and no walk of the game leads it out before that");
    }

    static void DamageLeavesAsleep()
    {
        Check(GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, true, true, false, false) && !GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, true, false, false, false),
            "damage: an enemy that has not noticed the group is left asleep in a fight, one that has is a target");
        Check(!GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, false, true, false, false) && !GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, true, true, true, false)
                && !GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, true, true, false, true),
            "damage: before the fight, with the player's order on it or under its taunt the sleeper is a target");
        Check(!GroupAiRoleRules.LeavesAsleep(TacticalRole.Tank, true, true, false, false) && !GroupAiRoleRules.LeavesAsleep(TacticalRole.Support, true, true, false, false)
                && !GroupAiRoleRules.LeavesAsleep(TacticalRole.Neutral, true, true, false, false),
            "damage: the other roles keep their targets");
        Check(GroupAiRoleRules.AsleepLine("a", "s", null, 7) == "CORE_AI_ROLE_DAMAGE unit=a action=asleep sleeper=s instead=- tick=7", "damage: the line of a sleeper left alone");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        const string asks = "GroupAiAsleep.LeavesAlone(owner, unit)";
        Check(Body("GroupAiFormation.cs", "internal static bool FoeInReach(").Contains(asks, StringComparison.Ordinal) && Body("GroupAiFormation.cs", "internal static IEntity NearestFoeInReach(").Contains(asks, StringComparison.Ordinal)
                && Body("GroupAiSituation.cs", "internal static GroupAiSituation Build(").Contains(asks, StringComparison.Ordinal),
            "damage: a sleeper is in nobody's reach there and stands in no choice of the group AI");
        var asleep = File.ReadAllText(Path.Combine(core, "GroupAiAsleep.cs"));
        Check(asleep.Contains("&& GroupAiFormation.FightsBeside(owner)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs")).Contains("(fight || TacticalFormation.MapMembers().Exists(", StringComparison.Ordinal),
            "role damage: a fight that began since the last look of the formation counts at once, so a waiting attack does not wake a sleeper");
        var start = Body("GroupAiAsleep.cs", "internal static bool HoldsStart(");
        Check(start.Contains("LeavesAlone(owner, foe)", StringComparison.Ordinal) && start.Contains("|| brain.HasInputTask()) return false;", StringComparison.Ordinal)
                && start.Contains("use._context = chosen;", StringComparison.Ordinal) && start.Contains("use._inMapData = ", StringComparison.Ordinal)
                && asleep.Contains("[HarmonyPatch(typeof(UseSkill), nameof(UseSkill.OnStart))]", StringComparison.Ordinal)
                && Body("GroupAiAsleep.cs", "private static bool Prefix(UseSkill __instance)").Contains("return !GroupAiAsleep.HoldsStart(__instance);", StringComparison.Ordinal),
            "role damage: an attack chosen earlier does not start on a sleeper, an order of the player does");
        Check(GroupAiRoleRules.AsleepStartLine("a", "s", 7) == "CORE_AI_ROLE_DAMAGE unit=a action=asleep-start sleeper=s tick=7", "role damage: the line of a start held back");
        Check(Body("GroupAiAsleep.cs", "internal static bool LeavesAlone(").Contains("foe.IsDead ||", StringComparison.Ordinal), "role damage: a dead enemy is none that sleeps");
        Check(asleep.Split("[HarmonyPriority(Priority.Last)]").Length == 4 && Body("GroupAiAsleep.cs", "internal static IEntity Target(").Contains("GroupAiEmptyMove.Mark(decide, \"asleep\")", StringComparison.Ordinal),
            "damage: the game's automatic attack is asked last, with and without the group AI, and strikes nobody rather than a sleeper");
    }

    static void SleepersAsTargets()
    {
        const int near = GroupAiFightStartRules.SightCells;
        Check(GroupAiSleepersRules.CountsAwake(true, near, true, 10f, float.NegativeInfinity) && !GroupAiSleepersRules.CountsAwake(true, near + 1, true, 10f, float.NegativeInfinity)
                && !GroupAiSleepersRules.CountsAwake(true, 2, false, 10f, float.NegativeInfinity),
            "sleepers: an enemy that is awake counts within eight cells of a member and in sight, not far away and not behind a wall");
        Check(GroupAiSleepersRules.CountsAwake(true, near + 4, false, 10f, 7f) && !GroupAiSleepersRules.CountsAwake(true, near + 4, false, 10.1f, 7f) && !GroupAiSleepersRules.CountsAwake(true, near + 4, false, 5f, 7f),
            "sleepers: one that struck a member counts for three seconds from anywhere");
        const float never = float.NegativeInfinity;
        Check(GroupAiSleepersRules.Fights(true, false, 10f, never) && !GroupAiSleepersRules.Fights(false, true, 10f, never) && !GroupAiSleepersRules.Fights(false, false, 10f, 9f)
                && !GroupAiSleepersRules.CountsAwake(false, 1, true, 10f, never) && GroupAiSleepersRules.CountsAwake(false, 1, true, 10f, 9f),
            "sleepers: one that is only surprised does not count as awake until it fights or strikes, so a member that stepped up to it stays");
        Check(GroupAiSleepersRules.Fights(false, true, 10f, 7f) && !GroupAiSleepersRules.Fights(false, true, 10.1f, 7f),
            "sleepers: one that fought up to three seconds ago and is surprised anew still counts");
        Check(GroupAiSleepersRules.IsTarget(false, near, true) && !GroupAiSleepersRules.IsTarget(true, 1, true) && !GroupAiSleepersRules.IsTarget(false, near + 1, true) && !GroupAiSleepersRules.IsTarget(false, 1, false),
            "sleepers: with nobody awake the near ones in sight are targets, with somebody awake none");
        Check(GroupAiSleepersRules.Line("s", 5, 4, 1, false, 7) == "CORE_AI_ASLEEP action=nobody-awake foe=s distance=5 foes=4 surprised=1 unaware=3 tick=7"
                && GroupAiSleepersRules.Line("s", 5, 4, 0, true, 7) == "CORE_AI_ASLEEP action=states foe=s distance=5 foes=4 surprised=0 unaware=4 tick=7"
                && GroupAiSleepersRules.AwakeLine("s", 3, true, true, 7) == "CORE_AI_ASLEEP action=awake foe=s distance=3 state=fights why=near tick=7"
                && GroupAiSleepersRules.AwakeLine("s", 9, false, false, 7) == "CORE_AI_ASLEEP action=awake foe=s distance=9 state=surprised why=struck tick=7",
            "sleepers: the lines name the states of the enemies");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(Body("GroupAiAsleep.cs", "internal static bool LeavesAlone(").Contains("&& !GroupAiSleepers.IsTarget(foe) &&", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("if (!sleeps && !counts)", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("GroupAiSleepersRules.GoesFor(inside, fromAfar) && GroupAiSleepers.IsTarget(unit)", StringComparison.Ordinal),
            "sleepers: the automatic attack and the grid ask the same");
        Check(GroupAiSleepersRules.GoesFor(true, false) && GroupAiSleepersRules.GoesFor(true, true) && GroupAiSleepersRules.GoesFor(false, true) && !GroupAiSleepersRules.GoesFor(false, false)
                && !Body("GroupAiRoleMoves.cs", "private static UnitEntity FoeOf(").Contains("GroupAiSleepers", StringComparison.Ordinal),
            "sleepers: a member that strikes the next cell never leaves the grid for one, one that strikes from afar shoots beyond it");
        var look = Body("GroupAiSleepers.cs", "private static void Look(");
        Check(look.Contains("Nearest(inMap, members, foe,", StringComparison.Ordinal) && look.Contains("Nearest(inMap, inGrid, foe,", StringComparison.Ordinal) && look.Contains("GroupAiBandits.IsDowned(foe)", StringComparison.Ordinal),
            "sleepers: an enemy awake counts near any member, a sleeper only near one in the grid");
    }

    static GroupAiGridTargetRules.Foe GridFoe(string guid, int distance, bool heals = false, bool onNonTank = false, bool boss = false, float share = 1f, bool way = true)
        => new() { Guid = guid, Distance = distance, Heals = heals, OnNonTank = onNonTank, Boss = boss, Share = share, Struck = distance <= 1, Finishable = distance <= 1, Way = () => way };

    // The giant stone golem's rock among the enemies.
    // A rock in the grid two cells away, the giant golem as everyone's target and out of the game's sight at times.
    static void TheBegunRockIsKept()
    {
        Check(GroupAiRockRules.GoesOn(true, () => true) && !GroupAiRockRules.GoesOn(true, () => false) && !GroupAiRockRules.GoesOn(false, () => true),
            "rock: a begun one is struck on without an enemy near while one fights elsewhere, and a rock alone is no fight");
        Check(GroupAiRockRules.Counts(true, false) && GroupAiRockRules.Counts(false, true) && !GroupAiRockRules.Counts(false, false),
            "rock: an enemy that has noticed the group and is still surprised keeps the fight going, one that knows of nobody does not");
        string goal = null;
        int goes = 0, leaves = 0;
        for (var tick = 0; tick < 828; tick += 10)
        {
            var near = tick % 50 != 20;
            var surprised = tick % 200 >= 100;
            if (!near && !GroupAiRockRules.GoesOn(goal != null, () => GroupAiRockRules.Counts(!surprised, surprised)))
            {
                if (goal != null) leaves++;
                goal = null;
            }
            if (tick % 30 != 0) continue;
            var distance = tick < 60 ? 2 : 1;
            var rocks = GroupAiRockRules.For(new[] { new GroupAiRockRules.Rock { Guid = "rock", Distance = distance, Left = GroupAiRockRules.Left(10f, tick / 60f) } }, goal, 1, null);
            var foes = rocks.ConvertAll(rock => GroupAiGridTargetRules.Stone(rock.Guid, (0, 0), rock.Distance, 1));
            foes.Add(new GroupAiGridTargetRules.Foe { Guid = "giant", Distance = 3, Share = 0.6f, Boss = true });
            var pick = GroupAiGridTargetRules.Choose(foes, goal, false, true).Foe.Guid;
            if (pick == goal) continue;
            if (goal != null) leaves++;
            if (pick == "rock") goes++;
            goal = pick;
        }
        Check(goes == 1 && leaves == 0 && goal == "rock", "rock: in the grid with the giant golem as the target it is taken once and kept until it is gone, past the end of the game's count too");
        var decide = PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPatches.cs")),
            "private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)") ?? "";
        var kept = decide.IndexOf("if (noEnemy && GroupAiRocks.GoesOn(owner) && GroupAiBuildings.RockSkill(__instance) is { } onRock)", StringComparison.Ordinal);
        Check(kept > 0 && kept < decide.IndexOf("GroupAiRocks.Over(guid);", StringComparison.Ordinal), "rock: the begun one is asked for before the fight counts as over");
    }

    static void Rocks()
    {
        string Pick(string begun, params GroupAiGridTargetRules.Foe[] foes) => GroupAiGridTargetRules.Choose(foes, begun, false, true) is ({ } foe, var why) ? foe.Guid + ":" + why : "-";
        var rock = GroupAiGridTargetRules.Stone("rock", (0, 0), 4, 1);
        var heals = GridFoe("heals", 6, heals: true);
        var hits = GridFoe("hits", 6, onNonTank: true);
        var near = GridFoe("near", 2);
        var boss = GridFoe("boss", 1, onNonTank: true, boss: true);
        Check(Pick(null, rock, near, boss, hits, heals) == "heals:healer" && Pick(null, rock, near, boss, hits) == "hits:on-nontank" && Pick(null, rock, near, boss) == "rock:rock",
            "rock: after a healer and an enemy on a member who is no tank, before the rest and a boss");
        Check(Pick("near", rock, near) == "rock:rock" && Pick("boss", rock, boss) == "rock:rock" && Pick("hits", rock, hits) == "hits:" && Pick("heals", rock, heals) == "heals:",
            "rock: it ends the stay at one of the rest or a boss, not at a healer or one on a member who is no tank");
        Check(Pick("rock", rock, near, hits, heals, boss) == "rock:" && Pick("rock", rock, GridFoe("dying", 1, share: 0.1f)) == "dying:finish", "rock: a begun one is struck to the end, one nearly dead beside the member goes first");
        GroupAiRockRules.Rock Stone(string guid, int distance, float left = 13.8f, bool taken = false, bool way = true) => new() { Guid = guid, Distance = distance, Left = left, Taken = taken, Way = () => way };
        string May(string begun, int? farthest, params GroupAiRockRules.Rock[] rocks) => string.Join(",", GroupAiRockRules.For(rocks, begun, 1, farthest).Select(each => each.Guid));
        Check(May(null, null, Stone("a", 2, taken: true), Stone("b", 5)) == "b" && May(null, null, Stone("a", 2, taken: true)) == "a" && May(null, null, Stone("a", 2, taken: true), Stone("b", 5, way: false)) == "a"
                && May(null, null, Stone("a", 2, taken: true), Stone("b", 5, taken: true)) == "a,b", "rock: one member for each while another free one is in reach, all on the only one");
        Check(May(null, 8, Stone("a", 9)) == "a" && May(null, 8, Stone("a", 10)) == "" && May(null, null, Stone("a", 10)) == "a", "rock: without a formation at most eight cells of way");
        Check(May(null, 8, Stone("a", 1, 4f)) == "a" && May(null, 8, Stone("a", 1, 3.9f)) == "" && May(null, 8, Stone("a", 6, 5.2f)) == "a" && May(null, 8, Stone("a", 6, 5.1f)) == "", "rock: only when the way and the blows fit into the time left");
        Check(May("a", 8, Stone("a", 1, 1f), Stone("b", 1)) == "a" && May("a", 8, Stone("a", 4, 1f), Stone("b", 1)) == "b", "rock: the begun one stays the only one, not one the member would come to too late");
        Check(GroupAiRockRules.Left(10f, 4f) == 9.8f && GroupAiRockRules.Left(10f, 12f) == 3.8f, "rock: the time left runs to the golem, not to the end of the count");
        Check(GroupAiRockRules.On(true, false, false) && GroupAiRockRules.On(true, true, false) && !GroupAiRockRules.On(false, true, false) && GroupAiRockRules.On(false, true, true) && !GroupAiRockRules.On(false, false, true),
            "rock: with the group AI only, under the formation alone by the test hook");
        Check(GroupAiRockRules.Goes(GroupAiRole.Melee) && GroupAiRockRules.Goes(GroupAiRole.Ranged) && GroupAiRockRules.Goes(GroupAiRole.Caster) && !GroupAiRockRules.Goes(GroupAiRole.Shield) && !GroupAiRockRules.Goes(GroupAiRole.Heal),
            "rock: for members that deal damage");
        Check(GroupAiRockRules.OverLine("a", 1, 2, 7) == "CORE_AI_ROCK_OVER unit=a surprised=1 unaware=2 tick=7", "rock: the line of a fight that is over");
        Check(GroupAiRockRules.Line("a", "r", "go", GroupAiRockRules.Grid, 3, 9.8f, 7) == "CORE_AI_ROCK unit=a rock=r action=go by=grid distance=3 left=9.8 tick=7", "rock: the line");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("GroupAiRocks.For(self, begun, basic, null, at => GroupAiGuardRules.InGrid((at.x, at.y), GroupAiFormation.Center, 0)", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("if (foes.Exists(foe => !foe.Sleeps))", StringComparison.Ordinal)
                && Body("GroupAiRocks.cs", "internal static void Look(").Contains("if (OwnChoice(s.Owner) is not { } by) return;", StringComparison.Ordinal),
            "rock: in a formation only one in the grid, and none without an enemy of the fight that is awake");
        Check(GroupAiRockRules.OwnChoice(false, false, false) == "free" && GroupAiRockRules.OwnChoice(true, true, true) == "hand" && GroupAiRockRules.OwnChoice(true, false, true) == null
                && GroupAiRockRules.OwnChoice(true, true, false) == null, "rock: a damage dealer placed by hand in a formation chooses on its own, one in its place by the grid");
        var rocks = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRocks.cs"));
        Check(rocks.Contains("OwnChoice(GroupAiFormation.Leads(CoreGame.GuidOf(unit))", StringComparison.Ordinal)
                && rocks.Contains("GroupAiFormation.Leads(CoreGame.GuidOf(unit)) ?", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs")).Contains("internal static bool Leads(Guid unit) => Active && members.Contains(unit) && TacticalFormation.IsOn(unit);", StringComparison.Ordinal),
            "rock: a member whose own switch is off chooses freely although a formation applies to the others");
        Check(Body("GroupAiRocks.cs", "private static GroupAiGridTargetRules.Foe Pick(").Contains("by != GroupAiRockRules.Hand || GroupAiChase.WalksTo(s.Owner, s.Role, at, range)", StringComparison.Ordinal)
                && GroupAiChaseRules.Hold(GroupAiRole.Melee, true, 1, 6, 6, false) == null && GroupAiChaseRules.Hold(GroupAiRole.Melee, true, 1, 7, 6, false) == "far"
                && GroupAiChaseRules.Hold(GroupAiRole.Ranged, true, 5, 9, 6, true) == null, "rock: placed by hand it goes only where it would go to an enemy, and strikes one in reach");
        Check(Body("GroupAiRocks.cs", "internal static IEntity Goal(").Contains("if (GroupAiSettings.Enabled && !GroupAiGate.OpenFor(unit)) return null;", StringComparison.Ordinal),
            "rock: one that waits for orders goes for none");
        string Judge(string begun, params GroupAiRockRules.Rock[] rocks) => string.Join(",", GroupAiRockRules.Judge(rocks, begun, 1, 8).Select(why => why ?? "-"));
        Check(Judge(null, Stone("a", 10), Stone("b", 1, 3.9f), Stone("c", 2, way: false), Stone("d", 2, taken: true), Stone("e", 2)) == "far,late,noway,taken,-"
                && Judge("a", Stone("a", 1), Stone("b", 1)) == "-,begun" && Judge(null, Stone("a", 2, taken: true)) == "-", "rock: why each one is left out");
        Check(GroupAiRockLogRules.Why(true, "wait", "far", "gcd") == "go" && GroupAiRockLogRules.Why(false, "wait", "", "gcd") == "wait" && GroupAiRockLogRules.Why(false, null, null, null) == "nolook"
                && GroupAiRockLogRules.Why(false, null, "", "gcd") == "target" && GroupAiRockLogRules.Why(false, null, "grid", "gcd") == "grid", "rock: the reason in the log, what holds the member off first");
        Check(GroupAiRockLogRules.Why(false, null, null, "gcd") == "nolook-gcd" && GroupAiRockLogRules.Why(false, "steered", null, "gcd") == "steered"
                && GroupAiRockLogRules.Why(false, null, null, GroupAiRockLogRules.NoEnemy) == "nolook-noenemy", "rock: without a choice the log names what the decision ended on");
        string Golem(params (string Guid, (int X, int Y) At)[] enemies) => GroupAiRockLogRules.Hatched((5, 5), enemies, new[] { "giant" }, new[] { "other" });
        Check(Golem(("giant", (6, 5)), ("new", (7, 5))) == "new" && Golem(("giant", (6, 5))) == null && Golem(("other", (5, 5))) == null && Golem(("new", (9, 5))) == null
                && Golem(("far", (8, 5)), ("near", (6, 6))) == "near", "rock: a new enemy beside it is its golem, without one it was destroyed, however late");
        TheBegunRockIsKept();
        ABuildingHidesNoEnemy();
        Check(GroupAiRockLogRules.LiesLine("r", (4, 5), 13.8f, (1, 2), true, 7) == "CORE_AI_ROCK rock=r action=lies cell=4,5 left=13.8 grid=in center=1,2 tick=7"
                && GroupAiRockLogRules.LiesLine("r", (4, 5), 13.8f, null, false, 7) == "CORE_AI_ROCK rock=r action=lies cell=4,5 left=13.8 grid=- center=- tick=7"
                && GroupAiRockLogRules.EndLine("r", true, 8) == "CORE_AI_ROCK rock=r action=golem tick=8" && GroupAiRockLogRules.EndLine("r", false, 8) == "CORE_AI_ROCK rock=r action=destroyed tick=8"
                && GroupAiRockLogRules.SkipLine("a", "r", "target", "f", 9) == "CORE_AI_ROCK unit=a rock=r action=skip why=target foe=f tick=9", "rock: the lines of a rock and of a member that leaves it out");
        Check(Body("GroupAiRocks.cs", "internal static void ResetLifecycle(").Contains("tacTest = false;", StringComparison.Ordinal)
                && Body("GroupAiSettings.cs", "internal static void ResetLifecycle(").Contains("GroupAiRocks.ResetLifecycle();", StringComparison.Ordinal), "rock: the test hook ends with the session");
        var decide = Body("GroupAiPatches.cs", "private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)");
        var look = decide.IndexOf("GroupAiRocks.Look(situation)", StringComparison.Ordinal);
        Check(look > decide.IndexOf("GroupAiPolicy.TryDodge(", StringComparison.Ordinal) && look > decide.IndexOf("GroupAiPlayerHand.TakesSkill(", StringComparison.Ordinal)
                && look < decide.IndexOf("GroupAiRangedReach.TryMove(", StringComparison.Ordinal), "rock: after the player's hand and the dodge");
        var cooled = decide.IndexOf("GroupAiRocks.StrikeInCooldown(__instance)", StringComparison.Ordinal);
        Check(cooled > decide.IndexOf("if (__instance._skillReader.HasGlobalCooldown())", StringComparison.Ordinal) && cooled < decide.IndexOf("GroupAiBandageUse.NoteGate(owner, \"gcd\")", StringComparison.Ordinal)
                && cooled < look, "rock: chosen while the global cooldown runs too, its blows need no skill");
    }

    static void ABuildingHidesNoEnemy()
    {
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var asked = 0;
        IReadOnlyList<string> List(params string[] units)
        {
            asked++;
            return units;
        }
        Check(GroupAiNearestRules.First("near", () => List("other")) == "near" && asked == 0, "nearest enemy: the game's own answer stands, the list is not read");
        Check(GroupAiNearestRules.First(null, () => List("behind", "farther")) == "behind", "nearest enemy: behind a building it is the first unit of the game's list");
        Check(GroupAiNearestRules.First<string>(null, () => List()) == null && GroupAiNearestRules.First<string>(null, () => null) == null, "nearest enemy: buildings alone are no enemy");
        Check(GroupAiNearestRules.Hidden(new[] { ("far", 5), ("rock", 3), ("side", 4) }, 4) == "rock" && GroupAiNearestRules.Hidden(new[] { ("far", 5) }, 4) == null,
            "nearest enemy: the building in front of it");
        Check(GroupAiNearestRules.Line("a", "r", 3, "g", 4, 9) == "CORE_AI_BUILDING_PASSED unit=a building=r distance=3 foe=g foeDistance=4 tick=9"
                && GroupAiNearestRules.Line("a", null, -1, "g", 4, 9).Contains(" building=- ", StringComparison.Ordinal), "nearest enemy: the log line");
        var decide = Body("GroupAiPatches.cs", "private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)");
        Check(decide.Contains("var noEnemy = !GroupAiNearestEnemy.Any(", StringComparison.Ordinal) && Body("GroupAiPlayerHand.cs", "internal static bool TakesSkill(").Contains("GroupAiNearestEnemy.Any(", StringComparison.Ordinal)
                && Body("GroupAiTacRoles.cs", "private static bool Acts(").Contains("GroupAiNearestEnemy.Any(", StringComparison.Ordinal), "nearest enemy: the same question for the group AI, the places after an order and the roles");
        Check(decide.IndexOf("GroupAiRocks.Over(guid);", StringComparison.Ordinal) is var over and >= 0 && over < decide.IndexOf("if (!GroupAiGate.Open(__instance) || noEnemy)", StringComparison.Ordinal)
                && over < decide.IndexOf("GroupAiRocks.Look(situation)", StringComparison.Ordinal), "nearest enemy: with rocks alone the choice stays the game's");
    }

    static void DamageGridTarget()
    {
        (string, string) Pick(string begun, bool combo, bool bossLast, params GroupAiGridTargetRules.Foe[] foes)
        {
            var (foe, why) = GroupAiGridTargetRules.Choose(foes, begun, combo, bossLast);
            return (foe?.Guid, why);
        }
        var boss = GridFoe("boss", 1, onNonTank: true, boss: true);
        var near = GridFoe("near", 2);
        var hits = GridFoe("hits", 3, onNonTank: true);
        var heals = GridFoe("heals", 4, heals: true);
        Check(Pick(null, false, true, boss, near, hits, heals) == ("heals", "healer") && Pick(null, false, true, boss, near, hits) == ("hits", "on-nontank")
                && Pick(null, false, true, boss, near) == ("near", "nearest") && Pick(null, false, true, boss) == ("boss", "boss") && Pick(null, false, true) == (null, null),
            "grid target: a healer, then one on a member who is no tank, then the nearest, a boss last");
        Check(Pick("near", false, true, boss, near, hits) == ("near", null) && Pick("near", false, true, near, hits, heals) == ("heals", "healer")
                && Pick("heals", false, true, heals, GridFoe("other", 1, heals: true)) == ("heals", null) && Pick("boss", false, true, boss, near) == ("near", "nearest"),
            "grid target: the begun one stays, only a healer or an add beside the boss ends it");
        Check(Pick("boss", false, false, boss, near) == ("boss", null), "grid target: with adds not first the boss is an enemy like any other");
        var shut = GridFoe("shut", 3, way: false);
        var beside = GridFoe("beside", 1);
        Check(Pick("shut", false, true, shut, near, beside, hits) == ("beside", "unreachable") && Pick("shut", false, true, shut, hits) == ("hits", "unreachable")
                && Pick(null, false, true, GridFoe("h", 3, heals: true, way: false), hits, beside) == ("beside", "unreachable")
                && Pick("near", false, true, near, GridFoe("h", 3, heals: true, way: false)) == ("near", null) && Pick("shut", false, true, shut) == (null, null),
            "grid target: one it does not get to gives way at once to the one beside it, else to the next with a way");
        var dying = GridFoe("dying", 1, share: 0.15f);
        Check(Pick("near", false, true, near, heals, dying, GridFoe("weaker", 1, share: 0.1f)) == ("weaker", "finish") && Pick("dying", false, true, dying, heals) == ("dying", null)
                && Pick("near", false, true, near, GridFoe("d", 2, share: 0.1f)) == ("near", null) && Pick("near", false, true, near, GridFoe("d", 1, share: 0.16f)) == ("near", null),
            "grid target: one nearly dead and in reach without a step is finished first, before a healer too, the weakest of several");
        GroupAiGridTargetRules.Foe Taken(int distance, float share = 0.15f, bool way = true, bool fromAfar = false)
            => new() { Guid = "taken", Distance = distance, Share = share, Struck = distance <= 1, Finishable = distance <= 1,
                FinishKept = GroupAiGridTargetRules.KeepsFinishing(fromAfar, distance), Way = () => way };
        Check(Pick("taken", false, true, Taken(2), heals) == ("taken", null) && Pick("taken", false, true, Taken(1), GridFoe("weaker", 1, share: 0.1f)) == ("taken", null)
                && GroupAiGridTargetRules.Choose(new[] { Taken(2), heals }, "taken", "heals", false, true) is ({ Guid: "taken" }, null, _),
            "grid target: the enemy it has stays its own two cells away while nearly dead, before a healer too");
        Check(Pick("taken", false, true, Taken(3), heals) == ("heals", "healer") && Pick("taken", false, true, Taken(2, share: 0.16f), heals) == ("heals", "healer")
                && Pick("taken", false, true, Taken(2, way: false), heals) == ("heals", "healer") && Pick("taken", false, true, Taken(2, fromAfar: true), heals) == ("heals", "healer")
                && Pick("near", false, true, near, Taken(2)) == ("near", null),
            "grid target: farther away, healed, without a way, for one that strikes from afar and for an enemy it does not have the order holds");
        (string, string, string) After(string begun, string left, params GroupAiGridTargetRules.Foe[] foes)
        {
            var (foe, why, held) = GroupAiGridTargetRules.Choose(foes, begun, left, false, true);
            return (foe?.Guid, why, held?.Guid);
        }
        var healsHere = new GroupAiGridTargetRules.Foe { Guid = "heals", Heals = true, Distance = 1, Share = 1f, Struck = true };
        Check(After("hits", "heals", hits, heals) == ("hits", null, "heals") && After("hits", null, hits, heals) == ("heals", "healer", null)
                && After("hits", "heals", hits, heals, GridFoe("second", 4, heals: true)) == ("second", "healer", "heals"),
            "grid left: a healer given up at the edge does not end the stay at the next one, another healer does");
        Check(After("hits", "heals", hits, healsHere) == ("heals", "healer", null) && After("shut", "heals", shut, heals) == ("heals", "healer", null)
                && After("shut", "heals", shut, heals, near) == ("near", "unreachable", "heals") && After("heals", "heals", hits, heals) == ("heals", null, null)
                && After("gone", "heals", near, heals) == ("heals", "healer", null)
                && GroupAiGridTargetRules.Choose(new[] { hits, heals }, "hits", "heals", true, true) is ({ Guid: "hits" }, null, null),
            "grid left: it counts at once when struck without a step, when there is no other with a way and once the next one is gone");
        Check(After("hits", "near", hits, near) == ("hits", null, null) && After("hits", "heals", hits, GridFoe("heals", 4, heals: true, way: false)) == ("hits", null, null),
            "grid left: nothing is noted when it would not have been taken anyway");
        Check(GroupAiGridTargetRules.StillLeft(13.4f, 10f) && !GroupAiGridTargetRules.StillLeft(13.5f, 10f)
                && GroupAiGridTargetRules.LeftLine("u", "f", "g", 1f, 7) == "CORE_AI_ROLE_DAMAGE unit=u action=stay foe=f why=left-grid goal=g since=1.0 tick=7",
            "grid left: for as long as the wait beyond the grid, and the line names both enemies");
        var walks = Body("GroupAiRoleWalk.cs", "private static void EndWalkUnderWay(");
        Check(Body("GroupAiRoleGrid.cs", "private static bool? RoamsInGrid(").Contains("else EndWalkUnderWay(unit);", StringComparison.Ordinal)
                && walks.Contains("brain.HasActiveExecution()", StringComparison.Ordinal) && walks.Contains("InterruptActions(false, false, true)", StringComparison.Ordinal)
                && Body("GroupAiFormation.cs", "private static string Why(").Contains("if (GroupAiRoleMoves.EndsStrayWalk(owner)) return \"own-foe\";", StringComparison.Ordinal),
            "stray walk: asked at the step toward the target and again once the role has chosen, never during a skill that has begun");
        var asked = 0;
        bool Ends(bool free, bool reaches, bool turns, float? endedAt, bool resumed = false) => GroupAiGridTargetRules.EndsWalk(free, reaches, () => { asked++; return turns; }, 20f, endedAt, resumed);
        Check(Ends(true, false, true, null) && !Ends(true, false, false, null), "stray walk: it ends when the next choice takes the member's own enemy, else it goes on");
        asked = 0;
        Check(!Ends(false, false, true, null) && !Ends(true, true, true, null) && asked == 0,
            "stray walk: an order, a click or a taunt goes first, and an enemy in reach is struck without a step");
        Check(!Ends(true, false, true, 18.1f) && Ends(true, false, true, 18f), "stray walk: one that comes back at once goes on");
        Check(Ends(true, false, true, 19.9f, resumed: true) && !Ends(true, true, true, 19.9f, resumed: true) && !Ends(false, false, true, 19.9f, resumed: true)
                && !Ends(true, false, false, 19.9f, resumed: true)
                && Body("GroupAiRoleWalk.cs", "private static void NoteEnded(").Contains("endedWalks[guid] = (foe, GameClock.Now, step == \"under-way\");", StringComparison.Ordinal),
            "stray walk: the one the game goes on with after its end under way ends once more, and only once");
        Check(GroupAiGridTargetRules.EndedLine("u", "f", "b", "start", 7) == "CORE_AI_ROLE_DAMAGE unit=u action=stay foe=f why=own-foe from=b step=start tick=7",
            "stray walk: the line names the own enemy, the one it was on its way to and the step");
        Check(!GroupAiGridTargetRules.SwitchDue(10.9f, 10f) && GroupAiGridTargetRules.SwitchDue(11f, 10f), "grid target: the next one in the grid after a second without a hit");
        Check(GroupAiGridTargetRules.Choose(new[] { shut }, null, false, true, anyWay: true) is ({ Guid: "shut" }, "nearest"), "grid target: a crowded one is gone for when there is no other");
        Check(GroupAiRoleRules.DamageLine("a", "roam", "f", true, 1f, 7, false, "healer", true) == "CORE_AI_ROLE_DAMAGE unit=a action=roam foe=f nontank=1 idle=1.0 why=healer grid=in tick=7"
                && GroupAiRoleRules.DamageLine("a", "roam", "f", false, 3.5f, 7, false, "outside").Contains(" why=outside grid=out ", StringComparison.Ordinal),
            "grid target: the line names the reason and whether the enemy stands in the grid");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var grid = Body("GroupAiRoleGrid.cs", "private static bool? RoamsInGrid(");
        Check(grid.Contains("Choose(foes, begun, LeftOf(guid, now), ", StringComparison.Ordinal)
                && grid.Contains("if (ownLeft && all.Exists(foe => foe.Guid == begun)) leftGrid[guid] = (begun, now, false);", StringComparison.Ordinal),
            "grid left: only an enemy that still fights beyond the grid is one it gave up there");
        Check(grid.Contains("if (!strikes) StepInGrid(", StringComparison.Ordinal) && grid.Contains("strikes || (!atOnce && units.Count > 0 && !GroupAiRoleRules.RoamDue(true, now, since))", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("InGrid((at.x, at.y), GroupAiFormation.Center, 0)", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "Fighting(UnitEntity self").Contains("Counts(state == CombatState.InCombat, state == CombatState.Awaring, own, inside)", StringComparison.Ordinal),
            "grid target: no walk is sent while it strikes somebody, it leaves the grid only when none stands there");
        const float wait = GroupAiRoleRules.DamageIdleSeconds;
        Check(GroupAiGridTargetRules.LeavesAtOnce(true, false, false, 10f, null) && !GroupAiGridTargetRules.LeavesAtOnce(false, false, false, 10f, null)
                && !GroupAiGridTargetRules.LeavesAtOnce(true, true, false, 10f, null) && !GroupAiGridTargetRules.LeavesAtOnce(true, false, true, 10f, null)
                && grid.Contains("if (foes.Exists(foe => !foe.IsStone)) filled = GroupAiFormation.Center;", StringComparison.Ordinal),
            "grid target: once the last enemy in the grid is gone it goes beyond without the wait, not before one stood there and not out of a strike or a skill");
        Check(!GroupAiGridTargetRules.LeavesAtOnce(true, false, false, 10f + wait - 0.1f, 10f) && GroupAiGridTargetRules.LeavesAtOnce(true, false, false, 10f + wait, 10f)
                && grid.Contains("if (beyond) calledBack[guid] = now;", StringComparison.Ordinal),
            "grid target: called back by an enemy at the edge it waits before it goes out again");
        Check(grid.Contains("StrikeTarget.FinishesOn(guid.ToString(\"D\"), begun)", StringComparison.Ordinal) && grid.Contains("Choose(foes, begun, LeftOf(guid, now), finishes,", StringComparison.Ordinal)
                && grid.Contains("return inGrid.Contains(guid) ? Waits(guid, known) : null;", StringComparison.Ordinal)
                && Body("GroupAiRoleMoves.cs", "internal static void Turn(").Contains("if (inGrid.Contains(", StringComparison.Ordinal),
            "grid target: a mod's begun strikes are finished first, beyond the grid too, and no other choice turns the member away meanwhile");
        Check(GroupAiGridTargetRules.Counts(true, false, false, false) && GroupAiGridTargetRules.Counts(false, true, false, true) && GroupAiGridTargetRules.Counts(false, true, true, false)
                && !GroupAiGridTargetRules.Counts(false, true, false, false) && !GroupAiGridTargetRules.Counts(false, false, true, true),
            "grid target: a surprised enemy in the grid counts, one beyond it only as the own one, and one that knows of nobody never");
        Check(GroupAiGridTargetRules.SkipLine("u2", "f", GroupAiGridTargetRules.NoWay, 9) == "CORE_AI_ROLE_DAMAGE unit=u2 action=skip foe=f why=noway grid=in tick=9",
            "grid target: the line of an enemy left out");
        Check(grid.Contains("LeavesGridEmpty(guid, known, strikes || !due)", StringComparison.Ordinal) && !grid.Contains("StaysWithoutWay", StringComparison.Ordinal)
                && grid.IndexOf("GroupAiCrowd.Crowded(", StringComparison.Ordinal) is > 0 and var crowds && crowds < grid.IndexOf("LeavesGridEmpty(guid, known, strikes || !due)", StringComparison.Ordinal)
                && Pick(null, false, true, shut, GridFoe("walled", 2, way: false)) == (null, null),
            "grid target: one shut off by walls does not keep the member in the grid, one that is only crowded does");
        Check(GroupAiGridTargetRules.LeavesCrowded(false, true, true) && !GroupAiGridTargetRules.LeavesCrowded(true, true, true)
                && !GroupAiGridTargetRules.LeavesCrowded(false, false, true) && !GroupAiGridTargetRules.LeavesCrowded(false, true, false)
                && grid.Contains("if (beyond && free) return null;", StringComparison.Ordinal),
            "grid target: with only crowded enemies in the grid it leaves after the longer wait for one it gets to beyond, and they do not call it back");
        Check(GroupAiGridTargetRules.OutingGoesOn(true, null) && !GroupAiGridTargetRules.OutingGoesOn(false, null) && GroupAiGridTargetRules.OutingGoesOn(false, 1f)
                && !GroupAiGridTargetRules.OutingGoesOn(true, GroupAiRoleRules.DamageIdleSeconds)
                && grid.IndexOf("if (OutingGoesOn(", StringComparison.Ordinal) is > 0 and var goesOn && goesOn < grid.IndexOf("Choose(", StringComparison.Ordinal)
                && Body("GroupAiPartyHits.cs", "internal static void OnDamage(").Contains("GroupAiRoleMoves.OnStrike(", StringComparison.Ordinal),
            "grid target: gone beyond the grid it ends its way and strikes once before it turns back, but does not wait for that strike without end");
        Check(GroupAiFormationRules.Why(true, false, 5f, 5f, nobodyLeft: true) == GroupAiFormationRules.Reason.Return
                && GroupAiFormationRules.Why(true, false, 5f, 5f) == null
                && Body("GroupAiFormation.cs", "private static void SendToPlaces(").Contains("GroupAiRoleMoves.NobodyLeft(unit, guid)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRoleMoves.cs")).Contains("=> noWay.Contains(guid) && !GroupAiFormation.FoeInReach(", StringComparison.Ordinal),
            "grid target: without an enemy it gets to it goes back to its place, also while one behind walls has it as its target");
        Check(Body("GroupAiRoleGrid.cs", "private static bool DamageLeavesGrid(").Contains("DamageAtEdge(", StringComparison.Ordinal)
                && Body("GroupAiRoleStepIn.cs", "internal static bool LeavesGrid(").Contains("return DamageLeavesGrid(owner, task);", StringComparison.Ordinal)
                && Body("GroupAiChase.cs", "internal static bool Holds(").Contains("if (GroupAiRoleMoves.GoesFor(owner, target)) return false;", StringComparison.Ordinal),
            "grid target: the game's walk to an enemy at the edge does not lead out of the grid, and no limit from the group's middle holds it back");
        Check(Pick("boss", true, true, boss, near, heals, dying) == ("boss", null), "grid target: begun strikes are finished before anything else");
        DamageGridRefusedCells(Body);
    }

    static void DamageGridRefusedCells(Func<string, string, string> body)
    {
        // An enemy at the edge of the grid, two of the cells around it taken.
        var refused = new GroupAiRefusedCells();
        (int X, int Y) at = (451, 151), foe = (448, 148), center = (451, 152);
        (int X, int Y)? Next(float now, (int X, int Y) from) => GroupAiGuardRules.StrikeCell(from, foe, center, 1,
            (x, y) => (x, y) != (448, 149) && (x, y) != (447, 149) && !refused.Refuses("a", from, (x, y), now));
        Check(Next(10f, at) == (449, 149), "grid refused cell: the nearest cell beside the enemy first");
        refused.Note("a", at, (449, 149), 10f);
        Check(Next(10.5f, at) == (449, 148), "grid refused cell: once the game gave up the way there it tries the next cell, not the same one again");
        refused.Note("a", at, (449, 148), 10.5f);
        refused.Note("a", at, (447, 148), 11f);
        Check(Next(11.5f, at) == null, "grid refused cell: with every cell refused the enemy is one it does not get to for now");
        Check(Next(12f, at) == (449, 149) && Next(11.5f, (450, 151)) == (449, 149) && !refused.Refuses("b", at, (449, 149), 11.5f),
            "grid refused cell: a cell counts again after a while, from another cell and for another member at once");
        Check(GroupAiRefusedCells.GivenUp("interrupted", 0, "none") && GroupAiRefusedCells.GivenUp("blocked", 0, "-") && !GroupAiRefusedCells.GivenUp("interrupted", 1, "none")
                && !GroupAiRefusedCells.GivenUp("interrupted", 0, "ActCombatBehaviourTask") && !GroupAiRefusedCells.GivenUp("held", 0, "-") && !GroupAiRefusedCells.GivenUp("replaced", 0, "-"),
            "grid refused cell: only a walk the game dropped without a step, not one that was held, replaced or ended by a skill");
        Check(body("GroupAiMoveWatch.cs", "private static void Finish(").Contains("if (GroupAiRefusedCells.GivenUp(result, o.Moved, o.By)) refusedCells.Note(", StringComparison.Ordinal)
                && body("GroupAiRoleGrid.cs", "private static void StepInGrid(").Contains("var open = OpenFrom(unit, inMap, from);", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRoleGrid.cs")).Contains("GroupAiFormation.Center, range, OpenFrom(unit, inMap, from));", StringComparison.Ordinal),
            "grid refused cell: every step in the grid and the question for a way ask for it");
    }

    static void DamageGridShots()
    {
        Func<int, int, bool> open = (_, _) => true;
        (int X, int Y)? Cell((int X, int Y) at, (int X, int Y) place, (int X, int Y)[] targets, Func<int, int, bool> free, params (int X, int Y)[] beyond)
            => GroupAiGridTargetRules.ShotCell(at, place, (0, 0), 3, targets, targets.Concat(beyond).ToList(), free);
        GroupAiGridTargetRules.Foe At(string guid, int x, bool nonTank) => new() { Guid = guid, At = (x, 0), Distance = Math.Abs(x + 4), OnNonTank = nonTank, Share = 1f, Way = () => false };
        var both = new[] { At("in", 4, true), At("far", -8, true) };
        Check(GroupAiGridTargetRules.ChooseFrom((1, 0), 3, both, "gone", false) is ({ Guid: "in" }, GroupAiGridTargetRules.OnNonTank)
                && GroupAiGridTargetRules.ChooseFrom((1, 0), 3, both, "in", false) is ({ Guid: "in" }, null) && GroupAiGridTargetRules.ChooseFrom((0, 0), 3, both, null, false).Foe == null
                && PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiRoleGrid.cs")), "private static bool StepsToShoot(").Contains("if (within) AimsFrom(", StringComparison.Ordinal),
            "grid shot: the enemy it steps for is its own before the first shot");
        Check(Cell((-4, 0), (-4, 0), new[] { (4, 0) }, open) == (1, 0), "grid shot: the nearest cell from which the basic attack reaches an enemy in the grid");
        Check(Cell((-4, 0), (-4, 0), new[] { (4, 0) }, open, (0, 0)) is { X: 1 } aside && Math.Max(Math.Abs(aside.X), Math.Abs(aside.Y)) > 1,
            "grid shot: of cells as near the one with no enemy beside it");
        Check(Cell((-4, 0), (2, 4), new[] { (4, 0) }, open) == (1, 3), "grid shot: then the one nearest to its place");
        Check(Cell((-4, 0), (-4, 0), new[] { (4, 0) }, (x, y) => x > 2) is { X: 3 } && Cell((-4, 0), (-4, 0), new[] { (4, 0) }, (_, _) => false) == null
                && Cell((6, 0), (4, 0), new[] { (2, 0) }, open) is { X: 4 },
            "grid shot: only a free cell of the grid, also for a member that stands beyond it");
        Check(GroupAiGridTargetRules.CellLine("a", (3, -2), 1.5f, true, 9) == "CORE_AI_ROLE_DAMAGE unit=a action=cell cell=3,-2 idle=1.5 grid=in tick=9"
                && GroupAiGridTargetRules.CellLine("a", (3, -2), 1.5f, false, 9).Contains(" grid=out ", StringComparison.Ordinal), "grid shot: the line names the cell");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        Check(Body("GroupAiRoleMoves.cs", "internal static bool Roams(").Contains("if (StrikesFromAfar(unit)) return ShootsInGrid(unit, guid, now);", StringComparison.Ordinal),
            "grid shot: a member that strikes from afar never goes beyond the grid by its role");
        GroupAiGridTargetRules.Shot Shot(bool inside = true, bool struckIn = false, bool struckOut = false, bool targets = false, bool foes = true, bool due = false, bool away = false)
            => GroupAiGridTargetRules.ShotStep(inside, struckIn, struckOut, targets, foes, due, away);
        Check(Shot(due: true) == GroupAiGridTargetRules.Shot.Steps && Shot() == GroupAiGridTargetRules.Shot.Leaves && Shot(struckOut: true, due: true) == GroupAiGridTargetRules.Shot.Strikes
                && Shot(due: true, foes: false) == GroupAiGridTargetRules.Shot.Leaves && Shot(inside: false, struckOut: true, due: true) == GroupAiGridTargetRules.Shot.Leaves,
            "grid shot: with none in the grid it steps for one beyond after the wait, and stays while it strikes one");
        Check(Shot(away: true) == GroupAiGridTargetRules.Shot.Waits && Shot(targets: true, away: true) == GroupAiGridTargetRules.Shot.Waits,
            "grid shot: off its place it stands through the wait and does not walk home in between");
        Check(Shot(struckIn: true, struckOut: true, targets: true) == GroupAiGridTargetRules.Shot.Strikes && Shot(struckOut: true, targets: true, due: true) == GroupAiGridTargetRules.Shot.Steps
                && Shot(struckOut: true, targets: true) == GroupAiGridTargetRules.Shot.Strikes && Shot(inside: false, targets: true) == GroupAiGridTargetRules.Shot.Steps,
            "grid shot: one in the grid comes first, by a step too");
        var shoots = Body("GroupAiRoleGrid.cs", "private static bool ShootsInGrid(");
        Check(shoots.IndexOf("ShotStep(inside, struck.Count > 0, near.Count > 0, targets.Count > 0, foes.Count > 0,", StringComparison.Ordinal) is > 0 and var stays && stays < shoots.IndexOf("StepsToShoot(", StringComparison.Ordinal)
                && shoots.Contains("targets.Count > 0 ? targets : foes, foes,", StringComparison.Ordinal) && shoots.Contains("|| sentCells.ContainsKey(guid);", StringComparison.Ordinal)
                && Body("GroupAiRoleGrid.cs", "private static bool StepsToShoot(").Contains("idleSince[guid] = GameClock.Now;", StringComparison.Ordinal)
                && shoots.IndexOf("StepsToShoot(", StringComparison.Ordinal) < shoots.IndexOf("near.Count > 0) return Shoots(", StringComparison.Ordinal),
            "grid shot: it stands while it strikes somebody in the grid, goes to another cell for one there, and shoots beyond the grid only without such a cell");
        Check(File.ReadAllText(Path.Combine(core, "GroupAiRoleGrid.cs")).Contains("var finishes = fromAfar ? 1 : basic;", StringComparison.Ordinal),
            "grid shot: only one right beside it is finished first");
        Check(File.ReadAllText(Path.Combine(core, "GroupAiPolicyTargets.cs")).Contains("GroupAiRoleMoves.Retarget(owner, chosen, skill)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "GroupAiTacRoles.cs")).Contains("GroupAiRoleMoves.Retarget(owner, target, skill)", StringComparison.Ordinal),
            "grid shot: with and without the group AI it turns to the chosen enemy only with a skill that reaches it");
    }

    static void DamageRoam()
    {
        DamageLeavesAsleep();
        SleepersAsTargets();
        Check(!GroupAiRoleRules.RoamDue(true, 13.4f, 10f) && GroupAiRoleRules.RoamDue(true, 13.5f, 10f) && !GroupAiRoleRules.RoamDue(false, 20f, 10f),
            "damage: leaves its place after 3.5 s without a foe in reach, only in a fight");
        var provoke = (Range: 5, Skipped: GroupAiRoleRules.SkipsForDamage(TacticalRole.Damage, "SKILL_VileInsult", 1f), InPriority: false, NotReady: false);
        var reach = GroupAiRoleRules.StrikeReach(1, new[] { provoke });
        Check(reach == 1 && !GroupAiFormationRules.InReach(0, 0, 3, 0, reach) && GroupAiRoleRules.RoamDue(true, 13.5f, 10f)
                && GroupAiRoleRules.ApproachCell((0, 0), (3, 0), reach, (_, _) => true) == (2, 0),
            "damage: a tank skill keeps it at no place, it goes next to the enemy after the wait");
        Check(GroupAiRoleRules.StrikeReach(1, new[] { (5, true, true, false) }) == 5 && GroupAiRoleRules.StrikeReach(1, new[] { (6, false, false, false), provoke }) == 6
                && GroupAiRoleRules.StrikeReach(5, new[] { (1, false, false, false) }) == 5,
            "damage: the skills it uses count, a tank skill only from the player's priority places");
        (int Range, bool Skipped, bool InPriority, bool NotReady) Thrown(TacticalRole role, bool place) => (10, GroupAiRoleRules.SkipsForDamage(role, "SKILL_OfAMod", 1f, advised: true), place, false);
        Check(GroupAiRoleRules.StrikeReach(1, new[] { Thrown(TacticalRole.Damage, false) }) == 1 && GroupAiRoleRules.StrikeReach(1, new[] { Thrown(TacticalRole.Damage, true) }) == 10
                && GroupAiRoleRules.StrikeReach(1, new[] { Thrown(TacticalRole.Tank, false) }) == 10,
            "damage: a tank skill of a mod neither, unless the player gave it a place");
        Check(GroupAiRoleRules.StrikeReach(1, new[] { (5, false, false, true) }) == 1 && GroupAiRoleRules.StrikeReach(1, new[] { (5, false, true, true) }) == 1
                && GroupAiRoleRules.StrikeReach(1, new[] { (5, false, false, false) }) == 5,
            "damage: a skill on its cooldown keeps it at no place, a ready one does");
        Check(GroupAiRoleRules.StrikeReach(6, new[] { (9, false, false, true) }) == 6 && GroupAiRoleRules.StrikeReach(1, new[] { (9, false, false, true), (4, false, false, false) }) == 4,
            "damage: with a skill on its cooldown the basic attack and the ready skills still count");
        var vines = !GroupAiRoleRules.CastsByItself(GroupAiRole.Ranged, "SKILL_ClingingVines", false, true);
        Check(vines && GroupAiRoleRules.StrikeReach(5, new[] { (7, vines, false, false) }) == 5 && GroupAiRoleRules.StrikeReach(5, new[] { (7, vines, true, false) }) == 7,
            "damage: the vines count only from the player's priority places");
        Check(!GroupAiRoleRules.CastsByItself(GroupAiRole.Ranged, "SKILL_ArrowRain", false, true) && GroupAiRoleRules.CastsByItself(GroupAiRole.Ranged, "SKILL_ArrowRain", true, false)
                && GroupAiRoleRules.CastsByItself(GroupAiRole.Melee, "SKILL_ArrowRain", false, true),
            "damage: a bow's arrow rain counts only where it pays, a single common enemy is none of these");
        Check(GroupAiRoleRules.CastsByItself(GroupAiRole.Ranged, "SKILL_SnipingShot", false, true) && !GroupAiRoleRules.CastsByItself(GroupAiRole.Ranged, "SKILL_SnipingShot", false, false),
            "damage: another skill counts while the energy reserve stays");
        Check(GroupAiRoleRules.CanCast("free") && GroupAiRoleRules.CanCast("noreach") && GroupAiRoleRules.CanCast("check:NotReachableTarget") && GroupAiRoleRules.CanCast("check:UnvalidTarget")
                && !GroupAiRoleRules.CanCast("cd") && !GroupAiRoleRules.CanCast("check:NotEquipped") && !GroupAiRoleRules.CanCast("check:NotEnoughItem"),
            "damage: a skill without its weapon, ammunition or energy counts nowhere, one that only lacks a near enemy does");
        var foes = new List<(int Distance, bool OnNonTank)> { (2, false), (5, true), (4, true) };
        Check(GroupAiRoleRules.RoamTarget(foes) == 2, "damage: goes to the nearest foe that attacks a member who is no tank");
        var asked = new List<int>();
        Check(GroupAiRoleRules.RoamTarget(foes, i => { asked.Add(i); return i != 2; }) is >= 0 and not 2 && asked.Count == 2 && asked[0] == 2
                && GroupAiRoleRules.RoamTarget(foes, _ => false) == -1,
            "damage: a foe without a way is passed over for the next, and without any way it goes to none");
        Check(GroupAiRoleRules.RoamTarget(foes, i => i != 2, _ => true, out var crowded) is >= 0 and not 2 && !crowded
                && GroupAiRoleRules.RoamTarget(foes, _ => false, _ => true, out crowded) == 2 && crowded
                && GroupAiRoleRules.RoamTarget(foes, _ => false, _ => false, out crowded) == -1 && !crowded,
            "damage: a foe with a way comes before a crowded one, a crowded one before none");
        Check(GroupAiRoleRules.DamageLine("a", "roam", "f", false, 3.5f, 7, true) == "CORE_AI_ROLE_DAMAGE unit=a action=roam foe=f nontank=0 idle=3.5 crowded=1 tick=7"
                && !GroupAiRoleRules.DamageLine("a", "roam", "f", false, 3.5f, 7).Contains("crowded"), "damage: the line says when the foe is crowded");
        var single = new[] { (10, 10) };
        Check(GroupAiRoleRules.LeadsInto(single, 1, (x, y) => (x, y) == (11, 9)) && !GroupAiRoleRules.LeadsInto(single, 1, (x, y) => x > 11 || (x, y) == (10, 10))
                && GroupAiRoleRules.LeadsInto(single, 3, (x, y) => (x, y) == (13, 11)) && !GroupAiRoleRules.LeadsInto(single, 3, (x, y) => x > 13)
                && GroupAiRoleRules.LeadsInto(new[] { (10, 10), (11, 10) }, 1, (x, y) => x == 12),
            "damage: a crowded foe has a connected cell within the reach, a foe shut off has none");
        Check(GroupAiRoleRules.RoamTarget(new List<(int Distance, bool OnNonTank)> { (3, false), (2, false) }) == 1
                && GroupAiRoleRules.RoamTarget(new List<(int Distance, bool OnNonTank)>()) == -1,
            "damage: else the nearest foe; none without foes");
        Check(GroupAiFormationRules.PlacesFollow(false, false) && GroupAiFormationRules.PlacesFollow(true, true) && !GroupAiFormationRules.PlacesFollow(true, false),
            "formation: in a fight the places follow the leader only while a player's order moves it, out of it always");
        Check(GroupAiFormationRules.WalkEnd((447, 145), (446, 144)) == (446, 144) && GroupAiFormationRules.WalkEnd((446, 144), (446, 144)) == (446, 144)
                && GroupAiFormationRules.WalkEnd((448, 146), (446, 144)) == (448, 146),
            "formation: the middle stands on the goal of the player's walk, seen one cell before it too; a walk broken off ends where the leader stands");
        var formation = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiFormation.cs"));
        Check(InOrder(formation, "var leads = PlayerLeads(leader, leaderGuid);", "var stop = WalkEnd(leaderGuid, leads, (at.x, at.y));", "if (!fight) fightAnchor = null;",
                "fightAnchor = (follow, followFacing)", "fightAnchor = (end, ", "fightAnchor ??= (gatherFrom ?? follow, followFacing)", "Center = anchor;", "LogCenter(anchor,"),
            "formation: the walk's end sets the middle once, after it the leader's own steps leave it, and each change is logged");
        Func<int, int, bool> open = (_, _) => true;
        Check(GroupAiRoleRules.ApproachCell((0, 0), (5, 5), 1, open) == (4, 4) && GroupAiRoleRules.ApproachCell((0, 0), (6, 0), 3, open) == (3, 0)
                && GroupAiRoleRules.ApproachCell((0, 0), (1, 1), 1, open) == null,
            "damage: walks until the foe is in its reach, not when it already is");
    }

    static void StrikeTargets()
    {
        var at = new Dictionary<string, int> { ["boss"] = 1, ["add"] = 4, ["near add"] = -1, ["archer"] = 3, ["fighter"] = 1 };
        var finishes = false;
        string Pick(string kept, string role, string add, bool keepsPlace, string gone, params string[] foes)
            => StrikeTargetRules.Choose(kept, () => role, target => target == "boss" && !finishes ? add : null, target => StrikeTargetRules.Through(target,
                chosen =>
                {
                    if (!keepsPlace || GroupAiChaseRules.InReach(Math.Abs(at[chosen]), StrikeTargetRules.Reach)) return null;
                    var nearest = GroupAiZoneRules.NearestInReach(0, 0, StrikeTargetRules.Reach, foes.Select(foe => (at[foe], 0)).ToList());
                    return nearest < 0 ? null : foes[nearest];
                },
                chosen => gone));
        Check(Pick(null, "boss", "add", true, null, "boss", "add") == "boss" && Pick("boss", "add", "add", true, null, "boss", "add") == "boss",
            "role damage: keeps its place beside the boss, so the strike goes to the boss and not to an add out of reach");
        Check(Pick(null, "archer", null, true, null, "archer", "fighter") == "fighter" && Pick(null, "archer", null, false, null, "archer", "fighter") == "archer",
            "role damage: from its place the enemy beside it, else it goes to the one the role chose");
        Check(Pick(null, "boss", "near add", false, "boss", "boss", "near add") == "boss" && Pick(null, "boss", "near add", false, null, "boss", "near add") == "near add",
            "role damage: gone out to an enemy the strike is for that one, else an add comes before the boss");
        finishes = true;
        Check(Pick("boss", "boss", "near add", false, null, "boss", "near add") == "boss" && Pick("boss", "boss", "near add", false, "near add", "boss", "near add") == "near add",
            "role damage: begun strikes on the boss are finished before an add");
        finishes = StrikeTargetRules.Begins(true, null, "boss") && StrikeTargetRules.Begins(true, "boss", "boss") && StrikeTargetRules.Finishes(10f, 20f, 14f);
        Check(Pick("boss", "near add", "near add", false, null, "boss", "near add") == "boss",
            "role damage: a strike under the player's hand counts, afterwards the member finishes on the boss and not on the add");
        finishes = false;
        Check(Pick("boss", "boss", "near add", false, null, "boss", "near add") == "near add" && Pick("boss", "boss", "add", true, null, "boss", "add") == "boss",
            "role damage: afterwards the add comes first, on the boss only from a place that reaches no add");
        Check(Pick("fighter", "archer", null, false, null, "archer", "fighter") == "fighter" && Pick(null, null, null, false, null) == null,
            "role damage: the kept enemy before the role's choice, none without enemies");
    }

    static void RoamTurn()
    {
        var (boss, add, healer) = ((Boss: true, Heals: false), (Boss: false, Heals: false), (Boss: false, Heals: true));
        bool Turns((bool Boss, bool Heals) from, (bool Boss, bool Heals) to, bool held = false, bool addsFirst = true) => GroupAiRoleRules.RoamTurns(held, addsFirst, from, to);
        Check(Turns(boss, add) && Turns(boss, healer) && Turns(add, healer),
            "damage: out at the boss it goes on to the add its choice names, and to a healer from any other enemy");
        Check(!Turns(add, add) && !Turns(healer, healer) && !Turns(healer, add) && !Turns(add, boss) && !Turns(healer, boss),
            "damage: at an add it stays until that one is dead, without going to and fro");
        Check(!Turns(boss, add, held: true) && !Turns(add, healer, held: true) && !Turns(boss, add, addsFirst: false) && Turns(boss, healer, addsFirst: false),
            "damage: begun strikes and the player's order keep it there, without adds first only a healer draws it off");
    }

    // The seed on a free cell beside a critical member when no foe stands there.
    static void SeedCell()
    {
        Check(GroupAiPriorityRules.AimsAtEnemies(1) && GroupAiPriorityRules.AimsAtEnemies(3) && GroupAiPriorityRules.AimsAtEnemies(4) && GroupAiPriorityRules.AimsAtEnemies(5)
                && !GroupAiPriorityRules.AimsAtEnemies(6) && !GroupAiPriorityRules.AimsAtEnemies(7) && !GroupAiPriorityRules.AimsAtEnemies(8)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPriority.cs")).Contains("GroupAiPriorityRules.AimsAtEnemies((int)slot.Data.AffectTarget)", StringComparison.Ordinal),
            "in its place: a skill that strikes everybody in its area needs an enemy in reach too, one for allies or the member itself does not");
        var none = new HashSet<(int X, int Y)>();
        var noSeeds = new List<(int X, int Y)>();
        (int X, int Y)? Pick((int, int) member, (int, int) caster, ISet<(int X, int Y)> taken = null, IReadOnlyList<(int X, int Y)> seeds = null,
            ISet<(int X, int Y)> places = null, Func<int, int, GroupAiSeedCellRules.Ground> ground = null)
            => GroupAiSeedCellRules.Pick(member, caster, 5, taken ?? none, seeds ?? noSeeds, places ?? none, ground ?? ((_, _) => GroupAiSeedCellRules.Ground.Clear));
        bool Beside((int X, int Y)? cell, (int X, int Y) member) => cell is { } c && c != member && GroupAiRules.Distance(c.X, c.Y, member.X, member.Y) == 1;

        Check(GroupAiSeedCellRules.HealerSeeds(TacticalRole.Neutral, true, false) && !GroupAiSeedCellRules.HealerSeeds(TacticalRole.Neutral, false, false)
                && !GroupAiSeedCellRules.HealerSeeds(TacticalRole.Neutral, true, true) && !GroupAiSeedCellRules.HealerSeeds(TacticalRole.Support, true, false)
                && !GroupAiSeedCellRules.HealerSeeds(TacticalRole.Tank, true, false),
            "seed cell: a healer without a role seeds beside a member in an emergency, not under the player's attack order; a role keeps its own rule");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        var heal = Body("GroupAiPolicyHealer.cs", "private static Choice Heal(");
        Check(heal.IndexOf("?? SeedCell(s, urgent)", StringComparison.Ordinal) > heal.IndexOf("\"heal-emergency-seed\"", StringComparison.Ordinal)
                && Body("GroupAiPriority.cs", "internal static ActiveSkill_Base Pick(").Contains("GroupAiPolicy.SeedFromPlace(healer)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPatches.cs")).Split("if (GroupAiPolicy.SeedOrdered)").Length == 3,
            "seed cell: her rule takes the foe beside the member first, then the cell; a priority place does the same, and no skill follows the order");

        var near = Pick((10, 10), (6, 10));
        Check(Beside(near, (10, 10)) && near is { X: 9 }, "seed cell: without a foe beside the member a free cell next to it, on the caster's side");
        Check(Beside(Pick((10, 10), (4, 10)), (10, 10)) && Pick((10, 10), (3, 10)) == null,
            "seed cell: a member six cells off is reached by the cell between, one seven cells off gets none");
        var ring = new HashSet<(int X, int Y)>(GroupAiHealerSeedRules.AroundCells(10, 10));
        ring.Remove((11, 11));
        Check(Pick((10, 10), (6, 10), taken: ring) == (11, 11), "seed cell: no cell somebody stands on");
        ring.Add((11, 11));
        Check(Pick((10, 10), (6, 10), taken: ring) == null && Pick((10, 10), (6, 10), ground: (_, _) => GroupAiSeedCellRules.Ground.Shut) == null,
            "seed cell: none free leaves it as it was");
        Check(Beside(Pick((10, 10), (10, 10)), (10, 10)) && Pick((10, 10), (9, 10)) != (9, 10), "seed cell: also beside the caster itself, never on its own cell");
        Check(Pick((10, 10), (6, 10), places: new HashSet<(int X, int Y)> { (9, 9), (9, 10) }) == (9, 11)
                && Pick((10, 10), (4, 10), places: new HashSet<(int X, int Y)> { (9, 9), (9, 10), (9, 11) }) is { X: 9 },
            "seed cell: nobody's place in the formation first, one of them when there is no other");
        foreach (var first in GroupAiHealerSeedRules.AroundCells(10, 10))
        {
            if (first == (10, 10)) continue;
            var second = Pick((10, 10), (8, 10), taken: new HashSet<(int X, int Y)> { (8, 10), (10, 10) }, seeds: new[] { first });
            Check(Beside(second, (10, 10)) && second is { } s && GroupAiRules.Distance(s.X, s.Y, first.X, first.Y) == 2,
                "seed cell: the second seed beside the member away from the first, so it stands in both areas " + first);
        }
        Check(Pick((10, 10), (6, 10), taken: new HashSet<(int X, int Y)>(ring.Where(cell => cell != (9, 10))), seeds: new[] { (9, 10) }) == null,
            "seed cell: never on her own seed");
        // The member stands at a wall (nothing below y 137) between two others, the caster behind it; foes fell on both cells left over.
        var party = new HashSet<(int X, int Y)> { (443, 137), (443, 138), (442, 137), (444, 137) };
        GroupAiSeedCellRules.Ground Wall(int x, int y, params (int X, int Y)[] bodies)
            => GroupAiSeedCellRules.GroundOf(y < 137, false, y >= 137 && !bodies.Contains((x, y)) && !party.Contains((x, y)));
        Check(Pick((443, 137), (443, 138), taken: party, ground: (x, y) => Wall(x, y, (442, 138), (444, 138))) is { Y: 138, X: 442 or 444 },
            "seed cell: a cell with only a body on it takes the seed when no other is left");
        Check(Pick((443, 137), (443, 138), taken: party, ground: (x, y) => Wall(x, y, (442, 138))) == (444, 138)
                && Pick((443, 137), (443, 138), taken: party, ground: (x, y) => Wall(x, y, (444, 138))) == (442, 138),
            "seed cell: a cell without a body first");
        // A member the player sent comes past the member the seed is for.
        var way = new HashSet<(int X, int Y)>(GroupAiPlayerHandRules.Way((9, 7), (9, 14), 0, 4));
        (int X, int Y)? Off(ISet<(int X, int Y)> stood, ISet<(int X, int Y)> crossed, out (int X, int Y)? without)
            => GroupAiSeedCellRules.Beside(stood, crossed, taken => Pick((10, 10), (4, 10), taken: taken), out without);
        Check(Off(none, none, out var free) is { X: 9 } && free == null && Off(none, new HashSet<(int X, int Y)> { (20, 20) }, out free) is { X: 9 } && free == null,
            "seed cell: nobody sent past, the choice stays as it is");
        Check(Off(none, new HashSet<(int X, int Y)> { (9, 9), (9, 10) }, out var lost) == (9, 11) && lost is { X: 9, Y: 9 or 10 },
            "seed cell: not on the cells a member the player sent comes through, another free one instead");
        Check(way.IsSupersetOf(new[] { (9, 9), (9, 10), (9, 11) }) && Off(none, way, out lost) == null && lost is { X: 9 },
            "seed cell: with no other cell in reach the seed waits until the sent member is past");
        Check(Off(new HashSet<(int X, int Y)> { (9, 9), (9, 10), (9, 11) }, way, out lost) == null && lost == null, "seed cell: where units stand on every cell no way is to blame");
        Check(GroupAiSeedCellRules.CrossedLine("h", (9, 10), (9, 11), "m", 5) == "CORE_AI_SEED_CROSSED unit=h cell=9,10 instead=9,11 by=m tick=5"
                && GroupAiSeedCellRules.CrossedLine("h", (9, 10), null, "m", 5) == "CORE_AI_SEED_CROSSED unit=h cell=9,10 instead=none by=m tick=5",
            "seed cell: the line names the cell left out, the one taken instead and whose way it is");
        string Seeds(string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiPolicySeedCell.cs")), method) ?? "";
        Check(new[] { "private static bool SeedBeside(", "internal static (int X, int Y)? IdleSeedCell(", "private static bool SeedAmong(" }.All(method => Seeds(method).Contains("OffSentWays(s, ", StringComparison.Ordinal))
                && Seeds("SentWays(GroupAiSituation s)").Contains("GroupAiPlayerAction.Walks(guid) || GroupAiPlayerAction.Ordered(guid)", StringComparison.Ordinal)
                && Seeds("SentWays(GroupAiSituation s)").Contains("GroupAiPlayerHand.CellsSoon(unit, s.InMap)", StringComparison.Ordinal)
                && !Seeds("private static bool StepForSeed(").Contains("OffSentWays", StringComparison.Ordinal),
            "seed cell: every own cast on a cell asks for the ways of the members the player sent, and nobody steps aside for it");
        Check(GroupAiSeedCellRules.GroundOf(false, true, false) == GroupAiSeedCellRules.Ground.Shut
                && GroupAiSeedCellRules.GroundOf(true, false, true) == GroupAiSeedCellRules.Ground.Shut,
            "seed cell: no wall and no building");
        Check(GroupAiSeedCellRules.Castable("free") && GroupAiSeedCellRules.Castable("noreach")
                && new[] { "cd", "auto", "nodata", "noskill", "refused", "role", "err", "check:NotEnoughEnergy", "" }.All(state => !GroupAiSeedCellRules.Castable(state)),
            "seed cell: no foe in reach does not hold the seed back, every other reason does");
        Check(GroupAiSeedCellRules.CellWord((445, 144), (443, 138), 5, false, GroupAiSeedCellRules.Ground.Clear) == "445,144:far"
                && GroupAiSeedCellRules.CellWord((445, 144), (443, 139), 5, false, GroupAiSeedCellRules.Ground.Clear) == "445,144:clear"
                && GroupAiSeedCellRules.CellWord((445, 144), (443, 139), 5, false, GroupAiSeedCellRules.Ground.Body) == "445,144:body"
                && GroupAiSeedCellRules.CellWord((445, 144), (443, 138), 5, false, GroupAiSeedCellRules.Ground.Shut) == "445,144:shut"
                && GroupAiSeedCellRules.CellWord((445, 144), (443, 138), 5, true, GroupAiSeedCellRules.Ground.Clear) == "445,144:unit"
                && GroupAiSeedCellRules.NoneLine("h", "m", "cell", (443, 138), 5, new[] { "445,144:far", "446,145:unit" }, 9)
                    == "CORE_AI_SEED_CELL unit=h member=m result=none why=cell at=443,138 range=5 cells=445,144:far|446,145:unit tick=9",
            "the line about a seed without a cell names the caster's cell, the range and the cells too far away");
    }

    // '#' is a wall, everything else free; the bottom left character is cell (0, 0).
    static Func<int, int, bool> Floor(params string[] rows)
        => (x, y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[0].Length && rows[rows.Length - 1 - y][x] != '#';

    static void NarrowPlaces()
    {
        // A room on the right, a way of one cell to the left, as in a camp whose only entrance the seed closed.
        var camp = Floor(
            "########",
            "####....",
            "........",
            "####....",
            "########");
        Check(GroupAiNarrowRules.Closes((2, 2), camp) && GroupAiNarrowRules.Closes((3, 2), camp) && GroupAiNarrowRules.Closes((4, 2), camp)
                && !GroupAiNarrowRules.Closes((5, 2), camp) && !GroupAiNarrowRules.Closes((4, 3), camp) && !GroupAiNarrowRules.Closes((7, 1), camp),
            "narrow place: the one cell between two sides and the room's mouth, not a cell in the room or in its corner");
        var bend = Floor(
            "#####",
            "##..#",
            "#..##",
            "#####");
        Check(GroupAiNarrowRules.Closes((2, 1), bend) && GroupAiNarrowRules.Closes((2, 2), bend) && !GroupAiNarrowRules.Closes((1, 1), bend),
            "narrow place: also in a bend, the end of a way closes nothing");
        var pillar = Floor(
            ".....",
            ".....",
            "..#..",
            ".....",
            ".....");
        Check(!GroupAiNarrowRules.Closes((2, 3), pillar) && !GroupAiNarrowRules.Closes((1, 2), pillar),
            "narrow place: a short way around is enough, beside a pillar the seed stands");
        var twoWide = Floor(
            "#######",
            ".......",
            ".......",
            "#######");
        Check(!GroupAiNarrowRules.Closes((3, 1), twoWide) && GroupAiNarrowRules.Closes((3, 1), (x, y) => twoWide(x, y) && (x, y) != (3, 2)),
            "narrow place: two cells wide stays open for one seed, the second one would close it");

        var none = new HashSet<(int X, int Y)>();
        GroupAiSeedCellRules.Ground Ground(int x, int y) => !camp(x, y) || GroupAiNarrowRules.Closes((x, y), camp)
            ? GroupAiSeedCellRules.Ground.Shut : GroupAiSeedCellRules.Ground.Clear;
        var hurt = new[] { (4, 2), (3, 2) };
        Check(GroupAiSeedCellRules.PickAmong(hurt, 0, (6, 2), 5, new HashSet<(int X, int Y)>(hurt), none, Ground) is { X: 4, Y: 1 or 3 },
            "seed cell: instead of the narrow place a free cell that reaches the same members");
        Check(GroupAiSeedCellRules.PickAmong(hurt, 2, (6, 2), 5, none, none, Ground) == null
                && GroupAiSeedCellRules.PickAmong(new[] { (1, 2) }, 0, (4, 2), 5, none, none, Ground) is not { X: 1 or 2 },
            "seed cell: only when it reaches more than the next enemy does, and never the narrow place itself");
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), file)), method) ?? "";
        Check(new[]
                {
                    ("GroupAiPolicyHealer.cs", "private static IEntity SeedAnchor("), ("GroupAiPolicyHealer.cs", "private static IEntity EnemyNextTo("),
                    ("GroupAiPolicyPlayerRoles.cs", "private static IEntity EnemyBesideSeeds("), ("GroupAiPolicyPlayerRoles.cs", "SupportSeedAnchor(GroupAiSituation s, out"),
                    ("GroupAiPolicyTargets.cs", "private static IEntity OwnTarget("), ("GroupAiPolicyTargets.cs", "private static IEntity Reaim("),
                    ("GroupAiPolicySeedCell.cs", "internal static bool SeedHasFoe("),
                }.All(at => Body(at.Item1, at.Item2).Contains("TakesSeed(s, ", StringComparison.Ordinal))
                && Body("GroupAiPolicySeedCell.cs", "GroundAt(GroupAiSituation s, int x, int y)").Contains("Closes(s, cell)", StringComparison.Ordinal)
                && Body("GroupAiPriority.cs", "internal static ActiveSkill_Base Pick(").Contains("GroupAiPolicy.SeedHasFoe(", StringComparison.Ordinal),
            "narrow place: every way the group AI picks an enemy or a cell for the seed asks");
    }

    static void SupportSeed()
    {
        Check(GroupAiRoleRules.SeedDue(false, false, 0f) && GroupAiRoleRules.SeedDue(true, true, 2f) && !GroupAiRoleRules.SeedDue(true, true, 2.1f)
                && !GroupAiRoleRules.SeedDue(true, false, 0f),
            "support: a new seed when hers is gone or has at most 2 s left, not earlier and not while its time is unknown");
        Check(StrikeTargetRules.Stays(true, true, false, false, 4) && !StrikeTargetRules.Stays(false, true, false, false, 1) && !StrikeTargetRules.Stays(true, false, false, false, 1)
                && !StrikeTargetRules.Stays(true, true, true, false, 1), "role damage: stays on the enemy of its strikes until it is dead, out of reach or another one must be attacked");
        StrikeTargets();
        RoamTurn();
        Check(GroupAiPriorityRules.OutOfReach(true, true, false) && !GroupAiPriorityRules.OutOfReach(true, true, true) && !GroupAiPriorityRules.OutOfReach(false, true, false)
                && !GroupAiPriorityRules.OutOfReach(true, false, false), "in its place: a skill that reaches no enemy from there is not used, one for the member itself is");
        Check(EarlySkillRules.Wait(5f, 5f, 5f, 2.5f) == 2.5f && EarlySkillRules.Wait(2.5f, 5f, 5f, 2.5f) == 0f && EarlySkillRules.Wait(1f, 5f, 5f, 2.5f) == 0f
                && EarlySkillRules.Wait(3f, 4f, 4f, 2f) == 1f, "early skill: ready after its share of the global cooldown");
        Check(EarlySkillRules.Wait(0f, 5f, 5f, 2.5f) == null && EarlySkillRules.Wait(2f, 10f, 5f, 2.5f) == null, "early skill: nothing without a global cooldown or with that of a change of weapons");
        Check(EarlySkillRules.On("a", null) && EarlySkillRules.On("a", "a") && !EarlySkillRules.On("a", "b"), "early skill: one target, any while none is chosen");
        Check(StrikeTargetRules.Finishes(10f, 20f, 10f) && StrikeTargetRules.Finishes(10f, 20f, 29.9f) && !StrikeTargetRules.Finishes(10f, 20f, 30f)
                && !StrikeTargetRules.Finishes(10f, 0f, 10f) && !StrikeTargetRules.Finishes(10f, 20f, 5f), "role damage: strikes are finished on their enemy within their time only");
        Check(!StrikeTargetRules.Begins(true, "other", "boss") && StrikeTargetRules.Begins(false, "other", "boss"),
            "role damage: not while the player's order at another enemy stands");
        Check(StrikeTargetRules.Stays(true, true, false, true, 1) && !StrikeTargetRules.Stays(true, true, false, true, 2), "role damage: in its place only on one with a cell next to it");
        Check(GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", true, 1f)
                && !GroupAiRoleRules.DropsUnderTac(true, true, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, false, TacticalRole.Damage, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Tank, "SKILL_GuardiansTaunt", false, 1f)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_BasicSwordAttack", false, 1f)
                && GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_OfAMod", false, 1f, advised: true)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Damage, "SKILL_OfAMod", true, 1f, advised: true)
                && !GroupAiRoleRules.DropsUnderTac(false, true, TacticalRole.Tank, "SKILL_OfAMod", false, 1f, advised: true),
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
        // The prices as the game's skill table lists them; Water Dive lists none.
        bool Skips(TacticalRole role, string skill, string creature, int bubblings = 1) => GroupAiWaterRules.SkipsForSupport(role, skill, creature, bubblings);
        Check(Skips(TacticalRole.Support, "SKILL_GlacierDrop", "UNIT_Bubbleling") && Skips(TacticalRole.Support, "SKILL_SummonBubbleToad", "UNIT_Bubbleling")
                && Skips(TacticalRole.Support, "SKILL_WaterDive", "NULL") && Skips(TacticalRole.Support, "SKILL_WaterDive", null)
                && Skips(TacticalRole.Support, "SKILL_AnyOther", "UNIT_Bubbleling"),
            "water mage, support: its own choice spends no bubbleling, not on the toad, Glacier Drop, Water Dive or any other skill with that price");
        Check(!Skips(TacticalRole.Support, "SKILL_EmbracingWave", "UNIT_Bubbleling") && !Skips(TacticalRole.Support, "SKILL_BasicMagicMissile", "NULL")
                && !Skips(TacticalRole.Support, "SKILL_StrangeSeed", null) && !Skips(TacticalRole.Support, "SKILL_AnyOther", "UNIT_Other"),
            "water mage, support: the wave and skills without that price stay");
        Check(!Skips(TacticalRole.Support, "SKILL_SummonBubbling", "NULL", 1) && Skips(TacticalRole.Support, "SKILL_SummonBubbling", "NULL", 2),
            "water mage, support: no third bubbleling, the game would end one of the two for it");
        Check(new[] { TacticalRole.Neutral, TacticalRole.Damage, TacticalRole.Tank }.All(role => !Skips(role, "SKILL_GlacierDrop", "UNIT_Bubbleling")
                && !Skips(role, "SKILL_SummonBubbleToad", "UNIT_Bubbleling") && !Skips(role, "SKILL_WaterDive", "NULL") && !Skips(role, "SKILL_SummonBubbling", "NULL", 2)),
            "water mage: without the role support everything stays free");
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
