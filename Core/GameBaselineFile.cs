namespace DungeonSettlersDelvers.Core;

// What Core and its packs expect of the game beyond their compiled references: the methods they patch or look up by name and the
// numbers of the enums they use (the compiler writes only the numbers into a DLL). The text is generated from the checked game
// version and is part of Core.dll. It holds no list of the game's own: signatures and whole enums stand in it as checksums only.
// One section per DLL:
//   build <GameAssembly SHA-256>
//   unity <version>
//   [assembly name]
//   P assembly|type|member|signature|calls    patched while the pack starts; calls: how much the method refers to
//   R assembly|type|member|signature|calls    the same, but our patch replaces it and handles data of the game in its place
//   D assembly|type|fields                    a type whose fields such a patch copies
//   N assembly|type|member|signature          looked up by name
//   S assembly|type|fields|calls              a routine of the game whose step number a patch reads or sets
//   T assembly|type                           a type known by its name only
//   E assembly|type|name=number,...           an enum of which only these values are used
//   H assembly|type|highest|checksum          an enum used as a whole: all names and numbers up to the highest known one
//   F assembly|type|from|to                   numbers our packs add to an enum of the game: the game itself must not use them
internal sealed class GameBaselineFile
{
    internal sealed class Member
    {
        internal string Assembly;
        internal string Type;
        internal string Name;
        internal string Signature;
        internal bool Patched;
        // Our patch does the work of this method: then a change inside it counts as a difference.
        internal bool Replaced;
        internal int Calls;
        // Not in the list: found by the check in the interop DLLs of the running game.
        internal string Pointer;
    }

    // Its fields and the size of its step method: another step in it shifts the numbers while every signature stays.
    internal sealed class Routine
    {
        internal string Assembly;
        internal string Type;
        internal string Fields;
        internal int Calls;
    }

    internal sealed class EnumValues
    {
        internal string Assembly;
        internal string Type;
        internal readonly Dictionary<string, string> Values = new(StringComparer.Ordinal);
        // Set for an enum used as a whole; Values is empty then.
        internal long Highest;
        internal string Checksum;
        // Set for numbers that must be free; Values is empty then.
        internal (long From, long To)? Free;
    }

    internal sealed class Section
    {
        internal readonly List<Member> Members = new();
        internal readonly List<EnumValues> Enums = new();
        internal readonly List<Routine> Routines = new();
        internal readonly List<(string Assembly, string Type)> Types = new();

        internal int Count => Members.Count + Routines.Count + Types.Count + Enums.Sum(values => Math.Max(1, values.Values.Count));
    }

    internal string Build = "";
    internal string Unity = "";
    internal readonly Dictionary<string, Section> Sections = new(StringComparer.Ordinal);

    // A line it cannot read is an error: a damaged list must never pass as a shorter one.
    internal static GameBaselineFile Parse(string text)
    {
        var file = new GameBaselineFile();
        Section section = null;
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            if (line.StartsWith("build ", StringComparison.Ordinal)) file.Build = line.Substring(6);
            else if (line.StartsWith("unity ", StringComparison.Ordinal)) file.Unity = line.Substring(6);
            else if (line[0] == '[' && line[^1] == ']') file.Sections.Add(line.Substring(1, line.Length - 2), section = new Section());
            else ReadEntry(section, line);
        }
        if (file.Build.Length == 0 || file.Unity.Length == 0 || file.Sections.Count == 0) throw new FormatException("Game baseline is empty.");
        return file;
    }

    private static void ReadEntry(Section section, string line)
    {
        var parts = line.Length > 2 && line[1] == ' ' ? line.Substring(2).Split('|') : Array.Empty<string>();
        var calls = 0;
        if (section != null && (line[0] is 'P' or 'R' && parts.Length == 5 && int.TryParse(parts[4], out calls) || line[0] == 'N' && parts.Length == 4))
            section.Members.Add(new Member { Assembly = parts[0], Type = parts[1], Name = parts[2], Signature = parts[3],
                Patched = line[0] != 'N', Replaced = line[0] == 'R', Calls = calls });
        else if (section != null && line[0] == 'S' && parts.Length == 4 && int.TryParse(parts[3], out calls))
            section.Routines.Add(new Routine { Assembly = parts[0], Type = parts[1], Fields = parts[2], Calls = calls });
        else if (section != null && line[0] == 'D' && parts.Length == 3)
            section.Routines.Add(new Routine { Assembly = parts[0], Type = parts[1], Fields = parts[2], Calls = NoSteps });
        else if (section != null && line[0] == 'T' && parts.Length == 2) section.Types.Add((parts[0], parts[1]));
        else if (section != null && line[0] == 'H' && parts.Length == 4 && long.TryParse(parts[2], out var highest) && parts[3].Length == ChecksumLength)
            section.Enums.Add(new EnumValues { Assembly = parts[0], Type = parts[1], Highest = highest, Checksum = parts[3] });
        else if (section != null && line[0] == 'F' && parts.Length == 4 && long.TryParse(parts[2], out var from) && long.TryParse(parts[3], out var to) && from <= to)
            section.Enums.Add(new EnumValues { Assembly = parts[0], Type = parts[1], Free = (from, to) });
        else if (section != null && line[0] == 'E' && parts.Length == 3)
        {
            var values = new EnumValues { Assembly = parts[0], Type = parts[1] };
            foreach (var pair in parts[2].Split(','))
            {
                var cut = pair.IndexOf('=');
                if (cut <= 0) throw new FormatException("Game baseline: " + line);
                values.Values.Add(pair.Substring(0, cut), pair.Substring(cut + 1));
            }
            section.Enums.Add(values);
        }
        else throw new FormatException("Game baseline: " + line);
    }

    private const int ChecksumLength = 16;

    // A type without a step method.
    internal const int NoSteps = -1;

    internal static string ChecksumOf(string text)
    {
        using var hash = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Substring(0, ChecksumLength);
    }

    // Over every name and number of an enum up to the highest one given. Its closing Max is left out: it grows with every new value.
    internal static string ChecksumOf(IReadOnlyDictionary<string, string> values, long highest)
        => ChecksumOf(string.Join(",", values.Where(pair => pair.Key != "Max").Select(pair => (pair.Key, Number: long.Parse(pair.Value)))
            .Where(pair => pair.Number <= highest).OrderBy(pair => pair.Number).ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key + "=" + pair.Number)));

    // A signature the way the list has it; the "!" of the only method of its name stays readable.
    internal static string Short(string signature)
        => signature.EndsWith("!", StringComparison.Ordinal) ? ChecksumOf(signature.Substring(0, signature.Length - 1)) + "!" : ChecksumOf(signature);

    // A game name the way the interop DLLs spell it: every sign that no C# name may hold is an underscore.
    internal static string Plain(string name)
    {
        var plain = (name ?? "").ToCharArray();
        for (var i = 0; i < plain.Length; i++)
            if (!char.IsLetterOrDigit(plain[i])) plain[i] = '_';
        return new string(plain);
    }

    // The section that speaks for a DLL: its own, or for a loader's entry DLL the one of its pack. null: not one of our packs.
    internal Section SectionFor(string name)
    {
        const string entry = ".BepInEx";
        if (Sections.TryGetValue(name, out var section)) return section;
        return name.EndsWith(entry, StringComparison.Ordinal) && Sections.TryGetValue(name.Substring(0, name.Length - entry.Length), out section)
            ? section : null;
    }

    // What differs in one enum: a name that is gone or has another number, or one that took a number of ours. New names are fine.
    internal static IEnumerable<string> Moved(EnumValues expected, IReadOnlyDictionary<string, string> found)
    {
        if (expected.Checksum != null && ChecksumOf(found, expected.Highest) != expected.Checksum)
            yield return expected.Type + " has other names or numbers up to " + expected.Highest;
        if (expected.Free is { } free)
        {
            if (found.Count == 0) yield return expected.Type + " is gone";
            foreach (var pair in found)
                if (pair.Key != "Max" && long.Parse(pair.Value) >= free.From && long.Parse(pair.Value) <= free.To)
                    yield return expected.Type + "." + pair.Key + " is " + pair.Value + ", a number our mods use themselves";
        }
        foreach (var pair in expected.Values)
            if (!found.TryGetValue(pair.Key, out var number)) yield return expected.Type + "." + pair.Key + " is gone";
            else if (number != pair.Value) yield return expected.Type + "." + pair.Key + " was " + pair.Value + ", is " + number;
    }

    // What differs in one member: its signature is gone, or a name that stood for one method now stands for several.
    internal static string Changed(Member expected, int expectedWithName, IReadOnlyCollection<string> found)
    {
        var name = expected.Type + "." + expected.Name;
        if (found.Count == 0) return name + " is gone";
        if (found.All(signature => Short(signature) != expected.Signature)) return name + " has another signature, found " + string.Join(" or ", found.Take(3));
        return expectedWithName == 1 && expected.Signature.EndsWith("!", StringComparison.Ordinal) && found.Count > 1 ? name + " is no longer the only one" : null;
    }
}
