namespace DungeonSettlersDelvers.Core;

// The game's effect numbers (Refactor.FX.VFXID) that Core compares with plain numbers in its rules, which run without the game.
// The game renumbers this enum with new effects (0.4.38 moved most of them by 5 to 8), so each number stands here once, beside the
// name the game gives it, and CoreVfxPatches compares the table with the game's enum when the first effect is created: a mismatch
// is logged (CORE_VFX_ID_MISMATCH) instead of silently tinting or hiding the wrong effect. Values of build 27594528 (0.4.42).
internal static class GameVfxIds
{
    internal const int Bleeding = 4;
    internal const int BleedingAlways = 5;
    internal const int ArrowRainArea = 89;
    internal const int GlacierDropArea = 123;
    internal const int StrangeSeedEvolving = 129;
    internal const int StrangeSeedArea = 130;
    internal const int MucusSprayerAttack = 136;
    internal const int MucusSprayerHit = 137;
    internal const int EarthCrashArea = 176;
    internal const int StoneStompArea = 177;
    internal const int MetalChargeArea = 187;
    internal const int ExplosiveCorpseArea = 193;
    internal const int AcidSpreadArea = 200;
    internal const int ElderGlothChargeArea = 208;
    internal const int BloodRainArea = 212;
    internal const int PhantomChainArea = 222;
    // The highest number the game uses (VFXID.Max is not counted).
    internal const int Highest = 256;

    // Each number with the game's name for it.
    internal static readonly (string Name, int Id)[] All =
    {
        ("Bleeding", Bleeding), ("Bleeding_Always", BleedingAlways), ("ArrowRain_Area", ArrowRainArea),
        ("GlacierDropArea", GlacierDropArea),
        ("StrangeSeedEvolving", StrangeSeedEvolving), ("StrangeSeedArea", StrangeSeedArea),
        ("MucusSprayerAttack", MucusSprayerAttack), ("MucusSprayerHit", MucusSprayerHit),
        ("EarthCrashArea", EarthCrashArea), ("StoneStompArea", StoneStompArea), ("MetalCharge_Area", MetalChargeArea),
        ("ExplosiveCorpse_Area", ExplosiveCorpseArea), ("AcidSpread_Area", AcidSpreadArea),
        ("ElderGlothChargeArea", ElderGlothChargeArea), ("BloodRain_Area", BloodRainArea), ("PhantomChainArea", PhantomChainArea),
    };

    // The names whose number in the game differs from the table (lookup: the game's number for a name, or null when it has none).
    internal static List<string> Mismatches(Func<string, int?> lookup, int gameHighest)
    {
        var bad = new List<string>();
        foreach (var (name, id) in All)
        {
            var game = lookup(name);
            if (game != id) bad.Add(name + "=" + id + "/" + (game?.ToString() ?? "none"));
        }
        if (gameHighest != Highest) bad.Add("highest=" + Highest + "/" + gameHighest);
        return bad;
    }
}
