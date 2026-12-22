using DungeonSettlersDelvers.Core;
using static TestKit;
using static DungeonSettlersDelvers.Core.TacticalFormationRules;

internal static class TacticalFormationSection
{
    internal static void Run()
    {
        Directions();
        Rotation();
        Turning();
        Stopping();
        Placing();
        Anchored();
        Defaults();
        Key();
    }

    static void Key()
    {
        static TacticalFormationKeyRules.Outcome Of(bool comfort = true, bool shown = true, bool allows = true, bool free = true, bool window = false, bool shift = false)
            => TacticalFormationKeyRules.Of(comfort, shown, allows, free, window, shift);
        Check(Of().Press == TacticalFormationKeyRules.Press.Switch && Of(shift: true).Press == TacticalFormationKeyRules.Press.Open,
            "tactical key: J switches, Shift+J opens the window");
        Check(Of(comfort: false).Why == "comfort-off" && Of(comfort: false, shift: true).Press == TacticalFormationKeyRules.Press.None,
            "tactical key: with the comfort option off the key does nothing");
        Check(Of(shown: false).Why == "no-button" && Of(allows: false).Why == "game-blocks" && Of(free: false).Why == "key-bound"
                && Of(window: true, shift: true).Why == "window-open",
            "tactical key: no button, a gate of the game, a binding with J or an open window keep the key still");
        Check(TacticalFormationKeyRules.Default == 106 && TacticalFormationKeyRules.Label(TacticalFormationKeyRules.Default) == "J",
            "tactical key: J is the default, UnityEngine.KeyCode.J");
        Check(TacticalFormationKeyRules.Free(106, new[] { 102, 103, 104 }) && !TacticalFormationKeyRules.Free(106, new[] { 104, 106 })
                && TacticalFormationKeyRules.Free(107, new[] { 104, 106 }),
            "tactical key: free unless a binding of the game uses the chosen key");
        Check(TacticalFormationKeyRules.Of(107) == 107 && TacticalFormationKeyRules.Of((double?)null) == 106 && TacticalFormationKeyRules.Of(27) == 106
                && TacticalFormationKeyRules.Of(107.5) == 106 && TacticalFormationKeyRules.Of(1e12) == 106,
            "tactical key: the saved key counts, a missing or unknown one is J");
        Check(string.Join(" ", new[] { 97, 122, 48, 57, 282, 293, 256, 265, 326, 327 }.Select(TacticalFormationKeyRules.Label))
                == "A Z 0 9 F1 F12 Num 0 Num 9 M4 M5"
                && TacticalFormationKeyRules.Choosable.Count == 60
                && TacticalFormationKeyRules.Choosable.Select(TacticalFormationKeyRules.Label).Distinct().Count() == 60
                && !TacticalFormationKeyRules.Choosable.Any(key => key is 27 or 13 or 32 or 303 or 304 or 323 or 324 or 325),
            "tactical key: letters, digits, F keys, number pad and side buttons are offered, each with its own label");
        Check(TacticalFormationKeyRules.Line(TacticalFormationKeyRules.Of(true, true, true, true, false, true), true, 4) == "CORE_TACTICAL_KEY press=Open shift=1 members=4"
                && TacticalFormationKeyRules.Line(TacticalFormationKeyRules.Of(true, false, true, true, false, false), false, 0) == "CORE_TACTICAL_KEY press=None shift=0 members=0 why=no-button",
            "tactical key: the log line");
    }

    static void Anchored()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var slots = new List<Slot> { new(b, 3, -1), new(a, 0, -1) };
        var anchors = new Dictionary<Guid, ((int X, int Y) Cell, Facing Facing)> { [a] = ((3, 0), Facing.North) };
        var places = GroupAiFormationRules.PlaceWithAnchors((0, 0), Facing.North, slots, anchors, (x, y) => true, (x, y) => false);
        Check(places[1] == (3, -1) && places[0] != null && places[0] != (3, -1) && places[0] != (-3, -1)
                && Math.Max(Math.Abs(places[0].Value.X - 3), Math.Abs(places[0].Value.Y + 1)) == 1,
            "tactical anchor: the anchored member keeps its cell, the leader's follower takes the free cell next to its slot, never the mirrored side");
        var plain = GroupAiFormationRules.PlaceWithAnchors((0, 0), Facing.North, slots, new Dictionary<Guid, ((int X, int Y) Cell, Facing Facing)>(),
            (x, y) => true, (x, y) => false);
        Check(plain[0] == (3, -1) && plain[1] == (0, -1), "tactical anchor: without anchors the plain placing around the leader");
    }

    static void Directions()
    {
        Check(FacingOf(0, 5) == Facing.North && FacingOf(3, 3) == Facing.NorthEast && FacingOf(4, 0) == Facing.East
                && FacingOf(1, -1) == Facing.SouthEast && FacingOf(0, -2) == Facing.South && FacingOf(-2, -2) == Facing.SouthWest
                && FacingOf(-1, 0) == Facing.West && FacingOf(-5, 5) == Facing.NorthWest && FacingOf(0, 0) == null,
            "tactical: a walk gives the nearest of the eight directions, none while standing");
        Check(FacingOf(1, 3) == Facing.North && FacingOf(2, 3) == Facing.NorthEast,
            "tactical: a walk between two directions goes to the nearer one");
        Check(Math.Abs(TurnDegrees(Facing.North, 0, -1) - 180.0) < 1e-9 && Math.Abs(TurnDegrees(Facing.West, 1, 1) - 135.0) < 1e-9
                && Math.Abs(TurnDegrees(Facing.NorthWest, 1, 1) - 90.0) < 1e-9,
            "tactical: the turn between a walk and a direction is the smaller angle");
    }

    static void Rotation()
    {
        Check(Rotate(0, 2, Facing.North) == (0, 2) && Rotate(0, 2, Facing.East) == (2, 0) && Rotate(0, 2, Facing.South) == (0, -2)
                && Rotate(0, 2, Facing.West) == (-2, 0),
            "tactical: the front turns with the walk, north east south west");
        Check(Rotate(1, 0, Facing.North) == (1, 0) && Rotate(1, 0, Facing.East) == (0, -1) && Rotate(-1, -1, Facing.East) == (-1, 1),
            "tactical: the leader's right stays right of the walk");
        Check(Rotate(1, 2, Facing.East) == (2, -1) && Rotate(-3, 1, Facing.South) == (3, -1),
            "tactical: the four main directions turn a place exactly by 90 degrees");
        Check(Rotate(0, 1, Facing.NorthEast) == (1, 1) && Rotate(0, 2, Facing.NorthEast) == (2, 2) && Rotate(1, 0, Facing.NorthEast) == (1, -1),
            "tactical: a diagonal walk turns a place along its ring by 45 degrees");
        var unique = true;
        var sameRing = true;
        foreach (Facing facing in Enum.GetValues(typeof(Facing)))
        {
            var seen = new HashSet<(int, int)>();
            for (var x = -MaxOffset; x <= MaxOffset; x++)
                for (var y = -MaxOffset; y <= MaxOffset; y++)
                {
                    var turned = Rotate(x, y, facing);
                    unique &= seen.Add(turned);
                    sameRing &= Math.Max(Math.Abs(turned.X), Math.Abs(turned.Y)) == Math.Max(Math.Abs(x), Math.Abs(y));
                }
        }
        Check(unique && sameRing, "tactical: a turn never puts two places on one cell and keeps each place as far from the leader");
        var full = true;
        for (var x = -3; x <= 3; x++)
            for (var y = -3; y <= 3; y++)
            {
                var p = (x, y);
                for (var i = 0; i < 8; i++) p = Rotate(p.Item1, p.Item2, Facing.NorthEast);
                full &= p == (x, y);
            }
        Check(full, "tactical: eight turns by 45 degrees bring every place back");
        Check(CellOf(10, 20, -1, -2, Facing.North) == (9, 18) && CellOf(10, 20, -1, -2, Facing.South) == (11, 22),
            "tactical: the map cell is the leader's cell plus the turned place");
    }

    static void Turning()
    {
        var turn = new Turn(Facing.North);
        Check(Next(turn, 0, 0, 1f).Facing == Facing.North && Next(turn, 0, 0, 1f).Candidate == null,
            "tactical: a standing leader keeps the last direction");
        Check(Next(turn, 1, 3, 1f).Candidate == null, "tactical: a walk less than 45 degrees off does not count");
        var first = Next(turn, 1, 0, 1f);
        Check(first.Facing == Facing.North && first.Candidate == Facing.East && first.Since == 1f,
            "tactical: a new walk direction waits as a candidate");
        Check(Next(first, 1, 0, 1.4f).Facing == Facing.North, "tactical: the formation does not turn before half a second");
        Check(Next(first, 1, 0, 1.5f).Facing == Facing.East && Next(first, 1, 0, 1.5f).Candidate == null,
            "tactical: the formation turns after half a second of the same walk direction");
        var other = Next(first, 0, -1, 1.3f);
        Check(other.Candidate == Facing.South && other.Since == 1.3f && Next(other, 0, -1, 1.6f).Facing == Facing.North,
            "tactical: a changed walk starts the half second again");
        Check(Next(first, 0, 0, 2f).Candidate == null && Next(Next(first, 0, 0, 2f), 1, 0, 2.1f).Since == 2.1f,
            "tactical: standing still drops a waiting turn");
        Check(Next(new Turn(Facing.North), 1, 1, 0f).Candidate == Facing.NorthEast,
            "tactical: a turn of exactly 45 degrees counts");
    }

    static void Stopping()
    {
        static bool Open(int x, int y) => true;
        Check(StopFacing(new[] { (0, 0), (0, -1) }, Open) == Facing.South && StopFacing(new[] { (0, 0), (1, 0) }, Open) == Facing.East
                && StopFacing(new[] { (0, 0), (-1, 0) }, Open) == Facing.West,
            "tactical stop: a single cell turns the formation the way the leader went");
        Check(StopFacing(new[] { (0, 0), (0, -1), (1, -2), (2, -3), (3, -3) }, Open) == Facing.SouthEast,
            "tactical stop: on open ground the way to the click, whatever path the game took (3 southeast)");
        Check(StopFacing(new[] { (0, 0), (1, 0), (2, 0), (3, -1) }, Open) == Facing.East
                && StopFacing(new[] { (0, 0), (1, 0), (2, -1) }, Open) == Facing.SouthEast,
            "tactical stop: the nearest of eight directions (3 east 1 south is east, 2 east 1 south is southeast)");
        static bool Wall(int x, int y) => !(y == -1 && x >= 0 && x <= 2);
        Check(StopFacing(new[] { (0, 0), (1, 0), (2, 0), (3, 0), (3, -1), (3, -2) }, Wall) == Facing.South,
            "tactical stop: behind a corner the last stretch counts (3 east, 2 south around a wall: south)");
        Check(StopFacing(new[] { (0, 0), (1, 0), (2, 0), (3, 0), (3, -1), (3, -2) }, Open) == Facing.SouthEast,
            "tactical stop: the same way without the wall faces the click");
        Check(StopFacing(new[] { (0, 0), (0, -1), (0, 0) }, Open) == null && StopFacing(new[] { (5, 5) }, Open) == null,
            "tactical stop: back where it started, or no walk, no turn");
        Check(!LineFree((0, 0), (2, 2), (x, y) => !(x == 1 && y == 0)) && LineFree((0, 0), (0, 3), (x, y) => x == 0),
            "tactical stop: a line through a corner touches both cells beside it");
    }

    static void Placing()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var slots = new[] { new Slot(a, -1, -1), new Slot(b, 1, -1), new Slot(c, 0, -2) };
        var open = Place(10, 10, Facing.North, slots, (x, y) => true);
        Check(open[0] == (9, 9) && open[1] == (11, 9) && open[2] == (10, 8), "tactical: free places are taken as planned");
        var east = Place(10, 10, Facing.East, slots, (x, y) => true);
        Check(east[0] == (9, 11) && east[1] == (9, 9) && east[2] == (8, 10), "tactical: walking east the group stands west of the leader");

        var blocked = Place(10, 10, Facing.North, slots, (x, y) => (x, y) != (9, 9));
        Check(blocked[0] == (9, 10) && blocked[1] == (11, 9) && blocked[2] == (10, 8),
            "tactical: a blocked place falls back to the nearest free cell on the same side");
        var leftWall = Place(10, 10, Facing.North, slots, (x, y) => x >= 10);
        Check(leftWall[0] == (11, 9) || leftWall[0] == (11, 10) || leftWall[0] == (11, 8) || leftWall[0] == (10, 9),
            "tactical: without a free cell on the same side another free cell near the place is taken");
        Check(leftWall[1] == (11, 9) != (leftWall[0] == (11, 9)), "tactical: never two members on one cell");

        var far = new[] { new Slot(a, -4, 0) };
        var onlyMirror = Place(20, 20, Facing.North, far, (x, y) => (x, y) == (24, 20));
        Check(onlyMirror[0] == (24, 20), "tactical: a blocked place without a free cell near it takes the mirrored place");
        var nearLeader = Place(20, 20, Facing.North, far, (x, y) => (x, y) == (21, 22));
        Check(nearLeader[0] == (21, 22), "tactical: else the nearest free cell around the leader");
        var none = Place(20, 20, Facing.North, far, (x, y) => false);
        Check(none[0] == null, "tactical: no free cell leaves the member without a place");
        var notLeader = Place(20, 20, Facing.North, new[] { new Slot(a, 0, -1) }, (x, y) => (x, y) == (20, 20));
        Check(notLeader[0] == null, "tactical: nobody is sent onto the leader's cell");

        var order = Place(10, 10, Facing.North, new[] { new Slot(a, 0, -1), new Slot(b, 1, -1) }, (x, y) => (x, y) != (10, 9));
        Check(order[1] == (11, 9) && order[0] != (11, 9) && order[0] != null,
            "tactical: a member whose place is free keeps it against another member's fallback");

        var forty = new List<Slot>();
        var offsets = new List<(int X, int Y)>();
        for (var y = -MaxOffset; y <= MaxOffset && offsets.Count < 40; y++)
            for (var x = -MaxOffset; x <= MaxOffset && offsets.Count < 40; x++)
                if ((x, y) != (0, 0)) offsets.Add((x, y));
        foreach (var (x, y) in offsets) forty.Add(new Slot(Guid.NewGuid(), x, y));
        var placed = Place(30, 30, Facing.East, forty, (x, y) => true);
        var distinct = new HashSet<(int, int)>();
        foreach (var cell in placed) if (cell is { } got) distinct.Add(got);
        Check(offsets.Count == 40 && distinct.Count == 40 && !distinct.Contains((30, 30)), "tactical: forty members each get a cell of their own");
        var blockedHalf = Place(30, 30, Facing.North, forty, (x, y) => x >= 30);
        var placedHalf = 0;
        var seen = new HashSet<(int, int)>();
        foreach (var cell in blockedHalf)
            if (cell is { } got && seen.Add(got) && got.Item1 >= 30) placedHalf++;
        Check(placedHalf == seen.Count && placedHalf >= 30, "tactical: with half the ground blocked they fall back onto the free half, no two on a cell");

        var single = new[] { new Slot(a, -1, -1) };
        Func<int, int, bool> noFigure = (x, y) => false;
        var wall = Place(10, 10, Facing.North, single, (x, y) => (x, y) != (9, 9), noFigure);
        Check(wall[0] == (11, 9), "tactical: a place blocked by terrain takes the mirrored place first");
        var figure = Place(10, 10, Facing.North, single, (x, y) => (x, y) != (9, 9), (x, y) => (x, y) == (9, 9));
        Check(figure[0] == (9, 10), "tactical: a place a figure stands on takes the nearest free cell on the same side first");
        var passable = Place(10, 10, Facing.North, single, (x, y) => true, (x, y) => (x, y) == (9, 9));
        Check(passable[0] == (9, 10), "tactical: a figure's cell is taken even where the movable check lets it pass");
        var bothWalls = Place(10, 10, Facing.North, single, (x, y) => (x, y) != (9, 9) && (x, y) != (11, 9), noFigure);
        Check(bothWalls[0] == (9, 10), "tactical: with the mirrored place blocked too, terrain falls back to the nearest free cell");
        var twice = Place(10, 10, Facing.North, new[] { new Slot(a, -1, -1), new Slot(b, -1, -1) }, (x, y) => true, noFigure);
        Check(twice[0] == (9, 9) && twice[1] == (9, 10), "tactical: another member's place counts as a figure, not as terrain");
        var axis = Place(10, 10, Facing.North, new[] { new Slot(a, 0, -1) }, (x, y) => (x, y) != (10, 9), noFigure);
        Check(axis[0] != null && axis[0] != (10, 9), "tactical: a place on the leader's axis has no mirror and falls back to the nearest free cell");
    }

    static void Defaults()
    {
        var offsets = DefaultOffsets(5);
        Check(offsets.Count == 5 && offsets[0] == (0, -1) && offsets[1] == (-1, -1) && offsets[2] == (1, -1),
            "tactical: the default places start right behind the leader, middle first, then left and right");
        var all = DefaultOffsets(100);
        var fit = all.Count == (GridSize - 1 - DefaultLeaderRow) * GridSize;
        foreach (var (x, y) in all)
            fit &= DefaultLeaderColumn + x >= 0 && DefaultLeaderColumn + x < GridSize && DefaultLeaderRow - y >= 0 && DefaultLeaderRow - y < GridSize;
        Check(fit && all.Distinct().Count() == all.Count, "tactical: every default place fits the grid behind the leader, each once");
        var slot = new Slot(Guid.NewGuid(), 12, -9);
        Check(slot.X == MaxOffset && slot.Y == -MaxOffset, "tactical: a place is at most four cells from the leader, a farther one is drawn to the edge");
    }
}
