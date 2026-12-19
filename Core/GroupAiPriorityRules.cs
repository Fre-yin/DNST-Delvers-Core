using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiPriorityRules
{
    internal static readonly string[] EmergencyCasts = { GroupAiHealerSeedRules.SeedSkill, LifebloomRules.SkillKey };

    internal static List<int> Order(IReadOnlyList<string> places, bool emergency)
    {
        var order = new List<int>();
        if (places == null) return order;
        if (emergency)
            for (var i = 0; i < places.Count; i++)
                if (Array.IndexOf(EmergencyCasts, places[i]) >= 0) order.Add(i);
        for (var i = 0; i < places.Count; i++)
            if (!string.IsNullOrEmpty(places[i]) && !order.Contains(i)) order.Add(i);
        return order;
    }

    internal static string Line(string unit, int place, string skill, string result, bool emergency)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_PRIORITY unit={0} slot={1} skill={2} result={3}{4}",
            unit, place + 1, skill, result, emergency ? " emergency=1" : "");
}
