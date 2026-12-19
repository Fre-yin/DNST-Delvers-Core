using System.Text;
using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

internal static class CoreSaveEffects
{
    internal const string Prefix = "AFFECTER_DelversCore";

    private static readonly Regex Holder = new(
        "\\{\\s*\"Key\"\\s*:\\s*\"" + Regex.Escape(Prefix) + "[^\"]*\"[^{}\\[\\]]*\\}",
        RegexOptions.CultureInvariant);

    internal static string Strip(string json, out int removed)
    {
        removed = 0;
        if (string.IsNullOrEmpty(json) || json.IndexOf(Prefix, StringComparison.Ordinal) < 0) return json;
        var matches = Holder.Matches(json);
        if (matches.Count == 0) return json;
        var text = new StringBuilder(json.Length);
        var copied = 0;
        foreach (Match match in matches)
        {
            var start = match.Index;
            var end = match.Index + match.Length;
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
            removed++;
        }
        text.Append(json, copied, json.Length - copied);
        return text.ToString();
    }
}
