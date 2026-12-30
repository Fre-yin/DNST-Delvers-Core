namespace DungeonSettlersDelvers.Core;

// Whom Lifebloom goes to where the game chooses the automatic skills: with the group AI off and while the player steers the member. Pure
// for the tests. The limits are the ones of the healer's own rule (GroupAiRules.HealShare, EmergencyShare): below the first with a charge
// to spare, the last charge for an emergency only.
internal static class GroupAiBloomRules
{
    // Somebody in reach of the skill. Low: the share the emergency line looks at (GroupAiLow). Full: all the stacks with time left, one more
    // would add nothing. Tank and Critical matter for a tank that heals (GroupAiRoleRules.TankHealAllows).
    internal sealed class Mark
    {
        internal float Share;
        internal float Low;
        internal bool Self;
        internal bool Lying;
        internal bool Summon;
        internal bool Full;
        internal bool Tank;
        internal bool Critical;
    }

    // On automatic: the most hurt one, by its place in the list, -1 for nobody. The party goes before the caster's own summons, somebody
    // standing before somebody lying in an emergency, and a summon is never an emergency.
    internal static int Auto(IReadOnlyList<Mark> marks, int charges, bool tankHeals, out bool emergency)
    {
        emergency = false;
        if (charges <= 0) return -1;
        var urgent = Lowest(marks, mark => !mark.Summon && mark.Low < GroupAiRules.EmergencyShare && Allows(mark, tankHeals), mark => mark.Low, standingFirst: true);
        if (urgent >= 0)
        {
            emergency = true;
            return urgent;
        }
        if (charges < 2) return -1;
        var member = Lowest(marks, mark => !mark.Summon && mark.Share < GroupAiRules.HealShare && (!tankHeals || mark.Tank), mark => mark.Share, standingFirst: false);
        return member >= 0 || tankHeals ? member : Lowest(marks, mark => mark.Summon && mark.Share < GroupAiRules.HealShare, mark => mark.Share, standingFirst: false);
    }

    // On one of the player's priority places: everybody who is hurt at all, with the last charge too. A critical member that stands goes first.
    internal static int Place(IReadOnlyList<Mark> marks, int charges)
    {
        if (charges <= 0) return -1;
        var falls = Lowest(marks, mark => !mark.Summon && mark.Critical && !mark.Lying && mark.Share < 1f, mark => mark.Share, standingFirst: false);
        if (falls >= 0) return falls;
        var member = Lowest(marks, mark => !mark.Summon && mark.Share < 1f, mark => mark.Share, standingFirst: false);
        return member >= 0 ? member : Lowest(marks, mark => mark.Summon && mark.Share < 1f, mark => mark.Share, standingFirst: false);
    }

    // Whether Lifebloom stands on the bar before the skill the game took; a basic attack stands on none and comes after all of them.
    internal static bool ComesBefore(IReadOnlyList<string> slots, string bloom, string chosen)
    {
        for (var i = 0; i < slots.Count; i++)
        {
            if (string.IsNullOrEmpty(slots[i])) continue;
            if (slots[i] == bloom) return true;
            if (slots[i] == chosen) return false;
        }
        return false;
    }

    // One line when Lifebloom is left out because nobody is hurt enough, and what comes instead.
    internal static string SkipLine(string unit, string instead, int charges, long tick)
        => FormattableString.Invariant($"CORE_LIFEBLOOM_SKIP unit={unit} instead={instead ?? "-"} charges={charges} tick={tick}");

    private static bool Allows(Mark mark, bool tankHeals) => !tankHeals || mark.Self || mark.Tank || mark.Critical;

    private static int Lowest(IReadOnlyList<Mark> marks, Func<Mark, bool> counts, Func<Mark, float> share, bool standingFirst)
    {
        var pick = -1;
        for (var i = 0; i < marks.Count; i++)
        {
            if (marks[i].Full || !counts(marks[i])) continue;
            if (pick >= 0)
            {
                var ahead = standingFirst && marks[i].Lying != marks[pick].Lying;
                if (ahead ? marks[i].Lying : share(marks[i]) >= share(marks[pick])) continue;
            }
            pick = i;
        }
        return pick;
    }
}
