using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CooldownCondition = global::Refactor.Combat.CooldownCondition;
using CooldownSuccessRoutine = global::Refactor.Combat.CooldownCondition._OnSuccessCondition_d__2;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using SkillCooldownCalculator = global::Refactor.Combat.SkillCooldownCalculator;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CooldownCondition = Il2CppRefactor.Combat.CooldownCondition;
using CooldownSuccessRoutine = Il2CppRefactor.Combat.CooldownCondition._OnSuccessCondition_d__2;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using SkillCooldownCalculator = Il2CppRefactor.Combat.SkillCooldownCalculator;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // After the skill the unit just used, this one is ready on this target once so many seconds of the global cooldown are over; what
    // shortens the game's global cooldown shortens them the same way. Every other skill waits for the whole of it, and the skill's own
    // cooldown stays as it is. It ends with the next skill the unit uses. Call it when the skill before landed; it does nothing for a
    // unit with no global cooldown. The advisor of RegisterTankSkills is then asked during that global cooldown too. Since API 1.29.0.
    public static void ReadyEarly(IEntity unit, string skill, IEntity target, float seconds)
    {
        if (unit == null || target == null || string.IsNullOrEmpty(skill) || float.IsNaN(seconds) || seconds < 0f) return;
        EarlySkills.Note(unit, skill, target, seconds);
    }
}

// The skills that are ready before the global cooldown ends (DelversCoreRuntime.ReadyEarly), one for each unit. The global cooldown itself
// stays the game's; Core only lets this one skill through.
internal static class EarlySkills
{
    private sealed class Entry
    {
        internal string Skill;
        internal string Target;
        internal UnitEntity Foe;
        internal float Seconds;
        internal float Duration;
    }

    private static readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private static readonly HashSet<string> failed = new(StringComparer.Ordinal);

    internal static bool Any => entries.Count > 0;

    internal static void Reset() => entries.Clear();

    internal static void Note(IEntity unit, string skill, IEntity target, float seconds)
    {
        var skills = CoreGame.Component<SkillComponent>(unit);
        var foe = target.TryCast<UnitEntity>();
        if (skills == null || foe == null || !skills.HasGlobalCooldown()) return;
        var id = unit.Guid.ToString();
        entries[id] = new Entry { Skill = skill, Target = target.Guid.ToString(), Foe = foe, Seconds = seconds, Duration = skills.GetGlobalCooldownDuration() };
        DelversHost.Info($"CORE_EARLY_SKILL unit={id} next={skill} target={target.Guid} wait={EarlyOf(unit, seconds):0.00} of={entries[id].Duration:0.00}");
    }

    // The unit used a skill that brings the global cooldown.
    internal static void Used(IEntity unit)
    {
        if (entries.Count > 0 && unit != null) entries.Remove(unit.Guid.ToString());
    }

    // What the skill still waits on this target, null when it waits like any other. A null target asks before one is chosen.
    internal static float? Wait(IEntity unit, string skill, string target, out float early)
    {
        early = 0f;
        if (unit == null || !entries.TryGetValue(unit.Guid.ToString(), out var entry) || entry.Skill != skill || entry.Foe.IsDead || !EarlySkillRules.On(entry.Target, target)) return null;
        var skills = CoreGame.Component<SkillComponent>(unit);
        if (skills == null) return null;
        early = EarlyOf(unit, entry.Seconds);
        return EarlySkillRules.Wait(skills.GetGlobalCooldown(), skills.GetGlobalCooldownDuration(), entry.Duration, early);
    }

    // The game's own sum for its global cooldown.
    private static float EarlyOf(IEntity unit, float seconds)
    {
        var status = CoreGame.Component<StatusComponent>(unit);
        return status == null ? seconds : SkillCooldownCalculator.GetAdjustedGlobalCooldown(seconds, new StatusReader(status));
    }

    // The skill a member is to use before the global cooldown ends, when the mod advises it and nothing comes before it; null waits.
    internal static ActiveSkill_Base Choose(DecidePlayerCombatBehaviour decide)
    {
        var owner = decide?._owner;
        if (owner == null || !entries.TryGetValue(owner.Guid.ToString(), out var entry) || !Decides(decide, owner)) return null;
        var unit = owner.Cast<IEntity>();
        if (Wait(unit, entry.Skill, entry.Target, out _) is not 0f || CoreGame.Component<SkillComponent>(unit).HasCooldown(entry.Skill)) return null;
        var s = GroupAiSituation.Build(decide, withSlots: true);
        if (GroupAiPolicy.WaitsForRole(s) || GroupAiPriority.WaitsForPlace(decide, owner, entry.Skill)) return null;
        var choice = TankAdvice.Early(s, entry.Skill, entry.Target);
        return choice == null ? null : CombatDataManager.Instance?.GetActiveSkillData(GroupAiPolicy.Record(s, choice).Skill);
    }

    private static bool Decides(DecidePlayerCombatBehaviour decide, UnitEntity owner)
    {
        if (owner.Faction != FactionType.Player || GroupAiExcluded.Has(owner.Guid.ToString()) || !GroupAiGate.Open(decide)) return false;
        if (GroupAiSettings.Enabled) return true;
        var foeNear = GroupAiNearestEnemy.Any(owner, decide._inMapData);
        return !GroupAiMoveWatch.Holds(owner, count: false)
            && GroupAiRoleRules.ActsUnderTac(false, GroupAiFormation.Active, GroupAiRoles.PlayerOf(owner.Guid.ToString()), true, foeNear, cooldown: false);
    }

    internal static void Report(string where, Exception ex)
    {
        if (failed.Add(where)) DelversHost.Error($"CORE_EARLY_SKILL_FAILED at={where}: {ex}");
    }
}

// The skill passes the game's cooldown check while only the rest of the global cooldown stands against it. The key press asks without a
// target; once there is one it must be the right one.
[HarmonyPatch(typeof(CooldownCondition), "CheckCondition")]
internal static class EarlySkillCheckPatch
{
    private static void Postfix(SkillExecutionContext context, ref ExecutionCheckResult __result)
    {
        if (__result != ExecutionCheckResult.Failed_CoolTimeNotMet || !EarlySkills.Any) return;
        try
        {
            var key = Lifebloom.SkillKeyOf(context);
            if (key == null || EarlySkills.Wait(context.User, key, context.TargetEntity?.Guid.ToString(), out _) is not 0f) return;
            if (!CoreGame.Component<SkillComponent>(context.User).HasCooldown(key)) __result = ExecutionCheckResult.Successed;
        }
        catch (Exception ex) { EarlySkills.Report("check", ex); }
    }
}

// The second step of this routine sets the global cooldown; a skill without one does not end the wait of another.
[HarmonyPatch(typeof(CooldownSuccessRoutine), "MoveNext")]
internal static class EarlySkillUsedPatch
{
    private static void Prefix(CooldownSuccessRoutine __instance)
    {
        if (!EarlySkills.Any || __instance.__1__state != 1) return;
        try
        {
            if (!Lifebloom.Active || !LifebloomRules.SkipsGlobalCooldown(Lifebloom.SkillKeyOf(__instance.context))) EarlySkills.Used(__instance.context?.User);
        }
        catch (Exception ex) { EarlySkills.Report("used", ex); }
    }
}

// The bar draws the global cooldown on each skill's slot; on this one it runs out earlier.
[HarmonyPatch(typeof(QuickSlotUI), "RefreshSkillSlotUI")]
internal static class EarlySkillSlotPatch
{
    private static void Postfix(QuickSlotUI __instance, int index, string skillKey, IEntity user)
    {
        if (!EarlySkills.Any) return;
        try
        {
            var slots = __instance._skillSlots;
            if (slots == null || index < 0 || index >= slots.Count || EarlySkills.Wait(user, skillKey, null, out var early) is not { } wait) return;
            slots[index].SetGlobalCooldown(wait, early);
            slots[index].UpdateCooldownState(CoreGame.Component<SkillComponent>(user).GetCooldown(skillKey), wait);
        }
        catch (Exception ex) { EarlySkills.Report("slot", ex); }
    }
}
