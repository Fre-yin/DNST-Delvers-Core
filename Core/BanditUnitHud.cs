using HarmonyLib;
using UnityEngine;
#if BEPINEX
using UnitEntityHUD = global::Refactor.View.UnitEntityHUD;
#else
using UnitEntityHUD = Il2CppRefactor.View.UnitEntityHUD;
#endif

namespace DungeonSettlersDelvers.Core;

// The game hides the bar and name above a unit whose table traits hold AFFECTER_BossMonster (UnitEntityHUD.Init switches
// _upperPivot off). Core gives the forest bandits that marker for the boss HUD, so after Init their upper pivot comes back on.
// The boss HUD keeps working: it reads the running effect (CombatStateApplier.IsBossUnit). The boss branch also loads a larger
// ring and lowers _lowerPivot by 0.170625; both go back to the normal look, height -0.359375.
[HarmonyPatch(typeof(UnitEntityHUD), nameof(UnitEntityHUD.Init))]
internal static class BanditUnitHudInitPatch
{
    private static bool logged;

    private static void Prefix(UnitEntityHUD __instance, IEntity entity, out Sprite __state)
    {
        __state = null;
        try
        {
            if (__instance == null || entity == null || !CoreUnitRules.IsCoreUnit(entity.Key)) return;
            var ring = __instance._groundHalo != null ? __instance._groundHalo.sprite : null;
            if (ring != null && ring.name != BanditBossBarRules.HugeRing) __state = ring;
        }
        catch (Exception ex) { ApocalypseHooks.Report("bandit-hud", ex); }
    }

    private static void Postfix(UnitEntityHUD __instance, IEntity entity, Sprite __state)
    {
        try
        {
            if (__instance == null || entity == null || !CoreUnitRules.IsCoreUnit(entity.Key)) return;
            var pivot = __instance._upperPivot;
            if (pivot != null && !pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
            var halo = __instance._groundHalo;
            var ring = "-";
            if (halo != null && __state != null && halo.sprite != __state)
            {
                halo.sprite = __state;
                ring = __state.name;
            }
            var lower = __instance._lowerPivot;
            if (lower != null)
            {
                var at = lower.localPosition;
                lower.localPosition = new Vector3(at.x, BanditBossBarRules.NormalLowerY, at.z);
            }
            if (!logged)
            {
                logged = true;
                DelversHost.Info("CORE_BANDIT_HUD at=init unit=" + entity.Key + " upper=on ring=" + ring + (__state == null ? " kept=none" : ""));
            }
        }
        catch (Exception ex) { ApocalypseHooks.Report("bandit-hud", ex); }
    }
}
