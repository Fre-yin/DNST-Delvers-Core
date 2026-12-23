using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// A save this Core cannot read the way it needs to: the load counts as failed and saving is off (LoadIntegrityGuard).
internal sealed class SaveFormatException : Exception
{
    internal SaveFormatException(string message) : base(message) { }
}

// On a game version Core has not been checked with, a changed save format could hide Core's own items and units from it without
// any error. So the read is counted: whatever Core's block holds must be back in the text, else the save is not loaded.
internal static class CoreSaveVersionCheck
{
    private static readonly Regex Record = new(
        "\"Guid\"\\s*:\\s*\"([0-9a-fA-F-]{36})\"\\s*,\\s*\"Key\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.CultureInvariant);
    private static readonly Regex OwnKey = new("(?<![A-Za-z0-9_])[A-Z]{4,}_Delvers\\w*", RegexOptions.CultureInvariant);

    // Where a save in the known form names keys of the mods as well: the combat log (which skill caused what), a mood that is blocked
    // just now and the background trait of a recruit. Core leaves them there, so they are no sign of another form.
    private static readonly Regex KnownPlace = new(
        "\"(?:CombatLogSaveData\"\\s*:\\s*\\{|InactiveMoodCauseHolders\"\\s*:\\s*\\[|BackgroundTrait\"\\s*:\\s*\"[^\"]*\")", RegexOptions.CultureInvariant);

    // How many own items and units known to this Core did not come back into the text the game is about to read.
    internal static int Missing(string text, IReadOnlyDictionary<Guid, string> items, IReadOnlyDictionary<Guid, string> units)
    {
        var expected = new Dictionary<Guid, string>();
        foreach (var item in items)
            if (CoreSaveItems.TryStandIn(item.Value, out _)) expected[item.Key] = item.Value;
        foreach (var unit in units)
            if (CoreUnitRules.TryGet(unit.Value, out _)) expected[unit.Key] = unit.Value;
        if (expected.Count == 0) return 0;
        for (var match = Record.Match(text); match.Success; match = match.NextMatch())
            if (Guid.TryParse(match.Groups[1].Value, out var guid) && expected.TryGetValue(guid, out var own) && own == match.Groups[2].Value)
                expected.Remove(guid);
        return expected.Count;
    }

    // How many keys of the mods are in the game's part of a save about to be written although Core takes them out of the known form.
    internal static int Left(string gamePart)
    {
        var left = 0;
        var from = 0;
        for (var place = KnownPlace.Match(gamePart); place.Success; place = KnownPlace.Match(gamePart, from))
        {
            left += OwnKeys(gamePart, from, place.Index);
            var last = place.Index + place.Length - 1;
            var end = gamePart[last] == '"' ? last + 1 : CoreSaveText.Close(gamePart, last);
            if (end < 0) return left + OwnKeys(gamePart, last, gamePart.Length);
            from = end;
        }
        return left + OwnKeys(gamePart, from, gamePart.Length);
    }

    private static int OwnKeys(string text, int from, int to) => OwnKey.Matches(text.Substring(from, to - from)).Count;

    // The campaign's file with the own items and units an older one still names. On an unknown version it only grows: a save
    // without Core's block may hold them in a form Core does not find. An item that is used up is no harm there, because one comes back
    // only when a save still holds it by its GUID (CoreSaveItemReturn).
    internal static string WithOlder(string block, CoreSaveData older)
    {
        var data = CoreSaveData.ParseAny(block);
        if (data == null || older == null) return block;
        var items = data.OwnedItems();
        var amounts = data.ItemAmounts();
        var known = older.ItemAmounts();
        foreach (var item in older.OwnedItems())
            if (items.TryAdd(item.Key, item.Value) && known.TryGetValue(item.Key, out var amount)) amounts[item.Key] = amount;
        var units = data.OwnedUnits();
        foreach (var unit in older.OwnedUnits()) units.TryAdd(unit.Key, unit.Value);
        data.SetOwnedItems(items);
        data.SetItemAmounts(amounts);
        data.SetOwnedUnits(units);
        return data.Serialize();
    }
}
