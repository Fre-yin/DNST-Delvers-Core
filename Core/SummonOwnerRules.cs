namespace DungeonSettlersDelvers.Core;

internal sealed class SummonOwnerRules
{
    internal const int Cap = 512;

    private readonly Dictionary<string, long> seen = new(StringComparer.Ordinal);
    private long next;

    internal int Count => seen.Count;

    internal long Note(string id)
    {
        if (string.IsNullOrEmpty(id)) return long.MaxValue;
        if (!seen.TryGetValue(id, out var number)) seen[id] = number = next++;
        return number;
    }

    internal List<string> Sort(IEnumerable<string> ids)
    {
        var result = new List<string>();
        foreach (var id in ids)
            if (!string.IsNullOrEmpty(id) && !result.Contains(id)) result.Add(id);
        foreach (var id in result) Note(id);
        result.Sort((a, b) => seen[a].CompareTo(seen[b]));
        return result;
    }

    internal void Keep(ICollection<string> alive)
    {
        if (seen.Count <= Cap || alive == null) return;
        foreach (var id in new List<string>(seen.Keys))
            if (!alive.Contains(id)) seen.Remove(id);
    }

    internal void Clear()
    {
        seen.Clear();
        next = 0;
    }

    internal static bool IsOwnedBy(string summoner, string owner)
        => !string.IsNullOrEmpty(summoner) && !string.IsNullOrEmpty(owner) && string.Equals(summoner, owner, StringComparison.OrdinalIgnoreCase);
}
