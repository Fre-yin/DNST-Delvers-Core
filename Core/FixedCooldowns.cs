using HarmonyLib;
#if BEPINEX
using SkillCooldownCalculator = global::Refactor.Combat.SkillCooldownCalculator;
#else
using SkillCooldownCalculator = Il2CppRefactor.Combat.SkillCooldownCalculator;
#endif

namespace DungeonSettlersDelvers.Core;

// Tree skills with DelversTreeSkill.FixedCooldown. The game keeps the time that is left with the character, through a reset of its
// skills and in the save.
internal static class FixedCooldowns
{
    private static readonly FixedCooldownRules rules = new();
    private static bool failed;

    internal static void ResetLifecycle() => rules.Clear();

    internal static bool IsFixed(string key, out DelversTreeSkill skill)
    {
        skill = TreeSkillTables.TryGet(key, out var entry) && entry.Skill.FixedCooldown ? entry.Skill : null;
        return skill != null;
    }

    // False when the game has nothing left to add.
    internal static bool Start(SkillComponent skills, DelversTreeSkill skill, ref float value)
    {
        value = FixedCooldownRules.Start(skill.Cooldown, skills.HasCooldown(skill.Key));
        return value > 0f;
    }

    internal static bool RunDown(SkillComponent skills, string key, ref float value)
    {
        value = rules.Take((skills._owner?.Guid.ToString() ?? "") + "|" + key, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, value);
        return value > 0f;
    }

    internal static void Report(Exception ex)
    {
        if (failed) return;
        failed = true;
        DelversHost.Error("CORE_FIXED_COOLDOWN_FAILED: " + ex);
    }
}

[HarmonyPatch(typeof(SkillComponent), nameof(SkillComponent.AddCooldown))]
internal static class FixedCooldownStartPatch
{
    private static bool Prefix(SkillComponent __instance, string key, ref float value)
    {
        if (!FixedCooldowns.IsFixed(key, out var skill)) return true;
        try { return FixedCooldowns.Start(__instance, skill, ref value); }
        catch (Exception ex)
        {
            FixedCooldowns.Report(ex);
            return true;
        }
    }
}

[HarmonyPatch(typeof(SkillComponent), nameof(SkillComponent.SubtractCooldown))]
internal static class FixedCooldownRunPatch
{
    private static bool Prefix(SkillComponent __instance, string key, ref float value)
    {
        if (!FixedCooldowns.IsFixed(key, out _)) return true;
        try { return FixedCooldowns.RunDown(__instance, key, ref value); }
        catch (Exception ex)
        {
            FixedCooldowns.Report(ex);
            return true;
        }
    }
}

// The time the skill window shows.
[HarmonyPatch(typeof(SkillCooldownCalculator), nameof(SkillCooldownCalculator.GetAdjustedCooldown), typeof(SkillTableData), typeof(StatusReader))]
internal static class FixedCooldownShownPatch
{
    private static void Postfix(SkillTableData skillData, ref float __result)
    {
        if (FixedCooldowns.IsFixed(skillData?.Key, out var skill)) __result = skill.Cooldown;
    }
}
