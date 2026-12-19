using System.Security.Cryptography;
using System.Text;

namespace DungeonSettlersDelvers.Core;

internal static class CoreSettingsCopyRules
{
    internal const string ApiVersion = "1.10.0";
    internal const string FileName = "settings.json";
    internal const string NoteName = "copy.txt";

    internal static string Normalize(string gameFolder)
    {
        if (string.IsNullOrWhiteSpace(gameFolder)) return null;
        var full = Path.GetFullPath(gameFolder.Trim()).Replace('/', '\\');
        while (full.Length > 3 && full.EndsWith("\\", StringComparison.Ordinal)) full = full.Substring(0, full.Length - 1);
        return full.ToLowerInvariant();
    }

    internal static string CopyId(string gameFolder)
    {
        var normal = Normalize(gameFolder);
        if (normal == null) return null;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normal));
        return Convert.ToHexString(hash, 0, 4);
    }

    internal static string CoreFolder(string dataRoot) => Path.Combine(dataRoot, "DungeonSettlersDelvers", "Core");

    internal static string SharedPath(string dataRoot) => Path.Combine(CoreFolder(dataRoot), FileName);

    // The copy's own file; the shared one when the game folder is unknown.
    internal static string CopyPath(string dataRoot, string gameFolder)
    {
        var id = CopyId(gameFolder);
        return id == null ? SharedPath(dataRoot) : Path.Combine(CoreFolder(dataRoot), "copies", id, FileName);
    }

    // Prepares the copy's folder: copy.txt with the game folder, and the shared file's values taken once when the copy has no
    // file yet. Throws on an IO failure; the caller then keeps the defaults for this session.
    internal static (string Path, string Id, bool Migrated) Prepare(string dataRoot, string gameFolder)
    {
        var prepared = Prepare(dataRoot, gameFolder, null);
        return (prepared.Path, prepared.Id, prepared.Source != null);
    }

    internal static (string Path, string Id, string Source) Prepare(string dataRoot, string gameFolder, string outsideRoot)
    {
        var id = CopyId(gameFolder);
        var path = CopyPath(dataRoot, gameFolder);
        if (id == null) return (path, null, null);
        var folder = System.IO.Path.GetDirectoryName(path);
        Directory.CreateDirectory(folder);
        var note = System.IO.Path.Combine(folder, NoteName);
        // One line: the game folder as a full path, UTF-8 without BOM, CRLF at its end. Written once, never changed.
        if (!File.Exists(note)) File.WriteAllText(note, NoteText(gameFolder), new UTF8Encoding(false));
        if (File.Exists(path)) return (path, id, null);
        var (from, source) = SourceFor(dataRoot, gameFolder, outsideRoot);
        if (from == null) return (path, id, null);
        File.Copy(from, path, false);
        return (path, id, source);
    }

    private static (string From, string Source) SourceFor(string dataRoot, string gameFolder, string outsideRoot)
    {
        var shared = SharedPath(dataRoot);
        if (File.Exists(shared)) return (shared, "shared");
        if (outsideRoot == null) return (null, null);
        var outsideShared = SharedPath(outsideRoot);
        if (File.Exists(outsideShared)) return (outsideShared, "game-shared");
        var outsideCopy = CopyPath(outsideRoot, gameFolder);
        return File.Exists(outsideCopy) ? (outsideCopy, "game-copy") : (null, null);
    }

    internal const string GameSavesVariable = "DSML_GAME_SAVES";

    internal static string OutsideRoot(string gameSaves, string dataRoot)
    {
        if (string.IsNullOrWhiteSpace(gameSaves)) return null;
        try
        {
            var parent = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(gameSaves.Trim()).TrimEnd('\\', '/'));
            if (string.IsNullOrEmpty(parent)) return null;
            return dataRoot != null && string.Equals(Normalize(parent), Normalize(dataRoot), StringComparison.Ordinal) ? null : parent;
        }
        catch (Exception) { return null; }
    }

    internal static string NoteText(string gameFolder) => System.IO.Path.GetFullPath(gameFolder.Trim()) + "\r\n";

    internal static string Line(string id, string gameFolder, bool migrated, string source = null)
        => "CORE_SETTINGS_COPY id=" + (id ?? "-") + " game=" + (string.IsNullOrWhiteSpace(gameFolder) ? "-" : gameFolder.Trim()) + " migrated=" + (migrated ? 1 : 0)
            + (source == null ? "" : " from=" + source);
}
