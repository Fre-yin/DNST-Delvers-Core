namespace DungeonSettlersDelvers.Core;

internal static class GroupAiFightStartRules
{
    internal const int SightCells = 8;
    internal const float HitSeconds = 3f;

    internal static bool InSight(int distance, bool visible) => visible && distance <= SightCells;

    internal static bool Hit(bool inCombat, float now, float lastHit) => inCombat && now - lastHit <= HitSeconds;

    internal static string Line(string cause, string foe, int members)
        => "CORE_AI_FIGHT_START cause=" + cause + " foe=" + (foe ?? "-") + " members=" + members;
}
