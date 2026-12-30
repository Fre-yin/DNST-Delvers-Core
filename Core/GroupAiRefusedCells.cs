namespace DungeonSettlersDelvers.Core;

// The cells the game found no way to for a walk of the group AI: it drops the walk after a few ticks without a step. Its map calls such a cell
// free all the same, so the same order would come again and again. From where the unit stands the cell is left out for a while.
internal sealed class GroupAiRefusedCells
{
    internal const float KeepSeconds = GroupAiFormationRules.ReorderSeconds;

    private readonly Dictionary<string, ((int X, int Y) From, Dictionary<(int X, int Y), float> Cells)> refused = new(StringComparer.Ordinal);

    // Whether the game gave the walk up by itself: no step was made and no other task took its place. One that was held is given again as it was.
    internal static bool GivenUp(string result, int moved, string by) => moved == 0 && (result == "blocked" || (result == "interrupted" && by == NoTask));

    // The name the log gives to a unit without a task.
    internal const string NoTask = "none";

    internal void Clear() => refused.Clear();

    internal void Note(string unit, (int X, int Y) from, (int X, int Y) to, float now)
    {
        if (!refused.TryGetValue(unit, out var known) || known.From != from) refused[unit] = known = (from, new Dictionary<(int X, int Y), float>());
        known.Cells[to] = now;
    }

    internal bool Refuses(string unit, (int X, int Y) from, (int X, int Y) cell, float now)
        => refused.TryGetValue(unit, out var known) && known.From == from && known.Cells.TryGetValue(cell, out var at) && !GameClockRules.Elapsed(now, at, KeepSeconds);
}
