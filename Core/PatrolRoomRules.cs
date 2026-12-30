using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Which entries of a patrol room's list of kinds stay when Core's bandits are among them (PatrolBanditRooms), pure for the tests.
internal static class PatrolRoomRules
{
    internal static string RoomOf(IReadOnlyList<string> queued, int left)
    {
        var index = (queued?.Count ?? 0) - left - 1;
        return index >= 0 && index < (queued?.Count ?? 0) ? queued[index] : null;
    }

    internal static int[] Kept(IReadOnlyList<int> kinds, int banditKind, int bandits)
    {
        if (kinds == null || bandits <= 0 || kinds.Count(kind => kind == banditKind) != bandits) return null;
        return kinds.Where(kind => kind != banditKind).ToArray();
    }

    internal static string Line(int region, int phase, string room, int bandits, int dead, IReadOnlyList<int> kept)
        => string.Format(CultureInfo.InvariantCulture, "CORE_PATROL_BANDIT_ROOM region={0} phase={1} room={2} bandits={3} dead={4} kept={5}",
            region, phase, room, bandits, dead, kept.Count == 0 ? "-" : string.Join(",", kept));
}
