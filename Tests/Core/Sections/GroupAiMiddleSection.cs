using DungeonSettlersDelvers.Core;
using static TestKit;

// Who counts for the group's middle without a formation (GroupMiddle).
internal static class GroupAiMiddleSection
{
    private const int Near = 6;

    static MiddleMember At(string guid, int x, bool steered = false, bool fights = true) => new() { Guid = guid, Cell = (x, 0), Steered = steered, InCombat = fights };

    static int? Of(GroupMiddle middle, float now, params MiddleMember[] members) => middle.Of(members, false, Near, now)?.X;

    internal static void Run()
    {
        var middle = new GroupMiddle();
        Check(Of(middle, 1f, At("a", 0), At("b", 2), At("c", 20, true)) == 1, "group middle: in a fight a steered member does not count");
        Check(Of(middle, 2f, At("a", 0), At("b", 2), At("c", 20)) == 1, "group middle: after the quiet it does not count from far away, the middle does not jump");
        Check(middle.IsApart("c") && !middle.IsApart("a") && GroupMiddle.WalksBack(true, true, false, false) && !GroupMiddle.WalksBack(false, true, false, false)
                && !GroupMiddle.WalksBack(true, false, false, false) && !GroupMiddle.WalksBack(true, true, true, false) && !GroupMiddle.WalksBack(true, true, false, true)
                && GroupMiddle.BackLine("u", (1, 2), (3, 4), 5) == "CORE_AI_WALK_BACK unit=u from=1,2 to=3,4 tick=5",
            "group middle: left far away without an enemy to go for it walks back, unless it waits for orders, is taunted or already walks");
        Check(Of(middle, 3f, At("a", 0), At("b", 2), At("c", 8)) == 1 && Of(middle, 4f, At("a", 0), At("b", 2), At("c", 7)) == 3 && !middle.IsApart("c"), "group middle: it counts again within 6 cells of the others' middle");
        Check(Of(middle, 5f, At("a", 0), At("b", 2), At("c", 20)) == 7, "group middle: a member that was not steered since counts wherever it stands");

        middle.Reset();
        Of(middle, 1f, At("a", 0), At("c", 20, true));
        Check(Of(middle, 3f, At("a", 0, fights: false), At("c", 20)) == 0 && Of(middle, 4f, At("a", 0, fights: false), At("c", 20)) == 10,
            "group middle: a short pause between two enemies ends nothing, 3 s without a fight do");
        middle.Reset();
        Check(Of(middle, 1f, At("a", 0, fights: false), At("c", 20, true, false)) == 10 && Of(middle, 2f, At("a", 0, fights: false), At("c", 20, true)) == 10,
            "group middle: while the others do not fight everyone counts");
        Check(Of(middle, 3f, At("a", 5), At("b", 9, true)) == 5, "group middle: the only one left is the middle");
        middle.Reset();
        Check(Of(middle, 1f, At("a", 0, true), At("c", 20, true)) == 10, "group middle: with all steered all count, it is never empty");
        Check(Of(middle, 2f, At("a", 0), At("c", 20, true)) == 0 && Of(middle, 3f, At("a", 0), At("c", 20)) != null && Of(middle, 4f) == null, "group middle: the first one free again is the middle");
        middle.Reset();
        Check(middle.Of(new[] { At("a", 0), At("c", 20, true) }, true, Near, 1f)?.X == 10 && middle.Of(new[] { At("a", 0), At("c", 20) }, true, Near, 2f)?.X == 10, "group middle: with a formation nothing changes");
        MiddleMember Placed(string guid, bool on, bool steered = false) => new() { Guid = guid, Steered = steered, InPlace = on };
        Check(!GroupMiddle.InFormation(new[] { Placed("a", false), Placed("b", false), Placed("c", false, true) }) && !GroupMiddle.InFormation(new[] { Placed("a", false), Placed("c", true, true) })
                && GroupMiddle.InFormation(new[] { Placed("a", true), Placed("b", false), Placed("c", false, true) }) && !GroupMiddle.InFormation(Array.Empty<MiddleMember>()),
            "group middle: a formation switched off for all the others is like none");
    }
}
