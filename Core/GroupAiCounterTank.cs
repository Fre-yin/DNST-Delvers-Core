using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiCounterTank
{
    internal const string TauntSkill = "SKILL_GuardiansTaunt";
    internal const string StrikeRule = "tank-guard-strike";
    private static readonly Dictionary<string, float> lastTaunt = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> onVictimSince = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);
    // tank guid -> the attacker it goes to first, because it does not get to the weakest member's (GroupAiGuardRules.Instead).
    private static readonly Dictionary<string, string> helpsFirst = new(StringComparer.Ordinal);
    // tank guid -> the attacker its last choice struck to taunt it.
    private static readonly Dictionary<string, string> struck = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lastTaunt.Clear();
        onVictimSince.Clear();
        lastLogged.Clear();
        helpsFirst.Clear();
        struck.Clear();
    }

    internal static GroupAiPolicy.Choice Choose(GroupAiSituation s, bool healerFirst = false)
    {
        if (s == null || s.Enemies.Count == 0 || GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var now = GameClock.Now;
        var attackers = AttackersByTarget(s);
        ForgetGone(attackers, now);
        var victim = CounterVictimOf(s, attackers, out var healer);
        if (victim == null || (healerFirst && victim != healer)) return null;
        var reason = victim == healer ? "healer" : "low";
        var taunt = s.Find(TauntSkill);
        var reach = taunt?.Data != null ? GroupAiReachRules.TauntReach(taunt.Data.AreaRadius) : 0;
        GroupAiSituation.Figure pick = null;
        var pickHeld = 0f;
        var tauntable = false;
        foreach (var attacker in attackers[victim])
        {
            var held = now - onVictimSince[victim + "|" + attacker.Guid];
            var taunts = CounterTaunts(s, taunt, attacker, victim == healer, now);
            var better = pick == null || (taunts && !tauntable) || (taunts == tauntable && held > pickHeld);
            if (!better) continue;
            pick = attacker;
            pickHeld = held;
            tauntable = taunts;
        }
        if (pick == null) return null;
        var current = s.CombatTarget?.Guid.ToString();
        var onPick = current != null && current == pick.Guid;
        var onOther = current != null && !onPick && attackers[victim].Exists(a => a.Guid == current);
        var (action, why) = GroupAiReachRules.CounterAction(taunt?.Free ?? false, tauntable, tauntable, pickHeld, onPick, onOther);
        // A mod's attack that takes several enemies off other members comes before the taunt on one of them.
        if (GroupAiReachRules.BeforeWalk(action, onPick, pick.Reach <= 1, GroupAiMainTank.Counts(s.Guid), TankAdvice.TurnsSeveral(s))
            && TankAdvice.At(s, DelversTankOrderRank.Attack) is { } several)
        {
            Note(s, victim, pick.Guid, "several", reason, why);
            return several;
        }
        if (Provoked(s, attackers[victim], action, onPick, pick) is { } provoked)
        {
            lastTaunt[provoked.Guid] = now;
            Note(s, victim, provoked.Guid, "provoke", reason, why);
            return new GroupAiPolicy.Choice { Skill = GroupAiRoleRules.ProvokeSkill, Target = provoked.Unit.Cast<IEntity>(), Rule = "shield-counter-provoke" };
        }
        // A tank with an order of the player does not turn to another enemy.
        if (action == "retarget" && !GroupAiChase.MayAim(s, pick.Guid)) return null;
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

    // Who each enemy attacks right now, its combat target.
    private static Dictionary<string, List<GroupAiSituation.Figure>> AttackersByTarget(GroupAiSituation s)
    {
        var attackers = new Dictionary<string, List<GroupAiSituation.Figure>>(StringComparer.Ordinal);
        foreach (var enemy in s.Enemies)
        {
            var target = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatTarget();
            if (target == null) continue;
            var guid = target.Guid.ToString();
            if (!attackers.TryGetValue(guid, out var list)) attackers[guid] = list = new List<GroupAiSituation.Figure>();
            list.Add(enemy);
        }
        return attackers;
    }

    private static string CounterVictimOf(GroupAiSituation s, Dictionary<string, List<GroupAiSituation.Figure>> attackers, out string healer)
    {
        healer = null;
        var allies = new List<(string Guid, float Share, int Attackers)>();
        foreach (var ally in s.Allies)
        {
            if (GroupAiRoles.Known(ally.Guid) == GroupAiRole.Heal) healer ??= ally.Guid;
            allies.Add((ally.Guid, ally.Share, attackers.TryGetValue(ally.Guid, out var on) ? on.Count : 0));
        }
        return GroupAiReachRules.CounterVictim(healer, allies);
    }

    // Whether the taunt, once ready, takes this attacker off its victim now.
    private static bool CounterTaunts(GroupAiSituation s, GroupAiSituation.Slot taunt, GroupAiSituation.Figure attacker, bool forHealer, float now)
        => taunt != null && GroupAiChase.HelpsInPlace(s) && Manhattan(s.Self.Position, attacker.Position) <= (taunt.Data != null ? GroupAiReachRules.TauntReach(taunt.Data.AreaRadius) : 0)
            && !GroupAiBandits.TauntWouldBreak(attacker.Unit) && GroupAiReachRules.CounterDue(forHealer, lastTaunt.TryGetValue(attacker.Guid, out var at), now, at,
                GroupAiReachRules.CounterSeconds(CoreSettings.Number(GroupAiReachRules.CounterSecondsKey)));

    // Whether Choose would taunt; nothing is noted.
    internal static bool TauntDue(GroupAiSituation s)
    {
        if (s.Find(TauntSkill) is not { Free: true } taunt || GroupAiStance.PlayerQuiet(s.Guid)) return false;
        var attackers = AttackersByTarget(s);
        var victim = CounterVictimOf(s, attackers, out var healer);
        return victim != null && attackers[victim].Exists(attacker => CounterTaunts(s, taunt, attacker, victim == healer, GameClock.Now));
    }

    // The victim's attacker the main tank taunts from here instead of walking to one, the nearest first; null for none.
    private static GroupAiSituation.Figure Provoked(GroupAiSituation s, List<GroupAiSituation.Figure> attackers, string action, bool onPick, GroupAiSituation.Figure pick)
    {
        if (s.Find(GroupAiRoleRules.ProvokeSkill) is not { Data: not null, Free: true } provoke) return null;
        var foe = attackers.Where(attacker => TauntsReach(s, null, provoke, attacker).Single && !GroupAiBandits.TauntWouldBreak(attacker.Unit) && !TauntedBy(attacker, s.Guid)
                && GroupAiSecondTank.MayTaunt(s.Owner.Cast<IEntity>(), attacker.Unit.Cast<IEntity>()))
            .OrderBy(attacker => attacker.Distance).FirstOrDefault();
        return GroupAiReachRules.BeforeWalk(action, onPick, pick.Reach <= 1, foe != null && GroupAiMainTank.Counts(s.Guid), foe != null) ? foe : null;
    }

    // in the taunt's reach, outOfReach holds them, the nearest first, for the tank to gather (GroupAiRoleMoves). Without a taunt it holds
    // every attacker of that member; empty when there is none. A member whose attacker the tank gets to comes before the lowest one while
    // it gets to none of that one's (GroupAiGuardRules.Instead).
    internal static GroupAiPolicy.Choice Guard(GroupAiSituation s, out IReadOnlyList<GroupAiSituation.Figure> outOfReach, out string victim,
        out string why)
    {
        outOfReach = Array.Empty<GroupAiSituation.Figure>();
        victim = null;
        why = "no-foe";
        if (s == null || s.Enemies.Count == 0) return null;
        why = "player-order";
        if (GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var taunt = s.Find(TauntSkill);
        var provoke = s.Find(GroupAiRoleRules.ProvokeSkill);
        // A tank without a taunt steps in, and so does one whose taunts all cool down: until one is ready again it helps on foot.
        var hasArea = taunt?.Data != null;
        var hasSingle = provoke?.Data != null;
        var areaFree = hasArea && taunt.Free;
        var singleFree = hasSingle && provoke.Free;
        victim = GuardVictimOf(s, taunt, provoke, out var attackers, out var first);
        NoteFirst(s.Guid, victim, first);
        why = "no-victim";
        if (victim == null) return null;
        why = "";
        if (!areaFree && !singleFree)
        {
            outOfReach = NearestFirst(attackers);
            return null;
        }
        var reach = hasArea ? GroupAiReachRules.TauntReach(taunt.Data.AreaRadius) : 0;
        GroupAiSituation.Figure inReach = null;
        GroupAiSituation.Figure inRange = null;
        var beyond = new List<GroupAiSituation.Figure>();
        foreach (var attacker in attackers)
        {
            if (GroupAiBandits.TauntWouldBreak(attacker.Unit)) continue;
            var (areaReaches, singleReaches) = TauntsReach(s, taunt, provoke, attacker);
            if (areaReaches) inReach ??= attacker;
            if (singleReaches && (inRange == null || attacker.Distance < inRange.Distance)) inRange = attacker;
            if (!areaReaches && !singleReaches) beyond.Add(attacker);
        }
        var pick = GroupAiRoleRules.GuardTaunt(areaFree, inReach != null, singleFree, inRange != null);
        if (pick == GroupAiRoleRules.TankTaunt.None)
        {
            if (beyond.Count == 0) why = "taunt-breaks";
            else outOfReach = NearestFirst(beyond);
            return null;
        }
        var now = GameClock.Now;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        if (pick == GroupAiRoleRules.TankTaunt.Single)
        {
            lastTaunt[inRange.Guid] = now;
            GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, "provoke", victim, inRange.Guid, null, tick));
            return new GroupAiPolicy.Choice { Skill = provoke.Key, Target = inRange.Unit.Cast<IEntity>(), Rule = "tank-guard-provoke" };
        }
        foreach (var attacker in attackers)
            if (Manhattan(s.Self.Position, attacker.Position) <= reach) lastTaunt[attacker.Guid] = now;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, "taunt", victim, inReach.Guid, null, tick));
        return new GroupAiPolicy.Choice { Skill = taunt.Key, Target = null, Rule = "tank-guard-taunt" };
        List<GroupAiSituation.Figure> NearestFirst(List<GroupAiSituation.Figure> foes)
            => foes.OrderBy(attacker => attacker.Guid == first ? 0 : 1).ThenBy(attacker => Manhattan(s.Self.Position, attacker.Position)).ToList();
    }

    // The member with the role damage or support a tank guards first, and the enemies on it. first: the attacker the tank goes to because it
    // gets to none of the weakest member's, else null.
    private static string GuardVictimOf(GroupAiSituation s, GroupAiSituation.Slot taunt, GroupAiSituation.Slot provoke,
        out List<GroupAiSituation.Figure> attackers, out string first)
    {
        var victim = WeakestOf(s, out var byAlly, out var attacks);
        var ready = GatherReach(s) > 0;
        var instead = GroupAiGuardRules.Instead(victim, attacks, helpsFirst.TryGetValue(s.Guid, out var begun) ? begun : null,
            attack => FoeOf(s, attack) is { } foe && !GroupAiBandits.TauntWouldBreak(foe.Unit) && TauntsReach(s, taunt, provoke, foe) is not (false, false),
            attack => FoeOf(s, attack) is { } foe && !(ready && GroupAiBandits.TauntWouldBreak(foe.Unit))
                && GroupAiRoleMoves.GetsTo(s, foe, VictimOf(s, attack)));
        first = instead?.Attacker;
        victim = instead?.Member ?? victim;
        attackers = victim == null ? null : byAlly[victim];
        return victim;
    }

    // The attacker a mod's skill may fetch for a member with the role tank in the formation (GroupAiGuardRules.Unreached), else null.
    internal static string UnreachedOf(GroupAiSituation s)
    {
        if (GroupAiRoles.PlayerOf(s.Guid) != TacticalRole.Tank || !GroupAiFormation.Active) return null;
        var weakest = WeakestOf(s, out _, out var attacks);
        return GroupAiGuardRules.Unreached(weakest, attacks, attack => FoeOf(s, attack) is { } foe && GroupAiRoleMoves.CanServe(s, foe, VictimOf(s, attack)))?.Attacker;
    }

    // The basic attack on an attacker next to the tank, when a mod says that it taunts whom it hits. Only a tank with no taunt ready comes
    // here (Guard).
    internal static GroupAiPolicy.Choice Strike(GroupAiSituation s, IReadOnlyList<GroupAiSituation.Figure> foes, string victim)
    {
        struck.Remove(s.Guid, out var last);
        if (foes.Count == 0 || GatherReach(s) > 0 || s.BasicAttack.Length == 0 || !TankAdvice.BasicTaunts(s.Owner)) return null;
        var range = Math.Max(1, GroupAiChase.SkillRange(s.Owner, s.BasicAttack));
        var foe = foes.FirstOrDefault(attacker => GroupAiGuardRules.StrikeHelps(TauntedBy(attacker, s.Guid), last, attacker.Guid) && GroupAiGuardRules.StrikesToTaunt(true, attacker.Reach, range,
            CoreGame.Component<CombatInfoComponent>(attacker.Unit.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString() == s.Guid,
            GroupAiBandits.TauntWouldBreak(attacker.Unit), GroupAiChase.MayAim(s, attacker.Guid, range)));
        if (foe == null) return null;
        struck[s.Guid] = foe.Guid;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, "strike", victim, foe.Guid, null, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        return new GroupAiPolicy.Choice { Skill = s.BasicAttack, Target = foe.Unit.Cast<IEntity>(), Rule = StrikeRule };
    }

    private static bool TauntedBy(GroupAiSituation.Figure foe, string tank)
        => CoreGame.Component<CombatInfoComponent>(foe.Unit.Cast<IEntity>())?.GetForceAttackTarget()?.Guid.ToString() == tank;

    private static GroupAiSituation.Figure FoeOf(GroupAiSituation s, GroupAiGuardRules.Attack attack) => s.Enemies.Find(enemy => enemy.Guid == attack.Attacker);

    private static GroupAiSituation.Figure VictimOf(GroupAiSituation s, GroupAiGuardRules.Attack attack) => s.Allies.Find(ally => ally.Guid == attack.Member);

    // The weakest attacked member with the role damage or support, the enemies on each member, and all attacks on such members.
    private static string WeakestOf(GroupAiSituation s, out Dictionary<string, List<GroupAiSituation.Figure>> byAlly, out List<GroupAiGuardRules.Attack> attacks)
    {
        byAlly = new Dictionary<string, List<GroupAiSituation.Figure>>(StringComparer.Ordinal);
        var allies = new List<(string Guid, TacticalRole Role, float Share, int Attackers)>();
        attacks = new List<GroupAiGuardRules.Attack>();
        var cooling = GatherReach(s) == 0 && (s.Find(TauntSkill)?.Data != null || s.Find(GroupAiRoleRules.ProvokeSkill)?.Data != null);
        foreach (var ally in s.Allies)
        {
            var on = new List<GroupAiSituation.Figure>();
            var role = GroupAiRoles.ChosenOf(ally.Guid);
            foreach (var enemy in s.Enemies)
            {
                var target = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString();
                if (target != ally.Guid && !GroupAiPartyHits.HitWithin(ally.Guid, enemy.Guid)) continue;
                // An enemy the tank just taunted is off the member: no walk to it while the taunts cool down.
                if (cooling && target == s.Guid) continue;
                on.Add(enemy);
                if (role is TacticalRole.Damage or TacticalRole.Support)
                    attacks.Add(new GroupAiGuardRules.Attack { Member = ally.Guid, Attacker = enemy.Guid, Distance = enemy.Distance, Share = ally.Share, OnTank = target == s.Guid });
            }
            byAlly[ally.Guid] = on;
            allies.Add((ally.Guid, role, ally.Share, on.Count));
        }
        return GroupAiRoleRules.GuardVictim(allies);
    }

    // One line for each attacker the tank goes to before the weakest member's.
    private static void NoteFirst(string tank, string victim, string attacker)
    {
        if (attacker == null)
        {
            helpsFirst.Remove(tank);
            return;
        }
        if (helpsFirst.TryGetValue(tank, out var before) && before == attacker) return;
        helpsFirst[tank] = attacker;
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(tank, "first", victim, attacker, null, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }

    // Whether a taunt that is free reaches the attacker: Guardian's Taunt, Provoke. Provoke's range as the game measures a skill's
    // range: the larger of the two axes (GroupAiSituation.Figure.Reach). With an order of the player Provoke goes to the ordered enemy only.
    private static (bool Area, bool Single) TauntsReach(GroupAiSituation s, GroupAiSituation.Slot taunt, GroupAiSituation.Slot provoke, GroupAiSituation.Figure attacker)
        => (taunt is { Data: not null, Free: true } && GroupAiChase.HelpsInPlace(s) && Manhattan(s.Self.Position, attacker.Position) <= GroupAiReachRules.TauntReach(taunt.Data.AreaRadius),
            provoke is { Data: not null, Free: true } && attacker.Reach <= Math.Max(1, provoke.Data.Range)
                && GroupAiChase.MayAim(s, attacker.Guid, Math.Max(1, provoke.Data.Range)));

    // Whether Guard, once the global cooldown is over, taunts for an attacked member or sends the tank to it; nothing is noted.
    internal static bool GuardDue(GroupAiSituation s)
    {
        if (GroupAiRoles.PlayerOf(s.Guid) != TacticalRole.Tank || GroupAiStance.PlayerQuiet(s.Guid)) return false;
        var taunt = s.Find(TauntSkill);
        var provoke = s.Find(GroupAiRoleRules.ProvokeSkill);
        if (GuardVictimOf(s, taunt, provoke, out var attackers, out _) is not { } victim) return false;
        return GroupAiRoleRules.GuardHelps(GatherReach(s) > 0, GroupAiRoleMoves.WalksTo(s, attackers, victim), attackers.ConvertAll(attacker =>
        {
            var (area, single) = TauntsReach(s, taunt, provoke, attacker);
            return (GroupAiBandits.TauntWouldBreak(attacker.Unit), area || single, attacker.Distance);
        }));
    }

    internal static int GatherReach(GroupAiSituation s)
    {
        var taunt = s.Find(TauntSkill);
        var provoke = s.Find(GroupAiRoleRules.ProvokeSkill);
        return GroupAiRoleRules.GatherReach(taunt?.Data != null && taunt.Free, taunt?.Data?.AreaRadius ?? 0,
            provoke?.Data != null && provoke.Free, provoke?.Data?.Range ?? 0);
    }

    // Why the damage path leaves Guardian's Taunt out (GroupAiReachRules.TauntWasted), null when it may cast it or for another skill.
    internal static string TauntWasted(GroupAiSituation s, GroupAiSituation.Slot slot)
    {
        if (slot.Key != TauntSkill || slot.Data == null) return null;
        if (!GroupAiChase.HelpsInPlace(s)) return "taunt";
        var inReach = 0;
        var breaking = 0;
        foreach (var enemy in s.Enemies)
        {
            if (!Reaches(s, enemy.Position, slot.Data)) continue;
            inReach++;
            if (GroupAiBandits.TauntWouldBreak(enemy.Unit)) breaking++;
        }
        return GroupAiReachRules.TauntWasted(inReach, breaking, inReach > 0 || s.HitsFoeAround(slot));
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
