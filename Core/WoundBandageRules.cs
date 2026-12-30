namespace DungeonSettlersDelvers.Core;

// WoundRules, the bandages: what a bandage takes from the wound's buffer, what it costs, and the share of the game's
// bleeding stacks it takes at once. Pure, like the rest of WoundRules.
internal static partial class WoundRules
{
    internal const double LightBandageShare = 0.10;
    internal const double HeavyBandageShare = 0.20;
    internal const double ClosesWound = double.PositiveInfinity;
    // What the herbal bandage takes from a heavy wound: this share of the blood loss itself. The stage then follows what is left.
    internal const double HerbalHeavyCut = 0.5;

    internal const int LightBandagePrice = 20;
    internal const int HeavyBandagePrice = 45;
    internal const int HerbalBandagePrice = 250;
    internal const int SalveBandagePrice = 280;
    internal const int AidKitPrice = 300;

    internal const string FatalBandageClosesKey = "wounds.fatal.bandagecloses";
    internal const double HerbalFatalShare = 0.30;
    internal const double SalveFatalShare = 0.40;

    internal static double FatalBandage(double buffer, bool salve, double maxLife, bool closes)
        => closes ? 0 : Bandage(buffer, salve ? SalveFatalShare : HerbalFatalShare, maxLife);

    internal static string SevereName(Stage stage) => stage == Stage.Fatal ? "lethal" : stage == Stage.Heavy ? "heavy" : null;

    internal const double HerbalBleedingCut = 1.0 / 3.0;
    internal const double SalveBleedingCut = 0.5;

    // Stacks to take from the game's bleeding for the given share, rounded up and never more than
    // there are.
    internal static int BleedingCut(int stacks, double share)
    {
        if (stacks > 0 && share > 0) return Math.Min(stacks, (int)Math.Ceiling(stacks * share - 1e-9));
        return 0;
    }

    internal static double Bandage(double buffer, double share, double maxLife)
        => double.IsPositiveInfinity(share) ? 0 : Math.Max(0, buffer - Math.Max(0, share) * MaxLifeOr(maxLife));
}
