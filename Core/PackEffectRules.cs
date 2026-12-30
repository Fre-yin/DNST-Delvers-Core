namespace DungeonSettlersDelvers.Core;

// An effect of a mod in the game's effect table, for units of either side: shown in the effect bar with its own name, text and
// icon, and kept out of the game's part of a save. Register it with DelversCoreRuntime.RegisterEffect while the mod starts.
// Since API 1.20.0.
public sealed class DelversEffect
{
    // The effect's key, AFFECTER_Delvers and a name of its own without further underscores. A save refers to it, so it never changes.
    public string Key { get; set; }
    public bool Positive { get; set; }
    // Whether the effect runs out by itself; its seconds are given with each use.
    public bool HasDuration { get; set; } = true;
    public int MaxStack { get; set; } = 1;
    // What is left of any damage the unit takes, reckoned after everything else: 0.7 for thirty percent less. Several such effects
    // multiply. 1 changes nothing.
    public float DamageTakenFactor { get; set; } = 1f;
    // How much stronger healing spells work on the unit: 1.3 for thirty percent more. Potions, bandages and what heals by itself are no
    // spells. Several such effects multiply. 1 changes nothing. Since API 1.21.0.
    public float HealTakenFactor { get; set; } = 1f;
    // The numbers a description shows as {0}, {1} and so on.
    public float[] Values { get; set; }
    // Full path of the icon, a PNG of 32x32.
    public string IconFile { get; set; }
    // The game effect whose icon is shown while the file is missing.
    public string IconFallback { get; set; }
    // Name and description by language, as for a tree skill.
    public IReadOnlyDictionary<string, string> Names { get; set; }
    public IReadOnlyDictionary<string, string> Descriptions { get; set; }
    // What each stack adds to the unit's stats, by the name of the game's StatType: PhysicalResistance with -20 takes 20 points away.
    // Since API 1.25.0.
    public IReadOnlyDictionary<string, float> StatsPerStack { get; set; }
    // For Core's own effects: not shown in the effect bar.
    internal bool Hidden { get; init; }
}

// The rules of the mods' effects, without the game.
internal static class PackEffectRules
{
    internal static string NameKey(string effect) => "TEXTKEY_" + effect + "_NAME";
    internal static string DescriptionKey(string effect) => "TEXTKEY_" + effect + "_DESC";

    // Why a definition cannot be registered; null when it can.
    internal static string Problem(DelversEffect effect)
    {
        if (effect == null) return "the definition is missing";
        if (!IsKey(effect.Key)) return "the key must be " + CoreSavePackKeys.AffecterPrefix + " and a name of letters and digits";
        if (effect.MaxStack == 0) return "the stacks start at 1, or -1 for an effect without stacks";
        if (!(effect.DamageTakenFactor >= 0f) || float.IsInfinity(effect.DamageTakenFactor)) return "the damage factor starts at 0";
        if (!(effect.HealTakenFactor >= 0f) || float.IsInfinity(effect.HealTakenFactor)) return "the heal factor starts at 0";
        if (effect.StatsPerStack != null)
            foreach (var stat in effect.StatsPerStack)
                if (string.IsNullOrWhiteSpace(stat.Key) || !float.IsFinite(stat.Value)) return "a stat needs a name and a number";
        if (string.IsNullOrWhiteSpace(TreeSkillRules.TextOf(effect.Names, "en"))) return "the English name is missing";
        if (string.IsNullOrWhiteSpace(TreeSkillRules.TextOf(effect.Descriptions, "en"))) return "the English description is missing";
        return null;
    }

    // What is left of the damage, or arrives of the heal, under all the unit's effects.
    internal static float Under(float amount, IEnumerable<float> factors)
    {
        foreach (var factor in factors) amount *= factor;
        return amount;
    }

    // A stat change as the game's table writes it.
    internal static string StatText(string stat, float value) => stat + "_" + value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static bool IsKey(string key)
    {
        if (!CoreSavePackKeys.IsPackEffect(key) || key.Length == CoreSavePackKeys.AffecterPrefix.Length) return false;
        for (var i = CoreSavePackKeys.AffecterPrefix.Length; i < key.Length; i++)
            if (!(key[i] is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9')) return false;
        return true;
    }
}

// The registered effects, each key once.
internal sealed class PackEffectRegistry : ICoreRegistry
{
    internal sealed class Entry
    {
        internal string Pack;
        internal DelversEffect Effect;
    }

    private readonly LeaseRegistry<string, Entry> entries = new(DuplicateRegistration.Reject, null, StringComparer.Ordinal);

    internal IDisposable Register(string packId, DelversEffect effect)
    {
        PackIds.Require(packId, nameof(packId));
        var problem = PackEffectRules.Problem(effect);
        if (problem != null) throw new ArgumentException("Effect " + (effect?.Key ?? "-") + ": " + problem + ".", nameof(effect));
        var entry = new Entry { Pack = packId, Effect = Copy(effect) };
        return entries.RegisterAll(new[] { new KeyValuePair<string, Entry>(effect.Key, entry) }, taken => RequireFree(taken, effect.Key));
    }

    private static void RequireFree(IReadOnlyCollection<Entry> taken, string key)
    {
        foreach (var other in taken)
            if (other.Effect.Key == key) throw new InvalidOperationException("Effect " + key + " is already registered by " + other.Pack + ".");
    }

    // A copy, so a later change of the mod's object changes nothing here.
    private static DelversEffect Copy(DelversEffect e) => new()
    {
        Key = e.Key, Positive = e.Positive, HasDuration = e.HasDuration, MaxStack = e.MaxStack, DamageTakenFactor = e.DamageTakenFactor, HealTakenFactor = e.HealTakenFactor,
        Values = e.Values == null ? Array.Empty<float>() : (float[])e.Values.Clone(), IconFile = e.IconFile, IconFallback = e.IconFallback, Hidden = e.Hidden,
        StatsPerStack = e.StatsPerStack == null ? new Dictionary<string, float>() : new Dictionary<string, float>(e.StatsPerStack),
        Names = new Dictionary<string, string>(e.Names), Descriptions = new Dictionary<string, string>(e.Descriptions)
    };

    internal bool TryGet(string key, out Entry entry) => entries.TryGet(key, out entry);

    internal Entry[] Snapshot() => entries.Snapshot();

    public void Clear() => entries.Clear();
}
