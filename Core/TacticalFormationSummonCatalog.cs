namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationSummonCatalog
{
    internal readonly record struct Kind(string Skill, string Unit, int PerSummoner);

    internal static readonly IReadOnlyList<Kind> Kinds = new[]
    {
        new Kind("SKILL_SummonBubbling", "UNIT_Bubbleling", 2),
        new Kind("SKILL_SummonBubbleToad", "UNIT_BubbleToad", 1)
    };

    private const string SummonPrefix = "SKILL_Summon";

    internal static string SkillOf(string unit)
    {
        foreach (var kind in Kinds)
            if (string.Equals(kind.Unit, unit, StringComparison.Ordinal)) return kind.Skill;
        return null;
    }

    internal static int PerSummoner(string unit)
    {
        foreach (var kind in Kinds)
            if (string.Equals(kind.Unit, unit, StringComparison.Ordinal)) return kind.PerSummoner;
        return int.MaxValue;
    }

    internal static List<string> KindsFor(IEnumerable<string> skills, out List<string> unknown)
    {
        var kinds = new List<string>();
        unknown = new List<string>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var skill in skills ?? Array.Empty<string>())
        {
            if (string.IsNullOrEmpty(skill)) continue;
            var found = false;
            foreach (var kind in Kinds)
                if (string.Equals(kind.Skill, skill, StringComparison.Ordinal))
                {
                    found = true;
                    known.Add(kind.Unit);
                }
            if (!found && skill.StartsWith(SummonPrefix, StringComparison.Ordinal) && !unknown.Contains(skill)) unknown.Add(skill);
        }
        foreach (var kind in Kinds)
            if (known.Contains(kind.Unit)) kinds.Add(kind.Unit);
        return kinds;
    }

    internal static bool CanPlanMore(string unit, int placed) => placed < PerSummoner(unit);
}
