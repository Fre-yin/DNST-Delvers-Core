using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiStance
{
    private const string SeedSkill = "SKILL_StrangeSeed";

    private sealed class State
    {
        internal UnitEntity Unit;
        internal string Mode = "";
        internal float LastOrder = float.MinValue;
        internal float LastPlayerOrder = float.MinValue;
        internal string QuietReason = "-";
        internal bool OnlyNoted;
        internal bool WasIn;
        // Out of its place for a member in an emergency, and when that walk was last seen under way.
        internal bool OutForEmergency;
        internal float WalkedAt;
        internal float OutOfCombatSince = float.NaN;
        internal bool FightEnded;
        // No decision of its own since the player's last order.
        internal bool Undecided;
        // Its running decision is the first one since that order.
        internal bool First;
    }

    private static readonly Dictionary<string, State> states = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        states.Clear();
        ForgetSeedSteps();
        GroupAiPlayerAction.Reset();
        GroupAiOrderReach.Reset();
    }

    // Whether Core steers the party at all, by the group AI or a formation. An order the player gives without both is only noted: it answers
    // what a mod's skill may do by itself (PlayerSteers, GroupAiChase.StandingTarget) and is no order for anything else.
    internal static bool CoreSteers => GroupAiSettings.Enabled || GroupAiFormation.Active;

    internal static bool PlayerQuiet(string guid) => PlayerSteers(guid) && !states[guid].OnlyNoted;

    // The player steers the unit, whether Core steers the party or not.
    internal static bool PlayerSteers(string guid)
        => guid != null && states.TryGetValue(guid, out var state) && GroupAiRules.StancePlayerQuiet(GameClock.Now, state.LastPlayerOrder);

    // Whether the player ordered the member after this moment, or an order of the player went on after it.
    internal static bool OrderedSince(string guid, float since) => guid != null && states.TryGetValue(guid, out var state) && state.LastPlayerOrder > since;

    // The member chose for itself again (GroupAiDecideSkillPatch, past the player's hand).
    internal static void NoteDecision(UnitEntity unit)
    {
        if (states.Count == 0 || unit == null || !states.TryGetValue(unit.Guid.ToString(), out var state)) return;
        state.First = state.Undecided;
        state.Undecided = false;
    }

    // Whether the member decides for the first time since the player's last order.
    internal static bool DecidesFirst(string guid) => guid != null && states.TryGetValue(guid, out var state) && state.First;

    // Whether the player's last order is over and the member has not chosen for itself since.
    internal static bool Undecided(string guid) => guid != null && states.TryGetValue(guid, out var state) && state.Undecided && !PlayerQuiet(guid);

    // The task of the player's last order goes on (GroupAiPlayerAction): the quiet starts at its end.
    internal static void StillSteered(string guid, float now)
    {
        if (states.TryGetValue(guid, out var state)) state.LastPlayerOrder = now;
    }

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
        state.OnlyNoted = !CoreSteers;
        state.Undecided = !state.OnlyNoted;
        state.QuietReason = "player task=" + (task ?? "-");
        GroupAiPolicy.Log(GroupAiRules.StanceOrderLine(unit.Guid.ToString(), "player", task, null, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0, via ?? "-"));
    }

    // late: after a choice that brought no heal (GroupAiHealFirst).
    internal static bool TryMove(GroupAiSituation s, string lastRule, bool late = false)
    {
        if (s.Role != GroupAiRole.Heal || s.Enemies.Count == 0) return false;
        var state = StateOf(s.Owner);
        var now = GameClock.Now;
        var at = s.Self.Position;
        var forced = Forced(s.Owner, out var taunted);
        var quiet = PlayerQuiet(s.Guid);

        var distance = GroupAiRules.StanceCells(CoreSettings.Number(GroupAiRules.StanceDistanceKey), GroupAiRules.StanceDistanceDefault);
        var castDistance = GroupAiRules.StanceCells(CoreSettings.Number(GroupAiRules.StanceCastDistanceKey), GroupAiRules.StanceCastDistanceDefault);
        var nearest = int.MaxValue;
        foreach (var enemy in s.Enemies) nearest = Math.Min(nearest, enemy.Distance);

        // Of those in an emergency the ones that still stand first.
        GroupAiSituation.Figure wanted = null;
        var wantedEmergency = false;
        foreach (var ally in s.Allies)
        {
            if (ally.Unit == null || ally.Unit.IsDead || !Emergency(ally.Unit)) continue;
            if (wanted == null || GroupAiRoleRules.CompareCritical(GroupAiFormation.Lying(ally.Unit), ally.Share, GroupAiFormation.Lying(wanted.Unit), wanted.Share) < 0) wanted = ally;
            wantedEmergency = true;
        }
        if (wanted == null && s.LowestAlly != null && s.LowestAlly.Share < GroupAiRules.HealShare && s.LowestAlly.Distance > 0) wanted = s.LowestAlly;
        // So she does on the cell the player sent her to in the fight (GroupAiHandPlace).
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
        // In the role tank at an attacker she stepped in to, she does not step back from it (GroupAiRoleMoves).
        if (mode == "back" && GroupAiRoleMoves.StaysAtFoe(CoreGame.GuidOf(s.Owner))) mode = "hold";
        if (!GroupAiRules.StanceMovesHeld(holds, mode)) return false;
        if (mode is "none" or "hold" || !GameClockRules.Elapsed(now, state.LastOrder, GroupAiRules.StanceOrderSeconds))
        {
            Note(s, state, mode, nearest, null, quiet ? "quiet:" + state.QuietReason : taunted ? "taunt-ignored" : null);
            return false;
        }
        // Somebody in an emergency she can heal from here goes before the distance.
        if (GroupAiHealFirstRules.Waits(mode, due: true, late) && GroupAiHealFirst.StepWaits(s)) return false;

        var foes = s.Enemies.ConvertAll(e => new EscapeRules.Foe(e.Position.x, e.Position.y, false));
        var occupied = new HashSet<(int, int)>();
        foreach (var e in s.Enemies) occupied.Add((e.Position.x, e.Position.y));
        foreach (var a in s.Allies) occupied.Add((a.Position.x, a.Position.y));
        bool Walkable(int x, int y) => !occupied.Contains((x, y)) && !GroupAiZones.InOwnZone(s.Guid, x, y) && IsMovable(s, x, y);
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
        state.OutForEmergency = holds && mode == "emergency";
        state.WalkedAt = now;
        state.Mode = "";
        Note(s, state, mode, nearest, pick.X + "," + pick.Y, taunted ? pick.Mode + ",taunt-ignored" : pick.Mode);
        return true;
    }

    internal static void OnGameTick()
    {
        if (states.Count == 0) return;
        GroupAiPlayerAction.OnGameTick();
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
            GroupAiChase.LookAtOrder(state.Unit, now);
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

    internal static bool Emergency(UnitEntity unit)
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

    // Whether she walked to somebody in an emergency and has not healed since.
    internal static bool LeftToHeal(string guid)
        => states.TryGetValue(guid, out var state) && state.WasIn && !(IsHealRule(GroupAiPolicy.LastRule(guid)) && GroupAiPolicy.LastRuleAt(guid) > state.LastOrder);

    // A healer that left its place for a member in an emergency stays out until its heal is cast, or a short while when none comes
    // (GroupAiRules.SeedStepWaits); an order of the player ends that.
    internal static bool OutForEmergency(UnitEntity unit, float now)
    {
        var guid = unit.Guid.ToString();
        if (!states.TryGetValue(guid, out var state) || !state.OutForEmergency) return false;
        if (!PlayerQuiet(guid))
        {
            if (GroupAiMoveWatch.Goal(unit)?.Reason == EmergencyWalk)
            {
                state.WalkedAt = now;
                return true;
            }
            var healed = !LeftToHeal(guid);
            if (GroupAiRules.SeedStepWaits(healed, now - (healed ? GroupAiPolicy.LastRuleAt(guid) : state.WalkedAt), SkillUnderWay.Of(unit, out _, out _) != null)) return true;
        }
        state.OutForEmergency = false;
        return false;
    }

    private const string EmergencyWalk = "stance-emergency";

    private static bool IsMovable(GroupAiSituation s, int x, int y)
    {
        try
        {
            return GroupAiGround.Takes(s.InMap, x, y);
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
