using HarmonyLib;
#if BEPINEX
using AidKitRoutine = global::Refactor.Combat.SkillRelated.SKILL_AidKit._SkillRoutine_d__0;
using BlackSerumRoutine = global::Refactor.Combat.SkillRelated.SKILL_BlackSerum._SkillRoutine_d__1;
#else
using AidKitRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_AidKit._SkillRoutine_d__0;
using BlackSerumRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_BlackSerum._SkillRoutine_d__1;
#endif

namespace DungeonSettlersDelvers.Core;

[HarmonyPatch(typeof(AidKitRoutine), "MoveNext")]
internal static class WoundAidKitPatch
{
    private static void Prefix(AidKitRoutine __instance)
    {
        try
        {
            if (__instance == null || __instance.__1__state != 0) return;
            var target = __instance.context?.TargetEntity?.TryCast<UnitEntity>();
            Wounds.ClearAll(target, "firstaid");
            if (target != null) GroupAiBandageUse.OnUsed(CoreGame.GuidOf(target).ToString("D"));
        }
        catch (Exception ex) { ApocalypseHooks.Report("wound-aidkit", ex); }
    }
}

[HarmonyPatch(typeof(BlackSerumRoutine), "MoveNext")]
internal static class WoundSerumPatch
{
    private static void Prefix(BlackSerumRoutine __instance)
    {
        try
        {
            if (__instance != null && __instance.__1__state == 0)
                Wounds.ClearAll(__instance.context?.TargetEntity?.TryCast<UnitEntity>(), "serum");
        }
        catch (Exception ex) { ApocalypseHooks.Report("wound-serum", ex); }
    }
}
