namespace DungeonSettlersDelvers.Core;

// On a game version Core has not been checked with, each save file is copied before that version overwrites it for the first time:
// <persistentDataPath>\DungeonSettlersDelvers\Core\backups\<game version>\<kind>\<file>. A copy is never replaced or deleted. A
// copy that fails is reported and never stops the save. A file written after the first start with this version may already be that
// version's own (its copy failed, or it is new): its copy ends with ".late" and never passes for the one from before.
// With the copy from before in place there is no late one.
// On the checked version nothing is copied.
internal static class GameVersionBackup
{
    // A second copy of the game shares the player's data folder. A file of this name in the game folder marks one; its first line is
    // the folder for the copies, else they go to DelversData in the game folder.
    internal const string TestCopyMark = "DelversTestCopy.txt";
    internal const string Saves = "saves";
    internal const string Campaigns = "campaigns";
    internal const string Late = ".late";
    // An empty file in the folder of the version; its time is the first start with that version.
    internal const string FirstStart = "first-start.txt";
    private static Action<string> onInfo;
    private static Action<string> onWarning;
    private static readonly HashSet<string> done = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime firstStart;
    private static string dataFolder;

    // The folder of this game version; null on the checked one.
    internal static string Folder { get; private set; }

    // data: the game's data folder; files from its usual places keep their plain name.
    internal static void Use(string folder, Action<string> info = null, Action<string> warning = null, string data = null)
    {
        lock (done)
        {
            done.Clear();
            Folder = folder;
            onInfo = info;
            onWarning = warning;
            dataFolder = data;
            firstStart = folder == null ? default : FirstStartOf(folder);
        }
    }

    private static DateTime FirstStartOf(string folder)
    {
        try
        {
            var mark = Path.Combine(folder, FirstStart);
            Directory.CreateDirectory(folder);
            if (!File.Exists(mark)) File.WriteAllText(mark, "");
            return File.GetLastWriteTimeUtc(mark);
        }
        catch (Exception ex)
        {
            onWarning?.Invoke("CORE_VERSION_BACKUP_FAILED kind=start: " + ex.GetType().Name + ": " + ex.Message);
            return DateTime.UtcNow;
        }
    }

    internal static void Before(string path, string kind)
    {
        lock (done)
        {
            if (Folder == null || string.IsNullOrEmpty(path) || done.Contains(path)) return;
            try
            {
                var late = File.Exists(path) && File.GetLastWriteTimeUtc(path) > firstStart;
                var before = Path.Combine(Folder, kind, NameOf(path));
                var copy = late ? before + Late : before;
                if (File.Exists(path) && !File.Exists(before) && !File.Exists(copy))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    var part = copy + ".part";
                    File.Copy(path, part, true);
                    File.Move(part, copy);
                    onInfo?.Invoke("CORE_VERSION_BACKUP kind=" + kind + " bytes=" + new FileInfo(copy).Length + (late ? " late=1" : ""));
                }
                done.Add(path);
            }
            catch (Exception ex) { onWarning?.Invoke("CORE_VERSION_BACKUP_FAILED kind=" + kind + ": " + ex.GetType().Name + ": " + ex.Message); }
        }
    }

    // A loader may keep saves elsewhere: two files of the same name in different folders are two copies.
    private static string NameOf(string path)
    {
        var name = Path.GetFileName(path);
        var folder = Path.GetDirectoryName(path) ?? "";
        if (dataFolder == null || Same(folder, Path.Combine(dataFolder, "Saves"))
            || Same(folder, Path.Combine(dataFolder, "DungeonSettlersDelvers", "Core", "campaigns"))) return name;
        return name + ".from-" + GameBaselineFile.ChecksumOf(Path.GetFullPath(folder).ToUpperInvariant()).Substring(0, 8);
    }

    private static bool Same(string folder, string usual)
        => string.Equals(Path.GetFullPath(folder), Path.GetFullPath(usual), StringComparison.OrdinalIgnoreCase);

    internal static string Root(string dataFolder, string gameFolder)
    {
        var mark = Path.Combine(gameFolder, TestCopyMark);
        if (!File.Exists(mark)) return Path.Combine(dataFolder, "DungeonSettlersDelvers", "Core", "backups");
        var other = (File.ReadLines(mark).FirstOrDefault() ?? "").Trim();
        return Path.IsPathFullyQualified(other) ? other : Path.Combine(gameFolder, "DelversData");
    }

    // A folder name from the game's version text and the start of its hash.
    internal static string FolderName(string version, string hash)
    {
        var name = new System.Text.StringBuilder();
        foreach (var c in version ?? "")
            if (name.Length < 40) name.Append(char.IsLetterOrDigit(c) || c == '.' || c == '_' ? c : '_');
        var text = name.ToString().Trim('.');
        return (text.Length == 0 ? "game" : text) + "_" + hash.Substring(0, 8);
    }
}
