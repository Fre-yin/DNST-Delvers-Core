using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
using UseSkill = global::Refactor.Task.UseSkill;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
using UseSkill = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

// A member with the role damage leaves an enemy asleep while the group fights others: one that has not noticed the group
// (CombatState.Unawared) is no enemy in reach for it and no target, neither of the group AI nor of the game's automatic attack, until it
// notices the group. While no enemy that fights counts for the group, the near ones are targets (GroupAiSleepers). The player's attack order
// on a sleeper stands. Area damage that also hits a sleeper stays as it is.
internal static class GroupAiAsleep
{
    private static readonly HashSet<string> logged = new(StringComparer.Ordinal);

    internal static void Reset() => logged.Clear();

    // Whether the rule applies to this member now, before any enemy is looked at.
    internal static bool Applies(UnitEntity owner)
        => owner != null && owner.Faction == FactionType.Player && GroupAiRoles.PlayerOf(owner.Guid.ToString()) == TacticalRole.Damage
           && GroupAiFormation.FightsBeside(owner);

    internal static bool LeavesAlone(UnitEntity owner, UnitEntity foe)
    {
        if (foe == null || foe.IsDead || foe.Faction != FactionType.Enemy || !Applies(owner)) return false;
        var entity = foe.Cast<IEntity>();
        var unaware = CoreGame.Component<CombatInfoComponent>(entity)?.GetCombatState() == CombatState.Unawared;
        return unaware && !GroupAiSleepers.IsTarget(foe) && GroupAiRoleRules.LeavesAsleep(TacticalRole.Damage, true, true, GroupAiChase.Ordered(owner, entity),
            CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetForceAttackTarget()?.Guid.ToString() == foe.Guid.ToString());
    }

    // The nearest enemies in this reach: one that is awake, and whether one that is asleep stands in it.
    private static UnitEntity Awake(UnitEntity owner, IInMapDataSupplier inMap, int reach, out bool asleep)
    {
        asleep = false;
        UnitEntity best = null;
        var nearest = int.MaxValue;
        var from = inMap.GetLogicalPosition(owner.Guid);
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy) continue;
            var distance = GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, unit.Cast<IEntity>()));
            if (distance > Math.Max(1, reach)) continue;
            if (LeavesAlone(owner, unit)) asleep = true;
            else if (distance < nearest)
            {
                best = unit;
                nearest = distance;
            }
        }
        return best;
    }

    private static bool OnFoes(ActiveSkill_Base skill) => skill?.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile;

    // A skill that would only hit sleepers gives way to the basic attack, which may reach farther.
    internal static ActiveSkill_Base Skill(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill)
    {
        var owner = decide?._owner;
        var inMap = decide?._inMapData;
        if (inMap == null || !OnFoes(skill) || GroupAiEmptyMove.Marked(decide) || !Applies(owner)) return null;
        var data = DataSheetManager.Instance?.GetSkillData(skill.Key);
        var basic = decide._skillReader?.GetBasicAttackSkill();
        if (data == null || string.IsNullOrEmpty(basic) || skill.Key == basic) return null;
        var reach = data.TargetType == TargetType.SelfTarget ? Math.Max(data.Range, data.AreaRadius) : GroupAiChase.SkillRange(owner, skill.Key);
        if (Awake(owner, inMap, reach, out var asleep) != null || !asleep) return null;
        return CombatDataManager.Instance?.GetActiveSkillData(basic);
    }

    // The awake enemy in reach instead of the sleeper; with none the member strikes nobody (GroupAiEmptyMove), and goes to the fighting
    // ones as without an enemy in reach (GroupAiRoleMoves.Roams).
    internal static IEntity Target(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, IEntity target)
    {
        var owner = decide?._owner;
        var inMap = decide?._inMapData;
        if (inMap == null || !OnFoes(skill) || GroupAiEmptyMove.Marked(decide) || !Applies(owner)) return target;
        // Without a target the game attacks the nearest enemy.
        var foe = (target ?? CombatUtility.GetClosestSingleEnemy(owner.Cast<IEntity>(), inMap))?.TryCast<UnitEntity>();
        if (!LeavesAlone(owner, foe)) return target;
        var instead = Awake(owner, inMap, GroupAiChase.SkillRange(owner, skill.Key), out _);
        var guid = owner.Guid.ToString();
        if (logged.Add(guid + "|" + foe.Guid.ToString()))
            GroupAiPolicy.Log(GroupAiRoleRules.AsleepLine(guid, foe.Guid.ToString(), instead?.Guid.ToString(), CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        if (instead != null) return instead.Cast<IEntity>();
        GroupAiEmptyMove.Mark(decide, "asleep");
        return target;
    }

    // An attack chosen earlier, while its target was awake or no fight ran, waits in the member and starts without a new choice. True when
    // it would now strike a sleeper: it does not start, and the member chooses again. An order of the player starts.
    internal static bool HoldsStart(UseSkill use)
    {
        var brain = use?.EntityBrain?.Value;
        var owner = brain?.Owner?.TryCast<UnitEntity>();
        if (!Applies(owner)) return false;
        var chosen = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetCombatBehaviour();
        var foe = chosen?.TargetEntity?.TryCast<UnitEntity>();
        if (!OnFoes(chosen?.Publisher?.TryCast<ActiveSkill_Base>()) || !LeavesAlone(owner, foe) || brain.HasInputTask()) return false;
        // The game's end of the step reads both.
        use._context = chosen;
        use._inMapData = brain.Read?.InMap;
        var guid = owner.Guid.ToString();
        if (logged.Add(guid + "|start|" + foe.Guid.ToString()))
            GroupAiPolicy.Log(GroupAiRoleRules.AsleepStartLine(guid, foe.Guid.ToString(), CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        return true;
    }
}

// The start of every skill in the game's behaviour tree. Without a start the step ends as after a skill the game itself refuses there.
// After every other prefix of this method: the bow's and the skills' reach pair theirs with a finalizer.
[HarmonyPatch(typeof(UseSkill), nameof(UseSkill.OnStart))]
internal static class GroupAiAsleepStartPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static bool Prefix(UseSkill __instance)
    {
        try { return !GroupAiAsleep.HoldsStart(__instance); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ASLEEP_START_FAILED: " + ex.Message);
            return true;
        }
    }
}

// After every other choice of the skill, the group AI's, the player's places and the game's own.
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideSkill")]
internal static class GroupAiAsleepSkillPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(DecidePlayerCombatBehaviour __instance, ref ActiveSkill_Base __result)
    {
        try { __result = GroupAiAsleep.Skill(__instance, __result) ?? __result; }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ASLEEP_SKILL_FAILED: " + ex.Message);
        }
    }
}

// After every other choice of the target.
[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideTarget")]
internal static class GroupAiAsleepTargetPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, ref IEntity __result)
    {
        try { __result = GroupAiAsleep.Target(__instance, skill, __result); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ASLEEP_TARGET_FAILED: " + ex.Message);
        }
    }
}
