using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using UseSkillMode = global::Refactor.Control.UseSkillMode;
using UseSkillModeContext = global::Refactor.Main.Processor.UseSkillModeContext;
using ItemUseSpendRoutine = global::Refactor.Combat.ItemUseCondition._OnSuccessCondition_d__2;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using UseSkillMode = Il2CppRefactor.Control.UseSkillMode;
using UseSkillModeContext = Il2CppRefactor.Main.Processor.UseSkillModeContext;
using ItemUseSpendRoutine = Il2CppRefactor.Combat.ItemUseCondition._OnSuccessCondition_d__2;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class BandageOnOther
{
    private static bool shiftTest;

    internal static void SetShiftTest(bool held) => shiftTest = held;

    internal static void ResetLifecycle()
    {
        shiftTest = false;
        BandageOtherWatch.ResetLifecycle();
    }

    internal static bool OnQuickSlot(PlayerControlEventHandler handler)
    {
        if (!shiftTest && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift)) return false;
        if (AidKitStanding.ResolveUnit(handler, out var unit) != null) return false;
        var bag = CoreGame.Component<InventoryComponent>(unit.Cast<IEntity>());
        var holder = bag == null ? null : AidKitStanding.SlotHolder(handler, unit, bag);
        var skillKey = holder == null || holder.IsEmpty() ? null : Bandages.OtherSkillOf(holder.Key);
        if (skillKey == null) return false;
        var guid = CoreGame.GuidOf(unit);
        var item = handler._entityContainer?.GetEntityOnMap<ItemEntity>(handler._currentMap, holder.Guid);
        var skill = CombatDataManager.Instance?.GetActiveSkillData(skillKey);
        var processor = handler._modeProcessor;
        if (item == null || skill == null || processor == null)
        {
            DelversHost.Info($"CORE_BANDAGE_OTHER unit={guid:D} item={holder.Key} result=failed:{(item == null ? "item" : skill == null ? "skill" : "mode")}");
            return false;
        }
        var context = new UseSkillModeContext();
        context.AddUseItem(unit, skill, item);
        processor.SwitchMode(ControlMode.UseSkill);
        processor.SetContext(context.Cast<IControlModeContext>());
        DelversHost.Info($"CORE_BANDAGE_OTHER unit={guid:D} item={holder.Key} result=aim");
        return true;
    }

    internal static UnitEntity TargetAt(UnitEntity helper, Vector2Int cell, string item)
        => NearestAt(cell, unit => Takes(helper, unit, item));

    internal static string RefusedAt(UnitEntity helper, Vector2Int cell, string item)
    {
        var unit = NearestAt(cell, candidate => IsComrade(helper, candidate));
        return unit == null ? "refused=-" : $"refused={CoreGame.GuidOf(unit):D} {Bandages.RefusalText(unit, item)}";
    }

    private static UnitEntity NearestAt(Vector2Int cell, Func<UnitEntity, bool> fits)
    {
        UnitEntity best = null;
        var bestDistance = int.MaxValue;
        foreach (var unit in CoreGame.PlayerUnits(false))
        {
            if (!fits(unit)) continue;
            var at = CoreGame.Position(unit);
            var distance = Math.Max(Math.Abs(at.x - cell.x), Math.Abs(at.y - cell.y));
            if (distance > 1 || distance >= bestDistance) continue;
            best = unit;
            bestDistance = distance;
        }
        return best;
    }

    internal static bool Takes(UnitEntity helper, UnitEntity unit, string item)
        => IsComrade(helper, unit)
            && BandageRules.TakesOnOther(BandageRules.KindOnOther(item), Wounds.IsOpen(CoreGame.GuidOf(unit)), BleedingStacks(unit), Bandages.IsFallen(unit),
                Bandages.HealRefusal(unit, item) == null);

    private static bool IsComrade(UnitEntity helper, UnitEntity unit)
        => unit != null && !unit.IsDead && (helper == null || unit.Guid != helper.Guid) && Wounds.IsPlayer(unit);

    // The game's own refusal, as when the item may not be used: the item stays in the bag. The game ends the target mode after every click.
    internal static void ShowRefusal(UseSkillMode mode)
        => mode?._viewDispatcher?.AddViewUpdateCall(new ViewStringData(UpdateType.ShowExecutionResultNotice,
            nameof(ExecutionCheckResult.Failed_UnvalidTarget)).Cast<IViewUpdateData>());

    private static int BleedingStacks(UnitEntity unit)
    {
        var affecters = CoreGame.Affecters(unit);
        return affecters != null && affecters.Has(Wounds.BleedingKey) ? affecters.GetStack(Wounds.BleedingKey) : 0;
    }

    internal static string Aim(UnitEntity unit, ItemEntity item, string skillKey)
    {
        var skill = CombatDataManager.Instance?.GetActiveSkillData(skillKey);
        var processor = CoreGame.Flow?._eventProcessor?.ControlModeProcessor;
        if (unit == null || item == null) return "item";
        if (skill == null) return "skill";
        if (processor == null) return "mode";
        var context = new UseSkillModeContext();
        context.AddUseItem(unit, skill, item);
        processor.SwitchMode(ControlMode.UseSkill);
        processor.SetContext(context.Cast<IControlModeContext>());
        return null;
    }
}

// UseSkillMode.GetPossibleTarget for the bandages on another unit: the wounded party unit at the clicked cell (BandageOnOther.TargetAt).
// The game itself finds entity targets only through its click interactions, which a standing comrade does not offer.
[HarmonyPatch(typeof(UseSkillMode), "GetPossibleTarget")]
internal static class BandageOtherTargetPatch
{
    private static int failures;

    private static bool Prefix(UseSkillMode __instance, UnitEntity user, ActiveSkill_Base skill, Vector2Int position, ref ICombatTargetSelector __result)
    {
        if (skill == null || !Bandages.IsOtherSkill(skill.Key)) return true;
        try
        {
            var item = Bandages.ItemOfOtherSkill(skill.Key);
            var target = BandageOnOther.TargetAt(user, position, item);
            DelversHost.Info($"CORE_BANDAGE_OTHER_TARGET helper={CoreGame.GuidOf(user):D} target={(target == null ? "-" : CoreGame.GuidOf(target).ToString("D"))} cell={position.x},{position.y}{(target == null ? " " + BandageOnOther.RefusedAt(user, position, item) : "")}");
            if (target == null)
            {
                __result = null;
                BandageOnOther.ShowRefusal(__instance);
                return false;
            }
            BandageOtherWatch.OnAim(user, skill.Key, item);
            var targets = new Il2CppSystem.Collections.Generic.List<IEntity>();
            targets.Add(target.Cast<IEntity>());
            __result = EntityTargetSelector.SelectFromSpecificTargets(targets.Cast<Il2CppSystem.Collections.Generic.IEnumerable<IEntity>>()).Cast<ICombatTargetSelector>();
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BANDAGE_OTHER_TARGET_FAILED: " + ex.Message);
            __result = null;
        }
        return false;
    }
}

// With more than one thing under the pointer the game opens a list of targets before GetPossibleTarget and leaves the click at that.
// For the bandages on another unit Core picks the target itself, so the list stays closed.
[HarmonyPatch(typeof(UseSkillMode), "TryShowEntityTargetSelection")]
internal static class BandageOtherSelectionPatch
{
    private static bool Prefix(ActiveSkill_Base skill, ref bool __result)
    {
        if (skill == null || !Bandages.IsOtherSkill(skill.Key)) return true;
        __result = false;
        return false;
    }
}

// A target named by the game's interface instead of a click on the map reaches UseSkill without GetPossibleTarget: the same check
// here, so a bandage is never used up on a unit it does nothing for. After a click on the map the target is empty and already checked.
[HarmonyPatch(typeof(UseSkillMode), nameof(UseSkillMode.UseSkill))]
internal static class BandageOtherNamedTargetPatch
{
    private static int failures;

    private static bool Prefix(UseSkillMode __instance, IEntity user, IEntity target, ActiveSkill_Base skill)
    {
        if (target == null || skill == null || !Bandages.IsOtherSkill(skill.Key)) return true;
        try
        {
            var helper = user?.TryCast<UnitEntity>();
            var unit = target.TryCast<UnitEntity>();
            var item = Bandages.ItemOfOtherSkill(skill.Key);
            var takes = BandageOnOther.Takes(helper, unit, item);
            DelversHost.Info($"CORE_BANDAGE_OTHER_TARGET helper={CoreGame.GuidOf(helper):D} target={(unit == null ? "-" : CoreGame.GuidOf(unit).ToString("D"))} named=1 result={(takes ? "ok" : "refused " + Bandages.RefusalText(unit, item))}");
            if (takes) BandageOtherWatch.OnAim(helper, skill.Key, item);
            else BandageOnOther.ShowRefusal(__instance);
            return takes;
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BANDAGE_OTHER_TARGET_FAILED: " + ex.Message);
            return false;
        }
    }
}

// The aid kit put on a comrade is never lost (the kit stops every bleeding). An entry opens only where the game uses up
// this very kit: the item condition's first step for SKILL_DelversCoreAidKitOther (ItemUseCondition.OnSuccessCondition, state 0,
// which takes the kit from the helper's hand; then the skill's routine runs). Core's dressing of that use (Bandages.TakeOver) closes
// it; an entry still open after BandageRules.RefundAfterSeconds gives the kit back (BandageRules.KitLedger): into the helper's bag
// through the game's own TryAddToInventory with the item's table durability, as the game's additem command does; with the bag full
// or the helper gone, onto the ground before the helper, or where it was used, through the game's DropToMapWithResult. A kit that
// leaves the bag any other way (dropped, given, traded, sold) opens nothing. Wounds.Tick looks once a second; a load or a new
// campaign clears the ledger (Wounds.ResetCampaign). CORE_BANDAGE_REFUNDED names the helper, the target, where the kit went and the
// kits in the bag before and after. A use that broke off before the kit was used up leaves it in the helper's hand; once the helper
// no longer uses an item it goes back into the bag (BandageRules.HandBack, CORE_BANDAGE_BACK), never as well as through the ledger.
// The hand back holds for every bandage, the game's ointment, its raw herbs and its aid kit too, on another unit and on oneself. One of these used up
// without doing anything (Bandages.ReturnsUnused) comes back as the kit of an open entry does, once the game took it from the hand.
internal static class BandageOtherWatch
{
    private readonly struct Spot
    {
        internal Spot(Guid target, string item, MapType map, Vector2Int cell)
        {
            Target = target;
            Item = item;
            Map = map;
            Cell = cell;
        }

        internal Guid Target { get; }
        internal string Item { get; }
        internal MapType Map { get; }
        internal Vector2Int Cell { get; }
    }

    private static readonly BandageRules.KitLedger<Spot> ledger = new();
    // The item each helper is about to use and has not used up yet, with its skill (BandageRules.HandBack). Bled: whether the one it is
    // put on had a wound or bleeding then; the game's ointment taken without either is the player's own choice and stays used.
    private static readonly Dictionary<Guid, (float Since, string Item, string Skill, bool Bled)> aimed = new();
    // The item each helper used up last, until the game settled its effect. Only such a one can come back unused, and once.
    private static readonly Dictionary<Guid, (string Item, bool Bled)> spent = new();
    private static readonly List<(Guid Helper, Spot Where, float Since, bool InHand)> unused = new();

    internal static void ResetLifecycle()
    {
        ledger.Clear();
        aimed.Clear();
        spent.Clear();
        unused.Clear();
    }

    // An item is about to be used (the target mode, the bag, the quick slot or the group AI): the game takes it into the helper's hand.
    internal static void OnAim(UnitEntity helper, string skillKey, string item)
    {
        if (helper == null || !Bandages.ComesBack(skillKey)) return;
        var guid = CoreGame.GuidOf(helper);
        aimed[guid] = (GameClock.Now, item, skillKey, Bandages.IsOtherSkill(skillKey) || Wounds.IsOpen(guid) || Bandages.BleedingStacks(helper) > 0);
    }

    internal static void OnUsedUp(SkillExecutionContext context)
    {
        var skill = context?.Publisher?.TryCast<ActiveSkill_Base>()?.Key;
        if (!Bandages.ComesBack(skill)) return;
        var helper = context.User?.TryCast<UnitEntity>();
        if (helper == null || !CoreGame.TryMapOfUnit(helper, out var map)) return;
        var guid = CoreGame.GuidOf(helper);
        aimed.Remove(guid, out var aim);
        if (skill != Bandages.AidKitOtherSkillKey)
        {
            if (context.UseItem != null) spent[guid] = (context.UseItem.Key, aim.Bled || skill != BandageRules.OintmentSkillKey);
            return;
        }
        var target = context.TargetEntity?.TryCast<UnitEntity>();
        ledger.UsedUp(guid, new Spot(target != null ? CoreGame.GuidOf(target) : Guid.Empty, BandageRules.AidKitItemKey, map, CoreGame.Position(helper)), GameClock.Now);
    }

    // The item this helper just used up did nothing: it is given back (OnGameTick). False when it was not used up that way. A kit put on
    // another unit by Core's skill has its entry in the ledger instead, which closes here, so only one of the two ways gives it back.
    // The game takes it from the hand through its event queue: what breaks off later finds the hand empty and puts no second one back.
    internal static bool OnUnused(UnitEntity helper, Guid target, string item, string skill)
    {
        var guid = CoreGame.GuidOf(helper);
        if (!CoreGame.TryMapOfUnit(helper, out var map)) return false;
        if (skill == Bandages.AidKitOtherSkillKey)
        {
            if (!ledger.Dressed(guid)) return false;
        }
        else if (!spent.Remove(guid, out var use) || use.Item != item || !use.Bled) return false;
        unused.Add((guid, new Spot(target, item, map, CoreGame.Position(helper)), GameClock.Now, Carries(helper, item)));
        return true;
    }

    internal static void OnGameTick()
    {
        for (var i = unused.Count - 1; i >= 0; i--)
        {
            var entry = unused[i];
            var helper = CoreGame.FindUnit(entry.Helper);
            var dead = helper == null || helper.IsDead;
            var step = BandageRules.UnusedNext(dead, !dead && Carries(helper, entry.Where.Item), entry.InHand, GameClock.Now - entry.Since);
            if (step == BandageRules.UnusedStep.Wait) continue;
            // Taken out first, so it comes back once even when giving it back fails.
            unused.RemoveAt(i);
            try
            {
                if (step == BandageRules.UnusedStep.Give) GiveBack(entry.Helper, entry.Where);
                else if (step == BandageRules.UnusedStep.FromHand) HandBack(helper, entry.Helper, entry.Where.Item);
            }
            catch (Exception ex) { Failed("unused", entry.Helper, ex); }
        }
    }

    internal static void OnDressed(UnitEntity helper)
    {
        if (helper != null && ledger.Count > 0) ledger.Dressed(CoreGame.GuidOf(helper));
    }

    internal static void Look()
    {
        if (aimed.Count > 0) LookHands();
        if (ledger.Count == 0) return;
        foreach (var entry in ledger.Due(GameClock.Now))
        {
            try { GiveBack(entry.Helper, entry.Where); }
            catch (Exception ex) { Failed("refund", entry.Helper, ex); }
        }
    }

    private static void LookHands()
    {
        var now = GameClock.Now;
        foreach (var helperGuid in aimed.Keys.ToList())
        {
            var helper = CoreGame.FindUnit(helperGuid);
            if (helper == null || helper.IsDead)
            {
                aimed.Remove(helperGuid);
                continue;
            }
            var aim = aimed[helperGuid];
            var inUse = UsesItem(helper, aim.Skill);
            var carries = Carries(helper, aim.Item);
            var step = BandageRules.HandBack(false, inUse, carries, now - aim.Since);
            if (step == BandageRules.HandStep.Wait) continue;
            aimed.Remove(helperGuid);
            if (step == BandageRules.HandStep.Done && !inUse && !carries)
                DelversHost.Info($"CORE_BANDAGE_BACK unit={helperGuid:D} item={Bandages.Describe(aim.Item)} by=game kits={InBag(helper, aim.Item)}");
            if (step != BandageRules.HandStep.Back) continue;
            try { HandBack(helper, helperGuid, aim.Item); }
            catch (Exception ex) { Failed("hand", helperGuid, ex); }
        }
    }

    private static void HandBack(UnitEntity helper, Guid helperGuid, string item)
    {
        var processor = CoreGame.Flow?._eventProcessor?.ItemControlProcessor;
        if (processor == null || !CoreGame.TryMapOfUnit(helper, out var map)) return;
        var before = InBag(helper, item);
        var hand = CoreGame.Component<InventoryComponent>(helper.Cast<IEntity>())?.GetTempSlot();
        var inHand = hand != null && !hand.IsEmpty() ? hand.Amount : 0;
        if (inHand <= 0) return;
        var held = processor.EndCarry(map, helper.Cast<IEntity>(), new Il2CppSystem.Nullable<int>(inHand));
        if (held.IsEmpty() || held.Amount <= 0) return;
        var amount = held.Amount;
        // Never null: under Il2Cpp the game's Nullable<int> is an object, and null throws before the game is reached.
        processor.TryAddToInventory(map, helper.Cast<IEntity>(), held.Key, held.Tags, ref amount, held.Durability, held.AutoFix, true, false, held.SourceGuid);
        var after = InBag(helper, item);
        var left = Math.Max(0, held.Amount - Math.Max(0, after - before));
        var to = left == 0 ? "bag" : "lost";
        var cell = CoreGame.Position(helper);
        if (left > 0 && processor.DropToMapWithResult(map, cell, held.Key, held.Tags, left, held.Durability, held.AutoFix, held.SourceGuid)?.IsFullyDropped() == true)
            to = after > before ? "bag+ground" : "ground";
        var line = $"CORE_BANDAGE_BACK unit={helperGuid:D} item={Bandages.Describe(item)} to={to} kits={before}->{after} cell={cell.x},{cell.y}";
        if (to == "lost") DelversHost.Warning(line);
        else DelversHost.Info(line);
    }

    // The helper still uses the item (BandageRules.StillUsing): its brain on its own map runs the aimed skill as an
    // ActCombatBehaviourTask, on the way to the target or putting it on, or one of the game's UseItem tasks.
    private static bool UsesItem(UnitEntity unit, string aimedSkill)
    {
        if (!CoreGame.TryMapOfUnit(unit, out var map)) return false;
        var task = CoreGame.TickHandler(map)?._taskSystem?._performers?.GetEntityBrain(unit.Cast<IEntity>())?.GetTask();
        if (task == null) return false;
        var skill = task.TryCast<ActCombatBehaviourTask>()?.Skill?.Key;
        return BandageRules.StillUsing(skill, task.GetIl2CppType().Name, aimedSkill);
    }

    private const int WarnCap = 5;
    private static int warnings;

    private static void Failed(string what, Guid helper, Exception ex)
    {
        if (warnings++ < WarnCap) DelversHost.Warning($"CORE_BANDAGE_WATCH_FAILED step={what} unit={helper:D}: {ex.GetType().Name}: {ex.Message}");
    }

    private static bool Carries(UnitEntity unit, string item)
    {
        var hand = CoreGame.Component<InventoryComponent>(unit.Cast<IEntity>())?.GetTempSlot();
        return hand != null && !hand.IsEmpty() && hand.Key == item;
    }

    private static void GiveBack(Guid helperGuid, Spot where)
    {
        var processor = CoreGame.Flow?._eventProcessor?.ItemControlProcessor;
        var data = DataSheetManager.Instance?.GetItemData(where.Item);
        var helper = CoreGame.FindUnit(helperGuid);
        var alive = helper != null && !helper.IsDead;
        var before = alive ? InBag(helper, where.Item) : 0;
        var after = before;
        var to = "lost";
        var map = where.Map;
        var cell = where.Cell;
        if (processor != null && data != null)
        {
            if (alive && CoreGame.TryMapOfUnit(helper, out var helperMap))
            {
                var amount = 1;
                processor.TryAddToInventory(helperMap, helper.Cast<IEntity>(), where.Item, null, ref amount, data.Durability, true, true, false);
                after = InBag(helper, where.Item);
                if (after > before) to = "bag";
                map = helperMap;
                cell = CoreGame.Position(helper);
            }
            if (to == "lost" && processor.DropToMapWithResult(map, cell, where.Item, null, 1, data.Durability, true)?.IsFullyDropped() == true)
                to = "ground";
        }
        var line = $"CORE_BANDAGE_REFUNDED unit={helperGuid:D} item={Bandages.Describe(where.Item)} target={where.Target:D} to={to} kits={before}->{after} cell={cell.x},{cell.y}";
        if (to == "lost") DelversHost.Warning(line);
        else DelversHost.Info(line);
    }

    private static int InBag(UnitEntity unit, string item)
    {
        var slots = CoreGame.Component<InventoryComponent>(unit.Cast<IEntity>())?.GetAllItems();
        var count = 0;
        for (var i = 0; slots != null && i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot != null && !slot.IsEmpty() && slot.Key == item) count += Math.Max(0, slot.Amount);
        }
        return count;
    }
}

// The game's item condition succeeded for a skill with an item (ItemUseCondition.OnSuccessCondition): at its first step (state 0)
// it takes the item from the user's hand. For the items of BandageOtherWatch the use counts from there.
[HarmonyPatch(typeof(ItemUseSpendRoutine), "MoveNext")]
internal static class BandageKitSpendPatch
{
    private static int failures;

    private static void Prefix(ItemUseSpendRoutine __instance)
    {
        try
        {
            if (__instance == null || __instance.__1__state != 0) return;
            BandageOtherWatch.OnUsedUp(__instance.context);
        }
        catch (Exception ex) { if (++failures <= 3) DelversHost.Warning("CORE_BANDAGE_WATCH_FAILED: " + ex.Message); }
    }
}
