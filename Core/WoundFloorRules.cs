namespace DungeonSettlersDelvers.Core;

// The chances of a bleeding hit by dungeon floor, pure so the offline tests cover it. The floors count through: forest 1 to 5,
// burrow 6 to 10, the abyss' first floor 11, everything below it 12. From the first to the last count the chances grow by the
// same step, then they stay. Elsewhere (the settlement, a safe floor, any other region) the values of the first floor apply.
internal static class WoundFloorRules
{
    internal const int ForestRegion = 0;
    internal const int BurrowRegion = 1;
    internal const int AbyssRegion = 6;

    internal const int FloorsPerRegion = 5;
    internal const int Outside = 0;
    internal const int First = 1;
    internal const int Last = 12;

    internal const double LastTraitBleedChance = 0.50;
    internal const double LastExtraChance = 0.25;
    internal const double LastJumpChance = 0.15;

    internal readonly struct Chances
    {
        internal double Bleed { get; }
        internal double Extra { get; }
        internal double Jump { get; }

        internal Chances(double bleed, double extra, double jump)
        {
            Bleed = bleed;
            Extra = extra;
            Jump = jump;
        }
    }

    internal static int LevelOf(int region, int floor)
    {
        if (floor < 0) return Outside;
        var number = floor + 1;
        return region switch
        {
            ForestRegion => Math.Min(number, FloorsPerRegion),
            BurrowRegion => FloorsPerRegion + Math.Min(number, FloorsPerRegion),
            AbyssRegion => Math.Min(2 * FloorsPerRegion + number, Last),
            _ => Outside
        };
    }

    internal static Chances Of(int level) => new(
        At(WoundRules.TraitBleedChance, LastTraitBleedChance, level),
        At(WoundRules.ExtraChance, LastExtraChance, level),
        At(WoundRules.JumpChance, LastJumpChance, level));

    private static double At(double first, double last, int level)
        => first + (last - first) * (Math.Clamp(level, First, Last) - First) / (Last - First);

    internal static double ExtraRollValue(Chances chances) => chances.Jump * WoundRules.EliteChanceFactor + 0.0001;

    internal static string Line(int region, int floor, int level, bool test)
    {
        var chances = Of(level);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "CORE_WOUND_FLOOR region={0} floor={1} level={2} bleed={3:0.000} cut={4:0.000} jump={5:0.000} source={6}",
            region, floor, level, chances.Bleed, chances.Extra, chances.Jump, test ? "test" : level == Outside ? "outside" : "game");
    }
}
