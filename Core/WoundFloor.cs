namespace DungeonSettlersDelvers.Core;

internal static class WoundFloor
{
    private static int? forced;
    private static (int Region, int Floor, int? Forced)? logged;

    internal static void ResetCampaign()
    {
        forced = null;
        logged = null;
    }

    internal static void Force(int? level) => forced = level;

    internal static WoundFloorRules.Chances ChancesOn(MapType map) => WoundFloorRules.Of(forced ?? LevelOn(map));

    internal static int LevelFor(UnitEntity member)
        => forced ?? (CoreGame.TryMapOfPartyMember(member, out var map) ? LevelOn(map) : WoundFloorRules.Outside);

    internal static WoundFloorRules.Chances Current() => ChancesOn(CoreGame.CurrentMap);

    private static int LevelOn(MapType map)
        => map == MapType.Dungeon && TryRead(out var region, out var floor) ? WoundFloorRules.LevelOf(region, floor) : WoundFloorRules.Outside;

    private static bool TryRead(out int region, out int floor)
    {
        region = floor = -1;
        var dungeon = CoreGame.Flow?._campaignData?.DungeonDataContainer;
        if (dungeon == null) return false;
        region = (int)dungeon.GetCurrentSelectedRegion();
        floor = dungeon.GetCurrentFloor();
        return true;
    }

    internal static void OnGameTick()
    {
        if (!ApocalypseRules.Wounds && !ApocalypseRules.EnemyAbilities) return;
        if (!CoreGame.CampaignReady || CoreGame.CurrentMap != MapType.Dungeon || !TryRead(out var region, out var floor)) return;
        var now = (region, floor, forced);
        if (logged is { } last && last.Region == region && last.Floor == floor && last.Forced == forced) return;
        logged = now;
        DelversHost.Info(WoundFloorRules.Line(region, floor, forced ?? WoundFloorRules.LevelOf(region, floor), forced.HasValue));
    }
}
