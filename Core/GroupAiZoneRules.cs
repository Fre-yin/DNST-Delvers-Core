namespace DungeonSettlersDelvers.Core;

// GroupAiZones and the zone lock as rules without the game: the book of marked zones (which zone a unit stands in, when an area's
// execution joins the caster's zone, which zones drop), the cells an enemy area covers, the party unit nearest in reach for a swapped
// target and when a hold applies. Cells are (X, Y); the game's types stay in GroupAiZones, GroupAiZoneLock and GroupAiAreaDodge.
internal static class GroupAiZoneRules
{
    internal const int DefaultLaneRange = 12;

    internal sealed class Zone
    {
        internal int Id;
        internal string Side = "";
        internal string Caster = "";
        internal string Skill = "";
        internal string Flag = "";
        internal readonly HashSet<long> Cells = new();
        internal float Until;
        internal GroupAiAreaRules.Area Area;
        internal readonly HashSet<IntPtr> Execs = new();
        internal (int X, int Y)? Lane;
        internal float StartedAt;
        internal float LastHit;
        internal string ExecId = "-";

        internal bool Holds(int x, int y) => Cells.Contains(GroupAiRules.CellKey(x, y));
    }

    internal sealed class Book
    {
        private readonly List<Zone> zones = new();
        private int nextId;

        internal IReadOnlyList<Zone> Zones => zones;

        internal int AreaZones { get; private set; }

        internal void Reset()
        {
            zones.Clear();
            AreaZones = 0;
        }

        internal Zone Mark(string side, string caster, string skill, string flag, IEnumerable<(int X, int Y)> cells, float until)
        {
            Clear(caster, skill);
            var zone = new Zone { Id = ++nextId, Side = side, Caster = caster, Skill = skill, Flag = flag, Until = until };
            AddCells(zone, cells);
            zones.Add(zone);
            return zone;
        }

        internal bool MarkArea(string side, IntPtr exec, string caster, GroupAiAreaRules.Area area, IEnumerable<(int X, int Y)> cells, float startedAt,
            (int X, int Y)? lane, float? lastHit, string execId)
        {
            var last = lastHit ?? area.LastHit;
            var held = area.ShownBy == null ? HeldAreaZone(caster, area, startedAt) : null;
            if (held != null)
            {
                held.Execs.Add(exec);
                AddCells(held, cells);
                held.Until = Math.Max(held.Until, GroupAiAreaRules.HoldUntil(startedAt, last));
                return false;
            }
            var zone = new Zone
            {
                Id = ++nextId, Side = side, Caster = caster, Skill = area.Source, Flag = area.Flag, Until = GroupAiAreaRules.HoldUntil(startedAt, last), Area = area,
                Lane = lane, StartedAt = startedAt, LastHit = last, ExecId = execId ?? "-"
            };
            if (area.ShownBy == null) zone.Execs.Add(exec);
            AddCells(zone, cells);
            zones.Add(zone);
            AreaZones++;
            return true;
        }

        private Zone HeldAreaZone(string caster, GroupAiAreaRules.Area area, float startedAt)
        {
            foreach (var zone in zones)
                if (zone.Area == area && zone.Caster == caster && zone.Until > startedAt) return zone;
            return null;
        }

        private static void AddCells(Zone zone, IEnumerable<(int X, int Y)> cells)
        {
            foreach (var cell in cells) zone.Cells.Add(GroupAiRules.CellKey(cell.X, cell.Y));
        }

        internal void Clear(string caster, string skill)
        {
            for (var i = zones.Count - 1; i >= 0; i--)
                if (zones[i].Caster == caster && zones[i].Skill == skill) zones.RemoveAt(i);
        }

        internal bool EndExecution(IntPtr exec)
        {
            var ended = false;
            for (var i = zones.Count - 1; i >= 0; i--)
            {
                if (zones[i].Area == null || !zones[i].Execs.Remove(exec) || zones[i].Execs.Count > 0) continue;
                zones.RemoveAt(i);
                AreaZones--;
                ended = true;
            }
            return ended;
        }

        internal bool IsAreaExecution(IntPtr exec)
        {
            foreach (var zone in zones) if (zone.Area != null && zone.Execs.Contains(exec)) return true;
            return false;
        }

        internal string ZoneExecOf(string caster, float now)
        {
            if (AreaZones == 0 || string.IsNullOrEmpty(caster)) return null;
            foreach (var zone in zones) if (zone.Area != null && zone.Until > now && zone.Caster == caster) return zone.ExecId;
            return null;
        }

        internal float UntilCrossed(List<(int X, int Y)> cells, float now)
        {
            if (AreaZones == 0 || cells == null || cells.Count == 0) return 0f;
            var until = 0f;
            foreach (var zone in zones)
            {
                if (zone.Area == null || zone.Until <= now) continue;
                foreach (var c in cells)
                    if (zone.Holds(c.X, c.Y)) { until = Math.Max(until, zone.Until); break; }
            }
            return until;
        }

        internal bool InEnemyAreaCell(int x, int y, float now)
        {
            if (AreaZones == 0) return false;
            foreach (var zone in zones) if (zone.Area != null && zone.Until > now && zone.Holds(x, y)) return true;
            return false;
        }

        internal Zone ZoneAt(string side, string self, int x, int y, float now, bool enemyOnly = false)
        {
            DropExpired(now);
            foreach (var zone in zones)
                if (zone.Side == side && zone.Caster != self && (!enemyOnly || zone.Area != null) && zone.Holds(x, y)) return zone;
            return null;
        }

        // The announced area of another member of the side that still runs on the cell; null for none. Enemy areas have their own questions.
        internal Zone OwnZone(string side, string self, int x, int y, float now)
        {
            foreach (var zone in zones)
                if (zone.Area == null && zone.Until > now && zone.Side == side && zone.Caster != self && zone.Holds(x, y)) return zone;
            return null;
        }

        // The announced area of the own side a walk ends in or leads through, on straight steps as the game's reach counts them; null for
        // none. A unit that stands in one may leave it.
        internal Zone OnWay(string side, string self, (int X, int Y) from, (int X, int Y) to, float now)
        {
            if (zones.Count == 0) return null;
            if (OwnZone(side, self, to.X, to.Y, now) is { } end) return end;
            if (OwnZone(side, self, from.X, from.Y, now) != null) return null;
            var (x, y) = from;
            while ((x, y) != to)
            {
                x += Math.Sign(to.X - x);
                y += Math.Sign(to.Y - y);
                if (OwnZone(side, self, x, y, now) is { } crossed) return crossed;
            }
            return null;
        }

        // The same for the path the game has found: the cells still ahead, the last one its end.
        internal Zone OnPath(string side, string self, (int X, int Y) from, IReadOnlyList<(int X, int Y)> ahead, float now)
        {
            if (zones.Count == 0 || ahead.Count == 0) return null;
            var last = ahead[ahead.Count - 1];
            if (OwnZone(side, self, last.X, last.Y, now) is { } end) return end;
            if (OwnZone(side, self, from.X, from.Y, now) != null) return null;
            foreach (var cell in ahead)
                if (OwnZone(side, self, cell.X, cell.Y, now) is { } crossed) return crossed;
            return null;
        }

        // Until when this very area still runs, 0 when it is over. One of the own side is marked anew when its skill begins.
        internal float StillUntil(Zone zone, float now)
            => zone.Area == null ? OwnOf(zone.Side, zone.Caster, zone.Skill, now)?.Until ?? 0f : zone.Until > now && zones.Contains(zone) ? zone.Until : 0f;

        // Whether an announced area of the side runs.
        internal bool AnyOwn(string side, float now)
        {
            foreach (var zone in zones)
                if (zone.Area == null && zone.Until > now && zone.Side == side) return true;
            return false;
        }

        // The running area of this caster and skill, also after it was announced anew; null for none.
        internal Zone OwnOf(string side, string caster, string skill, float now)
        {
            foreach (var zone in zones)
                if (zone.Area == null && zone.Until > now && zone.Side == side && zone.Caster == caster && zone.Skill == skill) return zone;
            return null;
        }

        // The announced area of the own side the way to an enemy leads into, up to the cell the skill reaches it from; null for none, and for a
        // unit that stands in one, which is on its way out.
        internal Zone OnAttackWay(string side, string self, (int X, int Y) from, (int X, int Y) foe, int range, float now)
        {
            if (zones.Count == 0 || OwnZone(side, self, from.X, from.Y, now) != null) return null;
            var (x, y) = from;
            while (!GroupAiChaseRules.InReach(GroupAiRules.Distance(x, y, foe.X, foe.Y), range))
            {
                x += Math.Sign(foe.X - x);
                y += Math.Sign(foe.Y - y);
                if (OwnZone(side, self, x, y, now) is { } crossed) return crossed;
            }
            return null;
        }

        private void DropExpired(float now)
        {
            for (var i = zones.Count - 1; i >= 0; i--)
            {
                if (zones[i].Until > now) continue;
                if (zones[i].Area != null) AreaZones--;
                zones.RemoveAt(i);
            }
        }

        // Whether a cell on the way lies in a zone the unit does not stand in yet. Every zone it stands in is on its way out.
        internal bool EntersZone(string side, int x, int y, (int X, int Y) from)
        {
            foreach (var zone in zones)
                if (zone.Side == side && zone.Holds(x, y) && !zone.Holds(from.X, from.Y)) return true;
            return false;
        }

        // The first enemy area on the cell the unit may still step out of (open), null for none: one it was sent out of already does not
        // hide another one shown since.
        internal Zone OpenArea(string side, int x, int y, float now, Func<Zone, bool> open)
        {
            foreach (var zone in zones)
                if (zone.Area != null && zone.Until > now && zone.Side == side && zone.Holds(x, y) && open(zone)) return zone;
            return null;
        }

        internal bool InAnyZone(string side, int x, int y)
        {
            foreach (var zone in zones)
                if (zone.Side == side && zone.Holds(x, y)) return true;
            return false;
        }
    }

    internal static (int X, int Y) LaneDirection(int fromX, int fromY, int toX, int toY) => (Math.Sign(toX - fromX), Math.Sign(toY - fromY));

    internal static HashSet<(int X, int Y)> LaneKeys(GroupAiAreaRules.Area area, int fromX, int fromY, int toX, int toY, int range)
        => LaneKeys(area, GroupAiAreaRules.LaneCells(fromX, fromY, toX, toY, range));

    // The same for the cells of the run, each step with the row's width.
    internal static HashSet<(int X, int Y)> LaneKeys(GroupAiAreaRules.Area area, IEnumerable<(int X, int Y)> steps)
    {
        var keys = new HashSet<(int X, int Y)>();
        foreach (var step in steps)
            foreach (var c in GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, area.Radius, step.X, step.Y)) keys.Add(c);
        return keys;
    }

    internal static HashSet<(int X, int Y)> CenterKeys(GroupAiAreaRules.Area area, int fromX, int fromY, int width, int height)
    {
        var keys = new HashSet<(int X, int Y)>();
        foreach (var cell in GroupAiAreaRules.Footprint(fromX, fromY, width, height))
            foreach (var c in GroupAiAreaRules.Cells(area.Shape, area.Radius, cell.X, cell.Y + area.ShiftY)) keys.Add(c);
        return keys;
    }

    // The game's cells of the skill when it names some; else the rule's shape around the target, or around the user's cell when the
    // skill has no row (hasRow false).
    internal static HashSet<(int X, int Y)> ShapeKeys(GroupAiAreaRules.Area area, bool hasRow, int fromX, int fromY, int toX, int toY,
        IEnumerable<(int X, int Y)> gameCells)
    {
        var keys = new HashSet<(int X, int Y)>();
        if (gameCells != null) foreach (var c in gameCells) keys.Add(c);
        else foreach (var c in GroupAiAreaRules.Cells(area.Shape, area.Radius, hasRow ? toX : fromX, hasRow ? toY : fromY)) keys.Add(c);
        return keys;
    }

    internal static int NearestInReach(int fromX, int fromY, int range, IReadOnlyList<(int X, int Y)> spots)
    {
        var best = -1;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < spots.Count; i++)
        {
            var distance = GroupAiRules.Distance(fromX, fromY, spots[i].X, spots[i].Y);
            if (!GroupAiRules.InRange(distance, range) || distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }
        return best;
    }

    internal const string DodgeWalk = "dodge";

    // Whether Core sends a unit out of an area: a bandit always, a party member only while the group AI runs; the formation alone sends
    // nobody. A way out already begun is walked to its end.
    internal static bool SendsOut(bool bandit, bool groupAi) => bandit || groupAi;

    // Whether a walk of Core waits for an area of the own side. The way out of one does not. The formation asks for itself, as it also
    // carries out the player's order for the whole group, which goes first.
    internal static bool WaitsForZone(string reason)
        => reason is not (DodgeWalk or GroupAiPlayerHandRules.FormationWalk or GroupAiPlayerHandRules.FormationAside);

    // Whether a walk goes on through an area of the own side: the way out of one, a tank's on purpose and the player's order for the group.
    internal static bool MayCross(string reason, bool intoZone, bool carriesOrder) => intoZone || reason == DodgeWalk || (!WaitsForZone(reason) && carriesOrder);

    internal static bool HoldExpired(float now, float until) => now >= until;

    // Whether a member's walk to its enemy waits for an area of its own side: only while the group AI leads it. The way to the enemy the player
    // ordered it at stays free.
    internal static bool WaitsToAttack(bool groupAi, bool party, bool excluded, bool playerSteers, bool ordered) => groupAi && party && !excluded && !playerSteers && !ordered;

    // Whether a bandit minds the areas of its own side: not while it is held or heeds a player's taunt. A foe in the area of a skill around
    // itself it needs all the same.
    internal static bool BanditMinds(bool bandit, bool excluded, bool taunted, bool held) => bandit && !excluded && !taunted && !held;

    // The game's numbers for the time a unit prepares a skill and for the time it takes effect, a channel included; the recovery comes after.
    private const int Preparing = 1;
    private const int TakingEffect = 2;

    // A skill under way runs through before its user steps out of an area of its own side; a basic attack or the recovery does not count.
    internal static bool RunsThrough(bool basic, int phase) => !basic && (phase is Preparing or TakingEffect);

    // Whether a walk ordered now would end the unit's skill: the game holds a party member's order back while the skill takes effect, a
    // bandit's walk ends it at any time.
    internal static bool WalkEndsSkill(bool party, int phase) => !party || phase == Preparing;

    // Why a comrade in an area of the own side was not sent out of it: it waits for orders (hold), its auto attack is off, the player steers
    // it (led), its cell belongs to no announced area (no-zone) or it was sent out of this one before (sent). Null when the try to step
    // out has written its own reason.
    internal static string StaysWhy(bool gateOpen, bool waitsForOrder, bool led, bool inZone, bool sent)
        => !gateOpen ? waitsForOrder ? "hold" : "no-autoattack" : led ? "led" : !inZone ? "no-zone" : sent ? "sent" : null;

    // Whether an area skill that was found free is looked at again when it begins: not for the player's own click, which the game carries
    // out as a task, not for the party without the group AI, nor for a bandit that does not mind its own side now.
    internal static bool AsksAtStart(bool minds, bool party, bool groupAi, bool playerTask) => minds && (!party || groupAi) && !playerTask;

    // The side a begun area skill is announced to, whoever had it cast; null for none. The party's only while the group AI moves it.
    internal static string AnnouncesFor(bool party, bool groupAi, bool bandit)
        => party ? groupAi ? "players" : null : bandit ? "bandits" : null;

    // An area skill at its beginning: from where, at which cell, how many comrades in it, and whether it began or was blocked.
    internal static string AreaStartLine(string unit, string skill, (int X, int Y) from, (int X, int Y) at, int allies, string result, string side, long tick)
        => FormattableString.Invariant($"CORE_AI_AREA_START unit={unit} skill={GroupAiRules.Short(skill)} from={from.X},{from.Y} target={at.X},{at.Y} allies={allies} result={result} side={side} tick={tick}");

    // Why a bandit left a free skill out: nobody in its area, comrades in the way of it before, or the cell a charge ends on.
    internal static string BanditPassedLine(string unit, string skill, string why, long tick)
        => FormattableString.Invariant($"CORE_AI_BANDIT_PASSED unit={unit} skill={skill} why={why} side=bandits tick={tick}");

    internal static bool MayHold(bool party, bool excluded, bool gateOpen, bool playerQuiet) => party && !excluded && gateOpen && !playerQuiet;
}
