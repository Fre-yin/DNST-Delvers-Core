using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// The other Delvers packs' traits on the recruit candidates of a save (ClanSaveData.AvailableRecruitCandidates): Frieren's
// Booklover is also rolled as an individual trait of ordinary candidates. On writing such a trait is cut out of the candidate's
// IndividualTraits and kept with the candidate's place in the list, its profile and name key and its place among the traits
// (CoreSaveData.CandidateTraits); on reading it goes back while the game knows the key and the candidate at that place is still the
// same one. Like CoreSavePackEffects for the units (CoreSavePackKeys). Pure, so the offline tests cover it. No lambdas (see
// CoreSaveItems).
internal static class CoreSaveCandidates
{
    internal sealed class Entry
    {
        internal int Index;
        internal string Profile = "";
        internal string Name = "";
        internal int Slot;
        internal string Key = "";
    }

    private static readonly Regex CandidateList = new("\"AvailableRecruitCandidates\"\\s*:\\s*\\[", RegexOptions.CultureInvariant);
    private static readonly Regex Traits = new("\"IndividualTraits\"\\s*:\\s*\\[", RegexOptions.CultureInvariant);
    private static readonly Regex ProfileKey = new("\"UnitProfileKey\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.CultureInvariant);
    private static readonly Regex NameKey = new("\"NameTextKey\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.CultureInvariant);

    private sealed class Candidate
    {
        internal int Index;
        internal string Profile = "";
        internal string Name = "";
        internal int TraitsOpen = -1;
    }

    private static bool Everything(string key) => true;

    // Writing: the text without the packs' traits on candidates; what was cut out goes into kept. The same instance when there is
    // nothing.
    internal static string ToNative(string json, List<Entry> kept)
    {
        if (string.IsNullOrEmpty(json) || json.IndexOf(CoreSavePackKeys.AffecterPrefix, StringComparison.Ordinal) < 0) return json;
        var spans = new List<(int Start, int End)>();
        foreach (var candidate in Candidates(json))
        {
            if (candidate.TraitsOpen < 0) continue;
            var traits = CoreSaveText.Elements(json, candidate.TraitsOpen);
            for (var slot = 0; slot < traits.Count; slot++)
            {
                var key = Unquote(json.Substring(traits[slot].Start, traits[slot].End - traits[slot].Start));
                if (!CoreSavePackKeys.IsPackEffect(key)) continue;
                kept.Add(new Entry { Index = candidate.Index, Profile = candidate.Profile, Name = candidate.Name, Slot = slot, Key = key });
                spans.Add(traits[slot]);
            }
        }
        spans.Sort(CompareSpans);
        return spans.Count == 0 ? json : CoreSaveText.Remove(json, spans);
    }

    // Reading: the kept traits back to their candidates; restored counts the traits put back. A key the game does not know goes into
    // waiting; one for a candidate no longer at its place is dropped (the list was rolled anew).
    internal static string FromNative(string json, IReadOnlyList<Entry> kept, Func<string, bool> known, out int restored,
        List<Entry> waiting)
    {
        restored = 0;
        if (string.IsNullOrEmpty(json) || kept == null || kept.Count == 0) return json;
        var text = json;
        // In the order they were cut, so each trait finds the ones before it back in place; every insert looks its candidate up anew.
        foreach (var entry in kept)
        {
            if (entry == null || !CoreSavePackKeys.IsPackEffect(entry.Key)) continue;
            if (!known(entry.Key))
            {
                waiting?.Add(entry);
                continue;
            }
            var candidate = Find(text, entry);
            if (candidate == null || candidate.TraitsOpen < 0 || Holds(text, candidate.TraitsOpen, entry.Key)) continue;
            text = CoreSaveText.InsertAt(text, candidate.TraitsOpen, entry.Slot, Quote(entry.Key));
            restored++;
        }
        return text;
    }

    internal static string FromNative(string json, IReadOnlyList<Entry> kept, out int restored)
        => FromNative(json, kept, Everything, out restored, null);

    // What Core keeps after a save: the traits cut out of this text and every earlier one the game could not take back (it does
    // not know the key now, or the last read found no place for it: waited), while its candidate still stands at its place.
    internal static List<Entry> Carry(List<Entry> cut, IReadOnlyList<Entry> before, Func<string, bool> known, string json,
        ISet<string> waited = null)
    {
        var result = new List<Entry>(cut);
        if (before == null) return result;
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in cut) present.Add(IdOf(entry));
        foreach (var entry in before)
        {
            if (entry == null || (known(entry.Key) && (waited == null || !waited.Contains(IdOf(entry)))) || Find(json, entry) == null
                || !present.Add(IdOf(entry))) continue;
            result.Add(entry);
        }
        return result;
    }

    internal static List<Entry> AddMissing(List<Entry> list, List<Entry> held)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in list) present.Add(IdOf(entry));
        foreach (var entry in held)
            if (present.Add(IdOf(entry))) list.Add(entry);
        return list;
    }

    internal static bool AnyUnknown(List<Entry> entries, Func<string, bool> known)
    {
        foreach (var entry in entries)
            if (!known(entry.Key)) return true;
        return false;
    }

    internal static string IdOf(Entry entry) => entry.Index + "|" + entry.Profile + "|" + entry.Name + "|" + entry.Key;

    private static Candidate Find(string json, Entry entry)
    {
        foreach (var candidate in Candidates(json))
            if (candidate.Index == entry.Index)
                return candidate.Profile == entry.Profile && candidate.Name == entry.Name ? candidate : null;
        return null;
    }

    private static List<Candidate> Candidates(string json)
    {
        var result = new List<Candidate>();
        if (string.IsNullOrEmpty(json)) return result;
        foreach (Match list in CandidateList.Matches(json))
        {
            var elements = CoreSaveText.Elements(json, list.Index + list.Length - 1);
            for (var i = 0; i < elements.Count; i++)
            {
                var (start, end) = elements[i];
                if (json[start] != '{') continue;
                var body = json.Substring(start, end - start);
                var profile = ProfileKey.Match(body);
                var name = NameKey.Match(body);
                var traits = Traits.Match(body);
                result.Add(new Candidate
                {
                    Index = i,
                    Profile = profile.Success ? profile.Groups[1].Value : "",
                    Name = name.Success ? name.Groups[1].Value : "",
                    TraitsOpen = traits.Success ? start + traits.Index + traits.Length - 1 : -1
                });
            }
        }
        return result;
    }

    private static bool Holds(string json, int open, string key)
    {
        foreach (var element in CoreSaveText.Elements(json, open))
            if (Unquote(json.Substring(element.Start, element.End - element.Start)) == key) return true;
        return false;
    }

    private static int CompareSpans((int Start, int End) a, (int Start, int End) b) => a.Start.CompareTo(b.Start);

    private static string Unquote(string item)
        => item.Length >= 2 && item[0] == '"' && item[item.Length - 1] == '"' ? item.Substring(1, item.Length - 2) : null;

    private static string Quote(string key) => "\"" + key + "\"";
}
