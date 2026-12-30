using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// A second shield in the weapon hand, the rules without the game.
internal static class SecondShieldRules
{
    // The places of the two hands among the equipment.
    internal const int WeaponHand = 0;
    internal const int ShieldHand = 1;

    internal const string SpeedKey = "AFFECTER_DelversSecondShieldSpeed";
    internal const string SpeedStat = "AttackSpeedPerModifier";
    internal const int SpeedMost = 200;

    // How much attack speed an item takes away, from its line of values in the item table (name_value).
    internal static int Slows(IEnumerable<string> values)
    {
        var sum = 0f;
        foreach (var entry in values)
        {
            if (entry == null || !entry.StartsWith(SpeedStat + "_", StringComparison.Ordinal)) continue;
            if (float.TryParse(entry.AsSpan(SpeedStat.Length + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) sum += value;
        }
        return sum < 0f ? (int)Math.Round(-sum) : 0;
    }

    // What gives the speed back to who has the skill, from what the worn shields take: no shield slows, whatever the other hand holds.
    internal static int SpeedBack(int slows) => Math.Clamp(slows, 0, SpeedMost);

    // The shield the game draws in the shield hand. A shield in the weapon hand is drawn there too, but anything on the shield hand's
    // own place covers it, a torch as well.
    internal static string Drawn(string inWeaponHand, string inShieldHand, bool shieldHandEmpty) => inShieldHand ?? (shieldHandEmpty ? inWeaponHand : null);

    // The hand whose shield a use wears: with two they take turns, else the one that holds a shield; null without one.
    internal static int? Wears(bool inWeaponHand, bool inShieldHand, int? last)
    {
        if (inWeaponHand && inShieldHand) return last == ShieldHand ? WeaponHand : ShieldHand;
        return inWeaponHand ? WeaponHand : inShieldHand ? ShieldHand : null;
    }
}

// A shield the player dropped on the weapon hand; the game carries the wish out some frames later and forgets the place by then.
internal sealed class SecondShieldWish
{
    internal const float Seconds = 1f;

    private string unit;
    private string item;
    private float until;

    internal void Note(string unitId, string itemKey, float now) => (unit, item, until) = (unitId, itemKey, now + Seconds);

    internal void Clear() => unit = item = null;

    // True once for the unit and item of the last drop.
    internal bool Take(string unitId, string itemKey, float now)
    {
        if (unit == null || unit != unitId || item != itemKey) return false;
        var inTime = now <= until;
        Clear();
        return inTime;
    }
}
