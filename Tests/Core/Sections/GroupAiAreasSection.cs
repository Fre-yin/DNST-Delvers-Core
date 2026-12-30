using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GroupAiAreasSection
{
    internal static void Run()
    {
        DodgedAreas();
        ZoneLock();
        AreaProbe();
        VfxIds();
    }

    static void VfxIds()
    {
        var game = GameVfxIds.All.ToDictionary(x => x.Name, x => (int?)x.Id);
        var moved = new Dictionary<string, int?>(game) { ["StrangeSeedArea"] = 122 };
        moved.Remove("Bleeding");
        Check(GameVfxIds.All.Select(x => x.Id).Distinct().Count() == GameVfxIds.All.Length && GameVfxIds.All.Length == 16
                && GameVfxIds.Mismatches(n => game.TryGetValue(n, out var v) ? v : null, GameVfxIds.Highest).Count == 0
                && string.Join(",", GameVfxIds.Mismatches(n => moved.TryGetValue(n, out var v) ? v : null, 241))
                    == "Bleeding=4/none,StrangeSeedArea=130/122,highest=256/241"
                && BanditTintRules.AreaVfx == GameVfxIds.StrangeSeedArea && WoundRules.GameVfxIdMax == GameVfxIds.Highest
                && GroupAiAreaRules.Areas.All(a => GameVfxIds.All.Any(x => x.Id == a.Vfx)),
            "the game's effect numbers stand once with their names and a renumbering is named, not followed silently");
    }

    static float ZoneEnd(GroupAiAreaRules.Area area, float startedAt, float? lastHit)
    {
        var book = new GroupAiZoneRules.Book();
        book.MarkArea("players", new IntPtr(1), "boss", area, GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, 1, 0, 0), startedAt, null, lastHit, "e");
        return book.Zones[0].Until;
    }

    static void DodgedAreas()
    {
        var f = GroupAiAreaRules.Areas.GroupBy(a => a.Flag).ToDictionary(g => g.Key, g => g.First());
        Check(GroupAiAreaRules.Areas.Length == 13 && GroupAiAreaRules.Areas.Select(a => a.Vfx).Distinct().Count() == 10
                && GroupAiAreaRules.BySource("AFFECTER_SporeExplosive") is { Flag: "F9", Vfx: GameVfxIds.ExplosiveCorpseArea, Radius: 1, Dodge: true } spores && spores.FirstHit == 1.5f
                && new[] { "F1", "F4", "F7", "F9" }.All(k => GroupAiAreaRules.Dodges(f[k], 1.0))
                && new[] { "F2", "F3" }.All(k => !GroupAiAreaRules.Dodges(f[k], 0.1) && GroupAiAreaRules.SkipReason(f[k], 0.1, 0.1f) == "harmless")
                && GroupAiAreaRules.SkipReason(f["F7"], 1.0, 4f) == null
                && !GroupAiAreaRules.Dodges(f["F5"], 0.1) && !GroupAiAreaRules.Dodges(f["F6"], 0.1)
                && !GroupAiAreaRules.Dodges(f["F8"], 0.5) && GroupAiAreaRules.Dodges(f["F8"], 0.49) && !GroupAiAreaRules.Dodges(f["F8"], double.NaN)
                && GroupAiAreaRules.BySource("SKILL_ArrowRain") == f["F8"]
                && GroupAiAreaRules.SkipReason(f["F8"], 0.8, 3f) == "hp" && GroupAiAreaRules.SkipReason(f["F1"], 1.0, 3.5f) == "over"
                && GroupAiAreaRules.SkipReason(f["F5"], 0.1, 3f) == "harmless" && GroupAiAreaRules.SkipReason(f["F4"], 1.0, 2f) == null
                && GroupAiAreaRules.SkipReason(null, 1.0, 2f) == "harmless"
                && GroupAiAreaRules.SkipReason(f["F9"], 1.0, 1.2f) == "late" && GroupAiAreaRules.SkipReason(f["F9"], 1.0, 0.5f) == null
                && GroupAiAreaRules.SkipReason(f["F4"], 1.0, 3.4f) == null && GroupAiAreaRules.SkipReason(f["F8"], 0.3, 3.5f) == null
                && GroupAiAreaRules.SkipReason(f["F8"], 0.3, 4.1f) == "over" && GroupAiAreaRules.SkipReason(f["F1"], 1.0, 2.9f) == null
                && f["F2"].CenterOnUser && f["F3"].CenterOnUser && !f["F8"].CenterOnUser
                && Math.Abs(f["F8"].HoldSeconds - 4.22f) < 0.001f && Math.Abs(f["F7"].HoldSeconds - 6.1f) < 0.001f
                && GroupAiAreaRules.Areas.Where(a => a.Dodge).All(a => a.FirstHit > 0f && a.LastHit >= a.FirstHit),
            "areas: F1, F4, F7, F9 dodged, F8 only below 50 % health, F2, F3, F5, F6 never; late before a single query, waves keep it open");
        StoneThrow(f["F10"]);
        StoneCharge(f["F11"], f["F4"]);
        GlacierDrop(f["F12"], f["F10"]);
        Check(Math.Abs(ZoneEnd(f["F8"], 0f, null) - 4.22f) < 0.001f && Math.Abs(ZoneEnd(f["F7"], 0f, null) - 6.1f) < 0.001f
                && ZoneEnd(f["F8"], 0f, null) == GroupAiAreaRules.HoldUntil(0f, f["F8"].LastHit) && ZoneEnd(f["F7"], 0f, null) == GroupAiAreaRules.HoldUntil(0f, f["F7"].LastHit),
            "areas: a zone marked at second 0 ends at the area's last hit plus the hold margin (arrow rain 4.22 s, phantom chain 6.1 s)");

        {
        var rain = GroupAiAreaRules.BySource("SKILL_ArrowRain");
        var stomp = GroupAiAreaRules.BySource("SKILL_StoneStomp");
        Check(Math.Abs(GroupAiAreaRules.LastHitFor(rain, new[] { 40f, 6f }) - 3.92f) < 0.001f
                && Math.Abs(GroupAiAreaRules.LastHitFor(rain, new[] { 40f, 8f }) - 4.92f) < 0.001f
                && Math.Abs(GroupAiAreaRules.LastHitFor(rain, new[] { 40f, 1f }) - 1.42f) < 0.001f
                && Math.Abs(GroupAiAreaRules.LastHitFor(rain, new[] { 40f }) - rain.LastHit) < 0.001f
                && Math.Abs(GroupAiAreaRules.LastHitFor(rain, null) - rain.LastHit) < 0.001f
                && Math.Abs(GroupAiAreaRules.HoldFor(rain, new[] { 40f, 8f }) - 5.22f) < 0.001f
                && Math.Abs(GroupAiAreaRules.LastHitFor(stomp, new[] { 1f, 9f }) - stomp.LastHit) < 0.001f
                && GroupAiAreaRules.SkipReason(rain, 0.3, 4.5f, 4.92f) == null && GroupAiAreaRules.SkipReason(rain, 0.3, 4.5f) == "over",
            "areas: the arrow rain's waves come from its row (FloatValues[1], 0.5 s apart); other areas keep the rule's last hit");
        var eightWaves = GroupAiAreaRules.LastHitFor(rain, new[] { 40f, 8f });
        Check(Math.Abs(ZoneEnd(rain, 0f, eightWaves) - 5.22f) < 0.001f && ZoneEnd(rain, 0f, eightWaves) == GroupAiAreaRules.HoldFor(rain, new[] { 40f, 8f })
                && ZoneEnd(rain, 0f, eightWaves) == GroupAiAreaRules.HoldUntil(0f, eightWaves),
            "areas: a zone of the arrow rain with eight waves, marked at second 0, ends at 5.22 s");
        }
        Check(GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, 1, 5, 5).Count == 9
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Manhattan, 3, 0, 0).Count == 25
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Manhattan, 2, 0, 0).Count == 13
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Circle, 5, 0, 0).Count == 81
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Count == 81
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Contains((-2, 4)) && !GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Contains((6, 0))
                && !GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Contains((0, 6)) && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Contains((5, 1))
                && !GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 0, 0).Contains((-2, 5))
                && GroupAiAreaRules.BySource("SKILL_PhantomChain") is { CenterOnUser: true, ShiftY: 1, Shape: GroupAiAreaRules.Shape.Chain }
                && GroupAiAreaRules.BySource("SKILL_EarthCrash").ShiftY == 1 && GroupAiAreaRules.BySource("SKILL_StoneStomp").ShiftY == 0
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Cell, 0, 3, 4).SequenceEqual(new[] { (3, 4) })
                && GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, 1, 449, 138).Contains((450, 139)) && !GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Square, 1, 449, 138).Contains((451, 138))
                && GroupAiAreaRules.PathCells(0, 0, 3, 1).SequenceEqual(new[] { (1, 1), (2, 1) }) && GroupAiAreaRules.PathCells(0, 0, 1, 1).Count == 0,
            "area shapes: square 3x3, Manhattan 3 is 25 cells, circle 5 is 81, a single cell; a straight walk's cells on the way");
        var zone = new HashSet<(int, int)> { (0, 0), (1, 0), (2, 0), (-1, 0) };
        bool Free(int x, int y) => !zone.Contains((x, y)) && !(x == 0 && y == 1);
        bool InZone(int x, int y) => zone.Contains((x, y));
        bool NoEnemy(int x, int y) => false;
        bool EnemyAbove(int x, int y) => y >= 1 && Math.Abs(x) <= 1;
        Check(GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (1, 0), Free, InZone, NoEnemy, 3, out var ax, out var ay) && ay != 0 && Math.Max(Math.Abs(ax), Math.Abs(ay)) == 1
                && GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (1, 0), Free, InZone, EnemyAbove, 3, out _, out var by) && by < 0
                && GroupAiAreaRules.PickCell(0, 0, true, true, 1, -2, null, Free, InZone, EnemyAbove, 3, out var cx, out var cy) && GroupAiRules.Distance(cx, cy, 1, -2) == 1
                && !GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, null, (x, y) => false, InZone, NoEnemy, 3, out _, out _)
                && GroupAiAreaRules.BandageAllowed(false) && !GroupAiAreaRules.BandageAllowed(true),
            "dodge cell: out of the lane across it, not next to an enemy for ranged units, a melee unit stays next to its target, none when no cell is free");
        var lane = new HashSet<(int, int)>();
        for (var x = -12; x <= 12; x++) for (var y = -1; y <= 1; y++) lane.Add((x, y));
        bool LaneFree(int x, int y) => !lane.Contains((x, y));
        bool InOtherZone(int x, int y) => false;
        Check(GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (1, 0), LaneFree, InOtherZone, NoEnemy, 3, out var lx, out var ly) && Math.Abs(ly) == 2 && lx == 0
                && GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (1, 0), LaneFree, InOtherZone, (x, y) => true, 3, out _, out var ey) && Math.Abs(ey) == 2
                && GroupAiAreaRules.LaneCells(0, 0, 3, 1, 6).SequenceEqual(new[] { (1, 0), (2, 1), (3, 1), (4, 1), (5, 2), (6, 2) })
                && GroupAiAreaRules.LaneCells(5, 5, 5, 2, 12).Count == 12 && GroupAiAreaRules.LaneCells(5, 5, 5, 2, 12)[2] == (5, 2)
                && GroupAiAreaRules.LaneCells(1, 1, 1, 1, 12).Count == 0
                && GroupAiAreaRules.Footprint(10, 10, 2, 2).Count == 9 && GroupAiAreaRules.Footprint(10, 10, 1, 1).SequenceEqual(new[] { (10, 10) })
                && GroupAiAreaRules.SearchRing(f["F7"], 3) == 7 && GroupAiAreaRules.SearchRing(f["F3"], 3) == 3 && GroupAiAreaRules.SearchRing(null, 3) == 3,
            "dodge: out of a 3 wide lane in two steps, next to an enemy before staying, the lane through the target, a 2x2 unit's footprint, wider search for wide areas");
        Check(GroupAiAreaRules.ZoneLine("F8", "u", "SKILL_ArrowRain", "cast", 13, 12.34f, "e") == "CORE_AI_ZONE side=players area=F8 unit=u source=SKILL_ArrowRain via=cast cells=13 until=12.3 exec=e"
                && GroupAiAreaRules.SkipLine("u", "F8", "hp", 0.734) == "CORE_AI_AUSWEICHEN_SKIP unit=u area=F8 reason=hp hp=0.73",
            "area log lines");
    }

    // The yellow stone golem's charge: a lane like the metal charge, and several of them at once.
    static void StoneCharge(GroupAiAreaRules.Area charge, GroupAiAreaRules.Area metal)
    {
        Check(charge == GroupAiAreaRules.BySource("SKILL_StoneCharge") && GroupAiAreaRules.Dodges(charge, 1.0) && charge.Lane && charge.Radius == metal.Radius && charge.Vfx == metal.Vfx
                && charge.Repeats && !charge.OwnShape && charge.FirstHit == 1.75f && Math.Abs(charge.HoldSeconds - 3.8f) < 0.001f
                && GroupAiAreaRules.SkipReason(charge, 1.0, 3f) == null && GroupAiAreaRules.SkipReason(charge, 1.0, 3.6f) == "over",
            "stone charge: a lane dodged like the metal charge, with the same times from the moment it is fixed");
        FixedLane(charge, metal);
        var book = new GroupAiZoneRules.Book();
        void Charge(int id, int x, int y) => book.MarkArea("players", new IntPtr(id), "golem" + id, charge, GroupAiZoneRules.LaneKeys(charge, x, y, 0, 0, 12), 0f,
            GroupAiZoneRules.LaneDirection(x, y, 0, 0), null, "e" + id);
        Charge(1, 6, 0);
        Charge(2, 0, 6);
        Charge(3, 6, 6);
        var picked = GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (-1, 0), (x, y) => !book.InAnyZone("players", x, y), (x, y) => book.EntersZone("players", x, y, (0, 0)),
            (_, _) => false, 3, out var tx, out var ty);
        Check(picked && GroupAiRules.Distance(0, 0, tx, ty) == 1 && book.AreaZones == 3 && !book.InAnyZone("players", tx, ty), "stone charge: out of three crossing lanes with one step into none of them");
        Charge(4, 6, -6);
        picked = GroupAiAreaRules.PickCell(0, 0, false, false, 0, 0, (-1, 0), (x, y) => !book.InAnyZone("players", x, y), (x, y) => book.EntersZone("players", x, y, (0, 0)),
            (_, _) => false, 3, out tx, out ty);
        Check(picked && GroupAiRules.Distance(0, 0, tx, ty) == 2 && !book.InAnyZone("players", tx, ty), "stone charge: with a lane on every side the way out leads two cells along one of them");
    }

    // Both charges fix their lane after a pause: no zone before, and then the cells of the routine.
    static void FixedLane(GroupAiAreaRules.Area charge, GroupAiAreaRules.Area metal)
    {
        Check(GroupAiAreaRules.Areas.Where(a => a.FixedByRoutine).SequenceEqual(new[] { metal, charge }) && new[] { charge, metal }.All(a => !a.Shows(-1) && !a.Shows(0) && !a.Shows(1))
                && GroupAiAreaRules.BySource("SKILL_ElderGlothCharge").Shows(-1),
            "charges: the start of the metal and the stone charge makes no zone, that of the elder gloth does");
        Check(GroupAiChargeRules.FixesLane(3) && !new[] { -1, 0, 1, 2, 4, 5, 9 }.Any(GroupAiChargeRules.FixesLane) && GroupAiChargeRules.IsOwnStart(-1) && !GroupAiChargeRules.IsOwnStart(0),
            "charges: only the step after the pause fixes the lane, and only the skill's own execution is the charge");
        var steps = Enumerable.Range(0, 12).Select(k => (X: 446 - k, Y: 147 + k)).ToList();
        var book = new GroupAiZoneRules.Book();
        Check(book.ZoneAt("players", "u", 445, 147, 0.5f) == null && !book.InEnemyAreaCell(445, 148, 0.5f), "charges: during the pause no cell is an area");
        var keys = GroupAiZoneRules.LaneKeys(charge, steps);
        book.MarkArea("players", new IntPtr(1), "golem", charge, keys, 0.7f, GroupAiZoneRules.LaneDirection(0, 0, -1, 1), charge.LastHit, "e");
        Check(keys.SetEquals(steps) && keys.Contains((435, 158)) && book.InEnemyAreaCell(445, 148, 0.8f) && !book.InEnemyAreaCell(445, 147, 0.8f) && Math.Abs(book.Zones[0].Until - 4.5f) < 0.001f,
            "charges: the zone is the lane that was run, not the one the target stood in at the start");
        var left = GroupAiAreaRules.PickCell(445, 148, false, false, 0, 0, book.Zones[0].Lane, (x, y) => !book.InAnyZone("players", x, y), (x, y) => book.EntersZone("players", x, y, (445, 148)),
            (_, _) => false, 3, out var tx, out var ty);
        Check(left && GroupAiRules.Distance(445, 148, tx, ty) == 1 && !keys.Contains((tx, ty)), "charges: one step leads out of the fixed lane");
        Check(GroupAiAreaRules.LaneText(steps.Take(3), (-1, 1)) == " lane=446,147|445,148|444,149 dir=-1,1", "charges: the zone line names the lane and its direction");
        var lanes = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiChargeLanes.cs"));
        var dodge = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiAreaDodge.cs"));
        Check(new[] { "Stone", "Metal" }.All(n => lanes.Contains("[HarmonyPatch(typeof(" + n + "ChargeRoutine), \"MoveNext\")]", StringComparison.Ordinal)
                    && lanes.Contains("GroupAiChargeLanes.OnFixed(\"SKILL_" + n + "Charge\", __instance.context, __instance.inMapData, __instance._userPos_5__2, __instance._direction_5__3, __instance._affectArea_5__4)", StringComparison.Ordinal))
                && lanes.Contains("|| lane.User.IsDead) return;", StringComparison.Ordinal)
                && dodge.Contains("GroupAiChargeLanes.OnGameTick();\n        GroupAiAreaWait.OnGameTick();", StringComparison.Ordinal) && dodge.Contains("GroupAiChargeLanes.Reset();", StringComparison.Ordinal),
            "charges: the game's part takes the lane from the routine, marks it in the same tick and leaves a dead user out");
    }

    // The water mage's Glacier Drop: little time, so one straight step out or none.
    static void GlacierDrop(GroupAiAreaRules.Area ice, GroupAiAreaRules.Area stone)
    {
        Check(ice == GroupAiAreaRules.BySource("SKILL_GlacierDrop") && ice.OneStep && GroupAiAreaRules.Areas.Count(a => a.OneStep) == 1 && ice.Shows(-1)
                && GroupAiAreaRules.SkipReason(ice, 1.0, 0.1f) == null && GroupAiAreaRules.SkipReason(ice, 1.0, 0.35f) == "late" && GroupAiAreaRules.SkipReason(ice, 1.0, 0.8f) == "over",
            "glacier drop: dodged from its start, late with less than 0.4 s left");
        var cells = GroupAiZoneRules.ShapeKeys(ice, true, 5, 5, 0, 0, null);
        Check(cells.Count == 5 && cells.Contains((0, 0)) && cells.Contains((1, 0)) && !cells.Contains((1, 1)), "glacier drop: the target cell and the four beside it");
        bool Leaves(GroupAiAreaRules.Area area, int x, int y, (int, int)[] blocked, out int tx, out int ty)
            => GroupAiAreaRules.PickCell(x, y, false, false, 0, 0, null, (cx, cy) => GroupAiAreaRules.StepCounts(area, cx - x, cy - y) && !cells.Contains((cx, cy)) && !blocked.Contains((cx, cy)),
                (_, _) => false, (_, _) => false, 3, out tx, out ty);
        Check(!Leaves(ice, 0, 0, Array.Empty<(int, int)>(), out _, out _) && Leaves(stone, 0, 0, Array.Empty<(int, int)>(), out _, out _),
            "glacier drop: who stands in the middle stays, unlike in the stone throw");
        Check(new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.All(c => Leaves(ice, c.Item1, c.Item2, Array.Empty<(int, int)>(), out var x, out var y)
                    && Math.Abs(x - c.Item1) + Math.Abs(y - c.Item2) == 1 && !cells.Contains((x, y)))
                && Leaves(ice, 1, 0, new[] { (2, 0), (1, 1) }, out var ax, out var ay) && (ax, ay) == (1, -1)
                && !Leaves(ice, 1, 0, new[] { (2, 0), (1, 1), (1, -1) }, out _, out _),
            "glacier drop: from the rim one straight step out, to the side when the way ahead is taken, and none when all are");
        var source = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiZoneDodge.cs"));
        Check(source.Contains("GroupAiAreaRules.StepCounts(area, x - position.x, y - position.y) && probe.Usable(x, y)", StringComparison.Ordinal)
                && source.Contains("z => !z.Area.OneStep && MayLeave(unit, guid, z))", StringComparison.Ordinal),
            "glacier drop: the game's part asks for the step, and an area with more time goes first");
    }

    // The golem's stone throw: shown by a delegated behaviour one second before the hit, at two cells.
    static void StoneThrow(GroupAiAreaRules.Area stone)
    {
        Check(stone == GroupAiAreaRules.BySource("SKILL_StoneThrow") && GroupAiAreaRules.Dodges(stone, 1.0) && !stone.CenterOnUser && !stone.Lane && stone.OwnShape
                && stone.Shows(3) && !stone.Shows(-1) && !stone.Shows(2) && GroupAiAreaRules.BySource("SKILL_ArrowRain").Shows(-1)
                && GroupAiAreaRules.SkipReason(stone, 1.0, 0.1f) == null && GroupAiAreaRules.SkipReason(stone, 1.0, 0.7f) == "late" && GroupAiAreaRules.SkipReason(stone, 1.0, 1.1f) == "over",
            "stone throw: dodged from the moment the game shows its area, not from the start of the skill");
        var keys = GroupAiZoneRules.ShapeKeys(stone, true, 0, 0, 10, 10, null);
        Check(keys.Count == 9 && keys.Contains((11, 9)) && !keys.Contains((12, 10)), "stone throw: the 3x3 around the shown cell, not the radius of its row");
        var book = new GroupAiZoneRules.Book();
        var first = book.MarkArea("players", new IntPtr(1), "golem", stone, GroupAiAreaRules.Cells(stone.Shape, stone.Radius, 10, 10), 0f, null, null, "a");
        var second = book.MarkArea("players", new IntPtr(2), "golem", stone, GroupAiAreaRules.Cells(stone.Shape, stone.Radius, 20, 20), 0.02f, null, null, "b");
        Check(first && second && book.AreaZones == 2 && book.Zones[0].Id != book.Zones[1].Id, "stone throw: both areas are zones of their own, so the members in each are sent out");
        Check(!book.EndExecution(new IntPtr(1)) && !book.EndExecution(new IntPtr(2)) && book.InEnemyAreaCell(11, 11, 1f) && book.InEnemyAreaCell(20, 21, 1f)
                && !book.InEnemyAreaCell(11, 11, 1.4f) && book.ZoneAt("players", "u", 10, 10, 1.4f) == null && book.AreaZones == 0,
            "stone throw: a zone holds until the hit, not only until the execution that shows it is over");
        var source = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "GroupAiAreaDodge.cs"));
        Check(source.Contains("!area.Shows(context.DelegateIndex)) return;", StringComparison.Ordinal) && source.Contains("data != null && !area.OwnShape ? GroupAiZones.AreaCells(", StringComparison.Ordinal),
            "stone throw: the game's part asks both");
    }

    static void ZoneLock()
    {
        Check(GroupAiAreaRules.DodgeAllowed(true, 0, false) && GroupAiAreaRules.DodgeAllowed(false, 0, false)
                && !GroupAiAreaRules.DodgeAllowed(true, 1, false) && GroupAiAreaRules.DodgeAllowed(true, 1, true)
                && GroupAiAreaRules.DodgeAllowed(true, 3, true) && !GroupAiAreaRules.DodgeAllowed(true, 4, true)
                && !GroupAiAreaRules.DodgeAllowed(false, 1, true) && GroupAiAreaRules.MaxDodgeAgain == 3
                && Math.Abs(GroupAiAreaRules.BySource("SKILL_PhantomChain").HoldSeconds - 6.1f) < 0.001f,
        "areas: a unit that walked back into an enemy area goes out again only after it was outside, at most 3 times; Core's own areas once; the chain's zone holds to 6.1 s");
        Check(Math.Abs(ZoneEnd(GroupAiAreaRules.BySource("SKILL_PhantomChain"), 0f, null) - 6.1f) < 0.001f,
            "areas: the phantom chain's zone, marked at second 0, holds to 6.1 s");
        {
            var zone = new HashSet<(int, int)>(GroupAiAreaRules.Cells(GroupAiAreaRules.Shape.Chain, 5, 449, 155));
            Func<int, int, bool> inZone = (x, y) => zone.Contains((x, y));
            Check(!zone.Contains((445, 150)) && GroupAiAreaRules.ApproachEntersZone(445, 150, 449, 154, 1, inZone)
                    && !GroupAiAreaRules.ApproachEntersZone(442, 154, 449, 154, 7, inZone)
                    && GroupAiAreaRules.Approach(442, 154, 449, 154, 7).Count == 0 && GroupAiAreaRules.Approach(445, 150, 449, 154, 0).Count == 0
                    && GroupAiAreaRules.Approach(0, 0, 5, 0, 1).SequenceEqual(new[] { (1, 0), (2, 0), (3, 0) })
                    && !GroupAiAreaRules.ApproachEntersZone(0, 0, 9, 0, 1, (x, y) => x == 9)
                    && GroupAiAreaRules.LockLine("u", "Hammering", "t", "-", "skip reason=zone") == "CORE_AI_ZONE_LOCK unit=u skill=Hammering target=t to=- result=skip reason=zone",
                "zone lock: a melee step to the knight crosses its chain area, a ranged unit in reach (range + 1) shoots from where it stands");
            // A stone throw's 3x3 around 449,152: a member just out of it steps neither into it nor through it; past it and from within it may.
            Func<int, int, bool> inThrow = (x, y) => Math.Abs(x - 449) <= 1 && Math.Abs(y - 152) <= 1;
            Check(GroupAiAreaRules.WalkEntersZone((449, 154), (449, 152), inThrow) && GroupAiAreaRules.WalkEntersZone((449, 154), (449, 150), inThrow)
                    && !GroupAiAreaRules.WalkEntersZone((451, 154), (451, 152), inThrow) && !GroupAiAreaRules.WalkEntersZone((449, 153), (449, 154), inThrow)
                    && !GroupAiAreaRules.WalkEntersZone((449, 154), (449, 154), inThrow) && !GroupAiAreaRules.WalkEntersZone((449, 154), (449, 152), (_, _) => false),
                "areas: the step into reach waits outside an enemy area that still runs");
            // Every walk that waits: into the area, past it, from within it, without the group AI, and on an order of the player.
            foreach (var walk in new[] { "formation", "formation-aside", "stance-back", "stance-in", "stance-return", "stance-taunt", "roam", "walk-back", "gather-back", "gather-edge", "reach" })
            {
                var orders = walk.StartsWith("formation", StringComparison.Ordinal);
                Check((GroupAiAreaWaitRules.Holds(walk, true, false, false, (449, 154), (449, 152), inThrow) != null) && (GroupAiAreaWaitRules.Holds(walk, true, false, false, (449, 154), (449, 150), inThrow) != null),
                    "area wait: " + walk + " from outside waits before the area, into it and through it");
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, false, (451, 154), (451, 152), inThrow) == null, "area wait: " + walk + " past the area goes on");
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, false, (449, 153), (449, 150), inThrow) == null, "area wait: " + walk + " from within the area goes on");
                Check(GroupAiAreaWaitRules.Holds(walk, false, false, false, (449, 154), (449, 152), inThrow) == null, "area wait: " + walk + " goes on without the group AI");
                Check((GroupAiAreaWaitRules.Holds(walk, true, true, false, (449, 154), (449, 152), inThrow) != null) != orders, "area wait: " + walk + (orders ? " goes on" : " still waits") + " while the formation carries out the player's order");
            }
            foreach (var walk in new[] { "gather", "stance-emergency", "seed-stay", "formation-place", "guard", "dodge", null })
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, false, (449, 154), (449, 152), inThrow) == null, "area wait: " + (walk ?? "a walk without a reason") + " never waits");
            // A step out of the area under way: no walk that waits takes its place, wherever it leads. The player's order for the group goes on, and so
            // do the walks to somebody in need. Without one, a walk from within waits when it ends in an area, and may leave it.
            foreach (var walk in new[] { "formation", "formation-aside", "stance-back", "stance-in", "stance-return", "stance-taunt", "roam", "walk-back", "gather-back", "gather-edge", "reach" })
            {
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, true, (450, 152), (449, 152), inThrow) == "dodging"
                        && GroupAiAreaWaitRules.Holds(walk, true, false, true, (450, 152), (455, 152), inThrow) == "dodging"
                        && GroupAiAreaWaitRules.Holds(walk, false, false, true, (450, 152), (449, 152), inThrow) == null,
                    "area wait: " + walk + " does not take the place of a step out of an area");
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, false, (450, 152), (449, 152), inThrow) == "inside"
                        && GroupAiAreaWaitRules.Holds(walk, true, false, false, (450, 152), (451, 152), inThrow) == null
                        && GroupAiAreaWaitRules.Holds(walk, true, false, false, (450, 152), (450, 152), inThrow) == null
                        && GroupAiAreaWaitRules.Holds(walk, true, false, false, (451, 152), (450, 152), inThrow) == "ahead",
                    "area wait: " + walk + " within the area waits when it would stay in one, and may leave it");
            }
            foreach (var walk in new[] { "formation", "formation-aside" })
                Check(GroupAiAreaWaitRules.Holds(walk, true, true, true, (450, 152), (449, 152), inThrow) == null, "area wait: " + walk + " by the player's order goes first, also before a step out");
            foreach (var walk in new[] { "gather", "stance-emergency", "seed-stay", "dodge" })
                Check(GroupAiAreaWaitRules.Holds(walk, true, false, true, (450, 152), (449, 152), inThrow) == null, "area wait: " + walk + " goes on during a step out");
            // A step that got stuck holds back only as long as the area it leaves runs, or another one the unit stands in.
            Check(GroupAiAreaWaitRules.KeepsStep(5f, false, 4.9f) && !GroupAiAreaWaitRules.KeepsStep(5f, false, 5f) && GroupAiAreaWaitRules.KeepsStep(0f, true, 9f)
                    && !GroupAiAreaWaitRules.KeepsStep(0f, false, 0f),
                "area wait: a step out holds other walks back no longer than the area runs");
            var steps = new GroupAiZoneRules.Book();
            var whirl = steps.Mark("players", "a", "SKILL_WhirlWind", "area", new[] { (1, 1) }, 3f);
            var again = steps.Mark("players", "a", "SKILL_WhirlWind", "area", new[] { (1, 1) }, 6f);
            var thrown = GroupAiAreaRules.Areas.First(area => area.Flag == "F1");
            steps.MarkArea("players", (IntPtr)7, "g", thrown, new[] { (2, 2) }, 1f, null, 1f, "e");
            var foes = steps.ZoneAt("players", "u", 2, 2, 1f);
            var runs = steps.StillUntil(foes, 1f);
            Check(steps.StillUntil(whirl, 2f) == 6f && steps.StillUntil(again, 6f) == 0f && runs == foes.Until && steps.EndExecution((IntPtr)7) && steps.StillUntil(foes, 1f) == 0f,
                "area wait: the area left counts until it is over, one of the own side also once it was announced anew");
            var areaWaits = new GroupAiAreaWaitRules.Book();
            Check(areaWaits.Held("u", "formation", "ahead", (432, 153), (432, 151), 705.5f, 704.4f) == "CORE_AI_AREA_WAIT unit=u reason=formation at=432,153 to=432,151 until=705.5 why=ahead"
                    && areaWaits.Held("u", "formation", "ahead", (432, 153), (432, 151), 705.5f, 704.9f) == null && areaWaits.Dropped(705.4f).Count == 0
                    && areaWaits.Sent("u", 705.6f) == "CORE_AI_AREA_WAIT_END unit=u reason=formation seconds=1.2 areas=1 end=sent" && areaWaits.Sent("u", 705.6f) == null,
                "area wait: one line at the start and one at the end, with the time");
            Check(areaWaits.Held("u", "formation", "dodging", (432, 153), (432, 151), 5f, 1f).EndsWith(" until=5.0 why=dodging", StringComparison.Ordinal)
                    && areaWaits.Held("u", "formation", "dodging", (432, 153), (432, 151), 5f, 1.1f) == null
                    && areaWaits.Held("u", "formation", "ahead", (432, 154), (432, 151), 5f, 1.2f) != null && areaWaits.Sent("u", 5f) != null,
                "area wait: each cause of one wait gets its line");
            areaWaits.Held("u", "formation", "ahead", (432, 153), (432, 151), 5f, 1f);
            areaWaits.Held("u", "roam", "ahead", (432, 153), (432, 150), 8f, 5.5f);
            var over = areaWaits.Dropped(8.6f);
            Check(over.Count == 1 && over[0] == "CORE_AI_AREA_WAIT_END unit=u reason=formation+roam seconds=4.5 areas=2 end=dropped" && areaWaits.Count == 0,
                "area wait: areas in a row are one wait with their number, and one nobody asks about any more ends");
            Check(GroupAiAreaRules.HoldApplies(true, 1f, 6.1f, true) && !GroupAiAreaRules.HoldApplies(false, 1f, 6.1f, true)
                    && !GroupAiAreaRules.HoldApplies(true, 6.1f, 6.1f, true) && !GroupAiAreaRules.HoldApplies(true, 1f, 6.1f, false)
                    && !GroupAiAreaRules.HoldApplies(true, 1f, 0f, true)
                    && GroupAiAreaRules.HoldLine("u", "BasicClubAttack", "t", 6.1f) == "CORE_AI_ZONE_HOLD unit=u skill=BasicClubAttack target=t until=6.1",
                "zone hold: only after a skipped choice, only until the crossed zone ends, only while the way still crosses it");
        }
    }

    static void AreaProbe()
    {
        Check(GroupAiAreaProbeRules.IsArea("Explosion_Area") && GroupAiAreaProbeRules.IsArea("StoneStompArea") && !GroupAiAreaProbeRules.IsArea("Bleeding")
                && !GroupAiAreaProbeRules.IsArea("AreaHit") && !GroupAiAreaProbeRules.IsArea(null)
                && GroupAiAreaProbeRules.CellOf(12.0f, 7.0f, 450, 150, 10.0f, 9.0f) == (452, 148)
                && GroupAiAreaProbeRules.CellOf(10.4f, 9.6f, 450, 150, 10.0f, 9.0f) == (450, 151)
                && GroupAiAreaProbeRules.Inside(3.2f, 4.1f, 3.0f, 4.0f) && !GroupAiAreaProbeRules.Inside(3.6f, 4.0f, 3.0f, 4.0f)
                && GroupAiAreaProbeRules.Short("0123456789abcdef") == "01234567" && GroupAiAreaProbeRules.Short(null) == "-"
                && GroupAiAreaProbeRules.CreateLine("01234567", "Explosion_Area", 104, 3f, 4.5f, "451,152", "bd0cac24", 9)
                    == "CORE_AI_AREA_FX_PROBE kind=create fx=01234567 vfx=Explosion_Area id=104 at=3.00,4.50 cell=451,152 inside=bd0cac24 tick=9"
                && GroupAiAreaProbeRules.CreateLine("a", "X_Area", 1, 0f, 0f, null, "", 1).Contains(" cell=- inside=- ")
                && GroupAiAreaProbeRules.DurationLine("a", "X_Area", 1.5f, 2) == "CORE_AI_AREA_FX_PROBE kind=duration fx=a vfx=X_Area duration=1.50 tick=2"
                && GroupAiAreaProbeRules.SeenLine("Bleeding", 4, 1f, 2f, 3) == "CORE_AI_VFX_SEEN vfx=Bleeding id=4 at=1.00,2.00 tick=3"
                && GroupAiAreaProbeRules.Repeat(100, 279) && !GroupAiAreaProbeRules.Repeat(100, 280) && !GroupAiAreaProbeRules.Repeat(-1, 5) && !GroupAiAreaProbeRules.Repeat(300, 100)
                && GroupAiAreaProbeRules.CreateLine("a", "X_Area", 1, 0f, 0f, "1,2", "", 9, 3).EndsWith(" tick=9 skipped=3"),
            "1a: the red area probe's lines, a repeat on the same cell within 3 s only counted");
    }
}
