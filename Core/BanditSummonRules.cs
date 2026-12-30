using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditSummonRules
{
    internal const float LookSeconds = 1f;
    internal const int StayCells = 2;

    internal static bool IsMage(string key) => (key ?? "").EndsWith("WaterMage", StringComparison.Ordinal);

    internal static bool IsSummon(string key) => key == WeakBanditKitKeys.Bubbling || key == WeakBanditKitKeys.BubbleToad;

    internal static bool Holds(bool mageInCombat, bool summonInCombat) => !mageInCombat && !summonInCombat;

    // Whether a bandit mage's summon is taken into its mage's fight. The game does that for the summons of the player's party alone
    // (UnitSpawner.QueueSummonCombat, CombatStateApplier.AddSummonCombat); a bandit's would stand until it is hit or sees somebody. stays:
    // what the game asks before it takes an enemy out of a fight (ComponentTickHandler.Tick_CombatState), so none goes in and out by turns.
    internal static bool Wakes(bool mageInCombat, bool summonInCombat, bool stays) => mageInCombat && !summonInCombat && stays;

    internal static string WakeLine(string summon, string key, string mage, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_WAKE summon={0} key={1} owner={2} tick={3}", summon ?? "-", key ?? "-", mage ?? "-", tick);

    internal static bool KeepsCell((int X, int Y) cell, (int X, int Y) mage)
        => Math.Max(Math.Abs(cell.X - mage.X), Math.Abs(cell.Y - mage.Y)) <= StayCells;
}
