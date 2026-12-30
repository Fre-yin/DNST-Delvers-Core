using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

// The beginning of a fight of the formation: until the group has contact the main tank takes enemies on itself from its place, and the damage
// dealers that strike the next cell stay on theirs (GroupAiOpeningRules).
internal static class GroupAiOpening
{
    private static readonly HashSet<string> logged = new(StringComparer.Ordinal);
    private static bool opening;
    private static float since;

    internal static void Reset()
    {
        opening = false;
        logged.Clear();
    }

    internal static void Look(List<UnitEntity> party, bool fight, bool starts, float now)
    {
        if (starts)
        {
            Reset();
            opening = true;
            since = now;
        }
        if (!fight) Reset();
        if (!opening || GroupAiOpeningRules.Over(HasContact(party), now - since) is not { } why) return;
        opening = false;
        Log(why, null, null);
    }

    private static bool HasContact(List<UnitEntity> party)
    {
        if (CoreGame.InMap is not { } inMap) return false;
        foreach (var foe in CoreGame.MapUnits())
        {
            if (!Fights(foe)) continue;
            foreach (var member in party)
                if (!member.IsDead && DistanceTo(inMap, member, foe.Cast<IEntity>()) <= GroupAiOpeningRules.ContactCells) return true;
        }
        return false;
    }

    private static bool Fights(UnitEntity foe)
        => foe != null && !foe.IsDead && foe.Faction == FactionType.Enemy && !GroupAiBandits.IsDowned(foe)
           && CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;

    private static int DistanceTo(IInMapDataSupplier inMap, UnitEntity unit, IEntity foe)
    {
        var from = inMap.GetLogicalPosition(unit.Guid);
        return GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe));
    }

    // Whether this member lets the tank go first now.
    internal static bool Waits(UnitEntity unit)
    {
        if (!opening || unit == null || unit.Faction != FactionType.Player || !GroupAiFormation.Fights) return false;
        var guid = unit.Guid.ToString();
        return GroupAiOpeningRules.Waits(opening, GroupAiMainTank.Current != null, GroupAiRoles.PlayerOf(guid) == TacticalRole.Damage, GroupAiRoleMoves.StrikesFromAfar(unit),
            GroupAiFormation.Keeps(unit) && !GroupAiStance.PlayerQuiet(guid), CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null, GroupAiSecondTank.RescueFoe(guid) != null);
    }

    // After every other choice of the target: with no enemy in the next cell a waiting member does nothing to them.
    internal static void HoldBack(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, IEntity target)
    {
        var owner = decide?._owner;
        var inMap = decide?._inMapData;
        if (inMap == null || skill?.AffectTarget is not (AffectTarget.SingleHostile or AffectTarget.MultipleHostile) || GroupAiEmptyMove.Marked(decide) || !Waits(owner)) return;
        // Without a target the game attacks the nearest enemy.
        var foe = (target ?? CombatUtility.GetClosestSingleEnemy(owner.Cast<IEntity>(), inMap))?.TryCast<UnitEntity>();
        if (foe == null || foe.Faction != FactionType.Enemy || !GroupAiOpeningRules.HoldsBack(true, DistanceTo(inMap, owner, foe.Cast<IEntity>()))) return;
        GroupAiEmptyMove.Mark(decide, "opening");
        if (logged.Add(owner.Guid.ToString())) Log("wait", owner.Guid.ToString(), foe.Guid.ToString());
    }

    // The main tank's taunt from afar, from where it stands. Null outside the beginning, for every other member and with nobody in range.
    internal static GroupAiPolicy.Choice Taunt(GroupAiSituation s)
    {
        if (!opening || !GroupAiFormation.Fights || GroupAiMainTank.Current != s.Guid || GroupAiStance.PlayerQuiet(s.Guid)) return null;
        // A mod's attack on several enemies comes first. One on a boss alone would pull the tank to it.
        if (TankAdvice.At(s, DelversTankOrderRank.Attack) is { Target: not null } several && (TankAdvice.TurnsSeveral(s) || several.Target.Guid.ToString() != s.Boss?.Guid.ToString()))
        {
            Log("several", s.Guid, several.Target?.Guid.ToString());
            return several;
        }
        if (s.Find(GroupAiRoleRules.ProvokeSkill) is not { Free: true, Data: not null } provoke) return null;
        var foes = new List<GroupAiOpeningRules.Foe>();
        foreach (var enemy in s.Enemies)
            if (GroupAiChase.MayAim(s, enemy.Guid))
                foes.Add(new GroupAiOpeningRules.Foe(enemy.Guid, enemy.Reach, Fights(enemy.Unit), GroupAiMainTank.TargetOf(enemy.Unit) == s.Guid, GroupAiBandits.TauntWouldBreak(enemy.Unit)));
        if (GroupAiOpeningRules.Provoked(foes, Math.Max(1, provoke.Data.Range)) is not { } id) return null;
        Log("provoke", s.Guid, id);
        return new GroupAiPolicy.Choice { Skill = provoke.Key, Target = s.Enemies.Find(enemy => enemy.Guid == id).Unit.Cast<IEntity>(), Rule = "tank-opening-provoke" };
    }

    private static void Log(string action, string unit, string foe)
        => GroupAiPolicy.Log(GroupAiOpeningRules.Line(action, unit, foe, GameClock.Now - since, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}

[HarmonyPatch(typeof(DecidePlayerCombatBehaviour), "DecideTarget")]
internal static class GroupAiOpeningTargetPatch
{
    private static int failures;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(DecidePlayerCombatBehaviour __instance, ActiveSkill_Base skill, IEntity __result)
    {
        try { GroupAiOpening.HoldBack(__instance, skill, __result); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_OPENING_FAILED: " + ex.Message);
        }
    }
}
