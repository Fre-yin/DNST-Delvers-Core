using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using RockSummon = global::Refactor.Combat.AffecterRelated.AFFECTER_PulsatingRock.Passive_PulsatingRockSummon;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using RockSummon = Il2CppRefactor.Combat.AffecterRelated.AFFECTER_PulsatingRock.Passive_PulsatingRockSummon;
#endif

namespace DungeonSettlersDelvers.Core;

// The game side of GroupAiRockRules. In a formation the role damage chooses its rocks with the enemies in the grid (GroupAiRoleMoves);
// without one, with its own switch off, and placed by hand in a fight, a damage dealer chooses here before each skill. A rock is struck with the basic attack alone
// (GroupAiBuildings).
internal static class GroupAiRocks
{
    // A rock as a possible target: its entity, its nearest cell and how far that is.
    internal sealed class Spot
    {
        internal IEntity Entity { get; init; }
        internal string Guid { get; init; }
        internal Vector2Int At { get; init; }
        internal int Distance { get; init; }
        internal float Left { get; init; }
    }

    private static readonly Dictionary<string, (string Rock, float At, string By)> goals = new(StringComparer.Ordinal);
    private sealed class Stone
    {
        internal BuildingEntity Rock { get; init; }
        internal string Guid { get; init; }
        internal float Left { get; init; }
    }

    private static readonly List<Stone> standing = new();
    private static long standingTick = -1;
    private static bool tacTest;
    private static int readFailures;

    internal static bool On => GroupAiRockRules.On(GroupAiSettings.Enabled, GroupAiFormation.Active, tacTest);

    internal static bool SetWithoutGroupAiForTest(bool on)
    {
        tacTest = on;
        Reset();
        DelversHost.Info("CORE_AI_ROCK_TEST enabled=" + (on ? "true" : "false"));
        return true;
    }

    internal static void Reset()
    {
        goals.Clear();
        standing.Clear();
        standingTick = -1;
        GroupAiRockWatch.Reset();
    }

    internal static void ResetLifecycle()
    {
        tacTest = false;
        Reset();
    }

    // The rocks on the shown map with the seconds until the golem, once a tick.
    private static List<Stone> OnMap()
    {
        var tick = Tick();
        if (tick >= 0 && tick == standingTick) return standing;
        standing.Clear();
        standingTick = tick;
        var buildings = CoreGame.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
            if (buildings[i] is { IsDead: false, Key: GroupAiRockRules.RockKey } rock && LeftOf(rock) is { } left) standing.Add(new Stone { Rock = rock, Guid = rock.Guid.ToString(), Left = left });
        return standing;
    }

    // The game's own count at the rock; null when it cannot be read, such a rock is left out.
    private static float? LeftOf(BuildingEntity rock)
    {
        try
        {
            var container = CoreGame.Flow is { } flow ? CoreGame.TickHandler(flow.CurrentMap)?._passiveActions : null;
            if (!BanditPassives.Holds(container, rock.Cast<IEntity>(), GroupAiRockRules.Summons)) return null;
            var summon = container._passiveActions[rock.Guid][GroupAiRockRules.Summons]?.TryCast<RockSummon>();
            var values = summon?.Values;
            return values == null || values.Length == 0 ? null : GroupAiRockRules.Left(values[0], summon._timeCounter);
        }
        catch (Exception ex)
        {
            if (++readFailures <= 3) DelversHost.Warning("CORE_AI_ROCK_READ_FAILED: " + ex.Message);
            return null;
        }
    }

    // The rocks this member may choose from (GroupAiRockRules.For). begun: the target it goes for. counts: which rocks are looked at at all.
    internal static List<Spot> For(UnitEntity self, string begun, int range, int? farthest, Func<Vector2Int, bool> counts, Func<IEntity, Vector2Int, int, bool> way)
    {
        var spots = new List<Spot>();
        if (!On || CoreGame.InMap is not { } inMap) return spots;
        var guid = self.Guid.ToString();
        var from = inMap.GetLogicalPosition(self.Guid);
        var rocks = new List<GroupAiRockRules.Rock>();
        foreach (var rock in OnMap())
        {
            var entity = rock.Rock.Cast<IEntity>();
            var at = GroupAiFormation.NearestCell(inMap, from, entity);
            if (!counts(at))
            {
                GroupAiRockWatch.Chose(guid, rock.Guid, farthest == null ? GroupAiRockLogRules.OutOfGrid : GroupAiRockLogRules.OffMiddle);
                continue;
            }
            var distance = GroupAiSituation.Distance(from, at);
            spots.Add(new Spot { Entity = entity, Guid = rock.Guid, At = at, Distance = distance, Left = rock.Left });
            rocks.Add(new GroupAiRockRules.Rock { Guid = rock.Guid, Distance = distance, Left = rock.Left, Taken = TakenByOther(guid, rock.Guid), Way = () => way(entity, at, distance) });
        }
        if (spots.Count == 0) return spots;
        var why = GroupAiRockRules.Judge(rocks, begun, range, farthest);
        for (var i = 0; i < why.Length; i++) GroupAiRockWatch.Chose(guid, spots[i].Guid, why[i]);
        return spots.Where((_, i) => why[i] == null).ToList();
    }

    private static bool TakenByOther(string member, string rock)
    {
        foreach (var (other, goal) in goals)
            if (other != member && goal.Rock == rock && !GameClock.Elapsed(goal.At, GroupAiRockRules.TakenSeconds)
                && Guid.TryParse(other, out var guid) && CoreGame.FindUnit(guid) is { IsDead: false } unit && !TacticalFormation.IsDown(unit)) return true;
        return false;
    }

    // What the member goes for now: a rock, or null for an enemy or nobody.
    internal static void Note(string member, string rock, string by, int distance)
    {
        goals.TryGetValue(member, out var before);
        if (rock == null) goals.Remove(member);
        else goals[member] = (rock, GameClock.Now, by);
        if (before.Rock == rock) return;
        var known = OnMap().Find(each => each.Guid == (rock ?? before.Rock));
        GroupAiPolicy.Log(GroupAiRockRules.Line(member, rock ?? before.Rock, rock != null ? "go" : known == null ? "gone" : "leave", rock != null ? by : before.By, distance, known?.Left ?? 0f, Tick()));
    }

    // The choice of a member without a formation or placed by hand, by the same order as in the grid: a healer, one that attacks somebody
    // other than a tank, the rock, the rest, a boss last. With an enemy first nothing changes for the rules that follow.
    internal static void Look(GroupAiSituation s)
    {
        if (OwnChoice(s.Owner) is not { } by) return;
        var pick = On && GroupAiRockRules.Goes(s.Role) && Free(s.Owner) && OnMap().Count > 0 ? Pick(s, by) : null;
        if (pick != null || goals.ContainsKey(s.Guid)) Note(s.Guid, pick?.Guid, by, pick?.Distance ?? -1);
    }

    // The same choice while the global cooldown runs: the blows at a rock need no skill, so it does not wait for its end. Null for no rock.
    internal static ActiveSkill_Base StrikeInCooldown(DecidePlayerCombatBehaviour decide)
    {
        if (!On || OnMap().Count == 0 || OwnChoice(decide._owner) == null) return null;
        var s = GroupAiSituation.Build(decide, withSlots: true);
        Look(s);
        return GoesFor(s.Guid) ? GroupAiBuildings.TakesSkill(s) : null;
    }

    private static string OwnChoice(UnitEntity unit)
        => GroupAiRockRules.OwnChoice(GroupAiFormation.Leads(CoreGame.GuidOf(unit)), GroupAiFormation.PlacedByHand(CoreGame.GuidOf(unit)), GroupAiRoles.PlayerOf(unit.Guid.ToString()) == TacticalRole.Damage);

    // Whether the member is one that deals damage, by its role in the formation or its own.
    internal static bool Suits(UnitEntity unit)
        => GroupAiFormation.Leads(CoreGame.GuidOf(unit)) ? GroupAiRoles.PlayerOf(unit.Guid.ToString()) == TacticalRole.Damage
            : GroupAiRoles.Known(unit.Guid.ToString()) is GroupAiRole role && GroupAiRockRules.Goes(role);

    private static GroupAiGridTargetRules.Foe Pick(GroupAiSituation s, string by)
    {
        var range = Math.Max(1, GroupAiChase.SkillRange(s.Owner, s.BasicAttack));
        // On the cell the player sent it to in the fight it goes for none that it does not strike from there.
        var stays = GroupAiHandPlace.Holds(s.Owner);
        var cells = GroupAiRockRules.Cells(stays);
        var held = GroupAiFocus.HeldTarget(s.Guid) ?? s.CombatTarget?.Guid.ToString();
        var begun = goals.TryGetValue(s.Guid, out var goal) && OnMap().Exists(rock => rock.Guid == goal.Rock) ? goal.Rock : held;
        bool GetsTo(IEntity target, int distance)
            => distance <= range || (GroupAiOrderReach.CanWalk(s.Owner) && GroupAiOrderReach.CanGetTo(s.Owner, target, range));
        var foes = For(s.Owner, begun, range, cells, at => by != GroupAiRockRules.Hand || GroupAiChase.WalksTo(s.Owner, s.Role, at, range), (rock, _, distance) => GetsTo(rock, distance))
            .ConvertAll(rock => GroupAiGridTargetRules.Stone(rock.Guid, (rock.At.x, rock.At.y), rock.Distance, range));
        if (foes.Count == 0) return null;
        foreach (var enemy in s.Enemies)
        {
            if ((stays || enemy.Guid != begun) && GroupAiRockRules.Steps(enemy.Reach, range) > cells) continue;
            var target = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatTarget()?.TryCast<UnitEntity>();
            foes.Add(new GroupAiGridTargetRules.Foe
            {
                Guid = enemy.Guid,
                At = (enemy.Position.x, enemy.Position.y),
                Distance = enemy.Reach,
                Struck = enemy.Reach <= range,
                Finishable = enemy.Guid == held && enemy.Reach <= (s.Role == GroupAiRole.Melee ? range : 1),
                Share = enemy.Share,
                Boss = enemy.Guid == s.Boss?.Guid.ToString(),
                Heals = GroupAiFocus.RoleOf(enemy.Unit) == GroupAiRules.EnemyHeal,
                OnNonTank = target != null && target.Faction == FactionType.Player && GroupAiRoles.Known(target.Guid.ToString()) != GroupAiRole.Shield,
                Way = () => !GroupAiChase.Blocks(s.Guid, enemy.Guid, enemy.Reach, range) && GetsTo(enemy.Unit.Cast<IEntity>(), enemy.Reach),
            });
        }
        var pick = GroupAiGridTargetRules.Choose(foes, begun, false, GroupAiSettings.AddsFirst).Foe;
        return pick is { IsStone: true } ? pick : null;
    }

    // No order of the player, no taunt and no stay in a seed.
    private static bool Free(UnitEntity unit) => Kept(unit) == null;

    private static string Kept(UnitEntity unit)
        => GroupAiChase.HasOrder(CoreGame.GuidOf(unit)) ? "order"
            : GroupAiPlayerHand.Steers(unit) ? "steered"
            : GroupAiSeedStay.Staying(unit) || GroupAiSeedStay.Waiting(unit) ? "seed"
            : CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null ? "taunted" : null;

    // The same for the log, with a member that lies, waits for orders or does not attack by itself.
    internal static string KeptOff(UnitEntity unit)
        => TacticalFormation.IsDown(unit) ? "lies" : GroupAiSettings.Enabled && !GroupAiGate.OpenFor(unit) ? "wait" : Kept(unit);

    private static bool GoesFor(string member) => goals.ContainsKey(member);

    internal static bool GoesFor(string member, string rock) => goals.TryGetValue(member, out var goal) && goal.Rock == rock;

    // The rocks on the shown map for the log.
    internal static List<(string Guid, (int X, int Y) At, float Left)> Standing()
    {
        var all = new List<(string Guid, (int X, int Y) At, float Left)>();
        if (CoreGame.InMap is not { } inMap) return all;
        foreach (var stone in OnMap())
        {
            var at = inMap.GetLogicalPosition(stone.Rock.Guid);
            all.Add((stone.Guid, (at.x, at.y), stone.Left));
        }
        return all;
    }

    // No enemy is left: a rock alone is no fight.
    internal static void Over(string member)
    {
        if (!GoesFor(member)) return;
        var states = Enemies();
        GroupAiPolicy.Log(GroupAiRockRules.OverLine(member, states.Count(state => state == CombatState.Awaring), states.Count(state => state == CombatState.Unawared), Tick()));
        Drop(member);
    }

    internal static void Drop(string member)
    {
        if (goals.ContainsKey(member)) Note(member, null, null, -1);
    }

    // Whether the member stays at its rock although no enemy is near it.
    internal static bool GoesOn(UnitEntity unit) => GroupAiRockRules.GoesOn(goals.ContainsKey(unit.Guid.ToString()), AnyFights);

    private static bool AnyFights()
    {
        foreach (var state in Enemies()) if (GroupAiRockRules.Counts(state == CombatState.InCombat, state == CombatState.Awaring)) return true;
        return false;
    }

    private static List<CombatState> Enemies()
    {
        var states = new List<CombatState>();
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && unit.Faction == FactionType.Enemy
                && CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() is { } state) states.Add(state);
        return states;
    }

    // The rock the member goes for, while it stands. None for one that waits for orders.
    internal static IEntity Goal(UnitEntity unit)
    {
        if (goals.Count == 0 || unit == null || !On || !goals.TryGetValue(unit.Guid.ToString(), out var goal) || !Free(unit)) return null;
        if (GroupAiSettings.Enabled && !GroupAiGate.OpenFor(unit)) return null;
        var rock = Find(goal.Rock);
        return rock != null && (OwnChoice(unit) != null || GroupAiRoleMoves.GoesFor(unit, rock)) ? rock : null;
    }

    internal static IEntity Find(string guid)
    {
        foreach (var rock in OnMap())
            if (rock.Guid == guid) return rock.Rock.Cast<IEntity>();
        return null;
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? -1;
}
