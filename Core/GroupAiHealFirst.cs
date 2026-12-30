using HarmonyLib;
using UnityEngine;
#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using UseSkill = global::Refactor.Task.UseSkill;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using UseSkill = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

// The game side of GroupAiHealFirstRules, with the group AI. The game carries a chosen strike to its end, the walk to its target included,
// and the healer chooses again only afterwards. A strike that has begun runs through.
internal static class GroupAiHealFirst
{
    // How often the walks are looked at.
    private const long LookTicks = 6;

    private static readonly HealFirstTurns turns = new();
    // Healers whose step back waits for the heal in the running decision.
    private static readonly HashSet<string> waiting = new(StringComparer.Ordinal);
    private static long lookedAt;

    internal static void Reset()
    {
        turns.Clear();
        waiting.Clear();
        lookedAt = 0;
    }

    // A new decision of the member begins.
    internal static void Begin(string guid)
    {
        waiting.Remove(guid);
        turns.Chose(guid);
    }

    // Before the healer steps back: true when somebody in reach is healed first. The choice that follows is looked at in StepsBack.
    internal static bool StepWaits(GroupAiSituation s)
    {
        if (Member(s.Owner, TacticalFormation.MapMembers(), s.Self.Position, s.InMap, inNeed: true) is not { } member) return false;
        waiting.Add(s.Guid);
        Log(s.Guid, GroupAiHealFirstRules.Step, member, null, null);
        return true;
    }

    // The choice brought no heal, such as a seed without a cell: the healer steps back after all. True when it went.
    internal static bool StepsBack(GroupAiSituation s, string skill, string lastRule, bool role = false)
    {
        if (!waiting.Remove(s.Guid) || GroupAiHealFirstRules.Rescues(skill, role) || !GroupAiStance.TryMove(s, lastRule, late: true)) return false;
        Log(s.Guid, GroupAiHealFirstRules.Back, null, skill, null);
        return true;
    }

    // The member the unit would heal first and gets to from where it stands with a heal that is ready; null for none. inNeed: also one with a
    // deadly wound or a body part gone, whatever its health.
    internal static UnitEntity Member(UnitEntity unit, List<UnitEntity> party, Vector2Int at, IInMapDataSupplier inMap, bool inNeed)
    {
        if (inMap == null || CoreGame.Component<SkillComponent>(unit.Cast<IEntity>()) is not { } skills) return null;
        var cooling = skills.HasGlobalCooldown();
        var reach = -1;
        foreach (var key in GroupAiMainTank.BarOf(unit))
            if ((key == GroupAiHealerSeedRules.SeedSkill || GroupAiRules.HealSkills.Contains(key)) && (!cooling || LifebloomRules.SkipsGlobalCooldown(key))
                && GroupAiHandPlace.Ready(unit, skills, key) is { } data) reach = Math.Max(reach, data.Range);
        if (reach < 0) return null;
        var support = GroupAiRoles.PlayerOf(CoreGame.GuidOf(unit).ToString("D")) == TacticalRole.Support;
        return party.Find(member => !member.IsDead && GroupAiSituation.Distance(at, inMap.GetLogicalPosition(member.Guid)) <= reach
            && (Urgent(member, support) || (inNeed && GroupAiStance.Emergency(member))));
    }

    private static bool Urgent(UnitEntity member, bool support)
    {
        var share = GroupAiSituation.ShareOf(member);
        return support ? GroupAiRoleRules.Critical(GroupAiLow.Share(member, share, LowLine.Critical), GroupAiFormation.Lying(member))
            : GroupAiLow.Share(member, share, LowLine.Emergency) < GroupAiRules.EmergencyShare;
    }

    // The walk to a strike that has not begun ends as soon as somebody in reach is to be healed first.
    internal static void OnGameTick(long tick)
    {
        if (!GroupAiSettings.Enabled || (tick >= lookedAt && tick - lookedAt < LookTicks)) return;
        lookedAt = tick;
        foreach (var unit in TacticalFormation.MapMembers())
        {
            if (unit.IsDead || GroupAiRoles.Known(unit.Guid.ToString()) != GroupAiRole.Heal || GroupAiMoveWatch.Holds(unit)) continue;
            var brain = GroupAiPlayerAction.Brain(unit);
            if (brain?.GetTask()?.TryCast<ActCombatBehaviourTask>() is not { TargetEntity: not null } attack || attack.Skill == null || brain.HasActiveExecution()) continue;
            if (GiveWay(unit, attack.Skill, brain.HasInputTask(), brain.Read?.InMap, GroupAiHealFirstRules.Walk, underWay: true)) brain.InterruptActions(false, false, true);
        }
    }

    // At the game's step toward the target of the chosen strike: true when it goes no further and the healer chooses again.
    internal static bool EndsWalk(UnitEntity unit, ActCombatBehaviourTask task)
    {
        if (!GroupAiSettings.Enabled || unit.Faction != FactionType.Player || task is not { Skill: not null, TargetEntity: not null }
            || GroupAiRoles.Known(unit.Guid.ToString()) != GroupAiRole.Heal) return false;
        var brain = GroupAiPlayerAction.Brain(unit);
        return brain != null && !brain.HasActiveExecution() && GiveWay(unit, task.Skill, brain.HasInputTask(), brain.Read?.InMap, GroupAiHealFirstRules.Walk, underWay: false);
    }

    // The same at the start of the strike. True when it does not start and the member chooses again.
    internal static bool HoldsStart(UseSkill use)
    {
        if (!GroupAiSettings.Enabled) return false;
        var brain = use?.EntityBrain?.Value;
        var unit = brain?.Owner?.TryCast<UnitEntity>();
        if (unit == null || unit.Faction != FactionType.Player || GroupAiRoles.Known(unit.Guid.ToString()) != GroupAiRole.Heal) return false;
        var context = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatBehaviour();
        var inMap = brain.Read?.InMap;
        if (context?.Publisher?.TryCast<ActiveSkill_Base>() is not { } skill || !GiveWay(unit, skill, brain.HasInputTask(), inMap, GroupAiHealFirstRules.Strike, underWay: false)) return false;
        // The game's end of the step reads both.
        use._context = context;
        use._inMapData = inMap;
        return true;
    }

    private static bool GiveWay(UnitEntity unit, ActiveSkill_Base skill, bool input, IInMapDataSupplier inMap, string gave, bool underWay)
    {
        var guid = unit.Guid.ToString();
        var now = GameClock.Now;
        if (inMap == null || turns.At(guid, underWay, now) is not { } at) return false;
        var led = unit.Faction == FactionType.Player && string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>())) && !GroupAiExcluded.Has(guid) && GroupAiGate.OpenFor(unit);
        var ordered = input || GroupAiPlayerHand.Steers(unit) || GroupAiChase.HasOrder(CoreGame.GuidOf(unit)) || GroupAiChase.OrderedBuilding(unit) != null
            || CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null;
        if (!GroupAiHealFirstRules.GivesWay(led, ordered, false, skill.Key, skill.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile)
            || Member(unit, TacticalFormation.MapMembers(), inMap.GetLogicalPosition(unit.Guid), inMap, inNeed: true) is not { } member) return false;
        turns.Took(guid, at, now);
        Log(guid, gave, member, skill.Key, at);
        return true;
    }

    private static void Log(string unit, string gave, UnitEntity member, string skill, string at)
        => GroupAiPolicy.Log(GroupAiHealFirstRules.Line(unit, gave, member?.Guid.ToString(), member == null ? 0f : GroupAiSituation.ShareOf(member), skill, at,
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}

// The start of every skill in the game's behaviour tree. Without a start the step ends as after a skill the game itself refuses there.
[HarmonyPatch(typeof(UseSkill), nameof(UseSkill.OnStart))]
internal static class GroupAiHealFirstStartPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static bool Prefix(UseSkill __instance, bool __runOriginal)
    {
        if (!__runOriginal) return true;
        try { return !GroupAiHealFirst.HoldsStart(__instance); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_HEAL_FIRST_FAILED: " + ex.Message);
            return true;
        }
    }
}
