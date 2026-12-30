namespace DungeonSettlersDelvers.Core;

// One main tank for each fight of the formation (GroupAiMainTankRules). Every other member with the role tank acts by the role damage
// meanwhile (GroupAiRoles.PlayerOf). Read with each look of the formation, forgotten when the fight ends. The first tank that decides in a
// fight the formation has not looked at yet has the choice made at once, so that no second one taunts before it.
internal static class GroupAiMainTank
{
    private static readonly HashSet<string> seconds = new(StringComparer.Ordinal);
    private static string main;
    private static bool settled;
    private static float since;
    // Chosen before the formation's first look at the fight.
    private static bool early;
    private static long askedAt = -1;

    internal static void Reset()
    {
        early = false;
        askedAt = -1;
        seconds.Clear();
        main = null;
        settled = false;
    }

    // A member with the role tank beside the main tank of the running fight.
    internal static bool IsSecond(string unit) => unit != null && (GroupAiFormation.Fights || Begun(unit)) && seconds.Contains(unit);

    // Whether a fight has begun since the formation's last look, asked by a member with the role tank, once a tick.
    private static bool Begun(string unit)
    {
        if (!GroupAiFormation.Active) return false;
        if (early) return true;
        if (!Guid.TryParse(unit, out var guid) || GroupAiFormation.RoleOf(guid) != TacticalRole.Tank) return false;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? -1;
        if (tick < 0 || tick == askedAt) return false;
        askedAt = tick;
        var party = TacticalFormation.MapMembers();
        if (!party.Exists(GroupAiFormation.InCombat)) return false;
        Look(party, GroupAiFormation.Leader, true, true, GameClock.Now);
        early = true;
        return true;
    }

    // The main tank of the running fight on its feet, or the only tank. Null for none.
    internal static string Current => GroupAiFormation.Fights ? main : null;

    // Whether this member is the main tank, or will be with the next look at a fight that has just begun.
    internal static bool Counts(string unit)
    {
        if (GroupAiFormation.Fights || (early && GroupAiFormation.Active)) return main != null && main == unit;
        return GroupAiFormation.Active && GroupAiMainTankRules.Next(Standing(TacticalFormation.MapMembers(), GroupAiFormation.Leader), null, false, 0f).Main == unit;
    }

    internal static UnitEntity Unit => Current is { } guid ? CoreGame.MapUnits().FirstOrDefault(unit => unit != null && !unit.IsDead && unit.Guid.ToString() == guid) : null;

    internal static void Look(List<UnitEntity> party, Guid leader, bool fight, bool starts, float now)
    {
        if (!fight)
        {
            Reset();
            return;
        }
        // A choice made just before this look stands.
        if (starts && !early)
        {
            Reset();
            since = now;
        }
        early = false;
        var tanks = Standing(party, leader);
        var before = main;
        (main, settled, var why) = GroupAiMainTankRules.Next(tanks, main, settled, now - since);
        seconds.Clear();
        foreach (var tank in tanks) if (tank.Guid != main) seconds.Add(tank.Guid);
        if (why != null && (tanks.Count > 1 || (before != null && before != main)))
            GroupAiPolicy.Log(GroupAiMainTankRules.Line(main, why, tanks, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }

    private static List<GroupAiMainTankRules.Tank> Standing(List<UnitEntity> party, Guid leader)
    {
        var units = party.FindAll(unit => !unit.IsDead && !GroupAiFormation.Lying(unit) && GroupAiFormation.RoleOf(CoreGame.GuidOf(unit)) == TacticalRole.Tank);
        var tanks = new List<GroupAiMainTankRules.Tank>();
        // A single tank is asked nothing.
        var foes = units.Count > 1 ? FoesOn() : null;
        foreach (var unit in units)
        {
            var guid = unit.Guid.ToString();
            tanks.Add(new GroupAiMainTankRules.Tank(guid, foes != null && foes.TryGetValue(guid, out var on) ? on : 0, foes == null ? 0 : Taunts(unit), CoreGame.GuidOf(unit) == leader));
        }
        return tanks;
    }

    // How many enemies of the fight attack each unit.
    private static Dictionary<string, int> FoesOn()
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var foe in CoreGame.MapUnits())
            if (TargetOf(foe) is { } target) result[target] = result.TryGetValue(target, out var count) ? count + 1 : 1;
        return result;
    }

    // Whom an enemy of the fight attacks, null for none and for one that takes no part.
    internal static string TargetOf(UnitEntity foe)
    {
        if (foe == null || foe.IsDead || foe.Faction != FactionType.Enemy || GroupAiBandits.IsDowned(foe)) return null;
        var info = CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>());
        return info?.GetCombatState() == CombatState.InCombat ? info.GetCombatTarget()?.Guid.ToString() : null;
    }

    // The taunts in the member's bar, and the passives that taunt.
    private static int Taunts(UnitEntity unit)
    {
        var count = 0;
        foreach (var key in BarOf(unit)) if (GroupAiRoleRules.IsTaunt(key) || TankAdvice.Taunts(key)) count++;
        if (CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.HasSkill(GroupAiMainTankRules.SwordsmanSkill) == true) count++;
        if (TankAdvice.BasicTaunts(unit)) count++;
        return count;
    }

    internal static List<string> BarOf(UnitEntity unit)
    {
        var keys = new List<string>();
        var slots = CoreGame.Flow?._campaignData?.PlayerUnitDataContainer?.QuickSlotViewer?.GetAll(unit.Guid);
        for (var i = 0; slots != null && i < slots.Length; i++)
            if (!string.IsNullOrEmpty(slots[i])) keys.Add(slots[i]);
        return keys;
    }
}
