using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// The one question of all walks of the group AI before they go out: a member outside an enemy area that still runs is sent neither into it nor
// through it, and one that steps out of an area ends that step first (GroupAiAreaWaitRules). It asks again at its next look and goes once the area is over.
internal static class GroupAiAreaWait
{
    private const int LogCap = 600;
    private static readonly GroupAiAreaWaitRules.Book waits = new();
    private static int lines;

    internal static void Reset()
    {
        waits.Clear();
        lines = 0;
    }

    internal static bool Holds(UnitEntity unit, Vector2Int to, string reason)
    {
        if (!GroupAiZones.Any || unit == null || unit.Faction != FactionType.Player) return false;
        var at = CoreGame.Position(unit);
        var from = (at.x, at.y);
        var goal = (to.x, to.y);
        var stepUntil = GroupAiZones.StepOutUntil(unit);
        if (GroupAiAreaWaitRules.Holds(reason, GroupAiSettings.Enabled, GroupAiFormation.CarriesOrder, stepUntil != null, from, goal, GroupAiZones.InEnemyAreaCell)
            is not { } why) return false;
        var until = why == GroupAiAreaWaitRules.Dodging ? stepUntil.Value : GroupAiZones.UntilCrossed(GroupAiPlayerHandRules.Way(from, goal, 0, int.MaxValue));
        Log(waits.Held(unit.Guid.ToString(), reason, why, from, goal, until, GameClock.Now));
        return true;
    }

    // A walk of the group AI went out (GroupAiZones.OrderMove).
    internal static void NoteSent(UnitEntity unit, string reason)
    {
        if (waits.Count == 0 || !GroupAiAreaWaitRules.Waits(reason, true, false)) return;
        Log(waits.Sent(unit.Guid.ToString(), GameClock.Now));
    }

    internal static void OnGameTick()
    {
        if (waits.Count == 0) return;
        foreach (var line in waits.Dropped(GameClock.Now)) Log(line);
    }

    private static void Log(string line)
    {
        if (line != null && lines++ < LogCap) DelversHost.Info(line);
    }
}
