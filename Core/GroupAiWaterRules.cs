using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiWaterRules
{
    // The game's cap per mage: two bubblelings and one toad.
    internal const int Bubblings = 2;
    internal const float GuardShare = 0.7f;
    internal const float SacrificeShare = 0.5f;
    internal const string GlacierDrop = "SKILL_GlacierDrop";
    internal const string WaterDive = "SKILL_WaterDive";
    internal const int DiveFoes = 2;

    internal enum Step { None, Wave, Bubbling, Toad, Glacier, Dive }

    internal static bool IsWaterMage(IEnumerable<string> slots)
    {
        foreach (var slot in slots ?? Array.Empty<string>())
            if (slot == WeakBanditKitKeys.SummonBubbling || slot == WeakBanditKitKeys.EmbracingWave) return true;
        return false;
    }

    internal static Step Support(bool waveFree, bool sacrificeTarget, int bubblings, bool summonFree)
    {
        if (waveFree && sacrificeTarget && bubblings > 0) return Step.Wave;
        return summonFree && bubblings < Bubblings ? Step.Bubbling : Step.None;
    }

    internal static Step Damage(int bubblings, int toads, bool toadFree, bool summonFree, bool glacierFree, bool glacierReach, bool diveFree,
        int diveFoes)
    {
        if (toadFree && WeakBanditMageRules.WantsToad(toads, bubblings)) return Step.Toad;
        if (diveFree && toads > 0 && diveFoes >= DiveFoes) return Step.Dive;
        if (glacierFree && glacierReach && bubblings > (toads == 0 ? 1 : 0)) return Step.Glacier;
        return summonFree && bubblings < Bubblings ? Step.Bubbling : Step.None;
    }

    internal static Step Refill(bool damage, int bubblings, int toads, bool toadReady, bool summonReady)
    {
        if (damage && toadReady && WeakBanditMageRules.WantsToad(toads, bubblings)) return Step.Toad;
        return summonReady && bubblings < Bubblings ? Step.Bubbling : Step.None;
    }

    internal static bool Guards(float lowestShare) => lowestShare < GuardShare;

    internal static string Line(string unit, string role, string action, string target, float share, int bubblings, int toads, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROLE_WATER unit={0} role={1} action={2} target={3} share={4:0.00} bubblings={5} toads={6} tick={7}",
            unit, role ?? "neutral", action, target ?? "-", share, bubblings, toads, tick);
}
