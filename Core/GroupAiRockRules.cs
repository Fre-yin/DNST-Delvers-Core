using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The rock the giant stone golem throws: it turns into another golem unless it is destroyed in time. Which rock a damage dealer may go for,
// without the game. Its place among the enemies is GroupAiGridTargetRules'.
internal static class GroupAiRockRules
{
    internal const string RockKey = "BUILDING_PulsatingRock";
    internal const string Summons = "AFFECTER_PulsatingRock";

    // From the end of the game's count to the golem; until then the rock can still be destroyed.
    internal const float SpawnSeconds = 3.8f;
    // What the blows of one member take, and one cell of the way to it.
    internal const float StrikeSeconds = 4f;
    internal const float CellSeconds = 0.23f;
    // The longest way to a rock without a formation. In one, the grid is the limit.
    internal const int FreeCells = 8;
    // stays: it keeps the cell the player sent it to and takes no step.
    internal static int Cells(bool stays) => stays ? 0 : FreeCells;
    // How long a member counts as gone for a rock without choosing it again.
    internal const float TakenSeconds = 3f;

    // How a member chooses its rocks, as in the log: among the enemies in the grid, on its own without a formation, or on its own because
    // the player placed it by hand. Such a one treats a rock as an enemy at that cell: it goes only where it would go to one.
    internal const string Grid = "grid", Free = "free", Hand = "hand";

    // Whether a member chooses on its own and how; null leaves it to the grid. formation: this member is under one, its switch is on.
    internal static string OwnChoice(bool formation, bool byHand, bool damageRole) => !formation ? Free : byHand && damageRole ? Hand : null;

    // With the group AI; without it only by the test hook, for the roles of a formation.
    internal static bool On(bool groupAi, bool formation, bool test) => groupAi || (formation && test);

    internal static float Left(float seconds, float counted) => Math.Max(0f, seconds - counted) + SpawnSeconds;

    // A begun rock without an enemy near the member: struck on while an enemy fights anywhere on the map, a rock alone is no fight.
    internal static bool GoesOn(bool begun, Func<bool> fights) => begun && fights();

    // Whether an enemy still counts for that: one that fights, and one that has noticed the group and is still surprised. An enemy that gets at
    // nobody is surprised again and again.
    internal static bool Counts(bool fights, bool noticed) => fights || noticed;

    internal static int Steps(int distance, int range) => Math.Max(0, distance - Math.Max(1, range));

    internal static bool Fits(int steps, float left) => steps * CellSeconds + StrikeSeconds <= left;

    internal sealed class Rock
    {
        internal string Guid { get; init; }
        internal int Distance { get; init; }
        internal float Left { get; init; }
        internal bool Taken { get; init; }
        internal Func<bool> Way { get; init; } = () => true;
    }

    // The rocks a member may choose from. The one it is at stays the only one, struck to the end even when the time is short. Else those it
    // gets to in time: the ones nobody has gone for, and only without such a one those of the others.
    internal static List<Rock> For(IReadOnlyList<Rock> rocks, string begun, int range, int? farthest)
    {
        var why = Judge(rocks, begun, range, farthest);
        return rocks.Where((_, i) => why[i] == null).ToList();
    }

    // Why a member may not choose each of the rocks, null for one it may.
    internal static string[] Judge(IReadOnlyList<Rock> rocks, string begun, int range, int? farthest)
    {
        string Early(Rock rock) => Steps(rock.Distance, range) is var steps && steps > (farthest ?? int.MaxValue) ? "far" : Fits(steps, rock.Left) ? null : "late";
        var own = begun == null ? null : rocks.FirstOrDefault(rock => rock.Guid == begun);
        if (own != null && (Steps(own.Distance, range) == 0 || Early(own) == null)) return rocks.Select(rock => rock == own ? null : "begun").ToArray();
        var why = rocks.Select(rock => Early(rock) ?? (rock.Way() ? null : "noway")).ToArray();
        if (!rocks.Where((rock, i) => why[i] == null && !rock.Taken).Any()) return why;
        return why.Select((reason, i) => reason ?? (rocks[i].Taken ? "taken" : null)).ToArray();
    }

    // Without a formation: a member that deals damage, no tank and no healer.
    internal static bool Goes(GroupAiRole role) => role is GroupAiRole.Melee or GroupAiRole.Ranged or GroupAiRole.Caster;

    // A begun rock left because no enemy counts any more, with the living ones on the map by their state.
    internal static string OverLine(string unit, int surprised, int unaware, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROCK_OVER unit={0} surprised={1} unaware={2} tick={3}", unit, surprised, unaware, tick);

    internal static string Line(string unit, string rock, string action, string by, int distance, float left, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROCK unit={0} rock={1} action={2} by={3} distance={4} left={5:0.0} tick={6}",
            unit, rock, action, by, distance, left, tick);
}
