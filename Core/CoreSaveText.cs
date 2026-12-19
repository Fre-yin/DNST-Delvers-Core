using System.Text;
using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

internal static class CoreSaveText
{
    internal const string GuidText = "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}";

    private static readonly Regex ComponentList = new(
        "\"(" + GuidText + ")\"\\s*:\\s*\\[\\s*\\{\\s*\"Type\"",
        RegexOptions.CultureInvariant);

    internal static MatchCollection UnitLists(string json) => ComponentList.Matches(json);

    internal static bool TryOwner(MatchCollection lists, int position, out Guid unit)
    {
        unit = Guid.Empty;
        Match owner = null;
        foreach (Match list in lists)
        {
            if (list.Index >= position) break;
            owner = list;
        }
        return owner != null && Guid.TryParse(owner.Groups[1].Value, out unit);
    }

    internal static string Remove(string json, List<(int Start, int End)> spans)
    {
        if (spans == null || spans.Count == 0) return json;
        var text = new StringBuilder(json.Length);
        var copied = 0;
        foreach (var span in spans)
        {
            var start = span.Start;
            var end = span.End;
            var before = start - 1;
            while (before >= copied && char.IsWhiteSpace(json[before])) before--;
            if (before >= copied && json[before] == ',') start = before;
            else
            {
                var after = end;
                while (after < json.Length && char.IsWhiteSpace(json[after])) after++;
                if (after < json.Length && json[after] == ',') end = after + 1;
            }
            text.Append(json, copied, start - copied);
            copied = end;
        }
        text.Append(json, copied, json.Length - copied);
        return text.ToString();
    }

    internal static int Close(string json, int open)
    {
        var depth = 0;
        var inString = false;
        for (var i = open; i < json.Length; i++)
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
            else if (c == '}' || c == ']')
            {
                depth--;
                if (depth == 0) return i + 1;
            }
        }
        return -1;
    }

    internal static int OpenBefore(string json, int at)
    {
        var depth = 0;
        for (var i = at - 1; i >= 0; i--)
        {
            var c = json[i];
            if (c == '}' || c == ']') depth++;
            else if (c == '{' || c == '[')
            {
                if (depth == 0) return c == '{' ? i : -1;
                depth--;
            }
        }
        return -1;
    }

    internal static List<(int Start, int End)> Elements(string json, int open)
    {
        var elements = new List<(int Start, int End)>();
        var close = Close(json, open);
        if (close < 0) return elements;
        var last = close - 1;
        var i = open + 1;
        while (i < last)
        {
            while (i < last && (char.IsWhiteSpace(json[i]) || json[i] == ',')) i++;
            if (i >= last) break;
            int end;
            switch (json[i])
            {
                case '{':
                case '[':
                    end = Close(json, i);
                    break;
                case '"':
                    end = StringEnd(json, i);
                    break;
                default:
                    end = i;
                    while (end < last && json[end] != ',' && !char.IsWhiteSpace(json[end])) end++;
                    break;
            }
            if (end < 0) break;
            elements.Add((i, end));
            i = end;
        }
        return elements;
    }

    internal static string InsertAt(string json, int open, int index, string item)
    {
        var elements = Elements(json, open);
        if (elements.Count == 0) return InsertFirst(json, open, item);
        if (index >= 0 && index < elements.Count)
        {
            var start = elements[index].Start;
            return json.Substring(0, start) + item + ", " + json.Substring(start);
        }
        var end = elements[elements.Count - 1].End;
        return json.Substring(0, end) + ", " + item + json.Substring(end);
    }

    private static int StringEnd(string json, int quote)
    {
        for (var i = quote + 1; i < json.Length; i++)
        {
            if (json[i] == '\\') i++;
            else if (json[i] == '"') return i + 1;
        }
        return -1;
    }

    internal static string InsertFirst(string json, int open, string item)
    {
        var next = open + 1;
        while (next < json.Length && char.IsWhiteSpace(json[next])) next++;
        var empty = next < json.Length && (json[next] == '}' || json[next] == ']');
        return json.Substring(0, open + 1) + item + (empty ? "" : ", ") + json.Substring(open + 1);
    }
}
