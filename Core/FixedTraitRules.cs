namespace DungeonSettlersDelvers.Core;

internal static class FixedTraitRules
{
    internal static List<string> WithMissing(IReadOnlyList<string> keys, IReadOnlyList<string> orderedFixedTraits)
    {
        var present = new HashSet<string>(keys.Where(key => key != null), StringComparer.Ordinal);
        if (orderedFixedTraits.All(present.Contains)) return null;

        var result = new List<string>(keys.Count + orderedFixedTraits.Count);
        void AppendMissingFrom(int start)
        {
            for (var i = start; i < orderedFixedTraits.Count && !present.Contains(orderedFixedTraits[i]); i++)
                result.Add(orderedFixedTraits[i]);
        }

        AppendMissingFrom(0);
        var anchored = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            result.Add(key);
            if (key == null || !anchored.Add(key)) continue;
            for (var i = 0; i < orderedFixedTraits.Count; i++)
                if (orderedFixedTraits[i] == key) { AppendMissingFrom(i + 1); break; }
        }
        return result;
    }
}
