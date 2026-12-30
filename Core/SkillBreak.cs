#if BEPINEX
using LockState = global::Refactor.LockState;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DamageType = global::Refactor.Combat.DamageType;
using SequenceType = global::Refactor.Combat.ExecutionProcess.SequenceType;
#else
using LockState = Il2CppRefactor.LockState;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DamageType = Il2CppRefactor.Combat.DamageType;
using SequenceType = Il2CppRefactor.Combat.ExecutionProcess.SequenceType;
#endif

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // Core's silence, an effect for units of either side: no skill but the basic attack. It does not end a skill already under way,
    // BreakSkill does. Since API 1.19.0.
    public const string SilenceEffectKey = EnemyAbilityRules.SilenceKey;

    // The seconds of the running campaign's clock; it stands still while the game is paused. Since API 1.19.0.
    public static float GameSeconds => GameClock.Now;

    // Ends the skill the unit is using, the way the game's stun ends it: every skill silence keeps a unit from using, so no basic attack
    // and no item. Since API 1.26.0 also one that takes effect already, a channel or further shots and waves; what is in the world by
    // then stays. False when there is none, when its effect is over, when it takes effect and needs its last step, or when nothing stops
    // it. Since API 1.34.0 also a magical basic attack with a long preparation while it is being prepared; the unit may begin it anew at
    // once. Since API 1.19.0.
    public static bool BreakSkill(IEntity unit)
    {
        var target = unit?.TryCast<UnitEntity>();
        if (target == null) return false;
        SilencedEnemies.Watch(target);
        var skill = SkillBreak.RunningSkill(target, out var map, out var phase) ?? SkillBreak.LongBasic(target, out map, out phase);
        if (skill == null) return false;
        if (!SkillBreakRules.CanStop(skill.Key, (int)phase) || SkillProtection.IsUnstoppable(skill.Key))
        {
            DelversHost.Info($"CORE_SKILL_NOT_BROKEN unit={target.Guid} skill={skill.Key} phase={phase}");
            return false;
        }
        if (SkillBreakRules.IsLocked((int)phase)) CoreGame.TickHandler(map)?._taskSystem?.Lock(LockState.None, unit);
        CoreGame.Apply(map, new TaskAbortData(unit).Cast<IApplyData>());
        DelversHost.Info($"CORE_SKILL_BROKEN unit={target.Guid} skill={skill.Key} phase={phase}");
        return true;
    }
}

internal static class SkillBreak
{
    // The skill the unit is using, its basic attack and items left out as silence leaves them; null for none.
    internal static ActiveSkill_Base RunningSkill(UnitEntity unit, out MapType map, out SequenceType phase)
        => Running(unit, out map, out phase) is { IsBasicAttackSkill: false } skill && skill.SkillType != SkillType.Item ? skill : null;

    // The long basic attack the unit is preparing (SkillBreakRules.IsLongBasic); null for none.
    internal static ActiveSkill_Base LongBasic(UnitEntity unit, out MapType map, out SequenceType phase)
        => Running(unit, out map, out phase) is { } skill && SkillBreakRules.CanStopBasic(IsLongBasic(skill.Key), (int)phase) ? skill : null;

    internal static bool IsLongBasic(string key)
        => DataSheetManager.Instance?.GetSkillData(key) is { } data && SkillBreakRules.IsLongBasic(data.IsBasicAttackSkill, data.DamageType == DamageType.Magic, data.StartDelay);

    // Whatever the unit is using, its basic attack and items included.
    internal static ActiveSkill_Base Running(UnitEntity unit, out MapType map, out SequenceType phase)
        => SkillUnderWay.Of(unit, out map, out phase);

    // Whether the unit uses a skill that can still be stopped.
    internal static bool CanBeStopped(UnitEntity unit) => RunningSkill(unit, out _, out var phase) is { } skill && SkillBreakRules.CanStop(skill.Key, (int)phase);
}
