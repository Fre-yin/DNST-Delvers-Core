namespace DungeonSettlersDelvers.Core;

// The members on their way by the player's own order, to each of them alone or to a selection it was in, also where the formation chose their
// cells: such a walk goes on when the member is told to wait (GroupAiHoldRules). One that only follows the leader is not among them.
internal static partial class GroupAiFormation
{
    private static readonly HashSet<Guid> onOrder = new();

    internal static bool WalksByOrder(Guid unit) => onOrder.Contains(unit);

    // A new goal for the group: whoever was not selected only follows now.
    private static void KeepOnOrder(Func<Guid, bool> selected) => onOrder.RemoveWhere(unit => !selected(unit));

    private static void LookAtOrders(List<UnitEntity> party, float now)
    {
        if (onOrder.Count == 0) return;
        onOrder.RemoveWhere(guid =>
        {
            var unit = party.Find(member => CoreGame.GuidOf(member) == guid);
            var fresh = orderedAt.TryGetValue(guid, out var at) && now - at <= GroupAiFormationRules.PlanSeconds;
            return unit == null || !GroupAiHoldRules.StillOrdered(fresh, CarriesOrder, TacticalFormationMove.WaypointsLeft(guid) > 0,
                CurrentMoveTarget(unit) != null, GroupAiMoveWatch.Goal(unit)?.Reason);
        });
    }

    // Core ended the member's walk: once it may follow again it is sent to its place at the next look.
    internal static void WalkEnded(Guid unit)
    {
        ordered.Remove(unit);
        orderedAt.Remove(unit);
        orderedFrom.Remove(unit);
        unmoved.Remove(unit);
    }
}
