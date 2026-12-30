#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiTacRoles
{
    private static bool seen;

    internal static bool TryDecide(DecidePlayerCombatBehaviour decide, UnitEntity owner, ref ActiveSkill_Base result)
    {
        GroupAiEmptyMove.Clear();
        TankAdvice.Reset();
        if (!Acts(decide, owner)) return false;
        var guid = owner.Guid.ToString();
        if (GroupAiMoveWatch.Holds(owner, count: true))
        {
            GroupAiPolicy.Forget(guid);
            GroupAiEmptyMove.Mark(decide, "tac-role-held");
            return true;
        }
        // At a rock (only by the test hook) it strikes that alone.
        if (GroupAiBuildings.RockSkill(decide) is { } strike)
        {
            GroupAiPolicy.Forget(guid);
            result = GroupAiPolicy.SecondHealFirst(decide, criticalOnly: true) ?? strike;
            return true;
        }
        var situation = GroupAiSituation.Build(decide, withSlots: true);
        TankAdvice.NoteUnderTac(situation);
        var first = GroupAiPolicy.RoleFirst(situation, out var walks);
        if (!seen)
        {
            seen = true;
            DelversHost.Info("CORE_AI_TAC_ROLES fired=1");
        }
        if (walks)
        {
            GroupAiPolicy.Forget(guid);
            GroupAiEmptyMove.Mark(decide, "tac-role-move");
            return true;
        }
        var skill = first == null ? null : CombatDataManager.Instance?.GetActiveSkillData(first.Skill);
        if (skill == null)
        {
            GroupAiPolicy.Forget(guid);
            return false;
        }
        result = skill;
        return true;
    }

    internal static IEntity Target(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, IEntity chosen)
    {
        var owner = decide._owner;
        if (owner == null || GroupAiEmptyMove.Marked(decide) || !GroupAiFormation.Active || owner.Faction != FactionType.Player
            || GroupAiExcluded.Has(owner.Guid.ToString()) || !GroupAiGate.Open(decide)
            || GroupAiRoles.PlayerOf(owner.Guid.ToString()) == TacticalRole.Neutral) return null;
        var target = GroupAiPolicy.PlannedTarget(decide, skill) ?? Kept(decide, owner, chosen) ?? chosen;
        return GroupAiHandPlace.Onward(owner, target, skill) ?? GroupAiRoleMoves.Retarget(owner, target, skill) ?? GroupAiRoleMoves.AtItsFoe(decide, skill, target) ?? (target == chosen ? null : target);
    }

    // A member that stays on an enemy for a mod's strikes attacks it with everything else too.
    private static IEntity Kept(DecidePlayerCombatBehaviour decide, UnitEntity owner, IEntity chosen)
        => chosen == null || chosen.Faction == owner.Faction ? null : StrikeTarget.Kept(GroupAiPolicy.SituationFor(decide));

    internal static void DropTankSkill(DecidePlayerCombatBehaviour decide, ref ActiveSkill_Base result)
    {
        var owner = decide?._owner;
        if (result == null || owner == null || owner.Faction != FactionType.Player || GroupAiExcluded.Has(owner.Guid.ToString())) return;
        var key = result.Key;
        var player = GroupAiRoles.PlayerOf(owner.Guid.ToString());
        var inPriority = TacticalFormation.PriorityCasts(CoreGame.GuidOf(owner)).Contains(key);
        var share = GroupAiSituation.ShareOf(owner);
        var shieldsUp = GroupAiSecondTank.KeepsShieldUp(owner, key, share);
        var basic = decide._skillReader?.GetBasicAttackSkill();
        // A second tank about to taunt an enemy off a member keeps its other skills back too.
        var rescues = GroupAiSecondTankRules.DropsForRescue(GroupAiSettings.Enabled, GroupAiFormation.Active, inPriority, key, basic, shieldsUp, share, () => GroupAiSecondTank.HoldsSkills(owner));
        if (!rescues && !GroupAiRoleRules.DropsUnderTac(GroupAiSettings.Enabled, GroupAiFormation.Active, player, key, inPriority, share, shieldsUp, TankAdvice.Owns(key))) return;
        var replacement = string.IsNullOrEmpty(basic) ? null : CombatDataManager.Instance?.GetActiveSkillData(basic);
        if (replacement == null) return;
        result = replacement;
        var why = rescues ? GroupAiSecondTankRules.Rescuing : "role";
        if (skipped.Add(owner.Guid.ToString() + "|" + key + "|" + why)) DelversHost.Info($"CORE_AI_TAC_ROLE_SKIP unit={owner.Guid:D} skill={key} instead={basic} why={why}");
    }

    private static readonly HashSet<string> skipped = new(StringComparer.Ordinal);

    internal static void Reset() => skipped.Clear();

    private static bool Acts(DecidePlayerCombatBehaviour decide, UnitEntity owner)
    {
        if (owner == null || owner.Faction != FactionType.Player || GroupAiExcluded.Has(owner.Guid.ToString())) return false;
        var role = GroupAiRoles.PlayerOf(owner.Guid.ToString());
        if (role == TacticalRole.Neutral) return false;
        var foeNear = GroupAiNearestEnemy.Any(owner, decide._inMapData);
        return GroupAiRoleRules.ActsUnderTac(GroupAiSettings.Enabled, GroupAiFormation.Active, role, GroupAiGate.Open(decide), foeNear,
            decide._skillReader.HasGlobalCooldown());
    }
}
