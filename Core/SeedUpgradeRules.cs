using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class SeedUpgradeRules
{
    internal const int LogCap = 40;

    internal static bool Allows(bool casterIsCore, bool seedIsCore) => casterIsCore == seedIsCore;

    internal static string RefusedLine(string caster, string seed, string key, bool casterIsCore, bool seedIsCore)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_UPGRADE_SIDE caster={0} seed={1} key={2} caster-side={3} seed-side={4} result=refused",
            caster ?? "-", seed ?? "-", key ?? "-", Side(casterIsCore), Side(seedIsCore));

    private static string Side(bool isCore) => isCore ? "core" : "party";
}
