using HarmonyLib;
#if BEPINEX
using VinesDelegatedRoutine = global::Refactor.Combat.SkillRelated.SKILL_ClingingVines._DelegatedRoutine_d__2;
#else
using VinesDelegatedRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_ClingingVines._DelegatedRoutine_d__2;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class BanditVines
{
    private static int lines;

    internal static void Narrow(VinesDelegatedRoutine routine)
    {
        if (routine == null || routine.__1__state != 1) return;
        var user = routine.context?.User?.TryCast<UnitEntity>();
        if (user == null || !CoreUnitRules.IsCoreUnit(user.Key)) return;
        var targets = routine._targets_5__2;
        if (targets == null) return;
        var skipped = 0;
        for (var i = targets.Count - 1; i >= 0; i--)
        {
            var target = targets[i];
            if (target != null && GroupAiRules.CoreVinesHits((int)target.Faction)) continue;
            targets.RemoveAt(i);
            skipped++;
        }
        if (skipped > 0 && lines++ < GroupAiBandits.LogCap)
            DelversHost.Info(GroupAiRules.VinesFilterLine(user.Guid.ToString(), skipped, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }

    internal static void Reset()
    {
        lines = 0;
    }
}

[HarmonyPatch(typeof(VinesDelegatedRoutine), "MoveNext")]
internal static class BanditVinesPatch
{
    private static bool Prefix(VinesDelegatedRoutine __instance)
    {
        if (!CoreUnits.Active) return true;
        try
        {
            BanditVines.Narrow(__instance);
        }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("bandit-vines", ex);
        }
        return true;
    }
}
