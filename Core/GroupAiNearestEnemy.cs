#if BEPINEX
using CombatUtility = global::Refactor.Combat.CombatUtility;
#else
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
#endif

namespace DungeonSettlersDelvers.Core;

// The nearest enemy unit of a member, also behind a hostile building (GroupAiNearestRules). The reach stays the game's: near it or in its
// room. CORE_AI_BUILDING_PASSED once per member and building.
internal static class GroupAiNearestEnemy
{
    private static readonly HashSet<(string Member, string Building)> logged = new();

    internal static void Reset() => logged.Clear();

    internal static bool Any(UnitEntity member, IInMapDataSupplier inMap) => Of(member, inMap) != null;

    private static UnitEntity Of(UnitEntity member, IInMapDataSupplier inMap)
    {
        var nearest = CombatUtility.GetClosestSingleEnemy(member.Cast<IEntity>(), inMap)?.TryCast<UnitEntity>();
        if (nearest != null) return nearest;
        var unit = GroupAiNearestRules.First(null, () => Units(member, inMap));
        if (unit != null) Note(member, unit, inMap);
        return unit;
    }

    private static IReadOnlyList<UnitEntity> Units(UnitEntity member, IInMapDataSupplier inMap)
    {
        var units = new List<UnitEntity>();
        var hostiles = inMap?.GetAllCombatableHostiles(member.Guid);
        for (var i = 0; hostiles != null && i < hostiles.Count; i++) units.Add(hostiles[i]);
        return units;
    }

    private static void Note(UnitEntity member, UnitEntity foe, IInMapDataSupplier inMap)
    {
        if (logged.Count >= GroupAiNearestRules.LineCap) return;
        var from = inMap.GetLogicalPosition(member.Guid);
        int Far(Il2CppSystem.Guid guid)
        {
            var at = inMap.GetLogicalPosition(guid);
            return GroupAiRules.Distance(from.x, from.y, at.x, at.y);
        }
        var near = new List<(string Guid, int Distance)>();
        var buildings = inMap.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
            if (buildings[i] is { IsDead: false } building && GroupAiBuildings.IsHostile(building.Cast<IEntity>())) near.Add((building.Guid.ToString(), Far(building.Guid)));
        var hidden = GroupAiNearestRules.Hidden(near, Far(foe.Guid));
        var guid = member.Guid.ToString();
        if (!logged.Add((guid, hidden))) return;
        GroupAiPolicy.Log(GroupAiNearestRules.Line(guid, hidden, hidden == null ? -1 : near.Find(each => each.Guid == hidden).Distance, foe.Guid.ToString(), Far(foe.Guid),
            CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}
