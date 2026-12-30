using HarmonyLib;

namespace DungeonSettlersDelvers.Core;

internal static class LatePatches
{
    internal static void TryAll(string at)
    {
        FalconCritInstall.TryInstall(at);
        PackEffectDamageInstall.TryInstall(at);
        TargetSortGuard.TryInstall(at);
        BanditCampFootprintInstall.TryInstall(at);
        SummonLimit.TryInstall(at);
    }
}

[HarmonyPatch(typeof(MainFlow), nameof(MainFlow.InitCore))]
internal static class LatePatchesAfterBootPatch
{
    private static void Postfix() => LatePatches.TryAll("boot");
}

[HarmonyPatch(typeof(MainFlow), nameof(MainFlow.OnCampaignEnter))]
internal static class LatePatchesCampaignEnterPatch
{
    private static void Postfix() => LatePatches.TryAll("campaign");
}
