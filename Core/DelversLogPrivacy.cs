using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// Players share their logs. Exceptions carry full paths through the Windows user folder, so every Core log line passes through
// here and that folder is replaced by a placeholder. Pure function without game types.
public static class DelversLogPrivacy
{
    internal const string Placeholder = "<user>";

    private static readonly Regex UserFolder = new(
        @"(?:[A-Za-z]:)?[\\/](?:users|home)[\\/][^\\/\r\n\t:*?""<>|]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Mask(string message)
        => string.IsNullOrEmpty(message) ? message : UserFolder.Replace(message, Placeholder);
}
