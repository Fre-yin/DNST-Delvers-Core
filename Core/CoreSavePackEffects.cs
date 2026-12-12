using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// The effects of the other Delvers packs on the units in a save (Frieren's traits: AFFECTER_DelversElfArchmage, -Booklover,
// -BookloverMood). On writing each such holder ({"Key": ..., "Stack": ..., "Duration": ..., "InitialDuration": ...}) is cut out
// of its unit's AffecterHolders and kept with its unit and its text as the game wrote it (CoreSaveData.PackEffects); on reading
// it goes back at the end of its unit's list while the game knows the key, else it waits in Core's data for the next save
// (CoreSavePackKeys). Core's own effects stay with CoreSaveEffects. Pure, so the offline tests cover it. No lambdas (see
// CoreSaveItems).
internal static class CoreSavePackEffects
{
    internal sealed class Entry
    {
        internal Guid Unit;
        internal string Key = "";
        internal string Holder = "";
    }

    private static readonly Regex HolderList = new(
        "\"\\$type\"\\s*:\\s*\"Refactor\\.AffecterComponentSaveData[^\"]*\"\\s*,\\s*\"AffecterHolders\"\\s*:\\s*\\[",
        RegexOptions.CultureInvariant);

    private static readonly Regex HolderKey = new("^\\{\\s*\"Key\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.CultureInvariant);

    private static bool Everything(string key) => true;

    // Writing: the text without the packs' holders; what was cut out goes into kept. The same instance when there is nothing.
    internal static string ToNative(string json, List<Entry> kept)
    {
        if (string.IsNullOrEmpty(json) || json.IndexOf(CoreSavePackKeys.AffecterPrefix, StringComparison.Ordinal) < 0) return json;
        var lists = CoreSaveText.UnitLists(json);
        var spans = new List<(int Start, int End)>();
        foreach (Match holders in HolderList.Matches(json))
        {
            if (!CoreSaveText.TryOwner(lists, holders.Index, out var unit)) continue;
            foreach (var element in CoreSaveText.Elements(json, holders.Index + holders.Length - 1))
            {
                var holder = json.Substring(element.Start, element.End - element.Start);
                var key = KeyOf(holder);
                if (!CoreSavePackKeys.IsPackEffect(key)) continue;
                kept.Add(new Entry { Unit = unit, Key = key, Holder = holder });
                spans.Add(element);
            }
        }
        return spans.Count == 0 ? json : CoreSaveText.Remove(json, spans);
    }

    // Reading: the kept holders back into their units' lists; restored counts the units that got something back. A key the game
    // does not know (known says no) and a unit without its list in the text go into waiting; a key the unit holds already is not
    // put back twice.
    internal static string FromNative(string json, IReadOnlyList<Entry> kept, Func<string, bool> known, out int restored,
        List<Entry> waiting)
    {
        restored = 0;
        if (string.IsNullOrEmpty(json) || kept == null || kept.Count == 0) return json;
        var byUnit = new Dictionary<Guid, List<Entry>>();
        foreach (var entry in kept)
        {
            if (entry == null || !CoreSavePackKeys.IsPackEffect(entry.Key) || KeyOf(entry.Holder) != entry.Key) continue;
            if (!known(entry.Key))
            {
                waiting?.Add(entry);
                continue;
            }
            if (!byUnit.TryGetValue(entry.Unit, out var own)) byUnit[entry.Unit] = own = new List<Entry>();
            own.Add(entry);
        }
        if (byUnit.Count == 0) return json;
        var lists = CoreSaveText.UnitLists(json);
        var places = new List<(int Open, Guid Unit)>();
        foreach (Match holders in HolderList.Matches(json))
            if (CoreSaveText.TryOwner(lists, holders.Index, out var unit) && byUnit.ContainsKey(unit))
                places.Add((holders.Index + holders.Length - 1, unit));
        var text = json;
        var reached = new HashSet<Guid>();
        // From the last list to the first, so the places before an insert keep their index.
        for (var i = places.Count - 1; i >= 0; i--)
        {
            var (open, unit) = places[i];
            if (!reached.Add(unit)) continue;
            var before = text;
            foreach (var entry in byUnit[unit])
                if (!Holds(text, open, entry.Key)) text = CoreSaveText.InsertAt(text, open, int.MaxValue, entry.Holder);
            if (!ReferenceEquals(before, text)) restored++;
        }
        foreach (var pair in byUnit)
            if (!reached.Contains(pair.Key)) waiting?.AddRange(pair.Value);
        return text;
    }

    internal static string FromNative(string json, IReadOnlyList<Entry> kept, out int restored)
        => FromNative(json, kept, Everything, out restored, null);

    // What Core keeps after a save: the holders cut out of this text and every earlier one the game could not take back
    // (CoreSavePackKeys.Carries).
    internal static List<Entry> Carry(List<Entry> cut, IReadOnlyList<Entry> before, Func<string, bool> known, string json,
        ISet<string> waited = null)
    {
        var result = new List<Entry>(cut);
        if (before == null) return result;
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in cut) present.Add(CoreSavePackKeys.IdOf(entry.Unit, entry.Key));
        foreach (var entry in before)
            if (entry != null && CoreSavePackKeys.Carries(entry.Unit, entry.Key, known(entry.Key), present, json, waited)) result.Add(entry);
        return result;
    }

    private static bool Holds(string json, int open, string key)
    {
        foreach (var element in CoreSaveText.Elements(json, open))
            if (KeyOf(json.Substring(element.Start, element.End - element.Start)) == key) return true;
        return false;
    }

    private static string KeyOf(string holder)
    {
        var match = holder == null ? null : HolderKey.Match(holder);
        return match != null && match.Success ? match.Groups[1].Value : null;
    }
}
