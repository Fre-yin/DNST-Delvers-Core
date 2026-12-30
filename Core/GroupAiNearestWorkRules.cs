using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Which released work in the dungeon a free member under the formation takes (GroupAiNearestWork): the player's priorities first, then
// the shortest real way, whatever kind of work it is. Pure, for the tests.
internal static class GroupAiNearestWorkRules
{
    internal const int PickUp = 101;
    // The kinds chosen by the way: picking up, harvesting, gathering, logging, mining. All others stay as the game hands them out.
    internal static readonly int[] Kinds = { PickUp, 150, 151, 152, 153 };
    // The game's TaskPriority: 0 to 4, the higher the sooner; Banned is 5.
    internal const int Banned = 5;
    // Cells one search looks at before it takes the best found so far.
    internal const int MaxSteps = 4000;
    internal const int LogCap = 400;

    internal static bool ByWay(int kind) => Array.IndexOf(Kinds, kind) >= 0;

    // The order of a work: the member's priority for its kind, then that of the single work. Null: banned for the member or the work.
    internal static int? Rank(int member, int work)
        => member is < 0 or >= Banned || work is < 0 or >= Banned ? null : member * Banned + work;

    // Whether a member's bag takes nothing more. limit: the share of its strength at which the player's setting stops it, negative for none.
    internal static bool Full(float weight, float strength, float limit, bool emptySlot)
        => !emptySlot || (limit >= 0f && strength > 0f && weight >= strength * limit);

    // With a full bag the member starts no work that yields something. Picking up keeps the game's own rule.
    internal static bool TooFull(int kind, bool full) => full && kind != PickUp && ByWay(kind);

    // Whether the search may stop: enough work of the highest order there is. need: one for each free member, so that everybody gets another.
    internal static bool Enough(IEnumerable<int> foundRanks, int highest, int need)
    {
        var count = 0;
        foreach (var rank in foundRanks)
            if (rank == highest) count++;
        return count >= need;
    }

    // One work per member and never the same for two. finds: per member what it gets to. The shortest way of all is given first; who loses
    // its first choice to a nearer member takes its next one. Null: nothing left for this member.
    internal static int?[] Assign(IReadOnlyList<IReadOnlyList<(int Work, int Rank, int Way)>> finds)
    {
        var result = new int?[finds.Count];
        var taken = new HashSet<int>();
        while (true)
        {
            var member = -1;
            (int Work, int Rank, int Way) next = default;
            for (var i = 0; i < finds.Count; i++)
            {
                if (result[i] != null || First(finds[i], taken) is not { } first || (member >= 0 && first.Way >= next.Way)) continue;
                member = i;
                next = first;
            }
            if (member < 0) return result;
            result[member] = next.Work;
            taken.Add(next.Work);
        }
    }

    private static (int Work, int Rank, int Way)? First(IReadOnlyList<(int Work, int Rank, int Way)> finds, HashSet<int> taken)
    {
        (int Work, int Rank, int Way)? best = null;
        foreach (var find in finds)
            if (!taken.Contains(find.Work) && (best is not { } kept || find.Rank > kept.Rank || (find.Rank == kept.Rank && find.Way < kept.Way))) best = find;
        return best;
    }

    // Whether the game may give this work to a member under the formation. own: it is the one chosen for it. others: chosen for another
    // member. chose: something was chosen for this member; without a choice the game decides about the rest.
    internal static bool Allows(int kind, bool full, bool chose, bool own, bool others)
        => !ByWay(kind) || (!TooFull(kind, full) && (own || (!chose && !others)));

    // Whether an idle member is offered work again: its bag has room again, or the work chosen for it went to somebody else.
    internal static bool AskAgain(bool wasFull, bool full, bool lost) => !full && (wasFull || lost);

    internal static string Line(string unit, int kind, int way, int rank, int of, int steps, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_WORK_NEAREST unit={0} type={1} way={2} rank={3} of={4} steps={5} tick={6}", unit, kind, way, rank, of, steps, tick);

    internal static string FullLine(string unit, bool full, float weight, float strength, float limit, bool emptySlot, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_WORK_BAG unit={0} full={1} weight={2:0.#} of={3:0.#} limit={4:0.##} slot={5} tick={6}",
            unit, full ? 1 : 0, weight, strength, limit, emptySlot ? 1 : 0, tick);
}
