using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// The game's own records of a campaign (ReportSaveData.InGameRecordData: its lists and counters such as npc.dead.<unit> and
// unit.killed.<unit>) also name Core's units, the forest bandits. On writing every entry that names a Delvers key is cut out and kept
// with the name of its list or table (CoreSaveData.Records); on reading it goes back where the text has no entry of that name.
// The game counts on while Core runs, so the kept value is always the one of the last save. Pure, so the offline tests cover it.
// No lambdas (see CoreSaveItems).
internal static class CoreSaveRecords
{
    internal sealed class Entry
    {
        internal string List = "";
        internal string Key = "";
        // The value of a table entry as the game wrote it; null for a plain list entry.
        internal string Value;
    }

    private const string Marker = "Delvers";

    private static readonly Regex Records = new("\"InGameRecordData\"\\s*:\\s*\\{", RegexOptions.CultureInvariant);
    private static readonly Regex Member = new("\"([A-Za-z]+)\"\\s*:\\s*([\\[{])", RegexOptions.CultureInvariant);
    private static readonly Regex Field = new("\"([^\"\\\\]*)\"\\s*:\\s*([^,\\s}\\]]+)", RegexOptions.CultureInvariant);

    // Writing: the text without the record entries that name a Delvers key; what was cut out goes into kept. The same instance when
    // there is nothing.
    internal static string ToNative(string json, List<Entry> kept)
    {
        if (string.IsNullOrEmpty(json) || json.IndexOf(Marker, StringComparison.Ordinal) < 0) return json;
        var spans = new List<(int Start, int End)>();
        foreach (Match records in Records.Matches(json))
        {
            var open = records.Index + records.Length - 1;
            var close = CoreSaveText.Close(json, open);
            if (close < 0) continue;
            foreach (Match member in Member.Matches(json.Substring(open + 1, close - open - 2)))
            {
                var memberOpen = open + 1 + member.Index + member.Length - 1;
                if (Depth(json, open, memberOpen) != 1) continue;
                Cut(json, member.Groups[1].Value, memberOpen, member.Groups[2].Value == "[", kept, spans);
            }
        }
        spans.Sort(CompareSpans);
        return spans.Count == 0 ? json : CoreSaveText.Remove(json, spans);
    }

    // Reading: the kept entries back into their lists and tables; restored counts the entries put back. One whose list the text
    // does not have is dropped, one the text holds already stays as it is.
    internal static string FromNative(string json, IReadOnlyList<Entry> kept, out int restored)
    {
        restored = 0;
        if (string.IsNullOrEmpty(json) || kept == null || kept.Count == 0) return json;
        var text = json;
        foreach (var entry in kept)
        {
            if (entry == null || entry.Key.IndexOf(Marker, StringComparison.Ordinal) < 0) continue;
            var open = MemberOpen(text, entry.List, entry.Value == null);
            if (open < 0 || Holds(text, open, entry)) continue;
            var item = entry.Value == null ? Quote(entry.Key) : Quote(entry.Key) + ": " + entry.Value;
            text = CoreSaveText.InsertAt(text, open, int.MaxValue, item);
            restored++;
        }
        return text;
    }

    private static void Cut(string json, string list, int open, bool isList, List<Entry> kept, List<(int Start, int End)> spans)
    {
        var close = CoreSaveText.Close(json, open);
        if (close < 0) return;
        if (isList)
        {
            foreach (var element in CoreSaveText.Elements(json, open))
            {
                var item = json.Substring(element.Start, element.End - element.Start);
                var key = Unquote(item);
                if (key == null || key.IndexOf(Marker, StringComparison.Ordinal) < 0) continue;
                kept.Add(new Entry { List = list, Key = key });
                spans.Add(element);
            }
            return;
        }
        foreach (Match field in Field.Matches(json.Substring(open + 1, close - open - 2)))
        {
            var key = field.Groups[1].Value;
            if (key.IndexOf(Marker, StringComparison.Ordinal) < 0) continue;
            var start = open + 1 + field.Index;
            kept.Add(new Entry { List = list, Key = key, Value = field.Groups[2].Value });
            spans.Add((start, start + field.Length));
        }
    }

    // The open bracket of the record list or table named list; -1 when the text has none.
    private static int MemberOpen(string json, string list, bool isList)
    {
        foreach (Match records in Records.Matches(json))
        {
            var open = records.Index + records.Length - 1;
            var close = CoreSaveText.Close(json, open);
            if (close < 0) continue;
            foreach (Match member in Member.Matches(json.Substring(open + 1, close - open - 2)))
            {
                var memberOpen = open + 1 + member.Index + member.Length - 1;
                if (member.Groups[1].Value == list && (member.Groups[2].Value == "[") == isList && Depth(json, open, memberOpen) == 1)
                    return memberOpen;
            }
        }
        return -1;
    }

    private static bool Holds(string json, int open, Entry entry)
    {
        var close = CoreSaveText.Close(json, open);
        if (close < 0) return true;
        var body = json.Substring(open, close - open);
        return body.IndexOf(Quote(entry.Key), StringComparison.Ordinal) >= 0;
    }

    // How deep index lies below the object that opens at open (1: one of its own members), strings respected.
    private static int Depth(string json, int open, int index)
    {
        var depth = 0;
        var inString = false;
        for (var i = open; i < index; i++)
        {
            var c = json[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"') inString = false;
                continue;
            }
            if (c == '"') inString = true;
            else if (c == '{' || c == '[') depth++;
            else if (c == '}' || c == ']') depth--;
        }
        return depth;
    }

    private static int CompareSpans((int Start, int End) a, (int Start, int End) b) => a.Start.CompareTo(b.Start);

    private static string Unquote(string item)
        => item.Length >= 2 && item[0] == '"' && item[item.Length - 1] == '"' ? item.Substring(1, item.Length - 2) : null;

    private static string Quote(string key) => "\"" + key + "\"";
}
