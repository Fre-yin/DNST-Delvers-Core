using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The nearest enemy of a member, without the game. The game asks for the one nearest hostile thing and then looks it up among the units
// only, so a building nearer than every enemy hides them all.
internal static class GroupAiNearestRules
{
    internal const int LineCap = 400;

    // The game's own answer; without one the first unit of its whole list, which is sorted by distance and leaves the buildings out. Null
    // when no unit is in it: buildings alone are no enemy.
    internal static T First<T>(T nearest, Func<IReadOnlyList<T>> units) where T : class => nearest ?? units()?.FirstOrDefault(unit => unit != null);

    // The building the game stopped at: the nearest one no farther than the unit behind it. Null when none is known.
    internal static string Hidden(IEnumerable<(string Guid, int Distance)> buildings, int unit)
        => buildings.Where(building => building.Distance <= unit).OrderBy(building => building.Distance).Select(building => building.Guid).FirstOrDefault();

    internal static string Line(string member, string building, int buildingDistance, string foe, int foeDistance, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BUILDING_PASSED unit={0} building={1} distance={2} foe={3} foeDistance={4} tick={5}",
            member, building ?? "-", buildingDistance, foe, foeDistance, tick);
}
