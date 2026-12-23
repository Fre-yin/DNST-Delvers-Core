namespace DungeonSettlersDelvers.Core;

// Which of our mods tells the player about a game version they do not know. Each brings its own copy of this class, so what they
// agree on is known to the whole process, and the mark in the shared folder keeps it for the next start. Core speaks for all: it
// reserves the notice while it loads. Everyone decides only in the title, when all mods are loaded, so their order does not matter,
// and Extended Hotbar speaks where Core is missing or stays off.
internal static class VersionNoticeTurn
{
    internal const string Name = "DungeonSettlersDelvers.VersionNotice";
    private const string Reserved = "reserved";
    private const string Taken = "taken";

    // The file that says this version's notice was seen.
    internal static string Mark(string folder) => Path.Combine(folder, "notice-shown.txt");

    internal static void Reserve()
    {
        if (AppDomain.CurrentDomain.GetData(Name) == null) AppDomain.CurrentDomain.SetData(Name, Reserved);
    }

    // Just before the notice opens: true for exactly one. forAll: the caller is the one that reserves it.
    internal static bool Take(string folder, bool forAll)
    {
        var state = AppDomain.CurrentDomain.GetData(Name) as string;
        if (state == Taken || state == Reserved && !forAll || File.Exists(Mark(folder))) return false;
        AppDomain.CurrentDomain.SetData(Name, Taken);
        return true;
    }
}
