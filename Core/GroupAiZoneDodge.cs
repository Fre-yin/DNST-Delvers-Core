using System.Globalization;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiZones
{
    private static readonly HashSet<string> dodged = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int Done, bool Left)> dodges = new(StringComparer.Ordinal);

    private sealed class CellProbe
    {
        private readonly IInMapDataSupplier inMap;
        private readonly string side;
        private readonly HashSet<long> occupied = new();

        internal CellProbe(IInMapDataSupplier inMap, string side)
        {
            this.inMap = inMap;
            this.side = side;
            var alive = inMap.GetAliveUnitsOnMap();
            for (var i = 0; alive != null && i < alive.Count; i++)
            {
                if (alive[i] == null || alive[i].IsDead) continue;
                var cell = inMap.GetLogicalPosition(alive[i].Guid);
                occupied.Add(GroupAiRules.CellKey(cell.x, cell.y));
            }
        }

        internal bool Usable(int x, int y)
        {
            var key = GroupAiRules.CellKey(x, y);
            if (occupied.Contains(key) || book.InAnyZone(side, x, y)) return false;
            var position = new Vector2Int(x, y);
            try
            {
                return inMap.IsMovable(position) && !inMap.IsBlocked(position);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    internal static void WatchReturns(IInMapDataSupplier inMap)
    {
        if (AreaZones == 0 || inMap == null || dodges.Count == 0) return;
        var now = GameClock.Now;
        foreach (var unit in CoreGame.PlayerUnits(false))
        {
            if (unit == null || unit.IsDead) continue;
            var guid = unit.Guid.ToString();
            var at = inMap.GetLogicalPosition(unit.Guid);
            var key = GroupAiRules.CellKey(at.x, at.y);
            var back = false;
            foreach (var zone in book.Zones)
            {
                if (zone.Area == null || zone.Until <= now) continue;
                var dodgeKey = guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture);
                if (!dodges.TryGetValue(dodgeKey, out var record)) continue;
                if (!zone.Cells.Contains(key)) { if (!record.Left) dodges[dodgeKey] = (record.Done, true); }
                else if (record.Left) back = true;
            }
            if (!back || GroupAiExcluded.Has(guid) || !GroupAiGate.OpenFor(unit)) continue;
            var target = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatTarget();
            TryDodge(Players, unit, inMap, target, GroupAiPolicy.IsMelee(guid));
        }
    }

    internal static bool TryDodge(string side, UnitEntity unit, IInMapDataSupplier inMap, IEntity anchor, bool melee)
    {
        if (unit == null || inMap == null || book.Zones.Count == 0 || GroupAiPlayerHand.Steers(unit)) return false;
        if (!GroupAiZoneRules.SendsOut(side == Bandits, GroupAiSettings.Enabled)) return false;
        var guid = unit.Guid.ToString();
        var position = inMap.GetLogicalPosition(unit.Guid);
        var zone = book.ZoneAt(side, guid, position.x, position.y, GameClock.Now);
        // A skill under way is not given up for an area of the own side; the unit steps out at its next decision. Enemy areas are as ever.
        if (zone is { Area: null } && SkillUnderWay.RunsThrough(unit, out _) is { } skill)
        {
            if (dodged.Add(guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture) + "|casting"))
                Log($"CORE_AI_AUSWEICHEN unit={guid} from={position.x},{position.y} to=none zone={zone.Caster}|{GroupAiRules.Short(zone.Skill)} {zone.Flag} casting={GroupAiRules.Short(skill)}{SideText(side)}");
            zone = book.ZoneAt(side, guid, position.x, position.y, GameClock.Now, enemyOnly: true);
        }
        // On its way out already: on to a cell that is still free, or to another one when an area shown since covers it.
        if (DodgeGoal(unit) is { } goal)
        {
            if (book.ZoneAt(side, guid, goal.x, goal.y, GameClock.Now, enemyOnly: true) is { } covered) zone = covered;
            else if (zone is { Area: not null }) return false;
        }
        else if (zone is { Area: not null }) zone = book.OpenArea(side, position.x, position.y, GameClock.Now, z => !z.Area.OneStep && MayLeave(unit, guid, z))
            ?? book.OpenArea(side, position.x, position.y, GameClock.Now, z => MayLeave(unit, guid, z)) ?? zone;
        if (zone == null) return false;
        var dodgeKey = guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture);
        if (GroupAiMoveWatch.IsHeld(unit))
        {
            if (dodged.Add(dodgeKey + "|held"))
                Log($"CORE_AI_AUSWEICHEN unit={guid} from={position.x},{position.y} to=none zone={zone.Caster}|{GroupAiRules.Short(zone.Skill)} {zone.Flag} held=1 why={GroupAiMoveWatch.HeldWhy(unit)}");
            return false;
        }
        var record = dodges.TryGetValue(dodgeKey, out var r) ? r : (Done: 0, Left: false);
        if (!GroupAiAreaRules.DodgeAllowed(zone.Area != null, record.Done, record.Left)) return false;
        var again = record.Done;
        var probe = new CellProbe(inMap, side);
        var anchored = melee && anchor != null;
        var anchorAt = anchored ? inMap.GetLogicalPosition(anchor.Guid) : position;
        var source = zone.Caster + "|" + GroupAiRules.Short(zone.Skill);
        int tx, ty;
        bool picked;
        if (zone.Area != null)
        {
            var share = HealthShare(unit);
            var skip = GroupAiAreaRules.SkipReason(zone.Area, share, GameClock.Now - zone.StartedAt, zone.LastHit);
            if (skip != null)
            {
                if (dodged.Add(dodgeKey + "|skip|" + skip)) Log(GroupAiAreaRules.SkipLine(guid, zone.Flag, skip, share));
                return false;
            }
            var enemies = EnemyCells(inMap);
            var area = zone.Area;
            picked = GroupAiAreaRules.PickCell(position.x, position.y, melee, anchored, anchorAt.x, anchorAt.y, zone.Lane,
                (x, y) => GroupAiAreaRules.StepCounts(area, x - position.x, y - position.y) && probe.Usable(x, y),
                (x, y) => book.EntersZone(side, x, y, (position.x, position.y)),
                (x, y) => enemies.Any(e => GroupAiRules.Distance(x, y, e.X, e.Y) <= 1), GroupAiAreaRules.SearchRing(zone.Area, GroupAiRules.MaxDodgeRing), out tx, out ty);
        }
        else picked = GroupAiRules.PickDodgeCell(position.x, position.y, anchored, anchorAt.x, anchorAt.y, probe.Usable, GroupAiRules.MaxDodgeRing, out tx, out ty);
        if (!picked)
        {
            if (dodged.Add(dodgeKey + "|none"))
                Log($"CORE_AI_AUSWEICHEN unit={guid} from={position.x},{position.y} to=none zone={source} {zone.Flag}");
            return false;
        }
        if (TryMapOf(inMap, out var map))
        {
            var info = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>());
            var state = info != null ? info.GetCombatState().ToString() : "-";
            var target = info?.GetCombatTarget();
            if (OrderMove(unit, map, new Vector2Int(tx, ty), GroupAiZoneRules.DodgeWalk))
            {
                dodges[dodgeKey] = (record.Done + 1, false);
                steppingFrom[guid] = zone;
                if (zone.Area != null) NoteSent(guid, side, position, zone);
                Log($"CORE_AI_AUSWEICHEN unit={guid} from={position.x},{position.y} to={tx},{ty} zone={source} {zone.Flag} state={state} target={(target != null ? target.Guid.ToString() : "-")}"
                    + (again > 0 ? " again=" + again.ToString(CultureInfo.InvariantCulture) : "") + SideText(side));
                return true;
            }
        }
        if (dodged.Add(dodgeKey + "|failed")) Warn("CORE_AI_AUSWEICHEN_FAILED unit=" + guid + ": no tick handler for the unit's map");
        return false;
    }

    // The cell a unit is on its way to out of an area, null when it is on no such way.
    private static Vector2Int? DodgeGoal(UnitEntity unit) => GroupAiMoveWatch.Goal(unit) is { } goal && goal.Reason == GroupAiZoneRules.DodgeWalk ? goal.To : null;

    // Per unit the area its last step out left.
    private static readonly Dictionary<string, GroupAiZoneRules.Zone> steppingFrom = new(StringComparer.Ordinal);

    // Until when a step out of an area under way keeps the unit's other walks back at most, null for none (GroupAiAreaWaitRules.KeepsStep).
    internal static float? StepOutUntil(UnitEntity unit)
    {
        if (DodgeGoal(unit) == null) return null;
        var guid = unit.Guid.ToString();
        var at = CoreGame.Position(unit);
        var now = GameClock.Now;
        var here = book.ZoneAt(SideOf(unit), guid, at.x, at.y, now);
        var left = steppingFrom.TryGetValue(guid, out var from) ? book.StillUntil(from, now) : 0f;
        return GroupAiAreaWaitRules.KeepsStep(left, here != null, now) ? Math.Max(left, here?.Until ?? 0f) : null;
    }

    // Whether a unit that steps out of an area is on its way to one of these cells.
    internal static bool DodgesInto(UnitEntity unit, HashSet<(int X, int Y)> cells) => DodgeGoal(unit) is { } goal && cells.Contains((goal.x, goal.y));

    private static double HealthShare(UnitEntity unit)
        => GroupAiRules.Share(CoreGame.Stat(unit, StatType.HealthHead), CoreGame.Stat(unit, StatType.HealthBody), CoreGame.Stat(unit, StatType.MaxHealthTotal));

    private static bool MayLeave(UnitEntity unit, string guid, GroupAiZoneRules.Zone zone)
    {
        var record = dodges.TryGetValue(guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture), out var r) ? r : (Done: 0, Left: false);
        return GroupAiAreaRules.DodgeAllowed(true, record.Done, record.Left)
            && GroupAiAreaRules.SkipReason(zone.Area, HealthShare(unit), GameClock.Now - zone.StartedAt, zone.LastHit) == null;
    }

    // The step out leads out of every area on the cell, so it counts for each of them.
    private static void NoteSent(string guid, string side, Vector2Int at, GroupAiZoneRules.Zone left)
    {
        foreach (var zone in book.Zones)
        {
            if (zone == left || zone.Area == null || zone.Side != side || !zone.Holds(at.x, at.y)) continue;
            var key = guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture);
            dodges[key] = ((dodges.TryGetValue(key, out var record) ? record.Done : 0) + 1, false);
        }
    }

    // One line for a member in an area of the own side that got no order to step out, where TryDodge gave none silently.
    internal static void NoteStays(UnitEntity unit, IInMapDataSupplier inMap, string caster, string skill)
    {
        var guid = unit.Guid.ToString();
        var at = inMap.GetLogicalPosition(unit.Guid);
        var zone = book.ZoneAt(Players, guid, at.x, at.y, GameClock.Now);
        var sent = zone != null && dodges.TryGetValue(guid + "|" + zone.Id.ToString(CultureInfo.InvariantCulture), out var record)
            && !GroupAiAreaRules.DodgeAllowed(zone.Area != null, record.Done, record.Left) && !GroupAiMoveWatch.IsHeld(unit) && SkillUnderWay.RunsThrough(unit, out _) == null;
        var why = GroupAiZoneRules.StaysWhy(GroupAiGate.OpenFor(unit), GroupAiGate.WaitsForOrder(unit), GroupAiPlayerHand.Steers(unit), zone != null, sent);
        if (why != null) Log($"CORE_AI_AUSWEICHEN unit={guid} from={at.x},{at.y} to=none zone={caster}|{GroupAiRules.Short(skill)} why={why}");
    }

    // Members on their way by an order of Core when an area is announced, which would take them into it: they step to a free cell outside
    // instead and are sent again once the area is over. A walk that carries out the player's order for the group goes on. underWay: only by
    // the path the game has found, for a walk sent while the area runs already.
    internal static void TurnAway(IInMapDataSupplier inMap, string side = Players, bool underWay = false)
    {
        if (inMap == null || book.Zones.Count == 0) return;
        CellProbe probe = null;
        foreach (var unit in side == Players ? CoreGame.PlayerUnits(false) : CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || SideOf(unit) != side || GroupAiPlayerHand.Steers(unit) || GroupAiMoveWatch.Goal(unit) is not { } goal || goal.Reason == GroupAiZoneRules.DodgeWalk) continue;
            if (side == Players && !GroupAiZoneRules.WaitsForZone(goal.Reason) && GroupAiFormation.CarriesOrder) continue;
            if (GroupAiMoveWatch.IsHeld(unit)) continue;
            var guid = unit.Guid.ToString();
            var crossed = PathZone(unit, side, guid);
            if (crossed == null && (underWay || !MustWait(unit, goal.To))) continue;
            if (SkillUnderWay.RunsThrough(unit, out var phase) != null && GroupAiZoneRules.WalkEndsSkill(side == Players, phase)) continue;
            var ahead = crossed ?? ZoneOnWay(unit, goal.To);
            var at = inMap.GetLogicalPosition(unit.Guid);
            probe ??= new CellProbe(inMap, side);
            if (!GroupAiRules.PickDodgeCell(at.x, at.y, false, at.x, at.y, probe.Usable, GroupAiRules.MaxDodgeRing, out var x, out var y)
                || !OrderMove(unit, new Vector2Int(x, y), GroupAiZoneRules.DodgeWalk)) continue;
            if (ahead != null) steppingFrom[guid] = ahead;
            if (crossed != null) NoteTurned(guid, goal.To, crossed);
            GroupAiMoveWatch.HeldUp(unit, goal.Reason);
            if (side == Bandits) GroupAiBandits.WalkTurned(guid, goal.Reason);
            Log($"CORE_AI_ZONE_TURN unit={guid} from={at.x},{at.y} to={x},{y} instead={goal.To.x},{goal.To.y} reason={goal.Reason}{(crossed != null ? " by=path" : "")}{SideText(side)}");
        }
    }

    private static List<(int X, int Y)> EnemyCells(IInMapDataSupplier inMap)
    {
        var cells = new List<(int X, int Y)>();
        var alive = inMap.GetAliveUnitsOnMap();
        for (var i = 0; alive != null && i < alive.Count; i++)
        {
            if (alive[i] == null || alive[i].IsDead || alive[i].Faction != FactionType.Enemy) continue;
            var at = inMap.GetLogicalPosition(alive[i].Guid);
            cells.Add((at.x, at.y));
        }
        return cells;
    }

    private static bool TryMapOf(IInMapDataSupplier inMap, out MapType map)
    {
        map = MapType.Base;
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return false;
        foreach (var pair in maps)
        {
            if (pair.Value != null && pair.Value.Pointer == inMap.Pointer)
            {
                map = pair.Key;
                return true;
            }
        }
        return false;
    }
}
