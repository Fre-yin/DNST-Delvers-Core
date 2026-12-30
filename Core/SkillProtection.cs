using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using ExecutionContext = global::Refactor.Combat.ExecutionContext;
using LockState = global::Refactor.LockState;
using ValidSelfCondition = global::Refactor.Combat.ValidSelfCondition;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using ExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using LockState = Il2CppRefactor.LockState;
using ValidSelfCondition = Il2CppRefactor.Combat.ValidSelfCondition;
#endif

namespace DungeonSettlersDelvers.Core;

// Tree skills with DelversTreeSkill.Unstoppable. The game locks a unit while its skill takes effect, so that no stun ends it; for
// these skills the same lock is on from the first moment, and the game takes it off itself when the skill is over. It asks once more
// before the effect whether the unit is fit; what came after the start does not count for them.
internal static class SkillProtection
{
    private static bool failed;

    internal static bool IsUnstoppable(string key) => TreeSkillTables.TryGet(key, out var entry) && entry.Skill.Unstoppable;

    internal static void OnStart(ActiveSkill_Base skill, IEntity user)
    {
        if (!IsUnstoppable(skill.Key) || user.TryCast<UnitEntity>() is not { } unit || !CoreGame.TryMapOfUnit(unit, out var map)) return;
        CoreGame.TickHandler(map)?._taskSystem?.Lock(LockState.HardLock, user);
        DelversHost.Info($"CORE_SKILL_PROTECTED unit={user.Guid.ToString()} skill={skill.Key}");
    }

    // Whether the skill may go on although the game found the user unfit.
    internal static bool Allows(ActiveSkill_Base skill, IEntity user)
    {
        if (skill == null || !IsUnstoppable(skill.Key) || user?.TryCast<UnitEntity>() is not { } unit || unit.IsDead) return false;
        if (CoreGame.Affecters(unit) is not { } affecters) return false;
        return SkillProtectionRules.Allows(SkillBreak.RunningSkill(unit, out _, out _)?.Key == skill.Key, affecters.HasCategory(AffecterCategory.Unconscious),
            affecters.HasCategory(AffecterCategory.Stun) || affecters.HasCategory(AffecterCategory.Knockback), affecters.HasCategory(AffecterCategory.Silence));
    }

    internal static void Report(Exception ex)
    {
        if (failed) return;
        failed = true;
        DelversHost.Error("CORE_SKILL_PROTECTION_FAILED: " + ex);
    }
}

[HarmonyPatch(typeof(ValidSelfCondition), nameof(ValidSelfCondition.CheckCondition))]
internal static class SkillProtectionPatch
{
    private static void Postfix(ExecutionContext context, ref ExecutionCheckResult __result)
    {
        if (__result != ExecutionCheckResult.Failed_UnvalidUser || context == null) return;
        try
        {
            if (SkillProtection.Allows(context.Publisher?.TryCast<ActiveSkill_Base>(), context.User)) __result = ExecutionCheckResult.Successed;
        }
        catch (Exception ex) { SkillProtection.Report(ex); }
    }
}
