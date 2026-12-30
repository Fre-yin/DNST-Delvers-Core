using DungeonSettlersDelvers.Core;
using static TestKit;
using Rules = DungeonSettlersDelvers.Core.GroupAiOpeningRules;

// The beginning of a fight: the tank goes first (GroupAiOpeningRules).
internal static class GroupAiOpeningSection
{
    internal static void Run()
    {
        Check(Rules.Over(false, 0f) == null && Rules.Over(false, Rules.Seconds - 0.1f) == null && Rules.Over(false, Rules.Seconds) == Rules.Time && Rules.Over(true, 0f) == Rules.Contact,
            "opening: over with the first contact, after five seconds at the latest");
        Check(Waits() && !Waits(opening: false) && !Waits(tank: false) && !Waits(damage: false) && !Waits(afar: true) && !Waits(free: false) && !Waits(forced: true) && !Waits(rescues: true),
            "opening: only a damage dealer of the next cell waits, with a tank on its feet, never against an order, a taunt or for a member to help");
        Check(Rules.HoldsBack(true, 2) && !Rules.HoldsBack(true, 1) && !Rules.HoldsBack(true, 0) && !Rules.HoldsBack(false, 5),
            "opening: a waiting member strikes an enemy in the next cell and nobody farther off");
        Check(Rules.Provoked(new[] { F("a", 5), F("b", 3), F("c", 4) }, 5) == "b" && Rules.Provoked(new[] { F("a", 6) }, 5) == null
                && Rules.Provoked(new[] { F("a", 1, onTank: true), F("b", 2, fights: false), F("c", 3, breaks: true), F("d", 5) }, 5) == "d" && Rules.Provoked(Array.Empty<Rules.Foe>(), 5) == null,
            "opening: the tank provokes the nearest fighting enemy in range that is not on it, none asleep or surprised");
        Check(Rules.Line("wait", "u", "f", 1.5f, 9) == "CORE_AI_OPENING action=wait unit=u foe=f seconds=1.5 tick=9",
            "opening: the line names the member, the enemy and the time");
        var core = FindCoreSourceDirectory();
        var formation = File.ReadAllText(Path.Combine(core, "GroupAiFormation.cs"));
        var moves = File.ReadAllText(Path.Combine(core, "GroupAiRoleMoves.cs"));
        Check(In(formation, "GroupAiSecondTank.Look(", "GroupAiOpening.Look(", "GroupAiRoleMoves.Look(") && In(moves, "if (Rescues(unit, guid, range, now)) return true;", "if (GroupAiOpening.Waits(unit)) return", "if (RoamsInGrid("),
            "opening: a second tank that helps goes, a waiting member is not sent to the enemies");
    }

    static bool In(string text, params string[] parts)
    {
        var at = -1;
        foreach (var part in parts)
        {
            at = text.IndexOf(part, at + 1, StringComparison.Ordinal);
            if (at < 0) return false;
        }
        return true;
    }

    static bool Waits(bool opening = true, bool tank = true, bool damage = true, bool afar = false, bool free = true, bool forced = false, bool rescues = false)
        => Rules.Waits(opening, tank, damage, afar, free, forced, rescues);

    static Rules.Foe F(string guid, int distance, bool fights = true, bool onTank = false, bool breaks = false) => new(guid, distance, fights, onTank, breaks);
}
