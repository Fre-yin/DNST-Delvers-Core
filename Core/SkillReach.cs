using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using ExecutionContext = global::Refactor.Combat.ExecutionContext;
using UseSkillTask = global::Refactor.Task.UseSkill;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using ExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using UseSkillTask = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    internal static readonly SkillHitRegistry SkillReaches = CoreRegistries.Track(new SkillHitRegistry());

    // Asks the mod whether these skills reach the target from where the user stands. It is asked once the user is in range and before
    // the skill begins; on false it does not begin and costs nothing: no energy, no cooldown, no wear. The player gets the game's own
    // notice, and a unit that chose the skill by itself does something else. What moves after the start is up to the skill.
    // The handler gets the user, the target and the map. Since API 1.35.0.
    public static IDisposable RegisterSkillReach(string packId, IEnumerable<string> skills, Func<IEntity, IEntity, IInMapDataSupplier, bool> reaches)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return SkillReaches.Register(packId, skills, reaches);
        }
    }
}

// The skills a mod asks a free way for (RegisterSkillReach): where a unit chooses one by itself and where a skill begins.
internal static class SkillReach
{
    private static readonly SkillPause paused = new();
    // The unit whose choice of a skill runs; empty outside of it, so a click and the skill bar never see a pause.
    private static string choosing = "";
    private static bool starting;
    private static int lines;

    internal static void Reset()
    {
        paused.Clear();
        choosing = "";
        starting = false;
        lines = 0;
    }

    private static bool Asked(string skill)
    {
        foreach (var entry in DelversCoreRuntime.SkillReaches.All) if (entry.Skills.Contains(skill)) return true;
        return false;
    }

    // A mod that fails to answer holds no skill back.
    private static bool IsFree(string skill, IEntity user, IEntity target, IInMapDataSupplier map)
    {
        foreach (var entry in DelversCoreRuntime.SkillReaches.All)
        {
            if (!entry.Skills.Contains(skill)) continue;
            try
            {
                if (!((Func<IEntity, IEntity, IInMapDataSupplier, bool>)entry.Handler)(user, target, map)) return false;
            }
            catch (Exception ex) { ApocalypseHooks.Report("skill-reach", ex); }
        }
        return true;
    }

    internal static void BeginChoice(UnitEntity unit)
        => choosing = unit == null || DelversCoreRuntime.SkillReaches.All.Length == 0 ? "" : unit.Guid.ToString();

    internal static void EndChoice() => choosing = "";

    internal static bool IsPaused(string skill) => choosing.Length > 0 && paused.Holds(choosing, skill, GameClock.Now);

    internal static void BeginStart() => starting = DelversCoreRuntime.SkillReaches.All.Length > 0;

    internal static void EndStart() => starting = false;

    // Only for a skill that is about to begin; the game asks the same question elsewhere, before the walk.
    internal static bool RefusesStart(string skill, ExecutionContext context, IInMapDataSupplier map)
    {
        if (!starting || context?.User is not { } user || context.TargetEntity is not { } target || map == null || !Asked(skill)
            || IsFree(skill, user, target, map)) return false;
        Refused(skill, user, target, started: true);
        return true;
    }

    // The skill a unit chose by itself for a target that is in range and out of its way.
    internal static bool RefusesChoice(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, IEntity target)
    {
        if (DelversCoreRuntime.SkillReaches.All.Length == 0 || skill == null || target == null || decide?._owner is not { } owner || decide._inMapData is not { } map) return false;
        if (!Asked(skill.Key)) return false;
        var user = owner.Cast<IEntity>();
        if (!SkillReachRules.RefusesChoice(true, CombatUtility.GetDistanceWithEnemy(user, target, map), skill.GetRange(user),
                () => IsFree(skill.Key, user, target, map))) return false;
        Refused(skill.Key, user, target, started: false);
        return true;
    }

    internal static ActiveSkill_Base BasicOf(UnitEntity unit)
    {
        var key = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill();
        return string.IsNullOrEmpty(key) ? null : CombatDataManager.Instance?.GetActiveSkillData(key);
    }

    private static void Refused(string skill, IEntity user, IEntity target, bool started)
    {
        var guid = user.Guid.ToString();
        paused.Note(guid, skill, GameClock.Now);
        if (lines++ >= SkillReachRules.LogCap) return;
        DelversHost.Info(SkillReachRules.Line(skill, guid, target.Guid.ToString(), started && GroupAiPlayerAction.Orders(guid, skill), started,
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}

[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideSkill")]
internal static class SkillReachChoicePatch
{
    private static void Prefix(DecidePlayerCombatBehaviour __instance) => SkillReach.BeginChoice(__instance._owner);

    private static Exception Finalizer(Exception __exception)
    {
        SkillReach.EndChoice();
        return __exception;
    }
}

// What the game and Core ask of a slot while a unit chooses.
[HarmonyPatch(typeof(ActiveSkill_Base), nameof(ActiveSkill_Base.CheckForUseSkill))]
internal static class SkillReachPausePatch
{
    private static void Postfix(ActiveSkill_Base __instance, ref ExecutionCheckResult __result)
    {
        if (__result == ExecutionCheckResult.Successed && SkillReach.IsPaused(__instance?.Key)) __result = ExecutionCheckResult.Failed_NotReachableTarget;
    }
}

// The chosen skill and its target are both known here. A refused one gives way to the basic attack, as the game does it for a skill on
// a blocked cell; its target is chosen anew, because a member of the formation keeps its place for it.
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "SetActCombatBehaviourTask")]
internal static class SkillReachTaskPatch
{
    private static void Prefix(DecidePlayerCombatBehaviour __instance, ref IEntity target, ref ActiveSkill_Base skill)
    {
        try
        {
            if (GroupAiEmptyMove.Marked(__instance) || !SkillReach.RefusesChoice(__instance, skill, target) || SkillReach.BasicOf(__instance._owner) is not { } basic) return;
            skill = basic;
            target = __instance.DecideTarget(basic);
        }
        catch (Exception ex) { ApocalypseHooks.Report("skill-reach-choice", ex); }
    }
}

[HarmonyPatch(typeof(UseSkillTask), "OnStart")]
internal static class SkillReachStartPatch
{
    private static void Prefix() => SkillReach.BeginStart();

    private static Exception Finalizer(Exception __exception)
    {
        SkillReach.EndStart();
        return __exception;
    }
}

// The game's last question before a skill begins. On this answer it begins nothing, takes nothing, and tells the player of an order.
[HarmonyPatch(typeof(ActiveSkill_Base), nameof(ActiveSkill_Base.CheckForActivate))]
internal static class SkillReachActivatePatch
{
    private static void Postfix(ActiveSkill_Base __instance, IInMapDataSupplier inMapData, ExecutionContext context, ref ExecutionCheckResult __result)
    {
        if (__result != ExecutionCheckResult.Successed) return;
        try
        {
            if (SkillReach.RefusesStart(__instance?.Key, context, inMapData)) __result = ExecutionCheckResult.Failed_NotReachableTarget;
        }
        catch (Exception ex) { ApocalypseHooks.Report("skill-reach-start", ex); }
    }
}
