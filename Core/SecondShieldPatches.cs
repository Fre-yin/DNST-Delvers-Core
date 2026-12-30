using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using BasicAttackHelper = global::Refactor.Main.BasicAttackHelper;
using BodyPartsStringDictionary = global::Refactor.BodyPartsStringDictionary;
using BodyPartsType = global::Refactor.BodyPartsType;
using DragData = global::Refactor.Main.InputModule.DragData;
using InventoryDropController = global::Refactor.UI.InventoryDropController;
using UnitVisualView = global::Refactor.View.UnitVisualView;
using WearRoutine = global::Refactor.Combat.DurabilityCondition._OnSuccessCondition_d__2;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using BasicAttackHelper = Il2CppRefactor.Main.BasicAttackHelper;
using BodyPartsStringDictionary = Il2CppRefactor.BodyPartsStringDictionary;
using BodyPartsType = Il2CppRefactor.BodyPartsType;
using DragData = Il2CppRefactor.Main.InputModule.DragData;
using InventoryDropController = Il2CppRefactor.UI.InventoryDropController;
using UnitVisualView = Il2CppRefactor.View.UnitVisualView;
using WearRoutine = Il2CppRefactor.Combat.DurabilityCondition._OnSuccessCondition_d__2;
#endif

namespace DungeonSettlersDelvers.Core;

[HarmonyPatch(typeof(InventoryDropController), nameof(InventoryDropController.HandleDrop))]
internal static class SecondShieldDropPatch
{
    private static void Prefix(bool isInventorySlot, IEntity slotOwner, int slotIndex, DragData payload)
    {
        if (!SecondShield.IsOn) return;
        try { SecondShield.OnDrop(isInventorySlot, slotOwner, slotIndex, payload?.Key); }
        catch (Exception ex) { SecondShield.Report("drop", ex); }
    }
}

[HarmonyPatch(typeof(ItemEventHandler), "PrepareEquipItem")]
internal static class SecondShieldPreparePatch
{
    private static void Prefix(UnitEntity target, ItemTableData itemData)
    {
        if (!SecondShield.IsOn) return;
        try { SecondShield.OnPrepare(target, itemData); }
        catch (Exception ex) { SecondShield.Report("prepare", ex); }
    }
}

// Every event that puts an item on: afterwards the shields' rows name the shield hand again, also when the game refused or failed.
[HarmonyPatch]
internal static class SecondShieldEventPatch
{
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach (var type in new[] { typeof(EquipItemRequested), typeof(TransferAndEquipRequested), typeof(TransferEquipRequested),
            typeof(ExpeditionEquipFromInventoryRequested), typeof(ExpeditionEquipFromGroundRequested) })
            yield return AccessTools.Method(typeof(ItemEventHandler), nameof(ItemEventHandler.OnEvent), new[] { type });
    }

    private static Exception Finalizer(Exception __exception)
    {
        SecondShield.TurnBack();
        return __exception;
    }
}

[HarmonyPatch(typeof(ItemEventHandler), nameof(ItemEventHandler.OnEvent), new[] { typeof(RemoveFromEquipmentRequested) })]
internal static class SecondShieldWornOutPatch
{
    private static void Prefix(RemoveFromEquipmentRequested msg)
    {
        if (!SecondShield.IsOn) return;
        try { SecondShield.OnWornOut(msg?.From, msg?.Index ?? -1); }
        catch (Exception ex) { SecondShield.Report("worn-out", ex); }
    }

    private static Exception Finalizer(Exception __exception)
    {
        SecondShield.TurnBack();
        return __exception;
    }
}

[HarmonyPatch(typeof(BasicAttackHelper), nameof(BasicAttackHelper.Refresh))]
internal static class SecondShieldAttackPatch
{
    private static void Postfix(UnitEntity unit, SkillComponent skills)
    {
        if (!SecondShield.IsOn) return;
        try { SecondShield.OnAttackChosen(unit, skills); }
        catch (Exception ex) { SecondShield.Report("attack", ex); }
    }
}

[HarmonyPatch(typeof(WearRoutine), nameof(WearRoutine.MoveNext))]
internal static class SecondShieldWearPatch
{
    private static void Prefix(WearRoutine __instance, out (SkillTableData Row, EquipmentType Hand)? __state)
    {
        __state = null;
        if (!SecondShield.IsOn || __instance.__1__state != 0) return;
        try { __state = SecondShield.OnWear(__instance.context?.Publisher?.TryCast<ActiveSkill_Base>()?.Data, __instance.context?.User); }
        catch (Exception ex) { SecondShield.Report("wear", ex); }
    }

    private static Exception Finalizer((SkillTableData Row, EquipmentType Hand)? __state, Exception __exception)
    {
        if (__state is { } before) before.Row.ProperDurabilityEquip = before.Hand;
        return __exception;
    }
}

[HarmonyPatch(typeof(UnitVisualView), "GetEquipInfo")]
internal static class SecondShieldLookPatch
{
    private static void Postfix(Il2CppSystem.Collections.Generic.List<ItemEntity> equips, BodyPartsStringDictionary __result)
    {
        if (!SecondShield.IsOn || __result == null) return;
        try
        {
            if (SecondShield.SecondOf(equips) is { } key) __result[BodyPartsType.Equipment_Hand_Primary] = key;
        }
        catch (Exception ex) { SecondShield.Report("look", ex); }
    }
}
