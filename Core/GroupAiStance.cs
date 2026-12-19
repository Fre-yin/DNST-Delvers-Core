using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiStance
{
    private const string SeedSkill = "SKILL_StrangeSeed";

    private sealed class State
    {
        internal UnitEntity Unit;
        internal string Mode = "";
        internal float LastOrder = float.MinValue;
        internal float LastPlayerOrder = float.MinValue;
        internal string QuietReason = "-";
        internal bool WasIn;
        internal float OutOfCombatSince = float.NaN;
        internal bool FightEnded;
    }

    private static readonly Dictionary<string, State> states = new(StringComparer.Ordinal);

    internal static void Reset() => states.Clear();

    internal static bool PlayerQuiet(string guid)
        => guid != null && states.TryGetValue(guid, out var state) && GroupAiRules.StancePlayerQuiet(GameClock.Now, state.LastPlayerOrder);

    private static State StateOf(UnitEntity unit)
    {
        var guid = unit.Guid.ToString();
        if (!states.TryGetValue(guid, out var state)) states[guid] = state = new State();
        state.Unit = unit;
        return state;
    }

    internal static void NotePlayerOrder(UnitEntity unit, string task, string via = null)
    {
        if (unit == null) return;
        var state = StateOf(unit);
        state.LastPlayerOrder = GameClock.Now;
        state.QuietReason = "player task=" + (task ?? "-");
        GroupAiPolicy.Log(GroupAiRules.StanceOrderLine(unit.Guid.ToString(), "player", task, null, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, via ?? "-"));
    }

    internal static bool TryMove(GroupAiSituation s, string lastRule)
    {
        if (s.Role != GroupAiRole.Heal || s.Enemies.Count == 0) return false;
        var state = StateOf(s.Owner);
        var now = GameClock.Now;
        var at = s.Self.Position;
        var forced = Forced(s.Owner, out var taunted);
        var quiet = GroupAiRules.StancePlayerQuiet(now, state.LastPlayerOrder);

        var distance = GroupAiRules.StanceCells(CoreSettings.Number(GroupAiRules.StanceDistanceKey), GroupAiRules.StanceDistanceDefault);
        var castDistance = GroupAiRules.StanceCells(CoreSettings.Number(GroupAiRules.StanceCastDistanceKey), GroupAiRules.StanceCastDistanceDefault);
        var nearest = int.MaxValue;
        foreach (var enemy in s.Enemies) nearest = Math.Min(nearest, enemy.Distance);

        GroupAiSituation.Figure wanted = null;
        var wantedEmergency = false;
        foreach (var ally in s.Allies)
        {
            if (ally.Unit == null || ally.Unit.IsDead || !Emergency(ally.Unit)) continue;
            if (wanted == null || ally.Share < wanted.Share) wanted = ally;
            wantedEmergency = true;
        }
        if (wanted == null && s.LowestAlly != null && s.LowestAlly.Share < GroupAiRules.HealShare && s.LowestAlly.Distance > 0) wanted = s.LowestAlly;
        var holds = GroupAiFormation.Holds(s.Owner);
        if (!wantedEmergency && holds) return false;
        var reach = HealReach(s);
        var castPending = wanted != null && reach > 0 && wanted.Distance > reach;
        var justCast = state.WasIn && IsHealRule(lastRule) && GroupAiPolicy.LastRuleAt(s.Guid) > state.LastOrder;
        var taunter = taunted ? s.Enemies.Find(e => e.Guid == forced) : null;
        var maxReach = MaxReach(s);
        var tauntApproach = taunter != null && GroupAiRules.StanceTauntApproach(true, taunter.Distance, maxReach);
        var waitsToCast = state.WasIn && wanted != null && reach > 0 && !castPending && !justCast;
        var mode = GroupAiRules.HealerStance(nearest, distance, castPending, justCast, castPending && wantedEmergency, quiet, tauntApproach, waitsToCast);
        if (!GroupAiRules.StanceMovesHeld(holds, mode)) return false;
        if (mode is "none" or "hold" || !GameClockRules.Elapsed(now, state.LastOrder, GroupAiRules.StanceOrderSeconds))
        {
            Note(s, state, mode, nearest, null, quiet ? "quiet:" + state.QuietReason : taunted ? "taunt-ignored" : null);
            return false;
        }

        var foes = s.Enemies.ConvertAll(e => new EscapeRules.Foe(e.Position.x, e.Position.y, false));
        var occupied = new HashSet<(int, int)>();
        foreach (var e in s.Enemies) occupied.Add((e.Position.x, e.Position.y));
        foreach (var a in s.Allies) occupied.Add((a.Position.x, a.Position.y));
        bool Walkable(int x, int y) => !occupied.Contains((x, y)) && IsMovable(s, x, y);
        var seed = EscapeRules.SeedOf(s.Guid, (long)now);
        EscapeRules.Pick pick;
        if (mode == "taunt")
            pick = EscapeRules.Approach(at.x, at.y, taunter.Position.x, taunter.Position.y, maxReach, foes, GroupAiRules.StanceInSteps, 0,
                GroupAiRules.StanceTauntMinDistance, Walkable, seed);
        else if (mode is "in" or "emergency")
        {
            var (steps, passFoes, minFoe) = GroupAiRules.StanceApproach(mode == "emergency", castDistance);
            pick = EscapeRules.Approach(at.x, at.y, wanted.Position.x, wanted.Position.y, reach, foes, steps, passFoes, minFoe, Walkable, seed);
        }
        else
        {
            var friends = s.Allies.ConvertAll(a => (a.Position.x, a.Position.y));
            var hurt = new List<(int X, int Y)>();
            if (wanted != null) hurt.Add((wanted.Position.x, wanted.Position.y));
            pick = EscapeRules.Choose(at.x, at.y, foes, friends, reach > 0 ? reach : distance, GroupAiRules.StanceBackSteps, Walkable, seed, hurt);
        }
        if (pick == null || (pick.X == at.x && pick.Y == at.y))
        {
            Note(s, state, mode, nearest, null, "nocell");
            return false;
        }
        var to = new Vector2Int(pick.X, pick.Y);
        if (!GroupAiZones.OrderMove(s.Owner, to, "stance-" + mode)) return false;
        state.LastOrder = now;
        state.WasIn = mode is "in" or "emergency";
        state.Mode = "";
        Note(s, state, mode, nearest, pick.X + "," + pick.Y, taunted ? pick.Mode + ",taunt-ignored" : pick.Mode);
        return true;
    }

    internal static void OnGameTick()
    {
        if (states.Count == 0) return;
        var now = GameClock.Now;
        foreach (var pair in states)
        {
            var state = pair.Value;
            if (state.Unit == null) continue;
            var down = state.Unit.IsDead || GroupAiBandits.IsDowned(state.Unit);
            var info = CoreGame.Component<CombatInfoComponent>(state.Unit.Cast<IEntity>());
            var inCombat = !down && info?.GetCombatState() == CombatState.InCombat;
            if (inCombat) state.OutOfCombatSince = float.NaN;
            else if (float.IsNaN(state.OutOfCombatSince)) state.OutOfCombatSince = now;
            var over = GroupAiRules.StanceFightOver(down, inCombat, float.IsNaN(state.OutOfCombatSince) ? 0f : now - state.OutOfCombatSince);
            if (over && !state.FightEnded)
            {
                state.FightEnded = true;
                GroupAiFocus.EndFight(pair.Key);
            }
            else if (inCombat) state.FightEnded = false;
            GroupAiChase.NoteFight(pair.Key, inCombat, over);
        }
    }

    private static string Forced(UnitEntity unit, out bool taunted)
    {
        var forced = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget();
        taunted = forced != null && CoreGame.Affecters(unit)?.Has(GroupAiRules.TauntKey) == true;
        return forced?.Guid.ToString();
    }

    private static int MaxReach(GroupAiSituation s)
    {
        var reach = 0;
        foreach (var slot in s.Slots)
            if (slot?.Data != null) reach = Math.Max(reach, slot.Data.Range);
        return reach;
    }

    internal static bool AllyInEmergency(GroupAiSituation s)
    {
        foreach (var ally in s.Allies)
            if (ally.Unit != null && !ally.Unit.IsDead && Emergency(ally.Unit)) return true;
        return false;
    }

    private static bool Emergency(UnitEntity unit)
        => GroupAiRules.HealerEmergency(CoreGame.Stat(unit, StatType.HealthBody), CoreGame.Stat(unit, StatType.HealthHead),
            CoreGame.Stat(unit, StatType.MaxHealthHead), Wounds.Buffer(CoreGame.GuidOf(unit)), CoreGame.Stat(unit, StatType.MaxHealthTotal));

    private static int HealReach(GroupAiSituation s)
    {
        var reach = 0;
        foreach (var key in new[] { LifebloomRules.SkillKey, SeedSkill })
        {
            var slot = s.Find(key);
            if (slot?.Data != null && slot.Free) reach = Math.Max(reach, slot.Data.Range);
        }
        return reach;
    }

    private static bool IsHealRule(string rule)
        => rule != null && rule.StartsWith("heal-", StringComparison.Ordinal) && !rule.StartsWith("heal-damage", StringComparison.Ordinal)
           && rule != "heal-wait";

    private static bool IsMovable(GroupAiSituation s, int x, int y)
    {
        try
        {
            var tile = new Vector2Int(x, y);
            return s.InMap.GetNearMovablePosition(tile) == tile;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void Note(GroupAiSituation s, State state, string mode, int nearest, string to, string reason)
    {
        if (to == null && state.Mode == mode) return;
        state.Mode = to == null ? mode : "";
        GroupAiPolicy.Log(GroupAiRules.StanceLine(s.Guid, mode, nearest, to, reason, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, s.Self.Share));
    }
}
