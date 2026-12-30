#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

// A hostile building as the target of a member: the one the player ordered it at, else the rock it goes for by
// itself (GroupAiRocks). A building is no unit, so it is in none
// of the lists of enemies the group AI chooses from; it counts for no area skill, and a fight is not open because of one.
internal static class GroupAiBuildings
{
    // By the rule that tells an enemy among the units.
    internal static bool IsHostile(IEntity target)
        => target.TryCast<BuildingEntity>() is { } building && (building.Faction == FactionType.Enemy || CoreFaction.IsBandit(target));

    // Dead, for a unit and a building.
    internal static bool IsGone(IEntity target)
        => target.TryCast<BuildingEntity>() is { } building ? building.IsDead : target.TryCast<UnitEntity>()?.IsDead != false;

    // A standing building of the shown map that can be fought; null for none.
    internal static IEntity Find(string guid)
    {
        var buildings = CoreGame.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
            if (buildings[i] is { IsDead: false } building && building.Guid.ToString() == guid) return building.Cast<IEntity>();
        return null;
    }

    // The building the member goes for now; null for none.
    internal static IEntity Goal(UnitEntity unit) => GroupAiChase.OrderedBuilding(unit) ?? GroupAiRocks.Goal(unit);

    // The basic attack for a damage dealer with such a goal; null leaves the choice to the rules.
    internal static ActiveSkill_Base TakesSkill(GroupAiSituation s)
    {
        if (!GroupAiBuildingRules.StrikesOnly(s.Role, Goal(s.Owner) != null) || s.BasicAttack.Length == 0) return null;
        return CombatDataManager.Instance?.GetActiveSkillData(s.BasicAttack);
    }

    // The goal as the target of a skill on enemies; null keeps the choice.
    internal static IEntity Target(UnitEntity unit, ActiveSkill_Base skill)
        => OnFoes(skill)
            ? GroupAiChase.OrderedBuilding(unit, GroupAiChase.SkillRange(unit, skill.Key)) ?? Rock(unit, skill)
            : null;

    // The same for a member of the formation without the group AI, only by the player's order: nothing else leads it back to the building
    // or the enemy it was ordered at after a heal or another skill. While it does not get there, the enemy it strikes meanwhile. planned:
    // its role chose the target of this skill, which only a building replaces. On a cell of the player it strikes the enemies beside it first.
    internal static IEntity Ordered(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, bool planned)
    {
        var owner = decide?._owner;
        if (owner == null || owner.Faction != FactionType.Player || !OnFoes(skill) || !GroupAiFormation.Leads(CoreGame.GuidOf(owner))
            || GroupAiExcluded.Has(owner.Guid.ToString()) || !GroupAiGate.Open(decide) || GroupAiPolicy.KeepsSeed(owner, skill)) return null;
        if (GroupAiChase.OrderedTarget(owner) is not { } target) return null;
        var range = GroupAiChase.SkillRange(owner, skill.Key);
        if (GroupAiChase.OrderedBuilding(owner, range) is { } building) return building;
        if (!GroupAiChaseRules.BackToOrdered(target.TryCast<BuildingEntity>() != null, planned, GroupAiHandPlace.StrikesBeside(owner))) return null;
        return GroupAiChase.OrderedFoe(GroupAiPolicy.SituationFor(decide), range)?.Unit.Cast<IEntity>();
    }

    // A skill that puts up a building of its own finds no room on the cell of another one. The game then strikes the nearest enemy with the
    // basic attack, and as the skill stays ready it is chosen again every time: the building is never struck.
    internal static bool Refuses(ActiveSkill_Base skill, IEntity target)
        => Builds(skill) && target != null && CoreGame.InMap is { } inMap && IsHostile(target)
            && inMap.IsBlocked(inMap.GetLogicalPosition(target.Guid));

    private static bool Builds(ActiveSkill_Base skill) => skill?.Categories?.Contains(SkillCategory.BuildingSpawn) == true;

    // Such a skill goes to the nearest enemy it reaches, null for none.
    internal static IEntity Instead(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill) => GroupAiPolicy.NearestFor(GroupAiPolicy.SituationFor(decide), skill);

    // Whether a member Core leads has nothing to use such a skill on but the building it goes for.
    internal static bool NoRoom(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill)
    {
        var owner = decide?._owner;
        if (!Builds(skill) || !Turns(owner)) return false;
        var self = owner.Cast<IEntity>();
        var target = GroupAiChase.OrderedTarget(owner) ?? CoreGame.Component<CombatInfoComponent>(self)?.GetCombatTarget() ?? CombatUtility.GetClosestSingleEnemy(self, decide._inMapData);
        return Refuses(skill, target) && Instead(decide, skill) == null;
    }

    // The choice, or the skill after it on the bar, else the basic attack, when there is no room for it.
    internal static ActiveSkill_Base Castable(DecidePlayerCombatBehaviour decide, ActiveSkill_Base choice)
    {
        if (!NoRoom(decide, choice)) return choice;
        var slots = new List<string>();
        var bar = decide._quickSlotViewer?.GetAll(decide._owner.Guid);
        for (var i = 0; bar != null && i < bar.Length; i++) slots.Add(bar[i]);
        return GroupAiLedArea.NextFree(decide, slots, choice.Key) ?? CombatDataManager.Instance?.GetActiveSkillData(decide._skillReader.GetBasicAttackSkill()) ?? choice;
    }

    // The members Core turns away from the building: with the group AI every one, without it those of the formation.
    internal static bool Turns(UnitEntity unit)
        => unit != null && unit.Faction == FactionType.Player && !GroupAiExcluded.Has(unit.Guid.ToString())
            && (GroupAiSettings.Enabled || GroupAiFormation.Leads(CoreGame.GuidOf(unit)));

    private static bool OnFoes(ActiveSkill_Base skill)
        => skill?.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile && !GroupAiRoles.OnItself(skill.Key);

    // The rock the member goes for by itself, for its basic attack only.
    internal static IEntity Rock(UnitEntity unit, ActiveSkill_Base skill) => skill is { IsBasicAttackSkill: true } ? GroupAiRocks.Goal(unit) : null;

    // The same basic attack for a member without the group AI, for a rock only.
    internal static ActiveSkill_Base RockSkill(DecidePlayerCombatBehaviour decide)
    {
        if (decide?._owner == null || GroupAiRocks.Goal(decide._owner) == null) return null;
        var basic = decide._skillReader?.GetBasicAttackSkill();
        return string.IsNullOrEmpty(basic) ? null : CombatDataManager.Instance?.GetActiveSkillData(basic);
    }
}
