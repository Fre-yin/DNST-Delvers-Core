using System.Diagnostics;
using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class CoreStartup
{
    internal static string Line(string at, double seconds)
        => "CORE_STARTUP at=" + at + " sinceProcess="
            + (double.IsNaN(seconds) || seconds < 0 ? "-" : seconds.ToString("0.0", CultureInfo.InvariantCulture) + "s");

    internal static void Log(string at)
    {
        double seconds;
        try
        {
            using var process = Process.GetCurrentProcess();
            seconds = (DateTime.Now - process.StartTime).TotalSeconds;
        }
        catch { seconds = double.NaN; }
        DelversHost.Info(Line(at, seconds));
    }
}
