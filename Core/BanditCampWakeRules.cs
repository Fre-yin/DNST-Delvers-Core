using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampWakeRules
{
    internal const float LeadShare = 0.5f;
    internal const float DefaultSurprisedSeconds = 4f;

    private static readonly Dictionary<string, bool> wakesOnEnter = new(StringComparer.Ordinal)
    {
        [BanditCampRoomFiles.NormalFile] = false,
        [BanditCampRoomFiles.MirroredFile] = false
    };

    internal static bool WakesOnEnter(string campFile) => campFile != null && wakesOnEnter.TryGetValue(campFile, out var wakes) && wakes;

    internal static string OffLine(string campFile) => "CORE_BANDITS_CAMP_WAKE off camp=" + (campFile ?? "-");

    internal static string WakeLine(int woken, float lead, string unit, int x, int y, int distance)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDITS_CAMP_WAKE woken={0} lead={1:0.0} by={2} at={3},{4} nearest={5}",
            woken, lead, unit ?? "-", x, y, distance);

    internal static int Chebyshev(int ax, int ay, int bx, int by) => Math.Max(Math.Abs(ax - bx), Math.Abs(ay - by));

    internal static bool Inside((int MinX, int MinY, int MaxX, int MaxY) box, int x, int y)
        => x >= box.MinX && x <= box.MaxX && y >= box.MinY && y <= box.MaxY;

    internal static float LeadSeconds(bool instantCombat, float surprisedSeconds)
        => instantCombat ? 0f : LeadShare * (surprisedSeconds > 0f ? surprisedSeconds : DefaultSurprisedSeconds);

    internal static bool Due(float enteredAt, float now, float lead) => enteredAt >= 0f && now - enteredAt >= lead;
}
