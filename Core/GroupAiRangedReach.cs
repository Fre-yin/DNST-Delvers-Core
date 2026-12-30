using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiRangedReach
{
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);

    // The walk each member was last sent on, and the enemies it found no way to from where it stands (WayTries).
    private static readonly Dictionary<string, WayTries> tries = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lastLogged.Clear();
        tries.Clear();
    }

    internal static bool TryMove(GroupAiSituation s)
    {
        if (s == null || s.Role != GroupAiRole.Ranged || s.State != CombatState.InCombat || s.Enemies.Count == 0 || GroupAiStance.PlayerQuiet(s.Guid)) return false;
        // So it does on the cell the player sent it to in the fight, as long as an enemy is in reach from there (GroupAiHandPlace).
        if (GroupAiFormation.Holds(s.Owner)) return false;
        var range = KitRange(s);
        var nearest = s.ClosestEnemy;
        var nearestDistance = nearest?.Distance ?? int.MaxValue;
        var from = (s.Self.Position.x, s.Self.Position.y);
        if (!tries.TryGetValue(s.Guid, out var way)) tries[s.Guid] = way = new WayTries();
        way.Look(from, GroupAiMoveWatch.LastUnmoved(s.Guid), GameClock.Now);
        // An enemy without a way is passed over for the next; with none left the member decides from where it stands.
        while (true)
        {
            var target = TargetOf(s, way);
            if (target == null) return false;
            var action = GroupAiReachRules.ReachAction(true, target.Distance, range, nearestDistance);
            if (action == "none") return false;
            if (action == "blocked")
            {
                Note(s, action, target, null, range, nearestDistance);
                return false;
            }
            var step = GroupAiReachRules.ReachStep(from.x, from.y, target.Position.x, target.Position.y, range);
            if (step == from) return false;
            var free = GroupAiReachRules.FreeStep(from, step, (target.Position.x, target.Position.y), (x, y) => Free(s, x, y));
            if (free is not { } to || !GroupAiOrderReach.CanGetTo(s.Owner, target.Unit.Cast<IEntity>(), range))
            {
                way.Close(target.Guid, GameClock.Now);
                Note(s, "noway", target, null, range, nearestDistance);
                continue;
            }
            // Not into an enemy area that still runs, as it would be sent out of it or struck in it. The next look asks again.
            if (GroupAiAreaWait.Holds(s.Owner, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.Reach))
            {
                Note(s, "zone", target, to.X + "," + to.Y, range, nearestDistance);
                return false;
            }
            if (!GroupAiZones.OrderMove(s.Owner, new Vector2Int(to.X, to.Y), GroupAiAreaWaitRules.Reach)) return false;
            way.Sent(target.Guid, from);
            Note(s, action, target, to.X + "," + to.Y, range, nearestDistance);
            return true;
        }
    }

    private static bool Free(GroupAiSituation s, int x, int y)
    {
        var cell = new Vector2Int(x, y);
        return s.InMap != null && s.InMap.IsMovable(cell) && !s.InMap.IsBlocked(cell);
    }

    private static int KitRange(GroupAiSituation s)
    {
        return Math.Max(1, GroupAiChase.SkillRange(s.Owner, s.BasicAttack));
    }

    private static GroupAiSituation.Figure TargetOf(GroupAiSituation s, WayTries way)
    {
        var focus = GroupAiFocus.HeldTarget(s.Guid);
        var held = focus == null || way.Closed(focus) ? null : s.Enemies.Find(e => e.Guid == focus);
        if (held != null) return held;
        GroupAiSituation.Figure healer = null;
        foreach (var ally in s.Allies)
            if (GroupAiRoles.Known(ally.Guid) == GroupAiRole.Heal)
            {
                healer = ally;
                break;
            }
        if (healer == null && (s.ClosestEnemy is not { } closest || !InCombat(closest))) return null;
        var near = healer ?? s.Self;
        GroupAiSituation.Figure best = null;
        var bestDistance = int.MaxValue;
        foreach (var enemy in s.Enemies)
        {
            if (way.Closed(enemy.Guid) || !InCombat(enemy)) continue;
            var distance = GroupAiSituation.Distance(enemy.Position, near.Position);
            if (distance < bestDistance)
            {
                best = enemy;
                bestDistance = distance;
            }
        }
        return best;
    }

    private static bool InCombat(GroupAiSituation.Figure enemy)
        => CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;

    private static void Note(GroupAiSituation s, string action, GroupAiSituation.Figure target, string to, int range, int nearest)
    {
        var key = action + "|" + (target?.Guid ?? "-") + "|" + (to ?? "-");
        if (lastLogged.TryGetValue(s.Guid, out var last) && last == key) return;
        lastLogged[s.Guid] = key;
        GroupAiPolicy.Log(GroupAiReachRules.ReachLine(s.Guid, action, target?.Guid, to, target?.Distance ?? -1, range, nearest,
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}
