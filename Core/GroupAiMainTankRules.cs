using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Which of several members with the role tank holds the enemies in a fight (GroupAiMainTank). Pure, for the tests.
internal static class GroupAiMainTankRules
{
    // So long after the fight began the main tank stands at the latest.
    internal const float SettleSeconds = 3f;
    // The taunt of the sword on a single enemy.
    internal const string DuelSkill = "SKILL_DualRequest";
    // The passive with which every melee skill taunts whom it hurts.
    internal const string SwordsmanSkill = "SKILL_SwordsmanTaunt";

    internal const string Skills = "skills", Holds = "holds", Time = "time", Gone = "gone";

    // A tank on its feet. Foes: the enemies of the fight that attack it. Taunts: the skills it can take enemies on itself with.
    internal readonly struct Tank
    {
        internal Tank(string guid, int foes, int taunts, bool leader) => (Guid, Foes, Taunts, Leader) = (guid, foes, taunts, leader);

        internal readonly string Guid;
        internal readonly int Foes;
        internal readonly int Taunts;
        internal readonly bool Leader;
    }

    // The main tank after a look. At first the one with the most taunts, so that never two taunt at once. It is settled as soon as more
    // enemies are on one tank than on every other, or when the time is over, and then changes only when it is no longer among the tanks.
    internal static (string Main, bool Settled, string Why) Next(IReadOnlyList<Tank> tanks, string main, bool settled, float sinceStart)
    {
        if (tanks.Count == 0) return (null, settled, null);
        var stands = Has(tanks, main);
        if (settled) return stands ? (main, true, null) : (Holder(tanks) ?? ByTaunts(tanks), true, Gone);
        if (Holder(tanks) is { } holder) return (holder, true, Holds);
        if (sinceStart >= SettleSeconds) return (stands ? main : ByTaunts(tanks), true, Time);
        return stands ? (main, false, null) : (ByTaunts(tanks), false, Skills);
    }

    private static bool Has(IReadOnlyList<Tank> tanks, string guid)
    {
        foreach (var tank in tanks) if (tank.Guid == guid) return true;
        return false;
    }

    // The tank with more enemies on it than every other, null for none.
    private static string Holder(IReadOnlyList<Tank> tanks)
    {
        string most = null;
        var foes = 0;
        foreach (var tank in tanks)
        {
            if (tank.Foes == foes) most = null;
            if (tank.Foes <= foes) continue;
            most = tank.Guid;
            foes = tank.Foes;
        }
        return most;
    }

    // The most taunts, then the leader, then the first of the group.
    private static string ByTaunts(IReadOnlyList<Tank> tanks)
    {
        var best = tanks[0];
        foreach (var tank in tanks)
            if (tank.Taunts > best.Taunts || (tank.Taunts == best.Taunts && tank.Leader && !best.Leader)) best = tank;
        return best.Guid;
    }

    internal static string Line(string main, string why, IReadOnlyList<Tank> tanks, long tick)
    {
        var all = new List<string>();
        foreach (var tank in tanks) all.Add(string.Format(CultureInfo.InvariantCulture, "{0}:foes={1}:taunts={2}", tank.Guid, tank.Foes, tank.Taunts));
        return string.Format(CultureInfo.InvariantCulture, "CORE_AI_MAIN_TANK main={0} why={1} tanks={2} tick={3}", main ?? "-", why ?? "-", string.Join("|", all), tick);
    }
}
