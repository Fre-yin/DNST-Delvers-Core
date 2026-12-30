using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using UseSkill = global::Refactor.Task.UseSkill;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using UseSkill = Il2CppRefactor.Task.UseSkill;
#endif

namespace DungeonSettlersDelvers.Core;

// A second tank fights by the role damage (GroupAiMainTank) and taunts nobody. Only when an enemy is on a member with the role damage or
// support and the main tank cannot taunt it now, it steps in (GroupAiSecondTankRules).
internal static class GroupAiSecondTank
{
    // second tank guid -> the enemy it takes off a member, and that member.
    private static readonly Dictionary<string, (string Foe, string Victim)> rescues = new(StringComparer.Ordinal);

    // second tank guid -> the enemy of the rescue a chosen strike already gave way for, once in each rescue.
    private static readonly Dictionary<string, string> gaveWay = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        rescues.Clear();
        gaveWay.Clear();
    }

    private static bool End(string guid)
    {
        gaveWay.Remove(guid);
        return rescues.Remove(guid);
    }

    internal static bool KeepsShieldUp(UnitEntity unit, string skill, float share)
    {
        if (unit == null || skill != GroupAiSecondTankRules.ShieldUpSkill) return false;
        var guid = unit.Guid.ToString();
        return GroupAiSecondTankRules.ShieldsUp(skill, GroupAiMainTank.IsSecond(guid), share, () => Attacked(guid));
    }

    private static bool Attacked(string guid)
    {
        foreach (var foe in CoreGame.MapUnits())
            if (foe != null && !foe.IsDead && foe.Faction == FactionType.Enemy && (GroupAiMainTank.TargetOf(foe) == guid || GroupAiPartyHits.HitWithin(guid, foe.Guid.ToString()))) return true;
        return false;
    }

    // The enemy the second tank goes for on foot, null for none.
    internal static string RescueFoe(string unit) => rescues.TryGetValue(unit, out var rescue) && GroupAiMainTank.IsSecond(unit) ? rescue.Foe : null;

    // Whether the enemy of the rescue is still on a member with the role damage or support. The rescue itself is read only with each look.
    private static bool Endangers(UnitEntity foe) => GroupAiMainTank.TargetOf(foe) is { } target && GroupAiRoles.ChosenOf(target) is TacticalRole.Damage or TacticalRole.Support;

    // Whether its own skills wait, because it is to taunt an enemy off a member and can do so now or soon. The player goes first.
    internal static bool HoldsSkills(UnitEntity unit)
    {
        if (rescues.Count == 0 || unit == null || RescueFoe(unit.Guid.ToString()) is not { } id || GroupAiStance.PlayerQuiet(unit.Guid.ToString())
            || GroupAiChase.HasOrder(CoreGame.GuidOf(unit)) || CoreGame.InMap is not { } inMap) return false;
        var foe = CoreGame.MapUnits().FirstOrDefault(enemy => enemy != null && enemy.Guid.ToString() == id);
        if (foe == null || !Endangers(foe) || CoreGame.Component<SkillComponent>(unit.Cast<IEntity>()) is not { } skills) return false;
        foreach (var key in GroupAiMainTank.BarOf(unit))
            if (IsTaunt(key) && GroupAiSecondTankRules.TauntSoon(skills.GetAutoSkillData(key),
                    Passes(unit, key, key == GroupAiCounterTank.TauntSkill ? unit : foe, inMap), skills.HasCooldown(key) ? skills.GetCooldown(key) : 0f)) return true;
        return false;
    }

    // A second tank whose formation is switched off fights as in the game without the group AI.
    private static bool Acts(string unit) => GroupAiMainTank.IsSecond(unit) && GroupAiRoles.PlayerOf(unit) == TacticalRole.Damage;

    internal static bool Heals(string unit) => GroupAiSecondTankRules.Heals(Acts(unit), GroupAiRoles.KitOf(unit));

    internal static bool MayTaunt(IEntity unit, IEntity foe)
    {
        if (unit == null || foe == null) return true;
        var guid = unit.Guid.ToString();
        var second = Acts(guid);
        return GroupAiSecondTankRules.MayTaunt(second, second && RescueFoe(guid) == foe.Guid.ToString(), second && GroupAiChase.Ordered(unit.TryCast<UnitEntity>(), foe));
    }

    // With each look of the formation, before the members' ways are read.
    internal static void Look(List<UnitEntity> party, bool fight)
    {
        if (!fight) Reset();
        foreach (var unit in party)
            if (fight && Acts(unit.Guid.ToString())) Read(unit, party);
            else End(unit.Guid.ToString());
    }

    private static void Read(UnitEntity unit, List<UnitEntity> party)
    {
        var guid = unit.Guid.ToString();
        var known = rescues.TryGetValue(guid, out var before);
        var attacks = new List<GroupAiSecondTankRules.Attack>();
        var victims = new Dictionary<string, string>(StringComparer.Ordinal);
        if (CoreGame.InMap is { } inMap && !GroupAiChase.HasOrder(CoreGame.GuidOf(unit)) && !GroupAiStance.PlayerQuiet(guid) && (!GroupAiFormation.PlacedByHand(CoreGame.GuidOf(unit)) || GroupAiHandPlace.MayRescue(unit)))
        {
            var main = GroupAiMainTank.Unit;
            var from = inMap.GetLogicalPosition(unit.Guid);
            foreach (var foe in CoreGame.MapUnits())
            {
                if (GroupAiMainTank.TargetOf(foe) is not { } target || GroupAiBandits.TauntWouldBreak(foe)) continue;
                var victim = party.Find(member => member.Guid.ToString() == target);
                if (victim == null || GroupAiRoles.ChosenOf(target) is not (TacticalRole.Damage or TacticalRole.Support)) continue;
                var id = foe.Guid.ToString();
                victims[id] = target;
                attacks.Add(new GroupAiSecondTankRules.Attack
                {
                    Foe = id,
                    VictimShare = GroupAiSituation.ShareOf(victim),
                    Distance = GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())),
                    MainTaunts = MainTaunts(main, foe, inMap)
                });
            }
        }
        if (GroupAiSecondTankRules.Pick(attacks, known ? before.Foe : null) is not { } pick)
        {
            if (End(guid)) Log(guid, "done", before.Foe, before.Victim);
            return;
        }
        rescues[guid] = (pick.Foe, victims[pick.Foe]);
        if (!known || before.Foe != pick.Foe) Log(guid, "rescue", pick.Foe, victims[pick.Foe]);
    }

    // Whether the main tank's own Provoke or Guardian's Taunt takes this enemy now or in a moment.
    internal static bool MainTaunts(UnitEntity main, UnitEntity foe, IInMapDataSupplier inMap)
    {
        if (main == null) return false;
        var guid = main.Guid.ToString();
        var acts = GroupAiRoles.PlayerOf(guid) == TacticalRole.Tank && GroupAiGate.OpenFor(main) && !GroupAiStance.PlayerQuiet(guid) && !GroupAiMoveWatch.IsStunned(main)
            && !GroupAiChase.HasOrder(CoreGame.GuidOf(main));
        if (!acts || CoreGame.Component<SkillComponent>(main.Cast<IEntity>()) is not { } skills) return false;
        var globalLeft = skills.HasGlobalCooldown() ? skills.GetGlobalCooldown() : 0f;
        foreach (var key in GroupAiMainTank.BarOf(main))
            if (IsTaunt(key) && GroupAiSecondTankRules.MainTaunts(acts, Takes(main, skills, key, foe, inMap), globalLeft)) return true;
        return false;
    }

    // Whether a second tank takes this enemy off the member it attacks: it stands beside it, is on its way to it, or taunts it now.
    internal static bool Helps(UnitEntity foe, IInMapDataSupplier inMap)
    {
        var id = foe.Guid.ToString();
        foreach (var guid in rescues.Keys)
        {
            if (RescueFoe(guid) != id || CoreGame.FindUnit(Guid.Parse(guid)) is not { IsDead: false } unit) continue;
            var from = inMap.GetLogicalPosition(unit.Guid);
            if (GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())) <= 1 || GroupAiRoleMoves.RoamsTo(unit, foe)
                || TauntsNow(unit, foe, inMap)) return true;
        }
        return false;
    }

    private static bool IsTaunt(string key) => key is GroupAiRoleRules.ProvokeSkill or GroupAiCounterTank.TauntSkill;

    private static bool InTaunt(UnityEngine.Vector2Int from, UnityEngine.Vector2Int at, int radius)
        => GroupAiRules.Manhattan(from.x, from.y, at.x, at.y) <= GroupAiReachRules.TauntReach(radius);

    // Whether this taunt of the tank reaches the enemy from where the tank stands and is ready but for the global cooldown.
    private static bool Takes(UnitEntity tank, SkillComponent skills, string key, UnitEntity foe, IInMapDataSupplier inMap)
    {
        if (GroupAiRoles.Sheet(key) is not { } data) return false;
        var from = inMap.GetLogicalPosition(tank.Guid);
        var area = key == GroupAiCounterTank.TauntSkill;
        var reaches = area ? InTaunt(from, inMap.GetLogicalPosition(foe.Guid), data.AreaRadius)
            : GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())) <= Math.Max(1, data.Range);
        return reaches && !skills.HasCooldown(key) && skills.GetAutoSkillData(key) && Passes(tank, key, area ? tank : foe, inMap);
    }

    // The same choice as Taunt(), asked between two decisions.
    private static bool TauntsNow(UnitEntity unit, UnitEntity foe, IInMapDataSupplier inMap)
    {
        if (CoreGame.Component<SkillComponent>(unit.Cast<IEntity>()) is not { } skills || skills.HasGlobalCooldown()) return false;
        var ready = GroupAiMainTank.BarOf(unit).Where(key => IsTaunt(key) && Takes(unit, skills, key, foe, inMap)).ToList();
        if (ready.Count == 0) return false;
        var radius = GroupAiRoles.Sheet(GroupAiCounterTank.TauntSkill)?.AreaRadius ?? 0;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var takesFromMain = CoreGame.MapUnits().Any(enemy => enemy != null && !enemy.IsDead && enemy.Faction == FactionType.Enemy
            && InTaunt(from, inMap.GetLogicalPosition(enemy.Guid), radius) && GroupAiMainTank.TargetOf(enemy) == GroupAiMainTank.Current);
        return GroupAiSecondTankRules.Rescue(ready.Contains(GroupAiRoleRules.ProvokeSkill), ready.Contains(GroupAiCounterTank.TauntSkill), takesFromMain) != GroupAiSecondTankRules.Step.Walk;
    }

    // A strike chosen before the rescue waits in the member while it walks up and would start before its taunt. True when it does not
    // start and the member chooses again; one that has begun runs to its end. An order of the player starts.
    internal static bool HoldsStart(UseSkill use)
    {
        if (rescues.Count == 0) return false;
        var brain = use?.EntityBrain?.Value;
        var unit = brain?.Owner?.TryCast<UnitEntity>();
        if (unit == null) return false;
        var guid = unit.Guid.ToString();
        if (RescueFoe(guid) is not { } id || (gaveWay.TryGetValue(guid, out var before) && before == id)) return false;
        var context = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatBehaviour();
        var skill = context?.Publisher?.TryCast<ActiveSkill_Base>();
        if (skill?.AffectTarget is not (AffectTarget.SingleHostile or AffectTarget.MultipleHostile) || IsTaunt(skill.Key)) return false;
        if (brain.HasInputTask() || GroupAiExcluded.Has(guid) || !GroupAiGate.OpenFor(unit) || GroupAiStance.PlayerQuiet(guid) || GroupAiChase.HasOrder(CoreGame.GuidOf(unit))) return false;
        var inMap = brain.Read?.InMap;
        var foe = CoreGame.MapUnits().FirstOrDefault(enemy => enemy != null && enemy.Guid.ToString() == id);
        if (inMap == null || foe == null || !Endangers(foe) || !TauntsNow(unit, foe, inMap)) return false;
        // The game's end of the step reads both.
        use._context = context;
        use._inMapData = inMap;
        gaveWay[guid] = id;
        Log(guid, "wait", id, rescues[guid].Victim);
        return true;
    }

    // The game's own check of the use, its cooldowns left out.
    private static bool Passes(UnitEntity user, string key, UnitEntity target, IInMapDataSupplier inMap)
    {
        if (CombatDataManager.Instance?.GetActiveSkillData(key) is not { } skill) return false;
        var context = SkillExecutionContext.Convert(skill.Cast<IExecutionPublisher>(), user.Cast<IEntity>(), target.Cast<IEntity>(), null);
        return skill.CheckForUseSkill(inMap, context, execeptCooldown: true) == ExecutionCheckResult.Successed;
    }

    // The taunt of the rescue at a decision of the second tank, null while it goes on foot or has nobody to help.
    internal static GroupAiPolicy.Choice Taunt(GroupAiSituation s)
    {
        if (RescueFoe(s.Guid) is not { } id || s.Enemies.Find(enemy => enemy.Guid == id) is not { } foe || !Endangers(foe.Unit) || GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var single = s.Find(GroupAiRoleRules.ProvokeSkill);
        var area = s.Find(GroupAiCounterTank.TauntSkill);
        var reach = area is { Free: true, Data: not null } ? GroupAiReachRules.TauntReach(area.Data.AreaRadius) : 0;
        bool Within(GroupAiSituation.Figure enemy) => GroupAiRules.Manhattan(s.Self.Position.x, s.Self.Position.y, enemy.Position.x, enemy.Position.y) <= reach;
        var main = GroupAiMainTank.Current;
        var step = GroupAiSecondTankRules.Rescue(single is { Free: true, Data: not null } && foe.Reach <= Math.Max(1, single.Data.Range) && GroupAiChase.MayAim(s, foe.Guid),
            reach > 0 && Within(foe), s.Enemies.Exists(enemy => Within(enemy) && GroupAiMainTank.TargetOf(enemy.Unit) == main));
        if (step == GroupAiSecondTankRules.Step.Walk) return null;
        Log(s.Guid, step == GroupAiSecondTankRules.Step.Single ? "provoke" : "taunt", id, rescues[s.Guid].Victim);
        return step == GroupAiSecondTankRules.Step.Single
            ? new GroupAiPolicy.Choice { Skill = single.Key, Target = foe.Unit.Cast<IEntity>(), Rule = "second-rescue-provoke" }
            : new GroupAiPolicy.Choice { Skill = area.Key, Target = null, Rule = "second-rescue-taunt" };
    }

    private static void Log(string unit, string action, string foe, string victim)
        => GroupAiPolicy.Log(GroupAiSecondTankRules.Line(unit, action, foe, victim, GroupAiMainTank.Current, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}

// The start of every skill in the game's behaviour tree. Without a start the step ends as after a skill the game itself refuses there.
[HarmonyPatch(typeof(UseSkill), nameof(UseSkill.OnStart))]
internal static class GroupAiSecondTankStartPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static bool Prefix(UseSkill __instance, bool __runOriginal)
    {
        if (!__runOriginal) return true;
        try { return !GroupAiSecondTank.HoldsStart(__instance); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_SECOND_TANK_START_FAILED: " + ex.Message);
            return true;
        }
    }
}
