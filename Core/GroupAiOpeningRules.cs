using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The beginning of a fight, until the group has contact (GroupAiOpening). Pure, for the tests.
internal static class GroupAiOpeningRules
{
    // Without contact the beginning is over after this time.
    internal const float Seconds = 5f;
    // Contact: an enemy of the fight in the next cell of a member.
    internal const int ContactCells = 1;

    internal const string Contact = "contact", Time = "time";

    // Why the beginning is over, null while it lasts. Once over it stays so for the whole fight.
    internal static string Over(bool contact, float sinceStart) => contact ? Contact : sinceStart >= Seconds ? Time : null;

    // A member with the role damage that strikes the next cell lets the tank go first. Only with a tank on its feet; an order of the player, a
    // taunt on the member and a member to help come first.
    internal static bool Waits(bool opening, bool tankStands, bool damage, bool strikesFromAfar, bool free, bool forced, bool rescues)
        => opening && tankStands && damage && !strikesFromAfar && free && !forced && !rescues;

    // While it waits it attacks only an enemy in the next cell, with no skill from afar.
    internal static bool HoldsBack(bool waits, int distance) => waits && distance > ContactCells;

    // An enemy the tank may provoke at the beginning. Fights: it takes part, so none asleep or surprised is drawn in.
    internal readonly struct Foe
    {
        internal Foe(string guid, int distance, bool fights, bool onTank, bool breaks) => (Guid, Distance, Fights, OnTank, Breaks) = (guid, distance, fights, onTank, breaks);

        internal readonly string Guid;
        internal readonly int Distance;
        internal readonly bool Fights;
        internal readonly bool OnTank;
        // A taunt on it would not last.
        internal readonly bool Breaks;
    }

    // The nearest one within the range that is not on the tank yet, null for none.
    internal static string Provoked(IReadOnlyList<Foe> foes, int range)
    {
        string best = null;
        var nearest = int.MaxValue;
        foreach (var foe in foes)
        {
            if (!foe.Fights || foe.OnTank || foe.Breaks || foe.Distance > range || foe.Distance >= nearest) continue;
            best = foe.Guid;
            nearest = foe.Distance;
        }
        return best;
    }

    internal static string Line(string action, string unit, string foe, float seconds, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_OPENING action={0} unit={1} foe={2} seconds={3:0.0} tick={4}", action, unit ?? "-", foe ?? "-", seconds, tick);
}
