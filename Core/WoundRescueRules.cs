namespace DungeonSettlersDelvers.Core;

// Who left near death since the last look, and so was rescued by the game (Wounds.CheckRescues). One whose wound was closed with the
// rescue itself (an aid kit, black serum, the scroll) does not count again: a wound it took since then is a new one.
internal sealed class WoundRescues
{
    // The rescue may take effect only after the next look, never later.
    internal const int LooksKept = 2;

    private readonly HashSet<Guid> down = new();
    private readonly HashSet<Guid> downNow = new();
    private readonly Dictionary<Guid, int> closed = new();

    internal void Clear()
    {
        down.Clear();
        downNow.Clear();
        closed.Clear();
    }

    // The rescue closed the wound of this unit.
    internal void Closed(Guid unit) => closed[unit] = LooksKept;

    internal void Begin() => downNow.Clear();

    // One living unit in a look; true when it was rescued and its wound is still to be closed.
    internal bool Look(Guid unit, bool nearDeath)
    {
        if (nearDeath) downNow.Add(unit);
        var done = closed.TryGetValue(unit, out var looks);
        if (done && nearDeath && looks > 1) closed[unit] = looks - 1;
        else if (done) closed.Remove(unit);
        return !nearDeath && !done && down.Contains(unit);
    }

    internal void End()
    {
        down.Clear();
        down.UnionWith(downNow);
    }
}
