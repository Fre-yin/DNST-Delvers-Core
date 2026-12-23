using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// Which game version runs. The checked one (its two hashes) starts as always. On any other Core checks itself first
// (GameSelfCheck, GameRuntimeCheck): when everything our packs use is there and unchanged it loads, says so once in the title and
// on its menu page, and backs up the saves (GameVersionBackup). Otherwise it stays off, and the log names every difference.
// Nothing here names a type of the game: the check must run and speak also where one is gone.
internal static class GameVersionGate
{
    internal const string Supported = "DS_B.0.4.42 / Steam build 27594528 (verified binary signature)";
    private const string GameAssemblySha256 = "294B2D2335C152037E4FE78A3E22B56B8412D765C7CE70B9249E8CA1DF047C49";
    private const string MetadataSha256 = "E6C1ED3E6ED471C20E215D23D45BFBC7397098BD0C8B4746AB3ABF565E887F9A";
    private const int MaxLines = 20;
    private const string CoreName = "DungeonSettlersDelvers.Core";
    private const string BaselineName = CoreName + ".GameBaseline.txt";
    private static string running = "";
    private static string failure = "The game version was not checked.";

    internal static bool Verified { get; private set; } = true;

    // DelversCoreRuntime.SupportedBuilds: a pack writes " verified" after it, so on another version it names that one first.
    internal static string Builds => Verified ? Supported : "game " + running + " not checked yet; last version " + Supported;

    // What the start line says about the game version.
    internal static string StartNote { get; private set; } = Supported + " verified.";

    // Called by the loader's entry before anything else of Core, so a game type that is gone cannot stop it. Never throws.
    internal static void Examine(string loader)
    {
        try { failure = Look(loader); }
        catch (Exception ex)
        {
            failure = "The check of the game version failed, " + ex.GetType().Name + ": " + ex.Message;
            DelversHost.Error("CORE_SELF_CHECK_FAILED " + failure);
        }
    }

    // Throws when Core must stay off.
    internal static void Require()
    {
        if (failure != null) throw new InvalidOperationException("Diese Ausgabe benötigt die geprüfte Spielsignatur: " + Supported + ". " + failure);
    }

    private static string Look(string loader)
    {
        var game = Path.GetDirectoryName(Application.dataPath);
        var hash = FileHash(Path.Combine(game, "GameAssembly.dll"));
        var metadata = FileHash(Path.Combine(Application.dataPath, "il2cpp_data", "Metadata", "global-metadata.dat"));
        Verified = hash == GameAssemblySha256 && metadata == MetadataSha256;
        GameVersionBackup.Use(null);
        StartNote = Supported + " verified.";
        if (Verified) return null;
        if (loader != "BepInEx") return "No self check with " + loader + ".";
        var id = GameVersionBackup.FolderName(Application.version, hash);
        running = id;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var packs = Packs();
        var result = GameRuntimeCheck.Compare(packs, typeof(GameVersionGate).Assembly.GetManifestResourceStream(BaselineName));
        foreach (var pack in result.Unlisted.Take(MaxLines))
            DelversHost.Warning("CORE_SELF_CHECK_UNLISTED " + pack + ": a mod of others, only its references into the game were checked");
        foreach (var problem in result.Foreign.Take(MaxLines)) DelversHost.Warning("CORE_SELF_CHECK_OTHER_MOD " + problem);
        foreach (var method in result.Inside.Take(MaxLines)) DelversHost.Info("CORE_SELF_CHECK_INSIDE_CHANGED " + method);
        var numbers = $"game={id} packs={packs.Count} checked={result.Checked} differences={result.Problems.Count} insideChanged={result.Inside.Count}"
            + $" otherMods={result.Foreign.Count} ms={watch.ElapsedMilliseconds}";
        if (result.Problems.Count > 0)
        {
            DelversHost.Error("CORE_SELF_CHECK_FAILED " + numbers + "; Core stays off, waiting for a Core update.");
            foreach (var problem in result.Problems.Take(MaxLines)) DelversHost.Error("CORE_SELF_CHECK_MISSING " + problem);
            return "Differences in this game version: " + result.Problems.Count + ".";
        }
        GameVersionBackup.Use(Path.Combine(GameVersionBackup.Root(Application.persistentDataPath, game), id), DelversHost.Info, DelversHost.Warning,
            Application.persistentDataPath);
        StartNote = "game " + id + " not checked yet, self check passed.";
        DelversHost.Warning("CORE_SELF_CHECK_PASSED " + numbers + "; not checked with this game version yet, saves are backed up first.");
        return null;
    }

    // After Core is ready: the notice, once for each game version.
    internal static void Announce()
    {
        if (Verified) return;
        var notice = TitleNotice.OncePerVersion(GameVersionText.NoticeKey, true, () => UniqueCandidateLocalization.EnsureRow(GameVersionText.NoticeKey),
            text => DelversHost.Info("CORE_VERSION_NOTICE " + text));
        if (notice != null) DelversHost.StartCoroutine(notice);
    }

    // Core and every installed pack that builds on it, wherever in the plugins folder it lies.
    private static List<string> Packs()
    {
        var core = typeof(GameVersionGate).Assembly.Location;
        var packs = new List<string> { core };
        var plugins = Path.GetDirectoryName(Path.GetDirectoryName(core));
        foreach (var file in Directory.EnumerateFiles(plugins, "*.dll", SearchOption.AllDirectories))
            if (Path.GetFileNameWithoutExtension(file) != CoreName && GameSelfCheck.UsesCore(file, CoreName,
                problem => DelversHost.Warning("CORE_SELF_CHECK_UNREADABLE " + problem))) packs.Add(file);
        return packs;
    }

    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        using var hash = System.Security.Cryptography.SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream));
    }
}
