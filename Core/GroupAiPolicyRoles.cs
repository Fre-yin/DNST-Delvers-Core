using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiPolicy
{
    private static Choice Shield(GroupAiSituation s)
    {
        var shieldUp = s.Find("SKILL_ShieldUp");
        var wall = WallReason(s);
        if ((shieldUp?.Free ?? false) && wall != null && s.Self.Share < GroupAiRules.ShieldUpShare)
        {
            var enemy = wall == "elite" ? s.EliteOnMe.Guid.ToString() : s.Leader?.Guid.ToString() ?? "-";
            Log(GroupAiRules.ShieldWallLine(s.Guid, wall, enemy, s.Self.Share, Tick()));
            return NewChoice(shieldUp.Key, null, "shield-up");
        }
        var forHealer = GroupAiCounterTank.Choose(s, healerFirst: true);
        if (forHealer != null) return forHealer;
        var taunt = s.Find("SKILL_GuardiansTaunt");
        if (taunt != null && taunt.Free && s.Boss != null && s.BossTarget != null && s.BossTarget.Guid.ToString() != s.Guid
            && GroupAiCounterTank.Reaches(s, s.PositionOf(s.Boss.Cast<IEntity>()), taunt.Data))
        {
            if (GameClock.Since(bossTargetSince) > GroupAiRules.HoldSeconds) tauntLate++;
            return NewChoice(taunt.Key, s.Boss.Cast<IEntity>(), "shield-taunt");
        }
        var counter = GroupAiCounterTank.Choose(s);
        if (counter != null) return counter;
        var ironClad = s.Find(GroupAiRoleRules.IronCladSkill);
        var low = GroupAiRoleRules.TankIronClad(s.Self.Share);
        var fight = s.Guid + "|" + (s.CombatTarget != null ? s.CombatTarget.Guid.ToString() : "-");
        if (ironClad != null && ironClad.Free && low && s.State == CombatState.InCombat && ironCladFight.Add(fight))
        {
            return NewChoice(ironClad.Key, null, "shield-ironclad");
        }
        return low ? Damage(s, "shield-damage", GroupAiRules.ShieldReserve)
            : Damage(s, "shield-damage", GroupAiRules.ShieldReserve, GroupAiRoleRules.IronCladSkill);
    }

    private static Choice Ranged(GroupAiSituation s)
    {
        var rain = s.Find("SKILL_ArrowRain");
        if (rain != null && rain.Free && rain.Data != null) GroupAiFocus.Choose(s, rain.Data.Range, rain.Data.AffectTarget, s.CombatTarget, "ranged");
        var rainFocus = rain != null && rain.Free && rain.Data != null ? GroupAiFocus.RainTarget(s, rain.Data.Range) : null;
        if (rainFocus != null)
        {
            return NewChoice(rain.Key, rainFocus, "ranged-rain-focus");
        }
        if (rain != null && rain.Free && s.CombatTarget != null)
        {
            var at = s.PositionOf(s.CombatTarget);
            var radius = Math.Max(1, rain.Data.AreaRadius);
            var hit = 0;
            foreach (var enemy in s.Enemies)
                if (GroupAiSituation.Distance(at, enemy.Position) <= radius) hit++;
            if (hit >= 2 && GroupAiRules.InRange(GroupAiSituation.Distance(s.Self.Position, at), rain.Data.Range))
            {
                return NewChoice(rain.Key, s.CombatTarget, "ranged-rain");
            }
        }
        var headAim = s.Find("SKILL_HeadAim");
        if (headAim != null && headAim.Free && !BuffRunning(s, headAim) && HasReserve(s, headAim, GroupAiRules.DamageReserve))
        {
            return NewChoice(headAim.Key, null, "ranged-headaim");
        }
        var ankle = s.Find("SKILL_AnkleBreak");
        var target = EnemyFigure(s, s.CombatTarget);
        if (ankle != null && ankle.Free && target != null && target.Distance <= 2 && HasReserve(s, ankle, GroupAiRules.DamageReserve))
        {
            return NewChoice(ankle.Key, s.CombatTarget, "ranged-ankle");
        }
        return Damage(s, "ranged", GroupAiRules.DamageReserve, "SKILL_ArrowRain", "SKILL_AnkleBreak", "SKILL_HeadAim");
    }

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
        foreach (var enemy in s.Enemies) occupied.Add(GroupAiRules.CellKey(enemy.Position.x, enemy.Position.y));
        foreach (var ally in s.Allies) occupied.Add(GroupAiRules.CellKey(ally.Position.x, ally.Position.y));
        var pick = GroupAiVines.Choose(s.InMap, s.Self.Position, near, threat.Unit.Cast<IEntity>(), null, occupied, out var reason);
        if (pick == null)
        {
            Log(GroupAiRules.VinesLine(true, s.Guid, "none:" + reason, 0, 0, "-", false, near.Count, tick));
            return null;
        }
        if (s.Role == GroupAiRole.Heal && !InReach(s, GroupAiSituation.Distance(s.Self.Position, s.PositionOf(pick.Target)), slot.Data.Range))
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
