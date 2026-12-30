#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

// The enemy a member with the role damage stays on once it used an advised skill of a mod (TankAdvice): until that enemy is dead or
// out of reach, the player gives the member an order, or it is forced to attack another one. Before that the role's own choice counts.
internal static class StrikeTarget
{
    // Since and Seconds: how long an add does not come before it, because a mod's strikes on it are to be finished.
    private static readonly Dictionary<string, (string Target, float Since, float Seconds)> kept = new(StringComparer.Ordinal);

    internal static void Reset() => kept.Clear();

    internal static void Release(string unit) => kept.Remove(unit);

    internal static void Keep(string unit, IEntity target)
    {
        var id = target.Guid.ToString();
        if (!kept.TryGetValue(unit, out var known) || known.Target != id) kept[unit] = (id, 0f, 0f);
    }

    internal static void Finish(string unit, IEntity target, float seconds) => kept[unit] = (target.Guid.ToString(), GameClock.Now, seconds);

    internal static void Finished(string unit)
    {
        if (kept.TryGetValue(unit, out var known)) kept[unit] = (known.Target, 0f, 0f);
    }

    internal static bool Finishes(string unit) => kept.TryGetValue(unit, out var known) && StrikeTargetRules.Finishes(known.Since, known.Seconds, GameClock.Now);

    // Whether the member finishes its strikes on this enemy before anything else, the adds of a boss included.
    internal static bool FinishesOn(GroupAiSituation s, string target) => Finishes(s.Guid) && Kept(s)?.Guid.ToString() == target;

    // The same without a look at the enemies: the strikes on this one are to be finished.
    internal static bool FinishesOn(string unit, string target) => target != null && Finishes(unit) && kept[unit].Target == target;

    internal static bool IsDamage(GroupAiSituation s) => GroupAiRoles.PlayerOf(s.Guid) == TacticalRole.Damage;

    // The kept enemy while the member may stay on it, else null and forgotten.
    internal static IEntity Kept(GroupAiSituation s)
    {
        if (!kept.TryGetValue(s.Guid, out var known)) return null;
        var foe = s.Enemies.Find(enemy => enemy.Guid == known.Target);
        if (foe != null && IsDamage(s) && Stays(s, foe)) return foe.Unit.Cast<IEntity>();
        kept.Remove(s.Guid);
        return null;
    }

    private static bool Stays(GroupAiSituation s, GroupAiSituation.Figure foe)
    {
        var target = foe.Unit.Cast<IEntity>();
        var forced = CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget();
        var ordered = GroupAiChase.OrderedFoe(s);
        var elsewhere = (forced != null && forced.Guid.ToString() != foe.Guid) || (ordered != null && ordered.Guid != foe.Guid) || GroupAiRoleMoves.Retarget(s.Owner, target) != null;
        return StrikeTargetRules.Stays(!foe.Unit.IsDead, GroupAiFocus.InFocusReach(s, foe, StrikeTargetRules.Reach), elsewhere, GroupAiFormation.Holds(s.Owner), foe.Reach);
    }

    // The enemy the role hits with this strike now, by the same steps as every other attack: the one the player ordered, else the kept one
    // or the role's choice, an add before the boss, then what the member can hit from where it stands.
    internal static IEntity Choose(GroupAiSituation s, ActiveSkill_Base strike)
    {
        var stays = GroupAiChase.OrderedFoe(s)?.Unit.Cast<IEntity>() ?? Kept(s);
        var native = s.CombatTarget ?? s.ClosestEnemy?.Unit.Cast<IEntity>();
        if (!GroupAiSettings.Enabled) return StrikeTargetRules.Through(stays ?? native, target => GroupAiRoleMoves.Retarget(s.Owner, target, strike));
        return StrikeTargetRules.Choose(stays, () => GroupAiFocus.Choose(s, StrikeTargetRules.Reach, AffectTarget.SingleHostile, native, "damage-advice"),
            target => GroupAiPolicy.AddBefore(s, target), target => GroupAiPolicy.FromItsPlace(s, strike, target, s.InMap));
    }
}
