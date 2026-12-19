using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TaskBase = global::Refactor.Task.Task_Base;
using TaskSystem = global::Refactor.Tick.TaskSystem;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TaskBase = Il2CppRefactor.Task.Task_Base;
using TaskSystem = Il2CppRefactor.Tick.TaskSystem;
#endif

namespace DungeonSettlersDelvers.Core;

// The game's combat decision of a party member, in two steps: the skill, then its target. With the
// group AI on (GroupAiSettings), Core's choice replaces the game's for party members on auto attack
// (GroupAiGate). Each hook logs once that it fired; failures are logged (capped) and the game's
// choice stays. Arguments bound by name.

// The skill: a dodge out of a marked zone comes first. Without an enemy nearby the game decides.
// During the global cooldown only a healer may still place Lifebloom (off the cooldown).
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideSkill")]
internal static class GroupAiDecideSkillPatch
{
    private static bool hookSeen;

    private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)
    {
        if (!hookSeen)
        {
            hookSeen = true;
            DelversHost.Info("CORE_AI_HOOK name=DecideSkill fired=1");
        }
        if (!GroupAiSettings.Enabled)
        {
            try
            {
                if (GroupAiTacRoles.TryDecide(__instance, __instance._owner, ref __result)) return;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLES_FAILED: " + ex.Message); }
            try
            {
                var owner = __instance._owner;
                var priority = owner != null && owner.Faction == FactionType.Player ? GroupAiPriority.Pick(__instance, owner) : null;
                if (priority != null)
                {
                    __result = priority;
                    return;
                }
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_PRIORITY_FAILED: " + ex.Message); }
            try { GroupAiTacRoles.DropTankSkill(__instance, ref __result); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLE_SKIP_FAILED: " + ex.Message); }
            try { GroupAiPolicy.NoteNativeLifebloom(__instance, __result); }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_NATIVE_PROBE_FAILED: " + ex.Message); }
            try
            {
                var bloom = GroupAiPolicy.NativeLifebloomOffGcd(__instance);
                if (bloom != null) __result = bloom;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_LIFEBLOOM_OGCD_FAILED: " + ex.Message); }
            return;
        }
        var watched = false;
        GroupAiEmptyMove.Clear();
        try
        {
            var owner = __instance._owner;
            if (owner == null || owner.Faction != FactionType.Player) return;
            var guid = owner.Guid.ToString();
            if (GroupAiExcluded.Has(guid)) return;
            watched = true;
            if (GroupAiGate.Open(__instance) && GroupAiPolicy.TryDodge(__instance))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "dodge");
                return;
            }
            if (GroupAiMoveWatch.Holds(owner, count: true))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiBandageUse.NoteGate(owner, "held");
                GroupAiEmptyMove.Mark(__instance, "held");
                return;
            }
            var noEnemy = CombatUtility.GetClosestSingleEnemy(owner.Cast<IEntity>(), __instance._inMapData) == null;
            if (noEnemy)
            {
                GroupAiFocus.EndFight(guid);
            }
            if (!GroupAiGate.Open(__instance) || noEnemy)
            {
                GroupAiPolicy.Forget(guid);
                GroupAiBandageUse.NoteGate(owner, noEnemy ? "noenemy" : "gate");
                return;
            }
            if (__instance._skillReader.HasGlobalCooldown() && Guid.TryParse(guid, out var woundGuid) && Wounds.Stage(woundGuid) >= WoundRules.Stage.Heavy
                && GroupAiBandageUse.TryUse(GroupAiSituation.Build(__instance, withSlots: true)))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "bandage");
                return;
            }
            if (__instance._skillReader.HasGlobalCooldown())
            {
                GroupAiPolicy.Forget(guid);
                if (GroupAiRoles.Known(guid) is GroupAiRole role && role != GroupAiRole.Heal)
                {
                    GroupAiBandageUse.NoteGate(owner, "gcd");
                    return;
                }
                var offGcd = GroupAiPolicy.DecideOffGcd(GroupAiSituation.Build(__instance, withSlots: true));
                if (offGcd != null)
                {
                    var bloom = CombatDataManager.Instance?.GetActiveSkillData(offGcd.Skill);
                    if (bloom != null) __result = bloom;
                }
                return;
            }
            var situation = GroupAiSituation.Build(__instance, withSlots: true);
            GroupAiChase.MarkRefused(situation);
            if (GroupAiSeedStay.TryWalk(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "seed-stay");
                return;
            }
            if (GroupAiStance.TryMove(situation, GroupAiPolicy.LastRule(guid)))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "stance");
                return;
            }
            if (GroupAiRangedReach.TryMove(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "reach");
                return;
            }
            if (GroupAiBandageUse.TryUse(situation))
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "bandage");
                return;
            }
            var first = GroupAiPolicy.RoleFirst(situation, out var gathers);
            if (gathers)
            {
                GroupAiPolicy.Forget(guid);
                GroupAiEmptyMove.Mark(__instance, "role-move");
                return;
            }
            if (first != null)
            {
                var skill = CombatDataManager.Instance?.GetActiveSkillData(first.Skill);
                if (skill != null)
                {
                    __result = skill;
                    return;
                }
                GroupAiPolicy.Forget(guid);
            }
            var priority = GroupAiPriority.Pick(__instance, owner, situation.Role == GroupAiRole.Heal && GroupAiStance.AllyInEmergency(situation));
            if (priority != null)
            {
                GroupAiPolicy.Forget(guid);
                __result = priority;
                return;
            }
            GroupAiPriority.MarkOutOfReach(situation);
            var choice = GroupAiPolicy.Decide(situation);
            var key = choice.Skill.Length > 0 ? choice.Skill : situation.BasicAttack;
            if (key.Length != 0)
            {
                var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
                if (skill != null) __result = skill;
            }
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_DECIDE_FAILED: " + ex);
        }
        finally
        {
            if (watched)
            {
                try
                {
                    GroupAiPolicy.NoteShieldUp(__instance, __result);
                }
                catch (Exception ex)
                {
                    GroupAiPolicy.Warn("CORE_AI_SHIELDUP_NOTE_FAILED: " + ex.Message);
                }
            }
        }
    }
}

// The target of the chosen skill: the one Core planned with it, or the game's choice redirected to
// an add next to the boss (GroupAiPolicy.Target).
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideTarget")]
internal static class GroupAiDecideTargetPatch
{
    private static bool hookSeen;

    private static void Postfix(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)
    {
        if (!hookSeen)
        {
            hookSeen = true;
            DelversHost.Info("CORE_AI_HOOK name=DecideTarget fired=1");
        }
        if (!GroupAiSettings.Enabled)
        {
            try
            {
                var planned = __instance._owner == null ? null : GroupAiPolicy.NativeOffGcdTarget(__instance._owner.Guid.ToString(), skill);
                if (planned != null) __result = planned;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_LIFEBLOOM_OGCD_TARGET_FAILED: " + ex.Message); }
            try
            {
                var planned = GroupAiTacRoles.Target(__instance, skill, __result);
                if (planned != null) __result = planned;
            }
            catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_TAC_ROLES_TARGET_FAILED: " + ex.Message); }
            return;
        }
        try
        {
            var owner = __instance._owner;
            if (GroupAiEmptyMove.Marked(__instance)) return;
            if (owner != null && owner.Faction == FactionType.Player && !GroupAiExcluded.Has(owner.Guid.ToString()) && GroupAiGate.Open(__instance))
            {
                var target = GroupAiPolicy.Target(GroupAiPolicy.SituationFor(__instance), skill, __result);
                if (target != null) __result = target;
                var inReach = GroupAiZoneLock.Retarget(owner.Cast<IEntity>(), skill, __result, __instance._inMapData);
                if (inReach != null) __result = inReach;
                var fromPlace = GroupAiFormation.Retarget(owner, skill, __result, __instance._inMapData);
                if (fromPlace != null) __result = fromPlace;
                var roam = GroupAiRoleMoves.Retarget(owner, __result);
                if (roam != null) __result = roam;
                GroupAiFightStart.NoteTarget(owner, __result);
                GroupAiChase.NoteChoice(owner, skill, __result);
            }
        }
        catch (Exception ex)
        {
            GroupAiPolicy.Warn("CORE_AI_TARGET_FAILED: " + ex);
        }
    }
}

// A player's direct order on a party unit: the game's input event calls TaskSystem.DirectOrder. The prefix blocks and replaces
// nothing of the game's: it ends Core's own open move order of the unit and notes an attack order for the move step
// (GroupAiChase.NoteOrder). Core's own orders pass here too and are excluded by their task (GroupAiMoveWatch.TakeOwnTask and the
// others). GroupAiStance then keeps the AI and the formation quiet for 3 s.
[HarmonyPatch(typeof(TaskSystem), nameof(TaskSystem.DirectOrder))]
internal static class GroupAiDirectOrderPatch
{
    private static bool hookSeen;

    private static void Prefix(IEntity target, TaskBase task)
    {
        if ((!GroupAiSettings.Enabled && !GroupAiFormation.Active) || target == null || task == null) return;
        try
        {
            var unit = target.TryCast<UnitEntity>();
            if (unit == null || unit.Faction != FactionType.Player) return;
            if (GroupAiMoveWatch.TakeOwnTask(task.Pointer) || GroupAiBandageUse.TakeOwnTask(task.Pointer) || GroupAiSummonCast.TakeOwnTask(task.Pointer)) return;
            GroupAiMoveWatch.End(unit, "player");
            if (!hookSeen)
            {
                hookSeen = true;
                DelversHost.Info("CORE_AI_HOOK name=DirectOrder fired=1");
            }
            GroupAiStance.NotePlayerOrder(unit, task.GetIl2CppType().Name, GroupAiOrderSource.Take(task.Pointer));
            GroupAiChase.NoteOrder(unit, task);
            GroupAiFormation.OnPlayerOrder(unit, task);
        }
        catch (Exception ex) { GroupAiPolicy.Warn("CORE_AI_ORDER_FAILED: " + ex.Message); }
    }
}
