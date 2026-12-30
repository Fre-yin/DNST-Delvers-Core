namespace DungeonSettlersDelvers.Core;

// The log of the rocks (GroupAiRockLogRules): each one once when it lies there and once when it is gone, and for every member that deals
// damage why it does not go for it, each time the reason changes. It changes nothing.
internal static class GroupAiRockWatch
{
    private sealed class Seen
    {
        internal (int X, int Y) At;
        // The enemies on the map when it came down.
        internal HashSet<string> Before;
        // It was gone at the last look. The golem may come a moment after the rock is gone, so the next look tells.
        internal bool Gone;
    }

    private static readonly Dictionary<string, Seen> rocks = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string Member, string Rock), (string Why, float At)> choices = new();
    private static readonly Dictionary<(string Member, string Rock), string> logged = new();
    private static readonly Dictionary<string, (string Why, float At)> before = new(StringComparer.Ordinal);
    // The golems that came out of a rock already.
    private static readonly HashSet<string> golems = new(StringComparer.Ordinal);
    private static IntPtr map;
    private static float nextLook;
    private static int lines;

    internal static void Reset()
    {
        Forget();
        lines = 0;
    }

    private static void Forget()
    {
        rocks.Clear();
        choices.Clear();
        logged.Clear();
        before.Clear();
        golems.Clear();
        nextLook = 0f;
    }

    // What a member's choice said of a rock, empty for one it could have taken.
    internal static void Chose(string member, string rock, string why) => choices[(member, rock)] = (why ?? "", GameClock.Now);

    // A decision of the member ended ahead of the choice of a rock.
    internal static void Ended(string member, string why)
    {
        if (rocks.Count > 0) before[member] = (why, GameClock.Now);
    }

    internal static void OnGameTick()
    {
        var now = GameClock.Now;
        if (!GroupAiRocks.On || lines >= GroupAiRockLogRules.LineCap || (now < nextLook && nextLook - now <= GroupAiRockLogRules.LookSeconds)) return;
        nextLook = now + GroupAiRockLogRules.LookSeconds;
        if (CoreGame.InMap is not { } inMap) return;
        if (map != inMap.Pointer)
        {
            Forget();
            nextLook = now + GroupAiRockLogRules.LookSeconds;
            map = inMap.Pointer;
        }
        var standing = GroupAiRocks.Standing();
        foreach (var (guid, at, left) in standing) Lies(guid, at, left);
        foreach (var guid in new List<string>(rocks.Keys))
            if (!standing.Exists(rock => rock.Guid == guid) && GroupAiBuildings.Find(guid) == null) Gone(guid);
        if (standing.Count == 0) return;
        foreach (var unit in CoreGame.PlayerUnits(false))
            if (unit != null && !unit.IsDead && GroupAiRocks.Suits(unit))
                foreach (var (guid, _, _) in standing) Look(unit, guid, now);
    }

    private static void Lies(string guid, (int X, int Y) at, float left)
    {
        if (rocks.ContainsKey(guid)) return;
        rocks[guid] = new Seen { At = at, Before = Enemies().ConvertAll(enemy => enemy.Guid).ToHashSet(StringComparer.Ordinal) };
        (int X, int Y)? center = GroupAiFormation.Active ? GroupAiFormation.Center : null;
        Write(GroupAiRockLogRules.LiesLine(guid, at, left, center, center is { } c && GroupAiGuardRules.InGrid(at, c, 0), Tick()));
    }

    private static List<(string Guid, (int X, int Y) At)> Enemies()
    {
        var all = new List<(string Guid, (int X, int Y) At)>();
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.Faction != FactionType.Enemy) continue;
            var at = CoreGame.Position(unit);
            all.Add((unit.Guid.ToString(), (at.x, at.y)));
        }
        return all;
    }

    private static void Gone(string guid)
    {
        var seen = rocks[guid];
        if (!seen.Gone)
        {
            seen.Gone = true;
            return;
        }
        var golem = GroupAiRockLogRules.Hatched(seen.At, Enemies(), seen.Before, golems);
        if (golem != null) golems.Add(golem);
        Write(GroupAiRockLogRules.EndLine(guid, golem != null, Tick()));
        rocks.Remove(guid);
        foreach (var key in new List<(string Member, string Rock)>(choices.Keys)) if (key.Rock == guid) choices.Remove(key);
        foreach (var key in new List<(string Member, string Rock)>(logged.Keys)) if (key.Rock == guid) logged.Remove(key);
    }

    private static void Look(UnitEntity unit, string rock, float now)
    {
        var member = unit.Guid.ToString();
        var choice = choices.TryGetValue((member, rock), out var last) && now - last.At <= GroupAiRockLogRules.ChoiceSeconds ? last.Why : null;
        var why = GroupAiRockLogRules.Why(GroupAiRocks.GoesFor(member, rock), GroupAiRocks.KeptOff(unit), choice,
            before.TryGetValue(member, out var end) && now - end.At <= GroupAiRockLogRules.ChoiceSeconds ? end.Why : null);
        logged.TryGetValue((member, rock), out var known);
        if (known == why) return;
        logged[(member, rock)] = why;
        // That it goes is a line of its own (GroupAiRocks.Note).
        if (why == GroupAiRockLogRules.Goes) return;
        Write(GroupAiRockLogRules.SkipLine(member, rock, why, CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatTarget()?.Guid.ToString(), Tick()));
    }

    private static void Write(string line)
    {
        if (lines++ < GroupAiRockLogRules.LineCap) GroupAiPolicy.Log(line);
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? -1;
}
