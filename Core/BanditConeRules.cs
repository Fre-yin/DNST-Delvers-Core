using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditConeRules
{
    internal const int ConeRadius = 1;

    internal const string SpareKey = "bandits.sparedownedincone";

    internal static bool ConeMayTurn(bool taunted) => !taunted;

    internal static bool ConeBasic(string basicShort) => basicShort == "BasicGreatswordAttack";

    internal static (string Action, string Pick) ConePick(bool finishAllowed, IReadOnlyList<(string Guid, bool HitsDowned)> candidates)
    {
        if (finishAllowed || candidates == null || candidates.Count == 0 || !candidates[0].HitsDowned) return ("keep", candidates != null && candidates.Count > 0 ? candidates[0].Guid : null);
        for (var i = 1; i < candidates.Count; i++)
            if (!candidates[i].HitsDowned) return ("switch", candidates[i].Guid);
        return ("none", candidates[0].Guid);
    }

    internal static string ConeLine(string unit, string skill, string action, string from, string to, int downed, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_AREA_DOWNED unit={0} skill={1} downed={2} action={3} from={4} to={5} tick={6}",
            unit, skill, downed, action, from ?? "-", to ?? "-", tick);
}
