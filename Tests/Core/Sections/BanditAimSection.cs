using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class BanditAimSection
{
    internal static void Run()
    {
        TargetKinds();
        FallbackOrder();
    }

    static void TargetKinds()
    {
        Check(CoreUnitRules.AimsAtCell(2) && !CoreUnitRules.AimsAtCell(3) && !CoreUnitRules.AimsAtCell(0) && !CoreUnitRules.AimsAtCell(1),
            "bandit aim: only a grid target skill aims at a cell");
        Check(CoreUnitRules.AimsAtSelf(3) && !CoreUnitRules.AimsAtSelf(2) && !CoreUnitRules.AimsAtSelf(0),
            "bandit aim: only a self target skill aims at the unit itself");
    }

    static void FallbackOrder()
    {
        Check(CoreUnitRules.AimFallback(true, false, true) == null, "aim fallback: a known cell in range, not provoked: no fallback");
        Check(CoreUnitRules.AimFallback(false, false, true) == "basic" && CoreUnitRules.AimFallback(false, false, false) == "basic",
            "aim fallback: without a cell the answer is basic");
        Check(CoreUnitRules.AimFallback(false, true, true) == "basic" && CoreUnitRules.AimFallback(false, true, false) == "basic" && CoreUnitRules.AimFallback(false, true, true) != "forced",
            "aim fallback: without a cell and under provocation the answer is basic, not forced");
        Check(CoreUnitRules.AimFallback(true, true, true) == "forced" && CoreUnitRules.AimFallback(true, true, false) == "forced",
            "aim fallback: with a cell under provocation the answer is forced, in range or not");
        Check(CoreUnitRules.AimFallback(true, false, false) == "range", "aim fallback: a known cell beyond the range, not provoked: range");
        Check(CoreUnitRules.FallbackNoCell == "basic" && CoreUnitRules.FallbackForced == "forced" && CoreUnitRules.FallbackRange == "range",
            "aim fallback: the three reasons are basic, forced and range");
    }
}
