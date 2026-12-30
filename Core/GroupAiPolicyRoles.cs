using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    private static Choice Shield(GroupAiSituation s)
    {
        if (WallDue(s, out var wall))
        {
            var enemy = wall == "elite" ? s.EliteOnMe.Guid.ToString() : s.Leader?.Guid.ToString() ?? "-";
            Log(GroupAiRules.ShieldWallLine(s.Guid, wall, enemy, s.Self.Share, Tick()));
            return NewChoice(ShieldUpSkill, null, "shield-up");
        }
        var forHealer = GroupAiCounterTank.Choose(s, healerFirst: true);
        if (forHealer != null) return forHealer;
        if (BossTauntDue(s))
        {
            if (GameClock.Since(bossTargetSince) > GroupAiRules.HoldSeconds) tauntLate++;
            return NewChoice(GroupAiCounterTank.TauntSkill, s.Boss.Cast<IEntity>(), "shield-taunt");
        }
        var counter = GroupAiCounterTank.Choose(s);
        if (counter != null) return counter;
        var low = GroupAiRoleRules.TankIronClad(s.Self.Share);
        if (IronCladDue(s) && ironCladFight.Add(FightOf(s)))
        {
            return NewChoice(GroupAiRoleRules.IronCladSkill, null, "shield-ironclad");
        }
        var advised = TankAdvice.At(s, DelversTankOrderRank.Attack);
        if (advised != null) return advised;
        return low ? Damage(s, "shield-damage", GroupAiRules.ShieldReserve)
            : Damage(s, "shield-damage", GroupAiRules.ShieldReserve, GroupAiRoleRules.IronCladSkill);
    }

    private const string ShieldUpSkill = "SKILL_ShieldUp";

    // What the shield does before a mod's strike, by the same conditions as Shield; nothing is noted.
    private static bool ShieldDue(GroupAiSituation s) => WallDue(s, out _) || BossTauntDue(s) || GroupAiCounterTank.TauntDue(s) || IronCladDue(s);

    private static bool WallDue(GroupAiSituation s, out string wall)
    {
        wall = WallReason(s);
        return wall != null && s.Find(ShieldUpSkill) is { Free: true } && s.Self.Share < GroupAiRules.ShieldUpShare;
    }

    // A boss on another member, within reach of the taunt. No walk toward the boss.
    private static bool BossTauntDue(GroupAiSituation s)
        => s.Boss != null && s.BossTarget != null && s.BossTarget.Guid.ToString() != s.Guid && s.Find(GroupAiCounterTank.TauntSkill) is { Free: true } taunt
            && GroupAiChase.HelpsInPlace(s) && GroupAiCounterTank.Reaches(s, s.PositionOf(s.Boss.Cast<IEntity>()), taunt.Data);

    private static bool IronCladDue(GroupAiSituation s)
        => s.State == CombatState.InCombat && GroupAiRoleRules.TankIronClad(s.Self.Share) && s.Find(GroupAiRoleRules.IronCladSkill) is { Free: true }
            && !ironCladFight.Contains(FightOf(s));

    private static string FightOf(GroupAiSituation s) => s.Guid + "|" + (s.CombatTarget != null ? s.CombatTarget.Guid.ToString() : "-");

    // How near an enemy stands for the shot at its legs.
    private const int AnkleCells = 2;

    private static Choice Ranged(GroupAiSituation s)
    {
        var rain = s.Find(GroupAiRules.RainSkill);
        if (rain != null && rain.Free && rain.Data != null) GroupAiFocus.Choose(s, rain.Data.Range, rain.Data.AffectTarget, s.CombatTarget, "ranged");
        var rainTarget = RainTarget(s, rain, out var rainRule);
        if (rainTarget != null) return NewChoice(rain.Key, rainTarget, rainRule);
        var headAim = s.Find("SKILL_HeadAim");
        if (headAim != null && headAim.Free && !BuffRunning(s, headAim) && HasReserve(s, headAim, GroupAiRules.DamageReserve))
        {
            return NewChoice(headAim.Key, null, "ranged-headaim");
        }
        var ankle = s.Find("SKILL_AnkleBreak");
        if (ankle != null && ankle.Free && ankle.Data != null && HasReserve(s, ankle, GroupAiRules.DamageReserve))
        {
            var target = EnemyFigure(s, s.CombatTarget);
            if (target == null || target.Distance > AnkleCells) target = GroupAiFocus.Beside(s, Math.Min(AnkleCells, ankle.Range));
            if (target != null) return NewChoice(ankle.Key, target.Unit.Cast<IEntity>(), "ranged-ankle");
        }
        return Damage(s, "ranged", GroupAiRules.DamageReserve, GroupAiRules.RainSkill, "SKILL_AnkleBreak", "SKILL_HeadAim");
    }

    // The enemy a bow's free arrow rain goes on now, and by which rule: the held focus of a high rank, else the combat target with another
    // enemy beside it. Null when the rain does not pay.
    private static IEntity RainTarget(GroupAiSituation s, GroupAiSituation.Slot rain, out string rule)
    {
        rule = "ranged-rain-focus";
        if (rain == null || !rain.Free || rain.Data == null) return null;
        var focus = GroupAiFocus.RainTarget(s, rain.Data.Range);
        if (focus != null) return focus;
        rule = "ranged-rain";
        if (s.CombatTarget == null) return null;
        var at = s.PositionOf(s.CombatTarget);
        var radius = Math.Max(1, rain.Data.AreaRadius);
        var hit = 0;
        foreach (var enemy in s.Enemies)
            if (GroupAiSituation.Distance(at, enemy.Position) <= radius) hit++;
        return hit >= 2 && GroupAiRules.InRange(s.ReachTo(s.CombatTarget), rain.Data.Range) ? s.CombatTarget : null;
    }

    // Whether Core's own choice casts the skill in this situation (GroupAiRoleRules.CastsByItself).
    internal static bool CastsByItself(GroupAiSituation s, GroupAiSituation.Slot slot)
        => GroupAiRoleRules.CastsByItself(s.Role, slot.Key, slot.Key == GroupAiRules.RainSkill && RainTarget(s, slot, out _) != null,
            HasReserve(s, slot, GroupAiRules.DamageReserve));

    private static Choice EscapeVines(GroupAiSituation s)
    {
        var slot = s.Find(GroupAiRules.VinesSkill);
        if (slot == null || slot.Data == null || !slot.Free) return null;
        var near = new List<(IEntity Entity, Vector2Int Position)>();
        GroupAiSituation.Figure threat = null;
        foreach (var enemy in s.Enemies)
        {
            if (enemy.Distance > GroupAiRules.VinesNearCells) continue;
            var entity = enemy.Unit.Cast<IEntity>();
            near.Add((entity, enemy.Position));
            var aim = CoreGame.Component<CombatInfoComponent>(entity)?.GetCombatTarget();
            var onMe = (aim != null && aim.Guid.ToString() == s.Guid) || GroupAiPartyHits.HitWithin(s.Guid, enemy.Guid);
            if (onMe && (threat == null || enemy.Distance < threat.Distance)) threat = enemy;
        }
        var tick = Tick();
        if (threat == null)
        {
            if (near.Count > 0) Log(GroupAiRules.VinesLine(true, s.Guid, "none:no-threat", 0, 0, "-", false, near.Count, tick));
            return null;
        }
        if (!GroupAiRules.VinesAllowed(slot.Free, GroupAiVines.Provoked(s.Self.Unit)))
        {
            Log(GroupAiRules.VinesLine(true, s.Guid, "provoked", 0, 0, "-", false, 0, tick));
            return null;
        }
        var occupied = new HashSet<long>();
        foreach (var enemy in s.Enemies.Concat(s.Asleep)) occupied.Add(GroupAiRules.CellKey(enemy.Position.x, enemy.Position.y));
        foreach (var ally in s.Allies) occupied.Add(GroupAiRules.CellKey(ally.Position.x, ally.Position.y));
        var pick = GroupAiVines.Choose(s.InMap, s.Self.Position, near, threat.Unit.Cast<IEntity>(), null, occupied, out var reason);
        if (pick == null)
        {
            Log(GroupAiRules.VinesLine(true, s.Guid, "none:" + reason, 0, 0, "-", false, near.Count, tick));
            return null;
        }
        if (s.Role == GroupAiRole.Heal && !InReach(s, s.ReachTo(pick.Target), slot.Range))
        {
            Log(GroupAiRules.VinesLine(true, s.Guid, "range", 0, 0, pick.Target.Guid.ToString(), false, near.Count, tick));
            return null;
        }
        Log(GroupAiRules.VinesLine(true, s.Guid, "cast", pick.Direction.X, pick.Direction.Y, pick.Target.Guid.ToString(),
            pick.HitsThreat, pick.NearHits, tick));
        return NewChoice(slot.Key, pick.Target, GroupAiRules.RuleFor(RolePrefix(s.Role) + "-escape", slot.Key));
    }

    private static string RolePrefix(GroupAiRole role) => role switch
    {
        GroupAiRole.Heal => "heal",
        GroupAiRole.Shield => "shield",
        GroupAiRole.Ranged => "ranged",
        GroupAiRole.Caster => "caster",
        _ => "melee"
    };

    private static GroupAiSituation.Figure EnemyFigure(GroupAiSituation s, IEntity entity)
    {
        if (entity == null) return null;
        var guid = entity.Guid.ToString();
        foreach (var enemy in s.Enemies)
            if (enemy.Guid == guid) return enemy;
        return null;
    }
}
