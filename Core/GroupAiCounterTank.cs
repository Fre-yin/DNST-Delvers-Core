using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiCounterTank
{
    internal const string TauntSkill = "SKILL_GuardiansTaunt";
    private static readonly Dictionary<string, float> lastTaunt = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> onVictimSince = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lastTaunt.Clear();
        onVictimSince.Clear();
        lastLogged.Clear();
    }

    internal static GroupAiPolicy.Choice Choose(GroupAiSituation s, bool healerFirst = false)
    {
        if (s == null || s.Enemies.Count == 0 || GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var now = GameClock.Now;
        var attackers = new Dictionary<string, List<GroupAiSituation.Figure>>(StringComparer.Ordinal);
        foreach (var enemy in s.Enemies)
        {
            var target = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatTarget();
            if (target == null) continue;
            var guid = target.Guid.ToString();
            if (!attackers.TryGetValue(guid, out var list)) attackers[guid] = list = new List<GroupAiSituation.Figure>();
            list.Add(enemy);
        }
        string healer = null;
        var allies = new List<(string Guid, float Share, int Attackers)>();
        foreach (var ally in s.Allies)
        {
            if (GroupAiRoles.Known(ally.Guid) == GroupAiRole.Heal) healer ??= ally.Guid;
            allies.Add((ally.Guid, ally.Share, attackers.TryGetValue(ally.Guid, out var on) ? on.Count : 0));
        }
        ForgetGone(attackers, now);
        var victim = GroupAiReachRules.CounterVictim(healer, allies);
        if (victim == null || (healerFirst && victim != healer)) return null;
        var reason = victim == healer ? "healer" : "low";
        var taunt = s.Find(TauntSkill);
        var reach = taunt?.Data != null ? GroupAiReachRules.TauntReach(taunt.Data.AreaRadius) : 0;
        var seconds = GroupAiReachRules.CounterSeconds(CoreSettings.Number(GroupAiReachRules.CounterSecondsKey));
        GroupAiSituation.Figure pick = null;
        var pickHeld = 0f;
        var tauntable = false;
        foreach (var attacker in attackers[victim])
        {
            var held = now - onVictimSince[victim + "|" + attacker.Guid];
            var inReach = taunt != null && Manhattan(s.Self.Position, attacker.Position) <= reach && !GroupAiBandits.TauntWouldBreak(attacker.Unit);
            var due = GroupAiReachRules.CounterDue(victim == healer, lastTaunt.TryGetValue(attacker.Guid, out var at), now, at, seconds);
            var better = pick == null || (inReach && due && !tauntable) || ((inReach && due) == tauntable && held > pickHeld);
            if (!better) continue;
            pick = attacker;
            pickHeld = held;
            tauntable = inReach && due;
        }
        if (pick == null) return null;
        var current = s.CombatTarget?.Guid.ToString();
        var onPick = current != null && current == pick.Guid;
        var onOther = current != null && !onPick && attackers[victim].Exists(a => a.Guid == current);
        var (action, why) = GroupAiReachRules.CounterAction(taunt?.Free ?? false, tauntable, tauntable, pickHeld, onPick, onOther);
        Note(s, victim, pick.Guid, action, reason, why);
        if (action == "taunt")
        {
            foreach (var attacker in attackers[victim])
                if (Manhattan(s.Self.Position, attacker.Position) <= reach) lastTaunt[attacker.Guid] = now;
            return new GroupAiPolicy.Choice { Skill = taunt.Key, Target = null, Rule = "shield-counter-taunt" };
        }
        if (action == "retarget" && s.BasicAttack.Length > 0)
            return new GroupAiPolicy.Choice { Skill = s.BasicAttack, Target = pick.Unit.Cast<IEntity>(), Rule = "shield-counter-retarget" };
        return null;
    }

    internal static GroupAiPolicy.Choice Guard(GroupAiSituation s, out GroupAiSituation.Figure outOfReach, out string victim,
        out string why)
    {
        outOfReach = null;
        victim = null;
        why = "no-foe";
        if (s == null || s.Enemies.Count == 0) return null;
        why = "player-order";
        if (GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var taunt = s.Find(TauntSkill);
        var provoke = s.Find(GroupAiRoleRules.ProvokeSkill);
        var hasArea = taunt?.Data != null;
        var hasSingle = provoke?.Data != null;
        var hasTaunt = hasArea || hasSingle;
        var areaFree = hasArea && taunt.Free;
        var singleFree = hasSingle && provoke.Free;
        why = "taunt-cooldown";
        if (GroupAiRoleRules.TauntsCooling(hasArea, areaFree, hasSingle, singleFree)) return null;
        var attackers = new Dictionary<string, List<GroupAiSituation.Figure>>(StringComparer.Ordinal);
        var allies = new List<(string Guid, TacticalRole Role, float Share, int Attackers)>();
        foreach (var ally in s.Allies)
        {
            var on = new List<GroupAiSituation.Figure>();
            foreach (var enemy in s.Enemies)
            {
                var target = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatTarget();
                if ((target != null && target.Guid.ToString() == ally.Guid) || GroupAiPartyHits.HitWithin(ally.Guid, enemy.Guid)) on.Add(enemy);
            }
            attackers[ally.Guid] = on;
            allies.Add((ally.Guid, GroupAiRoles.PlayerOf(ally.Guid), ally.Share, on.Count));
        }
        victim = GroupAiRoleRules.GuardVictim(allies);
        why = "no-victim";
        if (victim == null) return null;
        why = "";
        if (!hasTaunt)
        {
            foreach (var attacker in attackers[victim])
                if (outOfReach == null || Manhattan(s.Self.Position, attacker.Position) < Manhattan(s.Self.Position, outOfReach.Position)) outOfReach = attacker;
            return null;
        }
        var reach = hasArea ? GroupAiReachRules.TauntReach(taunt.Data.AreaRadius) : 0;
        var range = hasSingle ? Math.Max(1, provoke.Data.Range) : 0;
        GroupAiSituation.Figure inReach = null;
        GroupAiSituation.Figure inRange = null;
        foreach (var attacker in attackers[victim])
        {
            if (GroupAiBandits.TauntWouldBreak(attacker.Unit)) continue;
            var distance = Manhattan(s.Self.Position, attacker.Position);
            var areaReaches = areaFree && distance <= reach;
            // Provoke's range as the game measures a skill's range: the larger of the two axes (GroupAiSituation.Figure.Distance).
            var singleReaches = singleFree && attacker.Distance <= range;
            if (areaReaches) inReach ??= attacker;
            if (singleReaches && (inRange == null || attacker.Distance < inRange.Distance)) inRange = attacker;
            if (!areaReaches && !singleReaches && (outOfReach == null || distance < Manhattan(s.Self.Position, outOfReach.Position)))
                outOfReach = attacker;
        }
        var pick = GroupAiRoleRules.GuardTaunt(areaFree, inReach != null, singleFree, inRange != null);
        if (pick == GroupAiRoleRules.TankTaunt.None)
        {
            if (outOfReach == null) why = "taunt-breaks";
            return null;
        }
        outOfReach = null;
        var now = GameClock.Now;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        if (pick == GroupAiRoleRules.TankTaunt.Single)
        {
            lastTaunt[inRange.Guid] = now;
            GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, "provoke", victim, inRange.Guid, null, tick));
            return new GroupAiPolicy.Choice { Skill = provoke.Key, Target = inRange.Unit.Cast<IEntity>(), Rule = "tank-guard-provoke" };
        }
        foreach (var attacker in attackers[victim])
            if (Manhattan(s.Self.Position, attacker.Position) <= reach) lastTaunt[attacker.Guid] = now;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, "taunt", victim, inReach.Guid, null, tick));
        return new GroupAiPolicy.Choice { Skill = taunt.Key, Target = null, Rule = "tank-guard-taunt" };
    }

    internal static int GatherReach(GroupAiSituation s)
    {
        var taunt = s.Find(TauntSkill);
        var provoke = s.Find(GroupAiRoleRules.ProvokeSkill);
        if (taunt?.Data == null && provoke?.Data == null) return 0;
        return GroupAiRoleRules.GatherReach(taunt?.Data != null && taunt.Free, taunt?.Data?.AreaRadius ?? 0,
            provoke?.Data != null && provoke.Free, provoke?.Data?.Range ?? 0);
    }

    internal static bool TauntWasted(GroupAiSituation s, string skill, SkillTableData data)
    {
        if (skill != TauntSkill || data == null) return false;
        var inReach = 0;
        var breaking = 0;
        foreach (var enemy in s.Enemies)
        {
            if (!Reaches(s, enemy.Position, data)) continue;
            inReach++;
            if (GroupAiBandits.TauntWouldBreak(enemy.Unit)) breaking++;
        }
        return GroupAiReachRules.TauntWasted(inReach, breaking);
    }

    private static void ForgetGone(Dictionary<string, List<GroupAiSituation.Figure>> attackers, float now)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in attackers)
            foreach (var attacker in pair.Value)
            {
                var key = pair.Key + "|" + attacker.Guid;
                seen.Add(key);
                if (!onVictimSince.ContainsKey(key)) onVictimSince[key] = now;
            }
        var gone = new List<string>();
        foreach (var key in onVictimSince.Keys)
            if (!seen.Contains(key)) gone.Add(key);
        foreach (var key in gone) onVictimSince.Remove(key);
    }

    private static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);

    internal static bool Reaches(GroupAiSituation s, Vector2Int at, SkillTableData data)
        => data != null && GroupAiReachRules.InTauntReach(Manhattan(s.Self.Position, at), data.AreaRadius);

    private static void Note(GroupAiSituation s, string victim, string attacker, string action, string reason, string why)
    {
        var key = victim + "|" + attacker + "|" + action + "|" + why;
        if (lastLogged.TryGetValue(s.Guid, out var last) && last == key) return;
        lastLogged[s.Guid] = key;
        GroupAiPolicy.Log(GroupAiReachRules.CounterLine(s.Guid, victim, attacker, action, reason, why, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}
