#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using TaskBase = global::Refactor.Task.Task_Base;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using TaskBase = Il2CppRefactor.Task.Task_Base;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiChase
{
    private sealed class RefusalReport
    {
        internal string Skill = "";
        internal string Target = "";
        internal string Reason = "";
        internal float At;
        internal int Count;
    }

    private static readonly Dictionary<string, CastRefusal> refusals = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, CastWatch> watches = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, RefusalReport> reports = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, PlayerOrder> orders = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> lastStep = new(StringComparer.Ordinal);
    private static readonly HashSet<string> gathering = new(StringComparer.Ordinal);
    private static int chaseCells = (int)GroupAiChaseRules.ChaseDefault, gatherCells = (int)GroupAiChaseRules.GatherDefault;
    private static int lines, refusalLines;
    // Holds runs at every pass of a member's tree (the game's ShouldCancelSkill): the party's middle and the ordered foes are read once a
    // tick.
    private static readonly List<MiddleMember> middleMembers = new();
    private static readonly GroupMiddle groupMiddle = new();
    private static readonly Dictionary<string, float> backAt = new(StringComparer.Ordinal);
    private static (int X, int Y)? middleCell;
    private static long middleTick = -1, foesTick = -1;
    private static readonly Dictionary<string, IEntity> foes = new(StringComparer.Ordinal);
    private static readonly Dictionary<(IntPtr Unit, IntPtr Target), bool> orderedSeen = new();
    private static long orderedTick = -1;

    internal static void Reset()
    {
        refusals.Clear();
        watches.Clear();
        reports.Clear();
        orders.Clear();
        lastStep.Clear();
        gathering.Clear();
        middleTick = foesTick = orderedTick = -1;
        groupMiddle.Reset();
        backAt.Clear();
        orderedSeen.Clear();
        middleCell = null;
        foes.Clear();
        chaseCells = GroupAiChaseRules.Cells(CoreSettings.Number(GroupAiChaseRules.ChaseKey), GroupAiChaseRules.ChaseDefault);
        gatherCells = GroupAiChaseRules.Cells(CoreSettings.Number(GroupAiChaseRules.GatherKey), GroupAiChaseRules.GatherDefault);
        lines = 0;
        refusalLines = 0;
    }

    private static bool Steered(UnitEntity owner)
        => owner != null && owner.Faction == FactionType.Player && GroupAiSettings.Enabled && !Summoned(owner);

    private static bool Summoned(UnitEntity unit) => !string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>()));

    // True when the member holds instead of walking toward the task's target out of reach. The game's move step runs for a target in
    // reach too, so the reach comes first (GroupAiChaseRules.Hold).
    internal static bool Holds(UnitEntity owner, ActCombatBehaviourTask task)
    {
        if (!Steered(owner) || GroupAiPlayerHand.Steers(owner) || task == null || task.TargetEntity == null || task.Skill == null) return false;
        var guid = owner.Guid.ToString();
        if (GroupAiRoles.Known(guid) is not GroupAiRole role) return false;
        var inMap = CoreGame.InMap;
        var middle = Middle();
        if (inMap == null || middle == null) return false;
        var target = task.TargetEntity;
        if (GroupAiRoleMoves.GoesFor(owner, target)) return false;
        var range = SkillRange(owner, task.Skill.Key);
        var at = inMap.GetLogicalPosition(target.Guid);
        var from = inMap.GetLogicalPosition(owner.Guid);
        var distance = GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, target));
        var inReach = GroupAiChaseRules.InReach(distance, range);
        var fromMiddle = GroupAiRules.Distance(at.x, at.y, middle.Value.X, middle.Value.Y);
        var ordered = Ordered(owner, target);
        var reason = GroupAiChaseRules.Hold(role, IsFoe(target), range, fromMiddle, chaseCells, inReach, ordered);
        if (reason == null)
        {
            if (!inReach) Note(guid, role.ToString(), "walk", ordered ? GroupAiChaseRules.OrderReason : null, fromMiddle);
            return false;
        }
        Note(guid, role.ToString(), "hold", reason, fromMiddle);
        Refuse(guid, role.ToString(), task.Skill.Key, target.Guid.ToString(), reason, distance, range, fromMiddle);
        WalkBack(owner, guid, inMap, from, middle.Value);
        return true;
    }

    // Whether the member would walk to an enemy at this cell for an attack of this range, or reaches it from where it stands.
    internal static bool WalksTo(UnitEntity owner, GroupAiRole role, UnityEngine.Vector2Int at, int range)
    {
        if (CoreGame.InMap is not { } inMap || Middle() is not { } middle) return true;
        var inReach = GroupAiChaseRules.InReach(GroupAiSituation.Distance(inMap.GetLogicalPosition(owner.Guid), at), range);
        return GroupAiChaseRules.Hold(role, true, range, GroupAiRules.Distance(at.x, at.y, middle.X, middle.Y), chaseCells, inReach) == null;
    }

    // A member the player left far from the fighting others walks back to them when it has no enemy to go for (GroupMiddle.WalksBack).
    private static void WalkBack(UnitEntity owner, string guid, IInMapDataSupplier inMap, UnityEngine.Vector2Int from, (int X, int Y) middle)
    {
        if (!groupMiddle.IsApart(guid)) return;
        var forced = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>())?.GetForceAttackTarget() != null;
        if (!GroupMiddle.WalksBack(true, GroupAiGate.OpenFor(owner), forced, GroupAiMoveWatch.Holds(owner))) return;
        var now = GameClock.Now;
        if (backAt.TryGetValue(guid, out var sent) && now >= sent && now - sent < GroupAiFormationRules.ReorderSeconds) return;
        var to = new UnityEngine.Vector2Int(middle.X, middle.Y);
        if (!GroupAiGround.Takes(inMap, to.x, to.y)) to = inMap.GetNearMovablePosition(to);
        if (to == from || !GroupAiZones.OrderMove(owner, to, GroupAiAreaWaitRules.WalkBack)) return;
        backAt[guid] = now;
        if (lines++ < GroupAiChaseRules.LogCap) GroupAiPolicy.Log(GroupMiddle.BackLine(guid, (from.x, from.y), (to.x, to.y), Tick()));
    }

    private static bool IsFoe(IEntity target)
    {
        var unit = target.TryCast<UnitEntity>();
        return (unit != null && unit.Faction == FactionType.Enemy) || CoreFaction.IsBandit(target);
    }

    private static void Refuse(string guid, string role, string skill, string target, string reason, int distance, int range, int fromMiddle)
    {
        var now = GameClock.Now;
        if (!refusals.TryGetValue(guid, out var refusal)) refusals[guid] = refusal = new CastRefusal();
        refusal.Skill = skill;
        refusal.Target = target;
        refusal.At = now;
        refusal.Stuck = reason == GroupAiChaseRules.StuckReason;
        if (!reports.TryGetValue(guid, out var report) || report.Skill != skill || report.Target != target || report.Reason != reason)
            reports[guid] = report = new RefusalReport { Skill = skill, Target = target, Reason = reason, At = float.NegativeInfinity };
        report.Count++;
        if (now >= report.At && now - report.At < GroupAiChaseRules.RefusalReportSeconds) return;
        if (refusalLines++ < GroupAiChaseRules.LogCap)
            GroupAiPolicy.Log(GroupAiChaseRules.RefusalLine(guid, role, skill, target, reason, distance, range, fromMiddle, report.Count,
                CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
        report.At = now;
        report.Count = 0;
    }

    internal static void NoteOrder(UnitEntity unit, TaskBase task)
    {
        if (unit == null) return;
        var guid = unit.Guid.ToString();
        var attack = task?.TryCast<ActCombatBehaviourTask>();
        var target = attack?.TargetEntity;
        var ordered = GroupAiChaseRules.OrderTarget(true, attack != null, target != null && (IsFoe(target) || GroupAiBuildings.IsHostile(target)), target?.Guid.ToString());
        orders.TryGetValue(guid, out var current);
        Keep(guid, GroupAiChaseRules.NextOrder(current, true, ordered, false, InCombat(unit), false));
        if (ordered == null) return;
        orders[guid].OnlyNoted = !GroupAiStance.CoreSteers;
        if (refusals.TryGetValue(guid, out var refusal) && refusal.Target == ordered) refusals.Remove(guid);
        watches.Remove(guid);
    }

    private static bool InCombat(UnitEntity unit)
        => CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;

    internal static void NoteFight(string unit, bool inCombat, bool fightOver)
    {
        if (unit != null && orders.TryGetValue(unit, out var current))
            Keep(unit, GroupAiChaseRules.NextOrder(current, false, null, false, inCombat, fightOver));
    }

    // How far this unit reaches with a skill, 1 when unknown: the one place the group AI and the formation ask (GroupAiSkillRange).
    internal static int SkillRange(UnitEntity unit, string key) => GroupAiSkillRange.Of(unit, key);

    internal static bool HasOrder(Guid unit) => orders.Count > 0 && orders.TryGetValue(unit.ToString("D"), out var order) && !order.OnlyNoted;

    internal static IEntity OrderedTarget(UnitEntity unit)
        => unit != null && orders.TryGetValue(unit.Guid.ToString(), out var order) && !order.OnlyNoted ? StandingTarget(unit) : null;

    // The same, whether Core steered the party at the order or not.
    internal static IEntity StandingTarget(UnitEntity unit)
    {
        if (unit == null) return null;
        var guid = unit.Guid.ToString();
        if (!orders.TryGetValue(guid, out var order)) return null;
        var foe = FoeOf(order.Target);
        var next = GroupAiChaseRules.NextOrder(order, false, null, foe == null || GroupAiBuildings.IsGone(foe), false, false);
        Keep(guid, next);
        return next == null ? null : foe;
    }

    // The hostile building the player ordered this member at, for an attack of this range; null for none, under a taunt, and while the
    // member does not get to it.
    internal static IEntity OrderedBuilding(UnitEntity unit, int? range = null)
    {
        if (orders.Count == 0 || OrderedTarget(unit) is not { } target || target.TryCast<BuildingEntity>() == null
            || !orders.TryGetValue(unit.Guid.ToString(), out var order)) return null;
        var forced = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null;
        return GroupAiChaseRules.StrikesBuilding(forced, GroupAiOrderReachRules.Turns(order.Reach, range)) ? target : null;
    }

    // Whether the group AI may use a skill on this enemy by itself (GroupAiChaseRules.MayAim); on none while the player's order leads to a
    // building.
    internal static bool MayAim(GroupAiSituation s, string foe, int? range = null)
        => OrderedBuilding(s.Owner, range) == null && GroupAiChaseRules.MayAim(Lead(s, range)?.Guid, foe);

    // Whether the member gets to the ordered enemy: with the group AI, and without it a member of the formation.
    internal static void LookAtOrder(UnitEntity unit, float now)
    {
        if (OrderedTarget(unit) is not { } foe || !orders.TryGetValue(unit.Guid.ToString(), out var order)
            || !GroupAiChaseRules.LooksAtOrder(GroupAiSettings.Enabled, GroupAiFormation.Leads(CoreGame.GuidOf(unit)))) return;
        GroupAiOrderReach.Look(unit, foe, order.Reach, now);
    }

    // The member does not get to the ordered enemy and strikes another one meanwhile: whether its walk to the ordered one ends here.
    internal static bool TurnsFrom(UnitEntity unit, ActCombatBehaviourTask task)
        => orders.Count > 0 && task?.TargetEntity != null && task.Skill != null && orders.TryGetValue(unit.Guid.ToString(), out var order)
           && order.Target == task.TargetEntity.Guid.ToString() && GroupAiOrderReachRules.Turns(order.Reach, SkillRange(unit, task.Skill.Key));

    // The ordered enemy, or the one struck while the member does not get to it.
    internal static bool Leads(UnitEntity unit, IEntity target)
        => Ordered(unit, target) || (target != null && unit != null && orders.TryGetValue(unit.Guid.ToString(), out var order)
            && GroupAiOrderReachRules.Turns(order.Reach, null) && order.Reach.Instead == target.Guid.ToString());

    // The ordered enemy when it leads this member's choice of target (GroupAiChaseRules.OrderedFirst), else null. While the member does
    // not get to it, the enemy it strikes meanwhile, for every skill that does not reach the ordered one (range, null for any).
    internal static GroupAiSituation.Figure OrderedFoe(GroupAiSituation s, int? range = null)
    {
        if (orders.Count == 0 || OrderedTarget(s.Owner) == null || !orders.TryGetValue(s.Guid, out var order)) return null;
        var forced = CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget() != null;
        var first = GroupAiChaseRules.OrderedFirst(order, forced, s.Enemies.ConvertAll(enemy => enemy.Guid));
        var goes = first != null || (!forced && FoeOf(order.Target)?.TryCast<BuildingEntity>() != null);
        if (goes && GroupAiOrderReachRules.Turns(order.Reach, range) && s.Enemies.Find(enemy => enemy.Guid == order.Reach.Instead) is { } instead)
            return instead;
        return first == null ? null : s.Enemies.Find(enemy => enemy.Guid == first);
    }

    // The enemy a member with a standing order goes for: the one a taunt forces it to attack, else the ordered one; null without an order.
    // While it does not get to the ordered one, the enemy it strikes meanwhile (OrderedFoe).
    internal static GroupAiSituation.Figure Lead(GroupAiSituation s, int? range = null)
    {
        if (orders.Count == 0 || OrderedTarget(s.Owner) == null) return null;
        var forced = CoreGame.Component<CombatInfoComponent>(s.Owner.Cast<IEntity>())?.GetForceAttackTarget()?.Guid.ToString();
        return forced == null ? OrderedFoe(s, range) : s.Enemies.Find(enemy => enemy.Guid == forced);
    }

    internal static bool HelpsInPlace(GroupAiSituation s) => GroupAiChaseRules.HelpsInPlace(Lead(s) != null, GroupAiChaseRules.HelpsUnderOrder);

    // The ordered enemy or building, looked up once a tick.
    private static IEntity FoeOf(string target)
    {
        var tick = Tick();
        if (tick != foesTick)
        {
            foes.Clear();
            foesTick = tick;
        }
        if (tick >= 0 && foes.TryGetValue(target, out var known)) return known;
        var foe = Guid.TryParse(target, out var foeGuid) ? CoreGame.FindUnit(foeGuid)?.Cast<IEntity>() ?? GroupAiBuildings.Find(target) : null;
        if (tick >= 0) foes[target] = foe;
        return foe;
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? -1;

    internal static bool Ordered(UnitEntity unit, IEntity target)
    {
        if (orders.Count == 0 || unit == null || target == null) return false;
        var tick = Tick();
        if (tick != orderedTick)
        {
            orderedSeen.Clear();
            orderedTick = tick;
        }
        var key = (unit.Pointer, target.Pointer);
        if (tick >= 0 && orderedSeen.TryGetValue(key, out var seen)) return seen;
        var ordered = OrderedTarget(unit) != null && orders.TryGetValue(unit.Guid.ToString(), out var order)
            && GroupAiChaseRules.Ordered(order, target.Guid.ToString());
        if (tick >= 0) orderedSeen[key] = ordered;
        return ordered;
    }

    private static void Keep(string unit, PlayerOrder order)
    {
        orders.TryGetValue(unit, out var before);
        if (!ReferenceEquals(before, order)) orderedSeen.Clear();
        if (order == null) orders.Remove(unit);
        else orders[unit] = order;
    }

    internal static bool Cancelled(UnitEntity unit, IEntity target)
        => unit != null && target != null && refusals.TryGetValue(unit.Guid.ToString(), out var refusal)
           && GroupAiChaseRules.Fresh(refusal, GameClock.Now) && refusal.Target == target.Guid.ToString();

    internal static bool SkillRefused(string unit, string skill)
        => refusals.TryGetValue(unit, out var refusal) && GroupAiChaseRules.SkillRefused(refusal, skill, GameClock.Now);

    internal static bool Blocks(string unit, string target, int distance, int range)
        => refusals.TryGetValue(unit, out var refusal)
           && GroupAiChaseRules.Blocks(refusal, target, GroupAiChaseRules.InReach(distance, range), GameClock.Now);

    internal static void MarkRefused(GroupAiSituation s)
    {
        if (s == null || !refusals.TryGetValue(s.Guid, out var refusal)) return;
        var slot = s.Find(refusal.Skill);
        if (slot != null && slot.Free && SlotRefused(s, slot)) slot.State = GroupAiChaseRules.RefusedState;
    }

    // Whether the skill was refused just now and reaches no other enemy.
    internal static bool SlotRefused(GroupAiSituation s, GroupAiSituation.Slot slot)
        => refusals.TryGetValue(s.Guid, out var refusal) && GroupAiChaseRules.SkillRefused(refusal, slot.Key, GameClock.Now)
           && GroupAiChaseRules.SlotRefused(refusal, slot.Key, slot.Range, s.Enemies.ConvertAll(enemy => (enemy.Guid, enemy.Reach)), GameClock.Now);

    internal static void NoteChoice(UnitEntity owner, ActiveSkill_Base skill, IEntity target)
    {
        if (!Steered(owner) || skill == null || target == null || !IsFoe(target) || Ordered(owner, target)) return;
        if ((GroupAiRoles.Sheet(skill.Key)?.Cooldown ?? 0f) <= 0f || CoreGame.InMap is not { } inMap) return;
        var guid = owner.Guid.ToString();
        var from = inMap.GetLogicalPosition(owner.Guid);
        watches.TryGetValue(guid, out var watch);
        watches[guid] = watch = GroupAiChaseRules.Step(watch, skill.Key, target.Guid.ToString(), (from.x, from.y), GameClock.Now);
        if (!GroupAiChaseRules.Stuck(watch)) return;
        watches.Remove(guid);
        var at = inMap.GetLogicalPosition(target.Guid);
        var middle = Middle();
        Refuse(guid, GroupAiRoles.Known(guid)?.ToString(), skill.Key, target.Guid.ToString(), GroupAiChaseRules.StuckReason,
            GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, target)), skill.BaseRange, middle == null ? -1 : GroupAiRules.Distance(at.x, at.y, middle.Value.X, middle.Value.Y));
    }

    internal static (int X, int Y)? IdleTarget(UnitEntity owner, IInMapDataSupplier inMap)
    {
        if (!Steered(owner) || inMap == null) return null;
        var at = inMap.GetLogicalPosition(owner.Guid);
        var self = (at.x, at.y);
        var middle = Middle();
        if (GroupAiPlayerHand.Steers(owner)) return self;
        var guid = owner.Guid.ToString();
        // Hurt and in the seed it went to, or on the way there: it stays until it is healed up or the seed is gone.
        if (GroupAiSeedStay.StandsIdle(owner, inMap))
        {
            gathering.Remove(guid);
            return self;
        }
        // It stands on the cell the player sent it to.
        if (GroupAiHandPlace.IdleCell(owner, self, inMap) is { } stands)
        {
            gathering.Remove(guid);
            return stands;
        }
        if (middle == null) return self;
        var gather = GroupAiChaseRules.Gather(self, middle.Value, gatherCells);
        // Not through a running area of the own side: it stands until that is over.
        if (gather is { } to && !GroupAiZones.WayCrosses(owner, new UnityEngine.Vector2Int(to.X, to.Y)))
        {
            if (gathering.Add(guid) && lines++ < GroupAiChaseRules.LogCap)
                GroupAiPolicy.Log(GroupAiChaseRules.GatherLine(guid, self, to, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
            return to;
        }
        gathering.Remove(guid);
        return self;
    }

    // The middle of the standing party members on the shown map, once a tick (GroupMiddle).
    private static (int X, int Y)? Middle()
    {
        var inMap = CoreGame.InMap;
        if (inMap == null) return null;
        var tick = Tick();
        if (tick >= 0 && tick == middleTick) return middleCell;
        middleMembers.Clear();
        foreach (var unit in CoreGame.PlayerUnits(false))
        {
            if (unit == null || unit.IsDead || TacticalFormation.IsDown(unit) || Summoned(unit)) continue;
            var at = inMap.GetLogicalPosition(unit.Guid);
            middleMembers.Add(new MiddleMember { Guid = unit.Guid.ToString(), Cell = (at.x, at.y), Steered = GroupAiPlayerHand.Steers(unit), InCombat = InCombat(unit), InPlace = GroupAiFormation.StaysStill(unit) });
        }
        middleCell = groupMiddle.Of(middleMembers, GroupMiddle.InFormation(middleMembers), chaseCells, GameClock.Now);
        middleTick = tick;
        return middleCell;
    }

    private static void Note(string guid, string role, string step, string reason, int fromMiddle)
    {
        var key = step + "|" + reason;
        if (lastStep.TryGetValue(guid, out var last) && last == key) return;
        lastStep[guid] = key;
        if (lines++ < GroupAiChaseRules.LogCap)
            GroupAiPolicy.Log(GroupAiChaseRules.ChaseLine(guid, role, step, reason, fromMiddle, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}
