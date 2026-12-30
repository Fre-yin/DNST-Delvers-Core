using HarmonyLib;
using UnityEngine;
#if BEPINEX
using CombatPattern = global::Refactor.Combat.CombatPattern;
using DecideNonPlayerCombatBehaviour = global::Refactor.Task.DecideNonPlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
#else
using CombatPattern = Il2CppRefactor.Combat.CombatPattern;
using DecideNonPlayerCombatBehaviour = Il2CppRefactor.Task.DecideNonPlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;

// SilencedEnemyRules in the game. Every pattern takes its skills from CombatPattern.UseSkillTo, which does not know the unit;
// DecideNonPlayerCombatBehaviour.OnUpdate, the only way to a pattern in a fight, does. The game's own silence changes nothing here.
internal static class SilencedEnemies
{
    internal sealed class Watched
    {
        internal UnitEntity Unit;
        internal string Wanted;
        internal float Since;
        internal bool Silenced;
        internal Vector2Int Cell;
        internal readonly SilencedIdle Idle = new();
    }

    // The silence comes a step after the break; a unit it never reached is forgotten.
    private const float SilenceComesWithin = 2f;

    private static readonly Dictionary<string, Watched> watched = new(StringComparer.Ordinal);
    private static readonly List<string> done = new();
    private static DecideNonPlayerCombatBehaviour deciding;
    private static int lines, idleLines;

    internal static void Reset()
    {
        watched.Clear();
        deciding = null;
        lines = idleLines = 0;
    }

    internal static void Begin(DecideNonPlayerCombatBehaviour node) => deciding = node;

    internal static void End() => deciding = null;

    internal static bool IsSilenced(UnitEntity unit) => CoreGame.Affecters(unit)?.Has(EnemyAbilityRules.SilenceKey) == true;

    // The basic attack in place of the skill; null leaves the pattern's choice.
    internal static CombatPattern.CombatBehaviour Replace(CombatPattern pattern, string skill, ICombatTargetSelector target)
    {
        var unit = deciding?.EntityBrain?.Value?.Owner?.TryCast<UnitEntity>();
        if (unit == null || !IsSilenced(unit)) return null;
        if (Watch(unit) is { } entry) entry.Wanted = skill;
        var data = DataSheetManager.Instance?.GetSkillData(skill);
        if (data == null) return null;
        var basic = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill();
        var answer = SilencedEnemyRules.Choose(unit.Faction != FactionType.Player, true, skill, data.IsBasicAttackSkill || data.SkillType == SkillType.Item, basic,
            pattern.GetIl2CppType().Name);
        if (answer == SilencedEnemyRules.Answer.Keep) return null;
        if (lines++ < SilencedEnemyRules.LogCap)
            DelversHost.Info(SilencedEnemyRules.Line(unit.Guid.ToString(), unit.Key, skill, basic, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        if (answer == SilencedEnemyRules.Answer.NoBasic) return null;
        var keeps = target != null && SilencedEnemyRules.KeepsTarget(data.TargetType == TargetType.EntityTarget, CombatDataManager.Instance?.GetActiveSkillData(skill)?.IsAllyTarget() != false);
        return pattern.BasicAttackTo(keeps ? target : EntityTargetSelector.ClosestHostile().Cast<ICombatTargetSelector>());
    }

    // An enemy about to be silenced, or silenced already, is looked at every tick until the silence is over.
    internal static Watched Watch(UnitEntity unit)
    {
        if (unit == null || unit.Faction == FactionType.Player) return null;
        var guid = unit.Guid.ToString();
        if (!watched.TryGetValue(guid, out var entry)) watched[guid] = entry = new Watched { Unit = unit };
        entry.Since = GameClock.Now;
        return entry;
    }

    internal static void OnGameTick()
    {
        if (watched.Count == 0) return;
        var now = GameClock.Now;
        done.Clear();
        foreach (var pair in watched)
            if (!Look(pair.Key, pair.Value, now)) done.Add(pair.Key);
        foreach (var guid in done) watched.Remove(guid);
    }

    // False when there is nothing more to watch.
    private static bool Look(string guid, Watched entry, float now)
    {
        var unit = entry.Unit;
        if (unit.IsDead) return false;
        if (!IsSilenced(unit)) return !entry.Silenced && now - entry.Since <= SilenceComesWithin;
        entry.Silenced = true;
        var running = SkillBreak.Running(unit, out var map, out _);
        if (CoreGame.InMapOf(map) is not { } inMap) return false;
        var cell = inMap.GetLogicalPosition(unit.Guid);
        var moved = cell != entry.Cell;
        entry.Cell = cell;
        var target = running != null || moved || GroupAiMoveWatch.IsHeld(unit) ? null : InReach(unit, map, inMap);
        if (entry.Idle.Step(now, target != null) && idleLines++ < SilencedEnemyRules.LogCap)
            DelversHost.Info(SilencedEnemyRules.IdleLine(guid, unit.Key, entry.Wanted, target.Guid.ToString(), entry.Idle.Seconds(now), CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        return true;
    }

    // Its combat target when the basic attack reaches it, else a party member it reaches.
    private static UnitEntity InReach(UnitEntity unit, MapType map, IInMapDataSupplier inMap)
    {
        var entity = unit.Cast<IEntity>();
        var basic = CoreGame.Component<SkillComponent>(entity)?.GetBasicAttackSkill();
        var range = string.IsNullOrEmpty(basic) ? 1 : DataSheetManager.Instance?.GetSkillData(basic)?.Range ?? 1;
        bool Reaches(UnitEntity foe)
        {
            var at = inMap.GetLogicalPosition(foe.Guid);
            var from = GroupAiFormation.NearestCell(inMap, at, entity);
            return GroupAiRules.Distance(from.x, from.y, at.x, at.y) <= range;
        }
        var target = CoreGame.Component<CombatInfoComponent>(entity)?.GetCombatTarget()?.TryCast<UnitEntity>();
        if (target != null && !target.IsDead && Reaches(target)) return target;
        foreach (var member in CoreGame.PlayerUnits(map, false))
            if (!TacticalFormation.IsDown(member) && Reaches(member)) return member;
        return null;
    }
}

[HarmonyPatch(typeof(DecideNonPlayerCombatBehaviour), "OnUpdate")]
internal static class SilencedEnemyDecisionPatch
{
    private static void Prefix(DecideNonPlayerCombatBehaviour __instance) => SilencedEnemies.Begin(__instance);

    private static void Postfix() => SilencedEnemies.End();
}

// Arguments bound by name.
[HarmonyPatch(typeof(CombatPattern), "UseSkillTo")]
internal static class SilencedEnemySkillPatch
{
    private static bool Prefix(CombatPattern __instance, string skillKey, ICombatTargetSelector targetSelector, ref CombatPattern.CombatBehaviour __result)
    {
        try
        {
            if (SilencedEnemies.Replace(__instance, skillKey, targetSelector) is not { } basic) return true;
            __result = basic;
            return false;
        }
        catch (Exception ex)
        {
            ApocalypseHooks.Report("silenced-enemy", ex);
            return true;
        }
    }
}
