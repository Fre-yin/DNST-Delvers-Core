using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
#if BEPINEX
using ActionOrder = global::Refactor.Control.ActionOrder;
using Interaction = global::Refactor.Control.Interaction;
using InteractionType = global::Refactor.Control.InteractionType;
using RunCheck = global::Refactor.Control.RunCheck;
#else
using ActionOrder = Il2CppRefactor.Control.ActionOrder;
using Interaction = Il2CppRefactor.Control.Interaction;
using InteractionType = Il2CppRefactor.Control.InteractionType;
using RunCheck = Il2CppRefactor.Control.RunCheck;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class CorpseBurialWarning
{
    private static bool replaying;
    private static bool questionOpen;
    private static double questionAt;
    private static string questionWay;

    private static string CampaignOf() => CoreGame.Flow?._campaignData?.ClanDataContainer?.CampaignGuid.ToString();

    private static bool OnMap(IEntity target)
        => target != null && CoreGame.InMap?.GetEntity(target.Guid) != null;

    internal static bool Replaying => replaying;

    internal static void ResetCampaign()
    {
        if (questionOpen) DelversHost.Info(CorpseRules.BurialLine("dropped", "-", 0, questionWay ?? "-") + " reason=campaign");
        questionOpen = false;
        questionAt = 0;
    }

    private static UnitEntity Carried(UnitEntity user)
    {
        var carry = CoreGame.Component<CarryComponent>(user.Cast<IEntity>());
        return carry != null && Guid.TryParse(carry.GetCarriedGuid().ToString(), out var guid) && guid != Guid.Empty ? CoreGame.FindUnit(guid) : null;
    }

    internal static bool Allow(ActionOrder order, Interaction data, UnitEntity user, RunCheck check)
    {
        if (replaying || order == null || user == null) return true;
        if (!CoreSettings.BurialWarning || data.InteractionType != InteractionType.ClearDeadUnit) return true;
        var target = data.TargetEntity;
        return Ask(user, () => OnMap(target), () => order.Execute(data, user, check), "execute");
    }

    internal static bool AllowTask(EntityEventHandler handler, DirectTaskRequested msg)
    {
        if (replaying || handler == null || msg == null) return true;
        if (!CoreSettings.BurialWarning || (int)msg.TaskType != CorpseRules.ClearDeadBodyTask) return true;
        var user = CoreGame.FindUnit(Guid.Parse(msg.UserGuid.ToString()));
        if (user == null) return true;
        var map = msg.Map;
        var targetGuid = msg.TargetGuid;
        return Ask(user, () => OnMap(map, targetGuid), () => handler.OnEvent(msg), "task");
    }

    private static bool OnMap(MapType map, Il2CppSystem.Guid guid)
    {
        return CoreGame.InMapOf(map)?.GetEntity(guid) != null;
    }

    private static bool Ask(UnitEntity user, Func<bool> targetThere, Action runAgain, string way)
    {
        var carried = Carried(user);
        var party = carried != null && carried.IsDead && carried.Faction == FactionType.Player;
        var equipped = party ? CorpseKeep.EquippedKeys(carried.Cast<IEntity>()).Count : 0;
        if (!CorpseRules.BurialWarns(true, CorpseRules.ClearDeadUnitType, party, equipped)) return true;
        var dispatcher = UnityEngine.Object.FindObjectOfType<MainFlow>()?._viewDispatcher;
        var corpse = carried.Guid.ToString();
        if (dispatcher == null)
        {
            DelversHost.Info(CorpseRules.BurialLine("no-ui", corpse, equipped, way));
            return true;
        }
        if (CorpseRules.BurialBusy(questionOpen, questionAt, UnityEngine.Time.unscaledTime))
        {
            DelversHost.Info(CorpseRules.BurialLine("busy", corpse, equipped, way));
            return false;
        }
        UniqueCandidateLocalization.EnsureCurrent();
        var corpseGuid = carried.Guid;
        var campaign = CampaignOf();
        var confirm = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(() =>
        {
            questionOpen = false;
            try { Confirmed(); }
            catch (Exception ex) { DelversHost.Warning(CorpseRules.BurialLine("error", corpse, equipped, way) + " answer=yes: " + ex.Message); }
        }));
        void Confirmed()
        {
            var now = user.IsDead ? null : Carried(user);
            var still = CorpseRules.BurialStillValid(campaign != null && CampaignOf() == campaign, targetThere(),
                now != null && now.Guid == corpseGuid, now != null && now.IsDead, now != null ? CorpseKeep.EquippedKeys(now.Cast<IEntity>()).Count : 0);
            if (!still)
            {
                DelversHost.Info(CorpseRules.BurialLine("stale", corpse, equipped, way));
                return;
            }
            DelversHost.Info(CorpseRules.BurialLine("confirmed", corpse, equipped, way));
            replaying = true;
            try { runAgain(); }
            catch (Exception ex) { DelversHost.Warning("CORE_CORPSE_BURIAL_WARNING_FAILED replay way=" + way + ": " + ex.Message); }
            finally { replaying = false; }
        }
        var cancel = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(() =>
        {
            questionOpen = false;
            try { DelversHost.Info(CorpseRules.BurialLine("cancelled", corpse, equipped, way)); }
            catch (Exception ex) { DelversHost.Warning("CORE_CORPSE_BURIAL_WARNING_FAILED answer=no way=" + way + ": " + ex.Message); }
        }));
        dispatcher.DispatchViewUpdateImmediate(new ViewCallbackData(UpdateType.CommonNotice_ShowYesNo,
            ReviveText.BurialNoticeKey, confirm, cancel).Cast<IViewUpdateData>());
        questionOpen = true;
        questionAt = UnityEngine.Time.unscaledTime;
        questionWay = way;
        DelversHost.Info(CorpseRules.BurialLine("shown", corpse, equipped, way));
        return false;
    }
}

[HarmonyPatch(typeof(ActionOrder), nameof(ActionOrder.Execute))]
internal static class CorpseBurialWarningPatch
{
    private static bool Prefix(ActionOrder __instance, Interaction data, UnitEntity unit, RunCheck check, ref bool __result)
    {
        try
        {
            if (CorpseBurialWarning.Allow(__instance, data, unit, check)) return true;
            __result = true;
            return false;
        }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("burial-warning", ex);
            var clear = false;
            try { clear = !CorpseBurialWarning.Replaying && CoreSettings.BurialWarning && data.InteractionType == InteractionType.ClearDeadUnit; } catch { }
            if (!clear) return true;
            DelversHost.Warning(CorpseRules.BurialLine("error", "-", 0, "execute") + ": " + ex.Message);
            __result = true;
            return false;
        }
    }
}

// The action menu's way: the ClearDeadBody task as an event. The entry's input is DirectTask, which does not pass
// ActionOrder.Execute.
[HarmonyPatch(typeof(EntityEventHandler), nameof(EntityEventHandler.OnEvent), new[] { typeof(DirectTaskRequested) })]
internal static class CorpseBurialWarningTaskPatch
{
    private static bool Prefix(EntityEventHandler __instance, DirectTaskRequested msg)
    {
        try { return CorpseBurialWarning.AllowTask(__instance, msg); }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("burial-warning-task", ex);
            var clear = false;
            try { clear = !CorpseBurialWarning.Replaying && CoreSettings.BurialWarning && msg != null && (int)msg.TaskType == CorpseRules.ClearDeadBodyTask; } catch { }
            if (!clear) return true;
            DelversHost.Warning(CorpseRules.BurialLine("error", "-", 0, "task") + ": " + ex.Message);
            return false;
        }
    }
}
