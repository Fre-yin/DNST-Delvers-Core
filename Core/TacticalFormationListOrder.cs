namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationListOrder
{
    internal readonly record struct Row(Guid Unit, bool Member, int MemberIndex, bool UnderSummoner, bool LastUnder);

    internal static List<Row> Rows(IReadOnlyList<Guid> members, IReadOnlyList<Guid> summons, Func<Guid, Guid> summonerOf)
    {
        var result = new List<Row>();
        var placed = new HashSet<Guid>();
        for (var m = 0; m < members.Count; m++)
        {
            result.Add(new Row(members[m], true, m, false, false));
            var under = new List<Guid>();
            foreach (var summon in summons)
                if (!placed.Contains(summon) && summonerOf(summon) == members[m]) under.Add(summon);
            for (var k = 0; k < under.Count; k++)
            {
                placed.Add(under[k]);
                result.Add(new Row(under[k], false, m, true, k == under.Count - 1));
            }
        }
        foreach (var summon in summons)
            if (placed.Add(summon)) result.Add(new Row(summon, false, -1, false, false));
        return result;
    }

    internal static int DropIndex(IReadOnlyList<Row> rows, int row, int memberCount, int from)
    {
        if (memberCount <= 0) return -1;
        if (row < 0 || row >= rows.Count || rows[row].MemberIndex < 0) return memberCount - 1;
        var k = rows[row].MemberIndex;
        var index = rows[row].Member ? k : from <= k ? k : k + 1;
        return Math.Min(index, memberCount - 1);
    }

    internal readonly record struct Hint(int To, bool Changes, bool Crown);

    internal static Hint DropHint(IReadOnlyList<Row> rows, int row, int memberCount, int from)
    {
        if (from < 0 || row < 0 || memberCount <= 0) return new Hint(-1, false, false);
        var to = DropIndex(rows, row, memberCount, from);
        var changes = to >= 0 && to != from;
        return new Hint(to, changes, changes && to == 0);
    }
}