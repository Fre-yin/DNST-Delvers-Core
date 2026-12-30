namespace DungeonSettlersDelvers.Core;

// Which wound signs still have to be compared with the wound, and which of Core's changes are still on their way.
// The game does not apply an effect at once: the change waits in the queue of the unit's map until that map's next tick, and
// every map ticks on its own. A count read in between is old. Comparing it a second time adds a second change to the first
// one, and a rest of the sign stays for good. So a unit with a change on its way is not compared again before the queue ran,
// and it stays marked until a look finds nothing left to change (a change can also get lost, when the unit changes the map).
internal sealed class WoundSignQueue<TMap> where TMap : struct
{
    internal const int RemoveAll = 999;

    private readonly HashSet<Guid> marked = new();
    private readonly Dictionary<Guid, TMap> waiting = new();

    internal bool AnyMarked => marked.Count > 0;
    internal bool AnyWaiting => waiting.Count > 0;
    internal bool IsMarked(Guid unit) => marked.Contains(unit);
    internal bool IsWaiting(Guid unit) => waiting.ContainsKey(unit);

    internal void Mark(Guid unit) => marked.Add(unit);

    internal void Forget(Guid unit)
    {
        marked.Remove(unit);
        waiting.Remove(unit);
    }

    internal void Clear()
    {
        marked.Clear();
        waiting.Clear();
    }

    // The queue of this map ran in its tick: what waited there is applied.
    internal void Ran(TMap map)
    {
        if (waiting.Count == 0) return;
        foreach (var pair in waiting.ToList())
            if (EqualityComparer<TMap>.Default.Equals(pair.Value, map)) waiting.Remove(pair.Key);
    }

    // May the unit's count be read now? queueEmpty: nothing waits in the queue of its map (in a pause it runs without a tick).
    internal bool MayLook(Guid unit, bool queueEmpty)
    {
        if (!marked.Contains(unit)) return false;
        if (!waiting.ContainsKey(unit)) return true;
        if (!queueEmpty) return false;
        waiting.Remove(unit);
        return true;
    }

    // After a look: with a change sent the unit stays marked, and the next look checks that it arrived.
    internal void Looked(Guid unit, TMap map, bool changed)
    {
        if (changed) waiting[unit] = map;
        else marked.Remove(unit);
    }
}
