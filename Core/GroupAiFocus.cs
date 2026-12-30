#if BEPINEX
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiFocus
{
    private static readonly Dictionary<string, string> roles = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Target, float Since)> held = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> fightStart = new(StringComparer.Ordinal);
    internal static IEntity RainTarget(GroupAiSituation s, int range)
    {
        var guid = HeldTarget(s.Guid);
        var focus = guid == null ? null : s.Enemies.Find(e => e.Guid == guid);
        if (focus == null) return null;
        var rank = GroupAiRules.FocusRank(RoleOf(focus.Unit), s.Role is GroupAiRole.Melee or GroupAiRole.Ranged);
        var reaches = GroupAiRules.InRange(focus.Reach, range) && !GroupAiChase.Blocks(s.Guid, focus.Guid, focus.Reach, range);
        return GroupAiReachRules.RainOnFocus(rank, reaches) ? focus.Unit.Cast<IEntity>() : null;
    }

    internal static string HeldTarget(string unit) => unit != null && held.TryGetValue(unit, out var h) ? h.Target : null;

    internal static void Reset()
    {
        roles.Clear();
        held.Clear();
        fightStart.Clear();
    }

    internal static string RoleOf(UnitEntity unit)
    {
        var key = unit?.Key ?? "";
        if (roles.TryGetValue(key, out var known)) return known;
        string coreRole = null;
        if (CoreUnitRules.TryGet(key, out var definition)) coreRole = definition.Role;
        var heals = false;
        var shield = false;
        var basicRange = 1;
        if (coreRole == null)
        {
            var data = DataSheetManager.Instance?.GetUnitData(key);
            heals = GroupAiRules.HealerPattern(data?.CombatPattern);
            var skills = data?.DefaultSkills;
            for (var i = 0; skills != null && i < skills.Length; i++)
            {
                var skillKey = skills[i];
                if (string.IsNullOrEmpty(skillKey)) continue;
                if (skillKey.Contains("Shield")) shield = true;
                var skill = CombatDataManager.Instance?.GetActiveSkillData(skillKey);
                if (skill == null) continue;
                if (GroupAiRules.HealsAllies((int)skill.AffectTarget, skillKey)) heals = true;
                if (skill.IsBasicAttackSkill) basicRange = skill.BaseRange;
            }
            if (heals && !CoreSettings.FocusNativeHealers) heals = false;
        }
        var role = GroupAiRules.EnemyRoleFrom(coreRole, heals, shield, basicRange);
        roles[key] = role;
        return role;
    }

    internal static bool Applies(GroupAiSituation s, string rule)
        => s.Role != GroupAiRole.Shield && (s.Role != GroupAiRole.Heal || (rule ?? "").StartsWith("heal-damage", StringComparison.Ordinal));

    internal static IEntity Choose(GroupAiSituation s, int range, AffectTarget affect, IEntity fallback, string rule)
    {
        if (s.Enemies.Count == 0 || !(affect is AffectTarget.SingleHostile or AffectTarget.MultipleHostile)) return fallback;
        var now = GameClock.Now;
        // A melee member on the cell the player sent it to takes one of the enemies beside it, the ordered one first of those.
        if (GroupAiHandPlace.FoeBeside(s.Owner) is { } near && s.Enemies.Find(enemy => enemy.Guid == near.Guid.ToString()) is { } beside)
            return Hold(s, beside, GroupAiHandPlaceRules.BesideReason, now);
        // The enemy the player ordered the member at comes before every choice, for the shield and the healer too.
        if (GroupAiChase.OrderedFoe(s, range) is { } ordered) return Hold(s, ordered, GroupAiChaseRules.OrderReason, now);
        if (!Applies(s, rule)) return fallback;
        var forced = CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget();
        if (forced != null)
        {
            held[s.Guid] = (forced.Guid.ToString(), now);
            return fallback;
        }
        // An enemy the member stays on for a mod's strikes comes before the choice (StrikeTarget).
        if (StrikeTarget.Kept(s) is { } stays)
        {
            held[s.Guid] = (stays.Guid.ToString(), now);
            return stays;
        }
        if (!fightStart.ContainsKey(s.Guid)) fightStart[s.Guid] = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        // The enemy in the grid the member goes for by its role: its skills and its basic attack take the same one.
        if (GroupAiRoleMoves.GridFoe(s, range) is { } own) return Hold(s, own, GroupAiRules.GridReason, now);
        var melee = s.Role == GroupAiRole.Melee;
        var physical = s.Role is GroupAiRole.Melee or GroupAiRole.Ranged;
        var nearest = int.MaxValue;
        foreach (var enemy in s.Enemies) nearest = Math.Min(nearest, enemy.Distance);
        var currentGuid = held.TryGetValue(s.Guid, out var hold) ? hold.Target : s.CombatTarget?.Guid.ToString();
        var current = s.Enemies.Find(e => e.Guid == currentGuid);
        var candidates = new List<GroupAiRules.FocusCandidate>();
        var healerReachable = false;
        foreach (var enemy in s.Enemies)
        {
            var role = RoleOf(enemy.Unit);
            var reachable = Reachable(s, melee, enemy.Reach, range, nearest, enemy.Guid == currentGuid || role == GroupAiRules.EnemyHeal)
                && !GroupAiChase.Blocks(s.Guid, enemy.Guid, enemy.Reach, range);
            if (melee && enemy != current)
            {
                var others = new List<(int X, int Y)>();
                foreach (var other in s.Enemies)
                    if (other != enemy) others.Add((other.Position.x, other.Position.y));
                var onLine = GroupAiRules.FoeOnLine(s.Self.Position.x, s.Self.Position.y, enemy.Position.x, enemy.Position.y, others);
                if (!GroupAiRules.MeleeSwitchAllowed(onLine, current?.Share, role == GroupAiRules.EnemyHeal)) continue;
            }
            var rank = GroupAiRules.FocusRank(role, physical);
            if (rank == 0 && reachable) healerReachable = true;
            candidates.Add(new GroupAiRules.FocusCandidate { Guid = enemy.Guid, Rank = rank, Share = enemy.Share, Distance = enemy.Distance, Reachable = reachable });
        }
        var currentReachable = current != null && Reachable(s, melee, current.Reach, range, nearest, true)
            && !GroupAiChase.Blocks(s.Guid, current.Guid, current.Reach, range);
        var healerNew = healerReachable && current != null && RoleOf(current.Unit) != GroupAiRules.EnemyHeal;
        if (current != null && hold.Target == current.Guid && GroupAiRules.FocusHolds(now, hold.Since, currentReachable, healerNew))
            return Shot(s, current, range, nearest);
        var pick = GroupAiRules.FocusPick(candidates, fightStart[s.Guid]);
        var chosen = pick == null ? null : s.Enemies.Find(e => e.Guid == pick);
        if (chosen == null) return fallback;
        if (hold.Target != pick || !held.ContainsKey(s.Guid))
        {
            held[s.Guid] = (pick, now);
            var chosenRole = RoleOf(chosen.Unit);
            var reason = healerNew ? "healer" : current == null ? (currentGuid != null ? "lost" : "start") : !currentReachable ? "lost" : "rank";
            GroupAiPolicy.Log(GroupAiRules.FocusLine(s.Guid, pick, currentGuid, GroupAiRules.FocusRank(chosenRole, physical), chosenRole, reason,
                CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        }
        return Shot(s, chosen, range, nearest);
    }

    // The enemy in reach of a skill that does not reach the chosen target, null for none. The chosen target stays the focus.
    internal static GroupAiSituation.Figure Beside(GroupAiSituation s, int range)
    {
        var forced = CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget() != null;
        var tank = s.Role == GroupAiRole.Shield;
        if (!GroupAiRules.StrikesBeside(s.Role, GroupAiChase.HasOrder(CoreGame.GuidOf(s.Owner)), forced, tank && Hunts(s)) || StrikeTarget.Kept(s) != null) return null;
        var physical = tank || s.Role is GroupAiRole.Melee or GroupAiRole.Ranged;
        var candidates = new List<GroupAiRules.FocusCandidate>();
        string goesFor = null;
        foreach (var enemy in s.Enemies)
        {
            // A tank draws in nobody who is not in the fight yet.
            if (tank && CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatState() != CombatState.InCombat) continue;
            if (GroupAiRoleMoves.GoesFor(s.Owner, enemy.Unit.Cast<IEntity>())) goesFor = enemy.Guid;
            candidates.Add(new GroupAiRules.FocusCandidate
            {
                Guid = enemy.Guid,
                Rank = GroupAiRules.FocusRank(RoleOf(enemy.Unit), physical),
                Share = enemy.Share,
                Distance = enemy.Distance,
                Reachable = GroupAiChaseRules.InReach(enemy.Reach, range) && !GroupAiChase.Blocks(s.Guid, enemy.Guid, enemy.Reach, range)
            });
        }
        var boss = GroupAiSettings.AddsFirst ? s.Boss?.Guid.ToString() : null;
        var pick = GroupAiRules.BesidePick(candidates, goesFor, boss, fightStart.TryGetValue(s.Guid, out var seed) ? seed : 0);
        return pick == null ? null : s.Enemies.Find(enemy => enemy.Guid == pick);
    }

    // Whether the tank is after an enemy for the sake of somebody else: the attacker it stepped out to, or a target that attacks another member.
    private static bool Hunts(GroupAiSituation s)
    {
        if (GroupAiRoleMoves.GoesToFoe(CoreGame.GuidOf(s.Owner))) return true;
        var victim = s.CombatTarget == null ? null : CoreGame.Component<CombatInfoComponent>(s.CombatTarget)?.GetCombatTarget()?.Guid.ToString();
        return victim != null && s.Allies.Exists(ally => ally.Guid == victim);
    }

    private static IEntity Hold(GroupAiSituation s, GroupAiSituation.Figure foe, string reason, float now)
    {
        var previous = HeldTarget(s.Guid);
        held[s.Guid] = (foe.Guid, now);
        if (previous != foe.Guid)
        {
            var role = RoleOf(foe.Unit);
            GroupAiPolicy.Log(GroupAiRules.FocusLine(s.Guid, foe.Guid, previous, GroupAiRules.FocusRank(role, s.Role is GroupAiRole.Melee or GroupAiRole.Ranged),
                role, reason, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        }
        return foe.Unit.Cast<IEntity>();
    }

    private static bool Reachable(GroupAiSituation s, bool melee, int distance, int range, int nearest, bool keep)
        => s.Role == GroupAiRole.Ranged ? GroupAiReachRules.RangedReachable(distance, range, nearest, keep) : GroupAiRules.FocusReachable(melee, distance, range, nearest);

    // Whether the member can stay on this enemy with a skill of this range.
    internal static bool InFocusReach(GroupAiSituation s, GroupAiSituation.Figure foe, int range)
    {
        var nearest = int.MaxValue;
        foreach (var enemy in s.Enemies) nearest = Math.Min(nearest, enemy.Distance);
        return Reachable(s, s.Role == GroupAiRole.Melee, foe.Reach, range, nearest, true) && !GroupAiChase.Blocks(s.Guid, foe.Guid, foe.Reach, range);
    }

    private static IEntity Shot(GroupAiSituation s, GroupAiSituation.Figure focus, int range, int nearest)
    {
        if (s.Role != GroupAiRole.Ranged || !GroupAiReachRules.RangedInterim(focus.Reach, range, nearest)) return focus.Unit.Cast<IEntity>();
        GroupAiSituation.Figure interim = null;
        foreach (var enemy in s.Enemies)
            if (enemy.Reach <= Math.Max(1, range) && (interim == null || enemy.Distance < interim.Distance)) interim = enemy;
        return (interim ?? focus).Unit.Cast<IEntity>();
    }

    internal static void EndFight(string guid)
    {
        fightStart.Remove(guid);
        held.Remove(guid);
        StrikeTarget.Release(guid);
    }
}
