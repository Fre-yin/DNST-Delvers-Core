using HarmonyLib;
#if BEPINEX
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using OintmentRoutine = global::Refactor.Combat.SkillRelated.SKILL_Ointment._SkillRoutine_d__0;
#else
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using OintmentRoutine = Il2CppRefactor.Combat.SkillRelated.SKILL_Ointment._SkillRoutine_d__0;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class Bandages
{
    internal const string LightKey = BandageText.LightItemKey;
    internal const string HeavyKey = BandageText.HeavyItemKey;
    internal const string HerbalKey = BandageText.HerbalItemKey;
    internal const string SalveKey = BandageText.SalveItemKey;
    internal const string LightSkillKey = "SKILL_DelversCoreLightBandage";
    internal const string HeavySkillKey = "SKILL_DelversCoreHeavyBandage";
    internal const string HerbalSkillKey = "SKILL_DelversCoreHerbalBandage";
    internal const string SalveSkillKey = "SKILL_DelversCoreSalveBandage";
    // The same bandages put on another unit (BandageOnOther, Shift with the item's quick slot): an entity target in reach 1, as the
    // game's aid kit has.
    internal const string LightOtherSkillKey = "SKILL_DelversCoreLightBandageOther";
    internal const string HeavyOtherSkillKey = "SKILL_DelversCoreHeavyBandageOther";
    internal const string HerbalOtherSkillKey = "SKILL_DelversCoreHerbalBandageOther";
    internal const string SalveOtherSkillKey = "SKILL_DelversCoreSalveBandageOther";
    internal const string AidKitOtherSkillKey = BandageRules.AidKitOtherSkillKey;
    internal const string OintmentOtherSkillKey = "SKILL_DelversCoreOintmentOther";
    internal const string WildHerbOtherSkillKey = "SKILL_DelversCoreWildHerbOther";

    internal static void Initialize()
    {
        CoreSaveItems.Register(LightKey, StandIn(LightKey));
        CoreSaveItems.Register(HeavyKey, StandIn(HeavyKey));
        CoreSaveItems.Register(HerbalKey, StandIn(HerbalKey));
        CoreSaveItems.Register(SalveKey, StandIn(SalveKey));
        CoreSaveItems.RegisterLegacy(HerbalKey, "ITEM_ThickTextile");
    }

    internal static bool IsOurs(string itemKey)
        => itemKey == LightKey || itemKey == HeavyKey || itemKey == HerbalKey || itemKey == SalveKey;

    internal static bool IsOurSkill(string skillKey)
        => skillKey == LightSkillKey || skillKey == HeavySkillKey || skillKey == HerbalSkillKey || skillKey == SalveSkillKey || IsOtherSkill(skillKey);

    internal static bool IsOtherSkill(string skillKey)
        => skillKey == LightOtherSkillKey || skillKey == HeavyOtherSkillKey || skillKey == HerbalOtherSkillKey || skillKey == SalveOtherSkillKey
            || skillKey == AidKitOtherSkillKey || skillKey == OintmentOtherSkillKey || skillKey == WildHerbOtherSkillKey;

    internal static string OtherSkillOf(string itemKey) => itemKey switch
    {
        LightKey => LightOtherSkillKey,
        HeavyKey => HeavyOtherSkillKey,
        HerbalKey => HerbalOtherSkillKey,
        SalveKey => SalveOtherSkillKey,
        BandageRules.AidKitItemKey => AidKitOtherSkillKey,
        BandageRules.OintmentItemKey => OintmentOtherSkillKey,
        BandageRules.WildHerbItemKey => WildHerbOtherSkillKey,
        _ => null
    };

    internal static string ItemOfOtherSkill(string skillKey) => skillKey switch
    {
        LightOtherSkillKey => LightKey,
        HeavyOtherSkillKey => HeavyKey,
        HerbalOtherSkillKey => HerbalKey,
        SalveOtherSkillKey => SalveKey,
        AidKitOtherSkillKey => BandageRules.AidKitItemKey,
        OintmentOtherSkillKey => BandageRules.OintmentItemKey,
        WildHerbOtherSkillKey => BandageRules.WildHerbItemKey,
        _ => null
    };

    internal static string StandIn(string itemKey)
        => itemKey == SalveKey ? "ITEM_Ointment" : "ITEM_Textile";

    private static string Describe(string itemKey) => itemKey switch
    {
        SalveKey => "salve",
        HerbalKey => "herbal",
        HeavyKey => "heavy",
        BandageRules.AidKitItemKey => "aidkit",
        BandageRules.OintmentItemKey => "ointment",
        BandageRules.WildHerbItemKey => "wildherb",
        _ => "light"
    };

    internal static bool AllowUse(string skillKey, SkillExecutionContext context)
    {
        var item = context?.UseItem;
        if (item == null || !IsOurs(item.Key)) return true;
        var user = context.User?.TryCast<UnitEntity>();
        var guid = CoreGame.GuidOf(user);
        if (user != null && BandageRules.PassesGate(IsOtherSkill(skillKey), Wounds.IsOpen(guid), BandageRules.KindOf(item.Key).Value, BleedingStacks(user))) return true;
        DelversHost.Info($"CORE_BANDAGE_REFUSED unit={guid:D} item={Describe(item.Key)}");
        return false;
    }

    internal static bool TakeOver(OintmentRoutine routine)
    {
        if (routine == null || routine.__1__state != 0) return false;
        var context = routine.context;
        var item = context?.UseItem;
        if (item == null) return false;
        var onOther = Bandages.IsOtherSkill(context.Publisher?.TryCast<ActiveSkill_Base>()?.Key);
        var known = onOther ? BandageRules.KindOnOther(item.Key) : IsOurs(item.Key) ? BandageRules.KindOf(item.Key) : null;
        if (known == null) return false;
        var kind = known.Value;
        var leavesRunning = BandageRules.LeavesRoutineRunning(kind);
        if (!leavesRunning) routine.__1__state = -1;
        var helper = context.User?.TryCast<UnitEntity>();
        if (BandageRules.ClosesKitEntry(onOther, kind)) BandageOtherWatch.OnDressed(helper);
        var user = context.TargetEntity?.TryCast<UnitEntity>() ?? helper;
        var guid = CoreGame.GuidOf(user);
        var before = Wounds.Buffer(guid);
        var stageBefore = Wounds.StageAt(guid, before);
        var fallen = onOther && IsFallen(user);
        if (before > 0)
        {
            Wounds.SeeMaxLife(user, guid);
            var after = BandageRules.BufferAfter(stageBefore, kind, before, Wounds.MaxLife(guid),
                BandageRules.TakesFatalShare(stageBefore, kind) && CoreSettings.FatalBandageCloses);
            Wounds.Set(guid, after, "bandage");
            Wounds.LeaveFatal(user, guid);
            Wounds.SyncNow(user);
        }
        var line = $"CORE_BANDAGE_USED unit={guid:D} item={Describe(item.Key)} before={WoundRules.Stacks(before)} after={WoundRules.Stacks(Wounds.Buffer(guid))} stage={WoundRules.Describe(stageBefore)}->{WoundRules.Describe(Wounds.Stage(guid))}";
        if (BandageRules.CutsBleeding(kind))
            line += " bleeding=" + CutBleeding(user, BandageRules.BleedingCutShare(kind));
        if (helper != null && user != null && helper.Guid != user.Guid) line += $" helper={CoreGame.GuidOf(helper):D}";
        if (fallen) line += " fallen=1";
        DelversHost.Info(line);
        GroupAiBandageUse.OnUsed(guid.ToString("D"));
        return !leavesRunning;
    }

    internal static bool IsFallen(UnitEntity unit)
    {
        if (unit == null || unit.IsDead) return false;
        var affecters = CoreGame.Affecters(unit);
        return affecters != null && (affecters.Has(AidKitStanding.SevereDamageKey) || affecters.Has(ReviveSnapshots.DeadlyKey));
    }

    private static int BleedingStacks(UnitEntity unit)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null || !affecters.Has(Wounds.BleedingKey)) return 0;
        return affecters.GetStack(Wounds.BleedingKey);
    }

    // Takes the share of the game's bleeding stacks; returns "before->after" for the log.
    private static string CutBleeding(UnitEntity unit, double share)
    {
        var stacks = BleedingStacks(unit);
        var cut = WoundRules.BleedingCut(stacks, share);
        if (cut > 0 && unit != null)
            CoreGame.Apply(new AffecterApplyData(unit.Cast<IEntity>(), Wounds.BleedingKey, -cut, 0f, false, null).Cast<IApplyData>());
        return stacks + "->" + (stacks - cut);
    }
}

// Asked when an item is used from the bag or the quick slot (PlayerControlEventHandler.TryUseItem), and in the target mode at the
// click, before the target is known (UseSkillMode.LeftClickInteraction, CanUseOnClick). A failed result keeps the item in the bag
// and shows the game's own refusal.
[HarmonyPatch(typeof(ActiveSkill_Base), nameof(ActiveSkill_Base.CheckForUseItem))]
internal static class BandageUseGatePatch
{
    private static void Postfix(ActiveSkill_Base __instance, SkillExecutionContext context, ref ExecutionCheckResult __result)
    {
        if ((int)__result < 0) return;
        try
        {
            if (!Bandages.AllowUse(__instance?.Key, context)) __result = ExecutionCheckResult.Failed_UnvalidTarget;
        }
        catch (Exception ex) { ApocalypseHooks.Report("wound-bandage-gate", ex); }
    }
}

// Runs only when an ointment or a bandage actually fires.
[HarmonyPatch(typeof(OintmentRoutine), "MoveNext")]
internal static class BandageRoutinePatch
{
    private static bool Prefix(OintmentRoutine __instance, ref bool __result)
    {
        try
        {
            if (!Bandages.TakeOver(__instance)) return true;
            __result = false;
            return false;
        }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("wound-bandage", ex);
            return true;
        }
    }
}
