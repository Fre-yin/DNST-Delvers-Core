namespace DungeonSettlersDelvers.Core;

internal static class CoreRandomRules
{
    internal const string ModId = "delvers";

    internal const uint Wounds = 1;
    internal const uint EnemyAbilities = 2;
    internal const uint KitDrops = 3;
    internal const uint Founders = 4;
    internal const uint BanditWake = 5;
    internal const uint BanditTraits = 6;
    internal const uint BanditCombos = 7;
    internal const uint BanditCalls = 8;
    internal const uint BanditPatrol = 9;

    internal static readonly (uint Stream, string Function)[] Streams =
    {
        (Wounds, "wounds"), (EnemyAbilities, "enemy-abilities"), (KitDrops, "kit-drops"), (Founders, "founders"), (BanditWake, "bandit-wake"), (BanditTraits, "bandit-traits"),
        (BanditCombos, "bandit-combos"), (BanditCalls, "bandit-calls"), (BanditPatrol, "bandit-patrol")
    };

    internal static ulong Mix(ulong value)
    {
        value += 0x9E3779B97F4A7C15UL;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    internal static ulong Key(Guid guid)
    {
        var bytes = guid.ToByteArray();
        return BitConverter.ToUInt64(bytes, 0) ^ Mix(BitConverter.ToUInt64(bytes, 8));
    }

    internal static double Value(Guid campaign, long tick, Guid unit, uint stream, uint count)
    {
        var mixed = Mix(Key(campaign) ^ Mix((ulong)tick ^ Mix(Key(unit) ^ Mix(((ulong)stream << 32) | count))));
        return (mixed >> 11) * (1.0 / (1UL << 53));
    }

    internal static string Line(string source, string reason)
        => "CORE_RANDOM source=" + source + " reason=" + reason;
}
