namespace DungeonSettlersDelvers.Core;

// GroupAiFormation, a member whose place another one stands on: the places stay as they are, and the member waits beside its own. A walk
// there would only end where it stands and break off a skill it is preparing.
internal static partial class GroupAiFormation
{
    private static readonly Dictionary<Guid, ((int X, int Y) Place, Guid By)> beside = new();

    // Whether the member counts as arrived. Not while a player's order for the group is carried out.
    private static bool StaysBeside(List<UnitEntity> party, IReadOnlyList<TacticalFormationRules.Slot> slots, (int X, int Y)?[] places,
        UnitEntity unit, (int X, int Y) place, float now)
    {
        var at = new List<(int X, int Y)>(party.Count);
        var goals = new List<(int X, int Y)?>(party.Count);
        var self = -1;
        var by = -1;
        for (var i = 0; i < party.Count; i++)
        {
            var guid = CoreGame.GuidOf(party[i]);
            var stands = CoreGame.Position(party[i]);
            if (guid == CoreGame.GuidOf(unit)) self = i;
            else if ((stands.x, stands.y) == place) by = i;
            at.Add((stands.x, stands.y));
            goals.Add(GoalOf(guid, slots, places, now));
        }
        if (self < 0 || by < 0) return false;
        goals[self] = place;
        if (!GroupAiFormationRules.ArrivedBeside(self, at, goals)) return false;
        NoteBeside(CoreGame.GuidOf(unit), at[self], place, CoreGame.GuidOf(party[by]));
        return true;
    }

    // The place the formation sends the member to; null when it stays where it is: out for its role, held by the player, still under
    // attack, without a place, or the leader.
    private static (int X, int Y)? GoalOf(Guid guid, IReadOnlyList<TacticalFormationRules.Slot> slots, (int X, int Y)?[] places, float now)
    {
        if (skipped.ContainsKey(guid) || GroupAiFormationRules.Why(fight, false, now, LastHit(guid), GroupAiKite.GoesHome(guid)) == null) return null;
        for (var i = 0; i < slots.Count; i++)
            if (slots[i].Unit == guid) return places[i];
        return null;
    }

    private static void NoteBeside(Guid guid, (int X, int Y) at, (int X, int Y) place, Guid by)
    {
        if (beside.TryGetValue(guid, out var last) && last == (place, by)) return;
        beside[guid] = (place, by);
        GroupAiPolicy.Log(GroupAiFormationRules.BesideLine(guid.ToString("D"), at, place, by.ToString("D")) + " tick=" + Tick());
    }
}
