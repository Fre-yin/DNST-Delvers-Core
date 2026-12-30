#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using ExecutionConditionType = global::Refactor.Combat.ExecutionConditionType;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using TargetType = global::Refactor.Combat.TargetType;
using ValidTargetCondition = global::Refactor.Combat.ValidTargetCondition;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using ExecutionConditionType = Il2CppRefactor.Combat.ExecutionConditionType;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using TargetType = Il2CppRefactor.Combat.TargetType;
using ValidTargetCondition = Il2CppRefactor.Combat.ValidTargetCondition;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    // The last steps of every target choice: no target the unit would have to walk into an enemy area for (GroupAiZoneLock); in formation a
    // foe in reach of the member's place (GroupAiFormation); a damage dealer gone to the foes strikes the one it went to
    // (GroupAiRoleMoves), after it went on to an enemy that comes first.
    internal static IEntity FromItsPlace(GroupAiSituation s, ActiveSkill_Base skill, IEntity target, IInMapDataSupplier inMap)
    {
        var owner = s.Owner;
        return StrikeTargetRules.Through(target,
            chosen => GroupAiZoneLock.Retarget(owner.Cast<IEntity>(), skill, chosen, inMap),
            chosen =>
            {
                if (skill != null && !KeepsSeed(owner, skill)) GroupAiRoleMoves.Turn(s, chosen, GroupAiChase.SkillRange(owner, skill.Key));
                return null;
            },
            chosen => GroupAiFormation.Retarget(owner, skill, chosen, inMap),
            chosen => GroupAiRoleMoves.Retarget(owner, chosen, skill));
    }

    private static IEntity NoteOwnTarget(GroupAiSituation s, ActiveSkill_Base skill, IEntity current)
    {
        var own = OwnTarget(s, skill, current);
        if (own != null && own.Guid.ToString() != current?.Guid.ToString())
            Log("CORE_AI_OWN_TARGET unit=" + s.Guid + " skill=" + skill.Key + " target=" + own.Guid + " was=" + (current?.Guid.ToString() ?? "-"));
        return own;
    }

    private static IEntity OwnTarget(GroupAiSituation s, ActiveSkill_Base skill, IEntity current)
    {
        var data = GroupAiRoles.Sheet(skill.Key);
        if (data == null || data.TargetType == TargetType.SelfTarget) return current;
        if (Array.IndexOf(SeedUpgrades, skill.Key) >= 0) return OwnSeed(s, out var seed, out _, out _) ? seed : current;
        // A skill on one kind of building, the sun heart bloom on a solar bloom: the game has looked for it already, and no member can be its target.
        if (ValidTargetCondition.GetRequiredTargetEntityKey(skill.Key) != null) return current;
        if (data.AffectTarget is AffectTarget.SingleAlly or AffectTarget.MultipleAlly)
        {
            var hurt = MostHurtInReach(s, skill, data.Range);
            if (current != null && GroupAiAllySkillRules.OfAnother(DelversSummons.OwnerOf(current), s.Guid)) current = null;
            return hurt == null || GroupAiAllySkillRules.StaysWithGame(skill.Key, hurt.Guid == s.Self.Unit.Guid, s.Self.Share, current != null && current.Guid != s.Self.Unit.Guid)
                ? current : hurt;
        }
        var hostile = skill.Key == SeedSkill || data.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile;
        if (!hostile) return current;
        var onFoe = EnemyFigure(s, current);
        if (skill.Key == SeedSkill && (onFoe == null || !TakesSeed(s, onFoe))) return ClosestInReach(s, data.Range, forSeed: true) ?? current;
        return onFoe != null && !GroupAiChase.Cancelled(s.Self.Unit, current) ? current : ClosestInReach(s, GroupAiChase.SkillRange(s.Owner, skill.Key)) ?? current;
    }

    private static IEntity Reaim(GroupAiSituation s, ActiveSkill_Base skill, IEntity planned)
    {
        var foe = EnemyFigure(s, planned);
        var range = GroupAiChase.SkillRange(s.Owner, skill.Key);
        if (foe == null || !GroupAiChase.Blocks(s.Guid, foe.Guid, foe.Reach, range)) return planned;
        GroupAiSituation.Figure pick = null;
        foreach (var enemy in s.Enemies)
            if (GroupAiChaseRules.InReach(enemy.Reach, range) && !GroupAiChase.Blocks(s.Guid, enemy.Guid, enemy.Reach, range)
                && (skill.Key != SeedSkill || TakesSeed(s, enemy))
                && (pick == null || enemy.Distance < pick.Distance)) pick = enemy;
        if (pick == null) return planned;
        Log("CORE_AI_OWN_TARGET unit=" + s.Guid + " skill=" + skill.Key + " target=" + pick.Guid + " was=" + foe.Guid);
        return pick.Unit.Cast<IEntity>();
    }

    // The most hurt party member the skill reaches, the unit itself included when the skill can be cast on it; of the summons only the
    // unit's own. A critical member that still stands goes before one lying down.
    private static IEntity MostHurtInReach(GroupAiSituation s, ActiveSkill_Base skill, int range)
    {
        var reached = new List<GroupAiSituation.Figure>();
        var shares = new List<float>();
        var caster = -1;
        foreach (var figure in Party(s))
        {
            if (figure.Guid != s.Guid && !InReach(s, figure.Distance, range)) continue;
            if (GroupAiAllySkillRules.OfAnother(DelversSummons.OwnerOf(figure.Unit.Cast<IEntity>()), s.Guid)) continue;
            if (figure.Guid == s.Guid) caster = reached.Count;
            reached.Add(figure);
            shares.Add(figure.Share);
        }
        var pick = GroupAiRules.MostHurt(shares, caster, TakesCaster(s.InMap, s.Self.Unit, skill), i => FallsNext(reached[i]));
        return pick < 0 ? null : reached[pick].Unit.Cast<IEntity>();
    }

    private static readonly Dictionary<string, string> casterAnswers = new(StringComparer.Ordinal);

    // The skill's own condition for the target refuses some skills on the caster, the healing touch for one. CORE_AI_ALLY_SKILL at the
    // first answer for a skill and at every other one.
    internal static bool TakesCaster(IInMapDataSupplier inMap, UnitEntity caster, ActiveSkill_Base skill)
    {
        var self = caster.Cast<IEntity>();
        var context = SkillExecutionContext.Convert(skill.Cast<IExecutionPublisher>(), self, self, null);
        var conditions = skill._beforeActivationConditions;
        var types = new List<int>();
        for (var i = 0; conditions != null && i < conditions.Count; i++) types.Add((int)conditions[i].Type);
        var answer = GroupAiAllySkillRules.Caster(types, (int)ExecutionConditionType.ValidTarget, (int)ExecutionCheckResult.Failed_UnvalidTarget,
            i => (int)conditions[i].Check(inMap, context));
        if (!casterAnswers.TryGetValue(skill.Key, out var last) || last != answer)
        {
            casterAnswers[skill.Key] = answer;
            Log(GroupAiAllySkillRules.Line(skill.Key, answer));
        }
        return answer != GroupAiAllySkillRules.Refused;
    }

    // The nearest enemy this skill reaches; the seed at none in a narrow place.
    internal static IEntity NearestFor(GroupAiSituation s, ActiveSkill_Base skill)
        => ClosestInReach(s, GroupAiChase.SkillRange(s.Owner, skill.Key), forSeed: skill.Key == SeedSkill);

    private static IEntity ClosestInReach(GroupAiSituation s, int range, bool forSeed = false)
    {
        GroupAiSituation.Figure pick = null;
        foreach (var enemy in s.Enemies)
            if (InReach(s, enemy.Reach, range) && (pick == null || enemy.Distance < pick.Distance) && (!forSeed || TakesSeed(s, enemy))) pick = enemy;
        return pick?.Unit.Cast<IEntity>();
    }
}
