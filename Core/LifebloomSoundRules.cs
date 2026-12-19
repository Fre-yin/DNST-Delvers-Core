namespace DungeonSettlersDelvers.Core;

internal static class LifebloomSoundRules
{
    internal const string CastFile = "Lifebloom_Wirken.wav";
    internal const string BloomFile = "Lifebloom_Aufbluehen.wav";
    internal static readonly string[] Files = { CastFile, BloomFile };

    internal const float CastVolume = 0.9f, BloomVolume = 1f, BloomOthersVolume = 0.45f;

    internal static float BloomVolumeFor(bool targetSelected) => targetSelected ? BloomVolume : BloomOthersVolume;

    internal static bool BloomPlays(string burst, double amount) => burst != null && amount > 0;
}
