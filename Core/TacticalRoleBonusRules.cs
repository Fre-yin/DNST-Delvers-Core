using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The bonus of a role in the formation (TacticalRoleBonus): while the formation applies in the dungeon, each member
// carries the visible effect of its role, whether it keeps its place or its formation is switched off. The game reads the values from the effect like from any other; healing done
// has no value in the game, so Core raises the heals themselves (BossEffects.RaiseHeals). Neutral has no effect. Pure.
internal static class TacticalRoleBonusRules
{
    internal const string TankKey = CoreSaveEffects.Prefix + "RoleTank";
    internal const string DamageKey = CoreSaveEffects.Prefix + "RoleDamage";
    internal const string SupportKey = CoreSaveEffects.Prefix + "RoleSupport";

    // Healing done by a support, added to other bonuses on healing done.
    internal const double SupportHealBonus = 0.05;

    // Unstackable like the game's own permanent effects: the effect bar then shows no number, adding to a carried effect changes
    // nothing, and taking one away removes it whole.
    internal const int MaxStack = -1;

    // The game's icon while the role's own symbol is missing.
    internal const string IconFallback = "AFFECTER_IronWall";

    // The effect bar draws an icon 32 units wide, times the interface size from the settings, times the screen's height over 1080:
    // 35.2 pixels with the game's defaults at 1920x1080. The symbol lies on a ground of 32 or 35 pixels, whichever brings its
    // pixels closer to whole screen pixels without shrinking them.
    internal const int IconSide = 32;
    internal const int IconSideLarge = 35;
    private const double ReferenceHeight = 1080.0;

    internal static int IconSideFor(double interfaceSize, int screenHeight)
    {
        var drawn = IconSide * interfaceSize * screenHeight / ReferenceHeight;
        return drawn >= IconSideLarge && Uneven(drawn / IconSideLarge) < Uneven(drawn / IconSide) ? IconSideLarge : IconSide;
    }

    private static double Uneven(double pixel) => Math.Abs(pixel - Math.Round(pixel));

    // The free pixels before a symbol in the middle of its ground.
    internal static int IconMargin(int side, int size) => (side - size) / 2;

    internal static readonly IReadOnlyList<(TacticalRole Role, string Key)> Effects = new[]
    {
        (TacticalRole.Tank, TankKey), (TacticalRole.Damage, DamageKey), (TacticalRole.Support, SupportKey)
    };

    private static readonly (string Stat, float Value)[] None = Array.Empty<(string, float)>();

    private static readonly (string Stat, float Value)[] Tank =
        { ("DamageTakenBonus", -5f), ("GuardChance", 5f), ("DodgeChance", 5f) };

    private static readonly (string Stat, float Value)[] Damage =
    {
        ("CriticalChance", 5f), ("HitChance", 3f), ("DamageDealtBonus", 3f), ("CooldownReduction", 3f)
    };

    private static readonly (string Stat, float Value)[] Support =
        { ("CooldownReduction", 10f), ("SkillEnergyCostPerModifier", -10f) };

    internal static IReadOnlyList<(string Stat, float Value)> Values(TacticalRole role) => role switch
    {
        TacticalRole.Tank => Tank,
        TacticalRole.Damage => Damage,
        TacticalRole.Support => Support,
        _ => None
    };

    internal static string KeyOf(TacticalRole role)
    {
        foreach (var (known, key) in Effects)
            if (known == role) return key;
        return null;
    }

    // The role an effect key belongs to, Neutral for every other key.
    internal static TacticalRole RoleOf(string key)
    {
        foreach (var (role, known) in Effects)
            if (known == key) return role;
        return TacticalRole.Neutral;
    }

    // The text form of a value as the game's table writes it, "Stat_value".
    internal static string Entry(string stat, float value) => stat + "_" + value.ToString("0.###", CultureInfo.InvariantCulture);

    // The role whose effect a unit carries now: its own role while the formation applies to it, also with its own switch off, else none.
    internal static TacticalRole Wanted(bool applies, bool member, bool dead, TacticalRole role)
        => applies && member && !dead ? role : TacticalRole.Neutral;

    // What to change so that the unit carries the wanted role's effect once and no other: the effect key and the stacks to add.
    internal static List<(string Key, int Delta)> Changes(TacticalRole wanted, Func<string, int> stacks)
    {
        var changes = new List<(string, int)>();
        foreach (var (role, key) in Effects)
        {
            var target = role == wanted ? 1 : 0;
            var now = stacks(key);
            if (now != target) changes.Add((key, target - now));
        }
        return changes;
    }

    internal static string Line(string unit, TacticalRole role, int changes)
        => $"CORE_TACTICAL_ROLE_BONUS unit={unit} role={TacticalRoles.Word(role) ?? "neutral"} changes={changes}";
}
