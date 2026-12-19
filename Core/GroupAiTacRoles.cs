#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiTacRoles
{
    private static bool seen;

    internal static bool TryDecide(DecidePlayerCombatBehaviour decide, UnitEntity owner, ref ActiveSkill_Base result)
    {
        GroupAiEmptyMove.Clear();
        if (!Acts(decide, owner)) return false;
        var guid = owner.Guid.ToString();
        if (GroupAiMoveWatch.Holds(owner, count: true))
        {
            GroupAiPolicy.Forget(guid);
            GroupAiEmptyMove.Mark(decide, "tac-role-held");
            return true;
        }
        var situation = GroupAiSituation.Build(decide, withSlots: true);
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
        var target = GroupAiPolicy.PlannedTarget(decide, skill) ?? chosen;
        return GroupAiRoleMoves.Retarget(owner, target) ?? (target == chosen ? null : target);
    }

    internal static void DropTankSkill(DecidePlayerCombatBehaviour decide, ref ActiveSkill_Base result)
    {
        var owner = decide?._owner;
        if (result == null || owner == null || owner.Faction != FactionType.Player || GroupAiExcluded.Has(owner.Guid.ToString())) return;
        var key = result.Key;
        var player = GroupAiRoles.PlayerOf(owner.Guid.ToString());
        if (!GroupAiRoleRules.DropsUnderTac(GroupAiSettings.Enabled, GroupAiFormation.Active, player, key,
                TacticalFormation.PriorityCasts(CoreGame.GuidOf(owner)).Contains(key), GroupAiSituation.ShareOf(owner))) return;
        var basic = decide._skillReader?.GetBasicAttackSkill();
        var replacement = string.IsNullOrEmpty(basic) ? null : CombatDataManager.Instance?.GetActiveSkillData(basic);
        if (replacement == null) return;
        result = replacement;
        if (skipped.Add(owner.Guid.ToString() + "|" + key)) DelversHost.Info($"CORE_AI_TAC_ROLE_SKIP unit={owner.Guid:D} skill={key} instead={basic}");
    }

    private static readonly HashSet<string> skipped = new(StringComparer.Ordinal);

    internal static void Reset() => skipped.Clear();

    private static bool Acts(DecidePlayerCombatBehaviour decide, UnitEntity owner)
    {
        if (owner == null || owner.Faction != FactionType.Player || GroupAiExcluded.Has(owner.Guid.ToString())) return false;
        var role = GroupAiRoles.PlayerOf(owner.Guid.ToString());
        if (role == TacticalRole.Neutral) return false;
        var foeNear = CombatUtility.GetClosestSingleEnemy(owner.Cast<IEntity>(), decide._inMapData) != null;
        return GroupAiRoleRules.ActsUnderTac(GroupAiSettings.Enabled, GroupAiFormation.Active, role, GroupAiGate.Open(decide), foeNear,
            decide._skillReader.HasGlobalCooldown());
    }
}
