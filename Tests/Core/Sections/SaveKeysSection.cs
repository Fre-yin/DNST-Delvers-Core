using System.Text.RegularExpressions;
using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class SaveKeysSection
{
    static readonly string[] Frozen =
    {
        "active", "apocalypse", "at", "autoUse", "bandageHeals", "body", "box", "camp", "campaign", "candidateTraits", "casts", "combat", "cooldown", "count", "duration", "extra", "flip",
        "formationOff", "formationSleep", "formationTempo", "formations", "holder", "homes", "hotbarSlots", "index",
        "itemAmounts", "itemSlots", "items", "k", "key", "kind", "leader", "left", "lifebloom", "list", "m", "management", "n", "name", "next", "of", "on", "ownSkills", "order", "ownUnits", "packEffects", "passive", "places", "price", "profile", "queue",
        "rate",
        "pr", "pv", "px", "records", "remaining", "research", "revives", "roles", "roomFeatures", "s", "seed", "sets", "sickness", "slot", "snapshot", "storageItems", "summons", "tasks", "text",
        "total", "tree", "treeSkills", "undressed", "unit", "units", "version", "wagon", "wake", "wound", "woundfatal", "x", "y"
    };

    internal static void Run()
    {
        var core = FindCoreSourceDirectory();
        var path = core == null ? null : Path.Combine(core, "CoreSaveData.cs");
        Check(path != null && File.Exists(path), "save keys: CoreSaveData.cs stands in Core's sources");
        if (path == null || !File.Exists(path)) return;
        var found = KeysOf(File.ReadAllText(path));
        var added = found.Where(key => !Frozen.Contains(key)).OrderBy(key => key, StringComparer.Ordinal).ToList();
        var gone = Frozen.Where(key => !found.Contains(key)).ToList();
        Check(added.Count == 0, "save keys: every name Core writes into the save is frozen (new: " + string.Join(", ", added) + ")");
        Check(gone.Count == 0, "save keys: no frozen name is gone from the code (gone: " + string.Join(", ", gone) + ")");
        Check(Frozen.Distinct(StringComparer.Ordinal).Count() == Frozen.Length, "save keys: the frozen list holds each name once");
        Check(CoreSaveData.Version == 1, "save keys: the block's version is still 1");
    }

    static HashSet<string> KeysOf(string source)
    {
        var code = Regex.Replace(source, @"//[^\n]*", "");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(code, @"\[""([A-Za-z]+)""\]")) keys.Add(match.Groups[1].Value);
        foreach (Match match in Regex.Matches(code, @"\b(?:Text|Int|Flag)\(\w+, ""([A-Za-z]+)""")) keys.Add(match.Groups[1].Value);
        foreach (Match match in Regex.Matches(code, @"const string \w+ = ""([A-Za-z]+)""")) keys.Add(match.Groups[1].Value);
        return keys;
    }
}
