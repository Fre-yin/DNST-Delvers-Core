using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// What the log says about each rock of the giant stone golem and each member that could go for it, without the game. It only reads.
internal static class GroupAiRockLogRules
{
    internal const float LookSeconds = 0.5f;
    // How long the last choice of a member still explains it: it chooses nothing while a skill runs.
    internal const float ChoiceSeconds = 3f;
    internal const int LineCap = 2000;

    internal const string Goes = "go", Target = "target", NoLook = "nolook", OutOfGrid = "grid", OffMiddle = "middle";

    // Why the member does not go for the rock. kept: what holds it off any choice of its own (waits for orders, the player's hand). choice:
    // why its last choice left the rock out, empty when it was open to it and something else came first, null without a choice. before: what
    // its last decision ended on ahead of the choice, null when unknown.
    internal static string Why(bool goes, string kept, string choice, string before)
        => goes ? Goes : kept ?? (choice == null ? before == null ? NoLook : NoLook + "-" + before : choice.Length == 0 ? Target : choice);

    // A decision that ended ahead of the choice of a rock: a walk of Core under way, no enemy unit near it, the member is not free to
    // attack, the global cooldown, or a walk or a bandage that came first.
    internal const string Dodge = "dodge", Held = "held", NoEnemy = "noenemy", Gate = "gate", Cooldown = "gcd", First = "first";

    // How far the golem gets from its rock until the look after the rock is gone.
    internal const int HatchCells = 3;

    // The golem that came out of the rock: an enemy near it that was not on the map when the rock came down and belongs to no other rock.
    // Null when the rock was destroyed.
    internal static string Hatched((int X, int Y) rock, IEnumerable<(string Guid, (int X, int Y) At)> enemies, ICollection<string> before, ICollection<string> others)
        => enemies.Where(enemy => !before.Contains(enemy.Guid) && !others.Contains(enemy.Guid) && GroupAiRules.Distance(rock.X, rock.Y, enemy.At.X, enemy.At.Y) <= HatchCells)
            .OrderBy(enemy => GroupAiRules.Distance(rock.X, rock.Y, enemy.At.X, enemy.At.Y)).Select(enemy => enemy.Guid).FirstOrDefault();

    internal static string LiesLine(string rock, (int X, int Y) at, float left, (int X, int Y)? center, bool inGrid, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROCK rock={0} action=lies cell={1},{2} left={3:0.0} grid={4} center={5} tick={6}",
            rock, at.X, at.Y, left, center == null ? "-" : inGrid ? "in" : "out", center is { } c ? c.X + "," + c.Y : "-", tick);

    internal static string EndLine(string rock, bool hatched, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROCK rock={0} action={1} tick={2}", rock, hatched ? "golem" : "destroyed", tick);

    internal static string SkipLine(string unit, string rock, string why, string foe, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_ROCK unit={0} rock={1} action=skip why={2} foe={3} tick={4}", unit, rock, why, foe ?? "-", tick);
}
