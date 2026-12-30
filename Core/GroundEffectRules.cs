namespace DungeonSettlersDelvers.Core;

// An effect on a place: whoever of the party stands there now has it, whoever leaves loses it at once. Register it with
// DelversCoreRuntime.RegisterGroundEffect while the mod starts. Since API 1.26.0.
public sealed class DelversGroundEffect
{
    // The key of the effect, registered with RegisterEffect, with a duration.
    public string Effect { get; set; }
    // How long the place holds, in seconds of the game's clock.
    public float Seconds { get; set; }
    // The cells, seen from the one it is placed on.
    public IReadOnlyList<(int X, int Y)> Cells { get; set; }
    // The game's effect picture shown on the ground, by its name; empty for none.
    public string Picture { get; set; }
}

// The rules of effects on a place, without the game.
internal static class GroundEffectRules
{
    internal const int TicksPerSecond = 60;

    // Why a definition cannot be registered; null when it can.
    internal static string Problem(DelversGroundEffect ground)
    {
        if (ground == null) return "the definition is missing";
        if (!CoreSavePackKeys.IsPackEffect(ground.Effect)) return "the effect must be one of a mod";
        if (!(ground.Seconds > 0f) || float.IsInfinity(ground.Seconds)) return "the seconds start above 0";
        return ground.Cells == null || ground.Cells.Count == 0 ? "the cells are missing" : null;
    }

    internal static long TicksOf(float seconds) => Math.Max(1L, (long)Math.Round(seconds * TicksPerSecond));

    internal static float SecondsOf(long ticks) => ticks / (float)TicksPerSecond;
}

// The registered effects on places, each effect once.
internal sealed class GroundEffectRegistry : ICoreRegistry
{
    private readonly LeaseRegistry<string, DelversGroundEffect> entries = new(DuplicateRegistration.Reject, null, StringComparer.Ordinal);

    internal IDisposable Register(string packId, DelversGroundEffect ground)
    {
        PackIds.Require(packId, nameof(packId));
        var problem = GroundEffectRules.Problem(ground);
        if (problem != null) throw new ArgumentException("Ground effect " + (ground?.Effect ?? "-") + ": " + problem + ".", nameof(ground));
        var own = new DelversGroundEffect { Effect = ground.Effect, Seconds = ground.Seconds, Cells = ground.Cells.ToArray(), Picture = ground.Picture };
        return entries.Register(own.Effect, own, _ => new InvalidOperationException("Ground effect " + own.Effect + " is already registered."));
    }

    internal bool TryGet(string effect, out DelversGroundEffect ground) => entries.TryGet(effect, out ground);

    internal DelversGroundEffect[] Snapshot() => entries.Snapshot();

    public void Clear() => entries.Clear();
}

// The places that hold now and who has their effect. A place knows its map, its floor and its cell, never who made it.
internal sealed class GroundEffectBook
{
    internal sealed class Place
    {
        internal string Effect;
        internal int Map;
        // Tells the floors of the dungeon apart, which share one map.
        internal int Floor;
        internal HashSet<(int X, int Y)> Cells;
        internal long Start;
        internal long End;
    }

    // A member of the party on a map.
    internal readonly struct Member
    {
        internal Member(string id, int map, int x, int y, bool alive = true) => (Id, Map, X, Y, Alive) = (id, map, x, y, alive);
        internal string Id { get; }
        internal int Map { get; }
        internal int X { get; }
        internal int Y { get; }
        internal bool Alive { get; }
    }

    // What changes for a member: the effect for so many ticks, or its end at 0.
    internal readonly struct Change
    {
        internal Change(string id, string effect, long ticks) => (Id, Effect, Ticks) = (id, effect, ticks);
        internal string Id { get; }
        internal string Effect { get; }
        internal long Ticks { get; }
    }

    private readonly List<Place> places = new();
    // Who has which effect from a place, and until when.
    private readonly Dictionary<(string Id, string Effect), long> held = new();

    internal bool Idle => places.Count == 0 && held.Count == 0;

    internal void Clear()
    {
        places.Clear();
        held.Clear();
    }

    internal Place Add(DelversGroundEffect ground, int map, int floor, (int X, int Y) cell, long now)
    {
        var place = new Place { Effect = ground.Effect, Map = map, Floor = floor, Cells = new(), Start = now, End = now + GroundEffectRules.TicksOf(ground.Seconds) };
        foreach (var (x, y) in ground.Cells) place.Cells.Add((cell.X + x, cell.Y + y));
        places.Add(place);
        return place;
    }

    // The places that hold no more: their time is over, or their floor is gone. floorOf gives null for a map that is not loaded.
    internal List<Place> TakeEnded(long now, Func<int, int?> floorOf)
    {
        var ended = new List<Place>();
        foreach (var place in places)
            if (now >= place.End || now < place.Start || floorOf(place.Map) != place.Floor) ended.Add(place);
        foreach (var place in ended) places.Remove(place);
        return ended;
    }

    // Only what differs from before, so a member that stays inside keeps the effect untouched. The dead lose their effects by the
    // game; one who gets up inside has it again. A member on no map keeps it until its time is over.
    internal List<Change> Step(long now, IReadOnlyList<Member> members)
    {
        var changes = new List<Change>();
        // Each member found on a map, and whether it lives.
        var seen = new Dictionary<string, bool>(StringComparer.Ordinal);
        var inside = new Dictionary<(string Id, string Effect), long>();
        foreach (var member in members)
        {
            seen[member.Id] = member.Alive;
            if (!member.Alive) continue;
            foreach (var place in places)
            {
                if (place.Map != member.Map || !place.Cells.Contains((member.X, member.Y))) continue;
                var key = (member.Id, place.Effect);
                if (!inside.TryGetValue(key, out var end) || end < place.End) inside[key] = place.End;
            }
        }
        foreach (var (key, end) in inside)
        {
            if (held.TryGetValue(key, out var until) && until >= end) continue;
            held[key] = end;
            changes.Add(new Change(key.Id, key.Effect, end - now));
        }
        foreach (var (key, until) in held.ToArray())
        {
            var found = seen.TryGetValue(key.Id, out var alive);
            if (inside.ContainsKey(key) || (!found && now < until)) continue;
            held.Remove(key);
            if (alive) changes.Add(new Change(key.Id, key.Effect, 0));
        }
        return changes;
    }
}
