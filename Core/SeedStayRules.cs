using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class SeedStayRules
{
    internal const string BelowKey = "seeds.stay.below";
    internal const string UntilKey = "seeds.stay.until";
    internal const double BelowDefault = 0.30;
    internal const double UntilDefault = 0.50;

    internal const float MinSecondsLeft = 2f;

    internal const int LogCap = 120;

    internal const string HoldRule = "seed-hold";

    internal static double Below(double? setting) => Clamp(setting, BelowDefault);

    internal static double Until(double? setting, double below) => Math.Max(Clamp(setting, UntilDefault), below);

    private static double Clamp(double? setting, double fallback)
        => setting is double value && !double.IsNaN(value) ? Math.Clamp(value, 0.0, 1.0) : fallback;

    internal static bool Stays(bool staying, float share, double below, double until)
        => staying ? share < (float)until : share <= (float)below;

    internal static bool Freed(float low, double below) => low > (float)below;

    internal static float EntryShare(float low, float share, double until) => share >= (float)until ? share : low;

    internal static bool SeedUsable(float secondsLeft, float life) => life < 0f || secondsLeft >= MinSecondsLeft;

    internal static (int X, int Y)? PickCell(IReadOnlyList<(int X, int Y)> area, ICollection<(int X, int Y)> taken, int fromX, int fromY)
    {
        (int X, int Y)? best = null;
        var bestDistance = int.MaxValue;
        if (area == null) return null;
        foreach (var cell in area)
        {
            if (taken != null && taken.Contains(cell)) continue;
            var distance = GroupAiRules.Distance(fromX, fromY, cell.X, cell.Y);
            if (distance >= bestDistance) continue;
            best = cell;
            bestDistance = distance;
        }
        return best;
    }

    internal const int HealerReach = LifebloomRules.Range - 1;

    internal static bool SeeksHealer(bool hasHealSkill, bool isHealer) => !hasHealSkill && !isHealer;

    internal static List<(int X, int Y)> ReachCells(int x, int y, int reach)
    {
        var cells = new List<(int X, int Y)>();
        for (var dy = -reach; dy <= reach; dy++)
            for (var dx = -reach; dx <= reach; dx++)
                if ((dx != 0 || dy != 0) && GroupAiRules.Distance(x, y, x + dx, y + dy) <= reach) cells.Add((x + dx, y + dy));
        return cells;
    }

    internal static string HealSeekLine(string side, string unit, string healer, string step, float share, int x, int y, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_HEAL_SEEK side={0} unit={1} healer={2} step={3} share={4:0.00} at={5},{6} tick={7}",
            side, unit ?? "-", healer ?? "-", step, share, x, y, tick);

    internal static bool InArea(IReadOnlyList<(int X, int Y)> area, int x, int y)
    {
        if (area == null) return false;
        foreach (var cell in area)
            if (cell.X == x && cell.Y == y) return true;
        return false;
    }

    // Whether a staying member without a formation is left where it is instead of walking back to the group (GroupAiChase.IdleTarget):
    // while the seed stands, or the healer it went to, and it is in that reach or its walk there still runs. Once the seed is gone it
    // gathers like the others.
    internal static bool StandsForSeed(bool staying, bool sourceStands, bool inArea, bool walking) => staying && sourceStands && (inArea || walking);

    // Whether the stay of a formation's member ends without a decision of the fight: after the fight, once its seed is gone. It goes to
    // its place like the others then, healed up or not. While the seed stands the exit share ends the stay, and so for one at a healer.
    internal static bool EndsWithSeed(bool fight, bool atHealer, bool seedStands) => !fight && !atHealer && !seedStands;

    internal static string Step(bool inArea, bool ordered, bool hasCell, bool inReach)
        => inArea ? (inReach ? "attack" : "hold") : ordered || !hasCell ? "end" : "walk";

    // Whether a member's walk into the aura waits: it is outside and held in place, so the order would end at once. An order of the player
    // goes first, nothing waits behind it.
    internal static bool WalkWaits(bool inArea, bool held, bool ordered) => !inArea && held && !ordered;

    // Whether the walk may go out while the global cooldown runs: the skill that set the cooldown may still be in use and runs to its end.
    internal static bool WalksInCooldown(bool skillRuns) => !skillRuns;

    // Whether a walk into the aura that was cut short is given anew: the member was held on its way, not stopped by anything else.
    internal static bool WalkAgain(bool ordered, bool inArea, bool heldOnWay) => ordered && !inArea && heldOnWay;

    internal static string BurstSkill(bool sprayerFree, bool bloomFree)
        => sprayerFree ? GroupAiHealerSeedRules.SprayerSkill : bloomFree ? BloomSkill : null;

    internal const string BloomSkill = "SKILL_SolarBloom";

    internal static bool BurstNow(float? lowestAtSeed, double below) => lowestAtSeed is { } share && share <= (float)below;

    internal static string StayLine(string side, string unit, string seed, string step, float share, int x, int y, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_SEED_STAY side={0} unit={1} seed={2} step={3} share={4:0.00} at={5},{6} tick={7}",
            side, unit ?? "-", seed ?? "-", step, share, x, y, tick);

    internal static string NoSeedLine(string side, string unit, int seeds, int ofSide, int usable, float share, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_SEED_STAY side={0} unit={1} step=noseed seeds={2} ofSide={3} usable={4} share={5:0.00} tick={6}",
            side, unit ?? "-", seeds, ofSide, usable, share, tick);

    internal static string BanditBurstLine(string unit, string seed, string skill, float lowest, string comrade, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_SEED_BURST unit={0} seed={1} skill={2} lowest={3:0.00} comrade={4} tick={5}",
            unit ?? "-", seed ?? "-", GroupAiRules.Short(skill), lowest, comrade ?? "-", tick);
}
