using System.Text.Json;

namespace DungeonSettlersDelvers.Core;

internal static class ModLoaderRules
{
    internal const string RootVariable = "DSML_ROOT";
    internal const string ProfileVariable = "DSL_PROFILE";
    internal const string SteamVariable = "DSL_STEAM";
    internal const string ReleaseFile = "RELEASE";
    // The mod hell-difficulty, the game's own step 5 above Downfall (ApocalypseDifficultyRules.Hell).
    internal const string HellId = "hell-difficulty";
    private const int MaxIds = 64;

    internal static string Release(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var line = text.Split('\n')[0].Trim();
        return line.Length == 0 ? null : line;
    }

    internal static List<string> Enabled(string json)
    {
        var ids = new List<string>();
        if (string.IsNullOrWhiteSpace(json)) return ids;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("enabled", out var enabled) || enabled.ValueKind != JsonValueKind.Array) return ids;
            foreach (var item in enabled.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String && IsId(item.GetString()) && ids.Count < MaxIds) ids.Add(item.GetString());
        }
        catch (JsonException) { }
        return ids;
    }

    internal static bool IsId(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
        foreach (var c in id)
            if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.')) return false;
        return true;
    }

    internal static string Line(string release, IReadOnlyList<string> enabled, string steam)
        => "CORE_MOD_LOADER name=dsmodded release=" + (release ?? "-") + " steam=" + (string.IsNullOrEmpty(steam) ? "-" : steam)
            + " enabled=" + (enabled == null || enabled.Count == 0 ? "-" : string.Join(",", enabled));
}

internal static class SteamGuardRules
{
    internal static bool IsOff(string dslSteam) => dslSteam != null && dslSteam.Trim() == "0";

    internal static string Line(string release)
        => "CORE_STEAM_GUARD steam=0 loader=" + (string.IsNullOrWhiteSpace(release) ? "-" : release) + " inactive";

    internal static string NoticeLine(bool shown, string reason)
        => "CORE_STEAM_GUARD_NOTICE shown=" + (shown ? 1 : 0) + " reason=" + reason;
}

// The game side: reads the loader's variables and files once at Core's start.
internal static class ModLoader
{
    internal static bool Present => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ModLoaderRules.RootVariable));

    internal static string Release()
    {
        try
        {
            var root = Environment.GetEnvironmentVariable(ModLoaderRules.RootVariable);
            if (string.IsNullOrWhiteSpace(root)) return null;
            var releasePath = Path.Combine(root.Trim(), ModLoaderRules.ReleaseFile);
            return File.Exists(releasePath) ? ModLoaderRules.Release(File.ReadAllText(releasePath)) : null;
        }
        catch (Exception) { return null; }
    }

    private static List<string> enabled;

    internal static IReadOnlyList<string> Enabled()
    {
        if (enabled != null) return enabled;
        try
        {
            var profile = Present ? Environment.GetEnvironmentVariable(ModLoaderRules.ProfileVariable) : null;
            enabled = !string.IsNullOrWhiteSpace(profile) && File.Exists(profile.Trim())
                ? ModLoaderRules.Enabled(File.ReadAllText(profile.Trim())) : new List<string>();
        }
        catch (Exception) { enabled = new List<string>(); }
        return enabled;
    }

    internal static bool HellInstalled => Enabled().Contains(ModLoaderRules.HellId);

    internal static void LogStart()
    {
        try
        {
            if (!Present) return;
            DelversHost.Info(ModLoaderRules.Line(Release(), Enabled(), Environment.GetEnvironmentVariable(ModLoaderRules.SteamVariable)?.Trim()));
        }
        catch (Exception ex) { DelversHost.Warning("CORE_MOD_LOADER_FAILED: " + ex.Message); }
    }
}
