using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// Core's own items in a save the game wrote without Core. Such a save has no block, so its own items are plain stand-ins, and only the
// campaign's archive still names them. An item gets its own key back when the save still holds its GUID with its stand-in:
// - The game keeps a stack's GUID when native pieces are put on it, and only the amount grows. Where the archive knows the
//   amount (CoreSaveData.ItemAmounts), a larger stack holds native pieces and stays as it is,
//   unless the copy of the archive allows it (CoreSaveStore.RestoreItemsFromArchive).
// - Archives up to Core 0.5.5 know no amounts. There the whole stack comes back (UnknownAmountComesBack), native pieces put on it
//   included.
// - A piece split off or moved to an empty slot gets a new GUID and stays native. No item is ever created here.
// - An own item and its stand-in have the same stack limit, so no stack gets too large.
// Pure, so the offline tests cover it. No lambdas (see CoreSaveItems).
internal static class CoreSaveItemReturn
{
    internal const string Gone = "gone";
    internal const string Unreadable = "unreadable";
    internal const string UnknownAmount = "unknown-amount";
    internal const string Larger = "larger";

    // Whether a stack comes back when the archive does not know its amount. If not, only a single piece does.
    internal const bool UnknownAmountComesBack = true;

    private static readonly Regex Record = new(
        "\"Guid\"\\s*:\\s*\"(?<guid>[0-9a-fA-F-]{36})\"\\s*,\\s*\"Key\"\\s*:\\s*\"(?<key>[A-Za-z0-9_]+)\"(?:\\s*,\\s*\"Amount\"\\s*:\\s*(?<amount>[0-9]{1,9}))?",
        RegexOptions.CultureInvariant);

    private struct Stand
    {
        internal int Least;
        internal int Most;
    }

    private static Dictionary<Guid, Stand> StandsOf(string json, IReadOnlyDictionary<Guid, string> owned)
    {
        var stands = new Dictionary<Guid, Stand>();
        for (var match = Record.Match(json); match.Success; match = match.NextMatch())
        {
            if (!Guid.TryParse(match.Groups["guid"].Value, out var guid) || !owned.TryGetValue(guid, out var own)
                || !CoreSaveItems.IsStandIn(own, match.Groups["key"].Value)) continue;
            stands.TryGetValue(guid, out var stand);
            if (match.Groups["amount"].Success)
            {
                var amount = int.Parse(match.Groups["amount"].Value, CultureInfo.InvariantCulture);
                stand.Least = stand.Most == 0 ? amount : Math.Min(stand.Least, amount);
                stand.Most = Math.Max(stand.Most, amount);
            }
            stands[guid] = stand;
        }
        return stands;
    }

    // Writing: the amounts of the own items, from the text with the stand-ins. An item the save names twice
    // (its slot and a task on it) counts with the smaller amount.
    internal static Dictionary<Guid, int> Amounts(string json, IReadOnlyDictionary<Guid, string> owned)
    {
        var amounts = new Dictionary<Guid, int>();
        if (string.IsNullOrEmpty(json) || owned.Count == 0) return amounts;
        foreach (var pair in StandsOf(json, owned))
            if (pair.Value.Least > 0) amounts[pair.Key] = pair.Value.Least;
        return amounts;
    }

    // Reading: which of the archive's items the save text gets back; left counts the others as "<key>:<reason>".
    internal static Dictionary<Guid, string> Select(string json, IReadOnlyDictionary<Guid, string> owned,
        IReadOnlyDictionary<Guid, int> amounts, IDictionary<string, int> left, bool unknownComesBack = UnknownAmountComesBack)
    {
        var back = new Dictionary<Guid, string>();
        if (string.IsNullOrEmpty(json) || owned.Count == 0) return back;
        var stands = StandsOf(json, owned);
        foreach (var pair in owned)
        {
            var reason = ReasonOf(pair.Key, stands, amounts, unknownComesBack);
            if (reason == null) back[pair.Key] = pair.Value;
            else Count(left, pair.Value + ":" + reason);
        }
        return back;
    }

    private static string ReasonOf(Guid guid, Dictionary<Guid, Stand> stands, IReadOnlyDictionary<Guid, int> amounts,
        bool unknownComesBack)
    {
        if (!stands.TryGetValue(guid, out var stand)) return Gone;
        if (stand.Most == 0) return Unreadable;
        if (amounts.TryGetValue(guid, out var known)) return stand.Most > known ? Larger : null;
        return unknownComesBack || stand.Most == 1 ? null : UnknownAmount;
    }

    internal static string Line(IReadOnlyDictionary<Guid, string> back, IReadOnlyDictionary<Guid, int> amounts, int places,
        IDictionary<string, int> left)
    {
        var restored = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var unknown = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in back) Count(amounts.ContainsKey(pair.Key) ? restored : unknown, pair.Value);
        return $"CORE_SAVE_ITEMS_RESTORED source=archive items={back.Count} places={places} restored={Text(restored)} unknownAmount={Text(unknown)} left={Text(left)}";
    }

    private static void Count(IDictionary<string, int> counts, string name)
        => counts[name] = counts.TryGetValue(name, out var count) ? count + 1 : 1;

    private static string Text(IDictionary<string, int> counts)
    {
        if (counts.Count == 0) return "none";
        var text = new StringBuilder();
        foreach (var pair in counts)
        {
            if (text.Length > 0) text.Append(',');
            text.Append(pair.Key).Append('*').Append(pair.Value.ToString(CultureInfo.InvariantCulture));
        }
        return text.ToString();
    }
}
