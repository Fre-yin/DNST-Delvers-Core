using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditCampHomeRules
{
    internal const float LookSeconds = 1f;
    internal const int LogCap = 60;

    internal static bool Inside((int MinX, int MinY, int MaxX, int MaxY) box, (int X, int Y) cell)
        => cell.X >= box.MinX && cell.X <= box.MaxX && cell.Y >= box.MinY && cell.Y <= box.MaxY;

    internal static bool WalksHome(bool inCombat, bool fought, bool ordered, (int X, int Y) at, (int X, int Y) home, (int MinX, int MinY, int MaxX, int MaxY) box)
        => !inCombat && !ordered && at != home && (fought || !Inside(box, at));

    internal static (int X, int Y) IdleCell((int X, int Y) at, (int X, int Y) home, (int MinX, int MinY, int MaxX, int MaxY) box)
        => Inside(box, at) ? at : home;

    internal static string Line(string unit, (int X, int Y) at, (int X, int Y) home, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDITS_CAMP_HOME unit={0} at={1},{2} home={3},{4} tick={5}", unit ?? "-", at.X, at.Y, home.X, home.Y, tick);
}

internal static class BanditTakeoverRules
{
    internal const int LogCap = 40;

    internal static string Line(string unit, long wakeTick, long firstTick, string task)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_TAKEOVER unit={0} wake={1} first={2} ticks={3} task={4}",
            unit ?? "-", wakeTick, firstTick, Math.Max(0L, firstTick - wakeTick), task ?? "-");
}
