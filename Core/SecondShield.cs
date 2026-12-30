#if BEPINEX
using AffecterApplyData = global::Refactor.AffecterApplyData;
#else
using AffecterApplyData = Il2CppRefactor.AffecterApplyData;
#endif
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // Lets every character that has the skill carry a second shield in the weapon hand: the player drops it on the weapon slot, any
    // other way to put on a shield stays the game's. While a shield is in the weapon hand the character strikes with the basic
    // attack given here. Shields do not slow the attacks of who has the skill, and skills that wear the shield wear them
    // in turn. Without the skill the shield goes back to the inventory. One mod at a time. Since API 1.22.0.
    public static IDisposable RegisterSecondShield(string packId, string skill, DelversTreeSkill attack, DelversSkillEffect effect)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            if (string.IsNullOrEmpty(skill)) throw new ArgumentException("The skill that allows it is missing.", nameof(skill));
            if (attack?.BasicAttack != true || effect == null) throw new ArgumentException("A basic attack with an effect is needed.", nameof(attack));
            if (SecondShield.IsOn) throw new InvalidOperationException("The second shield is already registered.");
            var leases = new List<IDisposable> { RegisterEffect(packId, SecondShield.SpeedEffect) };
            try { leases.Add(RegisterTreeSkill(packId, attack, effect)); }
            catch
            {
                leases[0].Dispose();
                throw;
            }
            SecondShield.Begin(skill, attack.Key);
            return new SecondShield.Lease(leases);
        }
    }
}

// The second shield in the game.
internal static class SecondShield
{
    internal static readonly DelversEffect SpeedEffect = new()
    {
        Key = SecondShieldRules.SpeedKey,
        Positive = true,
        HasDuration = false,
        MaxStack = SecondShieldRules.SpeedMost,
        Hidden = true,
        StatsPerStack = new Dictionary<string, float> { [SecondShieldRules.SpeedStat] = 1f },
        Names = new Dictionary<string, string> { ["en"] = "Light shields" },
        Descriptions = new Dictionary<string, string> { ["en"] = "No shield slows the attacks." }
    };

    private static string skill;
    private static string attack;
    private static readonly SecondShieldWish wish = new();
    // The shields whose table row names the weapon hand for the length of one event.
    private static readonly List<ItemTableData> turned = new();
    private static readonly Dictionary<string, int> lastWorn = new(StringComparer.Ordinal);
    private static readonly HashSet<string> told = new(StringComparer.Ordinal);

    internal static bool IsOn => skill != null;

    internal static void Begin(string allowedBy, string attackKey) => (skill, attack) = (allowedBy, attackKey);

    internal static void ResetLifecycle()
    {
        TurnBack();
        wish.Clear();
        lastWorn.Clear();
        told.Clear();
    }

    internal sealed class Lease : IDisposable
    {
        private List<IDisposable> leases;
        internal Lease(List<IDisposable> leases) => this.leases = leases;

        public void Dispose()
        {
            if (leases == null) return;
            foreach (var lease in leases) lease.Dispose();
            leases = null;
            skill = attack = null;
        }
    }

    internal static void Report(string stage, Exception ex)
    {
        if (told.Add(stage)) DelversHost.Error($"CORE_SECOND_SHIELD_FAILED stage={stage}: {ex}");
    }

    private static ItemTableData ItemOf(string key) => string.IsNullOrEmpty(key) || key == TreeSkillRules.None ? null : DataSheetManager.Instance?.GetItemData(key);

    private static bool IsShield(ItemTableData item) => item != null && item.ItemSubType == ItemSubType.Equipment_Shield;

    // The shield in a hand; null when the hand holds something else or nothing.
    private static ItemTableData ShieldIn(IEntity unit, int hand)
    {
        var item = ItemKeyIn(unit, hand) is { } key ? ItemOf(key) : null;
        return IsShield(item) ? item : null;
    }

    // The key of what a hand holds; null when it is empty.
    private static string ItemKeyIn(IEntity unit, int hand)
    {
        var slots = unit == null ? null : CoreGame.Component<EquipmentComponent>(unit)?.GetAllItems();
        var holder = slots != null && hand < slots.Length ? slots[hand] : null;
        return holder == null || holder.IsEmpty() ? null : holder.Key;
    }

    private static bool Allowed(IEntity unit) => skill != null && unit != null && CoreGame.Component<SkillComponent>(unit)?.HasSkill(skill) == true;

    // The game knows a drop on the equipment only by the item, so the place is noted here.
    internal static void OnDrop(bool inventory, IEntity owner, int slot, string item)
    {
        wish.Clear();
        if (inventory || slot != SecondShieldRules.WeaponHand || !IsShield(ItemOf(item)) || !Allowed(owner)) return;
        wish.Note(owner.Guid.ToString(), item, Time.unscaledTime);
    }

    // The game takes the hand from the item's table row in every step of putting on, so for that one event the row names the weapon
    // hand: what was there goes, a two-handed weapon too, and the shield hand stays as it is.
    internal static void OnPrepare(UnitEntity unit, ItemTableData item)
    {
        if (unit == null || item == null || !wish.Take(unit.Guid.ToString(), item.Key, Time.unscaledTime) || !Allowed(unit.Cast<IEntity>())) return;
        Turn(item);
        DelversHost.Info($"CORE_SECOND_SHIELD_ON unit={unit.Guid.ToString()} item={item.Key}");
    }

    // When a worn out item goes, the game puts on the next one of its kind from the inventory; in the weapon hand it stays there.
    internal static void OnWornOut(IEntity unit, int slot)
    {
        if (slot != SecondShieldRules.WeaponHand || ShieldIn(unit, slot) == null || !Allowed(unit)) return;
        var items = CoreGame.Component<InventoryComponent>(unit)?.GetAllItems();
        for (var i = 0; items != null && i < items.Length; i++)
            if (items[i] != null && !items[i].IsEmpty() && ItemOf(items[i].Key) is { } item && IsShield(item)) Turn(item);
    }

    private static void Turn(ItemTableData item)
    {
        if (item.EquipmentType != EquipmentType.Secondary) return;
        item.EquipmentType = EquipmentType.Primary;
        turned.Add(item);
    }

    internal static void TurnBack()
    {
        foreach (var item in turned) item.EquipmentType = EquipmentType.Secondary;
        turned.Clear();
    }

    // After the game chose the basic attack for what is worn and learned.
    internal static void OnAttackChosen(UnitEntity unit, SkillComponent skills)
    {
        if (attack == null || unit == null || skills == null) return;
        var wanted = skills.HasSkill(skill) && ShieldIn(unit.Cast<IEntity>(), SecondShieldRules.WeaponHand) != null;
        if (wanted && (!skills.HasSkill(attack) || skills.GetBasicAttackSkill() != attack)) skills.AddSkill(attack);
        else if (!wanted && skills.HasSkill(attack)) skills.RemoveSkill(attack);
    }

    // Each use wears one shield: the game reads the hand from the skill's row at that moment. Returns the row to put back.
    internal static (SkillTableData Row, EquipmentType Hand)? OnWear(SkillTableData row, IEntity unit)
    {
        if (skill == null || row == null || !CoreSavePackKeys.IsPackSkill(row.Key) || row.DurabilityCost <= 0 || !TreeSkillTables.TryGet(row.Key, out var entry)
            || entry.Skill.DurabilitySlot != TreeSkillRules.ShieldHand || !Allowed(unit)) return null;
        var id = unit.Guid.ToString();
        var hand = SecondShieldRules.Wears(ShieldIn(unit, SecondShieldRules.WeaponHand) != null, ShieldIn(unit, SecondShieldRules.ShieldHand) != null,
            lastWorn.TryGetValue(id, out var last) ? last : null);
        if (hand is not { } wears) return null;
        lastWorn[id] = wears;
        var before = row.ProperDurabilityEquip;
        row.ProperDurabilityEquip = wears == SecondShieldRules.WeaponHand ? EquipmentType.Primary : EquipmentType.Secondary;
        return (row, before);
    }

    // The game draws every shield in the shield hand; the second one takes the weapon's place.
    internal static string SecondOf(Il2CppSystem.Collections.Generic.List<ItemEntity> worn)
    {
        if (skill == null || worn == null) return null;
        string first = null;
        for (var i = 0; i < worn.Count; i++)
        {
            if (worn[i] == null || !IsShield(ItemOf(worn[i].Key))) continue;
            if (first != null) return first;
            first = worn[i].Key;
        }
        return null;
    }

    // The shield the figure carries in the shield hand (SecondShieldRules.Drawn); null when something else is drawn there.
    internal static string DrawnInShieldHand(IEntity unit)
        => SecondShieldRules.Drawn(ShieldIn(unit, SecondShieldRules.WeaponHand)?.Key, ShieldIn(unit, SecondShieldRules.ShieldHand)?.Key,
            ItemKeyIn(unit, SecondShieldRules.ShieldHand) == null);

    // Core's clock: the attack speed, and a shield in the weapon hand of someone who may not carry it there any more.
    internal static void Tick()
    {
        if (skill == null) return;
        foreach (var map in new[] { MapType.Base, MapType.Dungeon })
            foreach (var unit in CoreGame.PlayerUnits(map, false))
            {
                var entity = unit.Cast<IEntity>();
                var second = ShieldIn(entity, SecondShieldRules.WeaponHand);
                var allowed = Allowed(entity);
                if (second != null && !allowed) PutAway(map, unit, second);
                Speed(map, unit, allowed ? SecondShieldRules.SpeedBack(Slows(second) + Slows(ShieldIn(entity, SecondShieldRules.ShieldHand))) : 0);
            }
    }

    private static int Slows(ItemTableData item) => item?.Equipment_AdditionalStatuses is { } values ? SecondShieldRules.Slows(values) : 0;

    private static void Speed(MapType map, UnitEntity unit, int wanted)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null) return;
        var delta = wanted - (affecters.Has(SecondShieldRules.SpeedKey) ? affecters.GetStack(SecondShieldRules.SpeedKey) : 0);
        if (delta != 0) CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), SecondShieldRules.SpeedKey, delta, 0f, false, null).Cast<IApplyData>());
    }

    // Into the inventory, and what does not fit onto the ground, as the game does it.
    private static void PutAway(MapType map, UnitEntity unit, ItemTableData item)
    {
        var items = CoreGame.Flow?._eventProcessor?.ItemControlProcessor;
        if (items == null) return;
        items.UnequipItem(map, unit, SecondShieldRules.WeaponHand, new Il2CppSystem.Nullable<int>(), true);
        var id = unit.Guid.ToString();
        if (ShieldIn(unit.Cast<IEntity>(), SecondShieldRules.WeaponHand) == null) DelversHost.Info($"CORE_SECOND_SHIELD_OFF unit={id} item={item.Key}");
        else if (told.Add("kept " + id)) DelversHost.Warning($"CORE_SECOND_SHIELD_KEPT unit={id} item={item.Key}: the game did not take it out of the weapon hand");
    }
}
