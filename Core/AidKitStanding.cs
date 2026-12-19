using System.Reflection;
using HarmonyLib;

namespace DungeonSettlersDelvers.Core;

internal static class AidKitStanding
{
    internal const string SevereDamageKey = "AFFECTER_SevereDamage";
    internal const string ExtendedHotbarHarmonyId = "fre-yin.dnst.extended-hotbar";

    private static MethodInfo resolveUnit;
    private static MethodInfo slotIndex;
    private static string hotbar;

    internal static bool OnQuickSlot(PlayerControlEventHandler handler)
    {
        string step = "start", key = "-", unitText = "-", quickText = "-";
        try
        {
            var unitStep = ResolveUnit(handler, out var unit);
            if (unitStep != null) { step = unitStep; return false; }
            unitText = CoreGame.GuidOf(unit).ToString("D");
            var quickSlot = QuickSlotKey(unit);
            quickText = string.IsNullOrEmpty(quickSlot) ? "-" : quickSlot;
            var bag = CoreGame.Component<InventoryComponent>(unit.Cast<IEntity>());
            if (bag == null) { step = "nobag"; return false; }
            var holder = SlotHolder(handler, unit, bag);
            if (holder == null)
            {
                if (quickSlot != GroupAiBandageRules.AidKitItemKey) { step = "noslot"; key = quickText; return false; }
                holder = FirstOf(bag, quickSlot);
                if (holder == null) { step = "noslot:notinbag"; key = quickSlot; return false; }
                step = "slotbykey";
            }
            if (holder == null || holder.IsEmpty()) { step = "empty"; return false; }
            key = holder.Key;
            if (key != GroupAiBandageRules.AidKitItemKey) { step = "other"; return false; }
            var item = handler._entityContainer?.GetEntityOnMap<ItemEntity>(handler._currentMap, holder.Guid);
            var (takeOver, result) = Decide(unit, item);
            step = step == "slotbykey" ? "kit:bykey" : "kit";
            var guid = CoreGame.GuidOf(unit);
            var affecters = CoreGame.Affecters(unit);
            var bleeding = affecters != null && affecters.Has(Wounds.BleedingKey) ? affecters.GetStack(Wounds.BleedingKey) : 0;
            DelversHost.Info($"CORE_AIDKIT_Q unit={guid:D} stage={WoundRules.Describe(Wounds.Stage(guid))} bleeding={bleeding} result={result}");
            return takeOver;
        }
        finally
        {
            if (calls++ < 200)
            {
                try { DelversHost.Info("CORE_AIDKIT_Q_CALL unit=" + unitText + " step=" + step + " item=" + key + " quick=" + quickText + " hotbar=" + Hotbar()); }
                catch (Exception) { }
            }
        }
    }

    private static int calls;

    internal static string ResolveUnit(PlayerControlEventHandler handler, out UnitEntity unit)
    {
        unit = null;
        if (handler == null) return "nohandler";
        resolveUnit ??= AccessTools.Method(typeof(PlayerControlEventHandler), "TryResolveSingleSelectedUnit");
        slotIndex ??= AccessTools.Method(typeof(PlayerControlEventHandler), "TryGetItemQuickSlotIndex");
        if (resolveUnit == null || slotIndex == null) return "nomethod";
        var args = new object[] { null };
        if (!(bool)resolveUnit.Invoke(handler, args) || args[0] is not UnitEntity found) return "nounit";
        unit = found;
        return null;
    }

    internal static ItemHolder SlotHolder(PlayerControlEventHandler handler, UnitEntity unit, InventoryComponent bag)
    {
        var slot = new object[] { unit, 0 };
        return (bool)slotIndex.Invoke(handler, slot) && slot[1] is int index && index >= 0 && index < bag.GetCapacity()
            ? bag.GetItemInfo(index) : null;
    }

    private static string QuickSlotKey(UnitEntity unit)
    {
        try { return CoreGame.Flow?._campaignData?.PlayerUnitDataContainer?._unitQuickSlot?.GetItemQuickSlotKey(unit.Guid); }
        catch (Exception) { return null; }
    }

    private static string Hotbar()
    {
        if (hotbar != null) return hotbar;
        var method = AccessTools.Method(typeof(PlayerControlEventHandler), nameof(PlayerControlEventHandler.OnEvent), new[] { typeof(UseItemQuickSlotRequested) });
        var info = method == null ? null : Harmony.GetPatchInfo(method);
        hotbar = info != null && info.Prefixes.Any(p => p.owner == ExtendedHotbarHarmonyId) ? "1" : "0";
        return hotbar;
    }

    private static ItemHolder FirstOf(InventoryComponent bag, string key)
    {
        for (var i = 0; i < bag.GetCapacity(); i++)
        {
            var holder = bag.GetItemInfo(i);
            if (holder != null && !holder.IsEmpty() && holder.Key == key) return holder;
        }
        return null;
    }
    private static (bool, string) Decide(UnitEntity unit, ItemEntity item)
    {
        var refusal = BandageRules.AidKitRefusal(ReadFacts(unit, item));
        if (refusal != null) return (false, refusal);
        var failed = GroupAiBandageUse.OrderOnSelf(unit, item, GroupAiBandageRules.AidKitSkillKey);
        return failed == null ? (true, "ordered") : (false, failed);
    }

    private static BandageRules.AidKitFacts ReadFacts(UnitEntity unit, ItemEntity item)
    {
        var affecters = CoreGame.Affecters(unit);
        var bleeding = affecters != null && affecters.Has(Wounds.BleedingKey) ? affecters.GetStack(Wounds.BleedingKey) : 0;
        return new BandageRules.AidKitFacts(
            hasItem: item != null,
            woundsRule: ApocalypseRules.Wounds,
            woundOpen: Wounds.IsOpen(CoreGame.GuidOf(unit)),
            livingPartyMember: !unit.IsDead && CoreGame.TryMapOfPartyMember(unit, out _),
            hasAffecters: affecters != null,
            down: affecters != null && (affecters.Has(SevereDamageKey) || affecters.Has(ReviveSnapshots.DeadlyKey)),
            bleedingStacks: bleeding);
    }
}

[HarmonyPatch(typeof(PlayerControlEventHandler), nameof(PlayerControlEventHandler.OnEvent), typeof(UseItemQuickSlotRequested))]
internal static class AidKitQuickSlotPatch
{
    [HarmonyAfter(AidKitStanding.ExtendedHotbarHarmonyId)]
    private static bool Prefix(PlayerControlEventHandler __instance)
    {
        try { return !BandageOnOther.OnQuickSlot(__instance) && !AidKitStanding.OnQuickSlot(__instance); }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("aidkit-q", ex);
            return true;
        }
    }
}
