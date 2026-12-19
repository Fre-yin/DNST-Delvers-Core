namespace DungeonSettlersDelvers.Core;

internal static class BanditCampRoomFiles
{
    internal const string Folder = "Rooms";
    internal const string NormalFile = "Bandit-Forestcamp.json";
    internal const string MirroredFile = "Bandit-Forestcamp-gespiegelt.json";
    private const string ResourcePrefix = "DungeonSettlersDelvers.Core.Rooms.";

    private static readonly Dictionary<string, (BanditCampRoom Room, string Problem)> read = new(StringComparer.Ordinal);

    internal static string FileOf(int variant) => variant == BanditCampChoice.Mirrored ? MirroredFile : NormalFile;

    internal static bool MirroredAvailable => Room(BanditCampChoice.Mirrored, out _) != null;

    internal static BanditCampRoom Room(int variant, out string problem)
    {
        var file = FileOf(variant);
        if (!read.TryGetValue(file, out var entry))
        {
            var text = Text(file);
            if (text == null) entry = (null, "missing " + file);
            else entry = BanditCampFile.TryRead(text, out var room, out var refused) ? (room, null) : (null, file + ": " + refused);
            read[file] = entry;
        }
        problem = entry.Problem;
        return entry.Room;
    }

    private static string Text(string file)
    {
        using var stream = typeof(BanditCampRoomFiles).Assembly.GetManifestResourceStream(ResourcePrefix + file);
        if (stream == null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
