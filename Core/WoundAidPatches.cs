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
    // A kit that would do nothing any more goes back to the unit that puts it on, and the routine ends without an effect.
    private static bool Prefix(AidKitRoutine __instance, ref bool __result)
    {
        try
        {
            if (__instance == null || __instance.__1__state != 0) return true;
            if (Bandages.ReturnsUnusedKit(__instance.context))
            {
                __instance.__1__state = -1;
                __result = false;
                return false;
            }
            var target = __instance.context?.TargetEntity?.TryCast<UnitEntity>();
            Wounds.ClearAll(target, "firstaid");
            if (target != null) GroupAiBandageUse.OnUsed(CoreGame.GuidOf(target).ToString("D"));
        }
        catch (Exception ex) { ApocalypseHooks.Report("wound-aidkit", ex); }
        return true;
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
