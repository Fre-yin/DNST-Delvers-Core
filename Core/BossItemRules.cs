using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BossItemRules
{
    internal const string GreatSwordKey = CoreSaveItems.Prefix + "BossGreatSword";
    internal const string ShieldKey = CoreSaveItems.Prefix + "BossShield";
    internal const string BowKey = CoreSaveItems.Prefix + "BossBow";
    internal const string StaffKey = CoreSaveItems.Prefix + "BossStaff";

    // Own part, the game's blood wood part it copies and is saved as.
    internal static readonly (string Key, string Native)[] Parts =
    {
        (GreatSwordKey, "ITEM_BloodWoodGreatSword"),
        (ShieldKey, "ITEM_BloodWoodShield"),
        (BowKey, "ITEM_BloodWoodBow"),
        (StaffKey, "ITEM_NatureBloodWoodStaff")
    };

    internal const int RarityValue = 3;

    internal static bool IsBossItem(string key) => StandIn(key) != null;

    internal readonly struct StatChange
    {
        internal readonly string Key;
        internal readonly string Stat;
        internal readonly float Value;
        internal readonly bool Add;
        internal readonly bool Missing;

        internal StatChange(string key, string stat, float value, bool add, bool missing)
        {
            Key = key;
            Stat = stat;
            Value = value;
            Add = add;
            Missing = missing;
        }
    }

    internal static readonly StatChange[] StatChanges =
    {
        new(ShieldKey, "GuardChance", 5f, true, true),
        new(ShieldKey, "AttackSpeedPerModifier", -20f, false, false),
        new(ShieldKey, "PhysicalResistance", 15f, false, true),
        new(GreatSwordKey, "HitChance", -5f, false, false),
        new(GreatSwordKey, "PhysicalAttackPowerPerModifier", 15f, false, false),
        new(StaffKey, "SkillEnergyCostPerModifier", 25f, true, true),
        new(BowKey, "VisionRange", 3f, true, true)
    };

    internal static readonly (string Key, float? Physical, float? Magic)[] BaseAttacks =
    {
        (GreatSwordKey, 62f, null),
        (BowKey, 38f, null),
        (StaffKey, null, 46f)
    };

    internal static (float Physical, float Magic) BaseAttack(string key, float physical, float magic)
    {
        foreach (var (part, ownPhysical, ownMagic) in BaseAttacks)
            if (part == key) return (ownPhysical ?? physical, ownMagic ?? magic);
        return (physical, magic);
    }

    internal const string EmptyColumn = "NULL";

    internal static string[] Statuses(string key, string[] native)
    {
        var entries = new List<string>();
        foreach (var entry in native ?? Array.Empty<string>())
            if (!string.IsNullOrEmpty(entry) && entry != EmptyColumn) entries.Add(entry);
        foreach (var change in StatChanges)
        {
            if (change.Key != key) continue;
            var found = false;
            for (var i = 0; i < entries.Count; i++)
            {
                if (!TryStat(entries[i], out var stat, out var value) || stat != change.Stat) continue;
                entries[i] = Stat(stat, change.Add ? value + change.Value : change.Value);
                found = true;
            }
            if (!found && change.Missing) entries.Add(Stat(change.Stat, change.Value));
        }
        return entries.Count == 0 ? new[] { EmptyColumn } : entries.ToArray();
    }

    internal static bool TryStat(string entry, out string stat, out float value)
    {
        stat = null;
        value = 0f;
        var at = entry?.LastIndexOf('_') ?? -1;
        if (at <= 0) return false;
        stat = entry.Substring(0, at);
        return float.TryParse(entry.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    internal static string Stat(string stat, float value) => stat + "_" + value.ToString("0.###", CultureInfo.InvariantCulture);

    // The tooltip's subtitle names the rarity, then the slot ("TEXTKEY_RarityType_{0}", Tooltip_Item). For a boss part the
    // game's Legendary word becomes the Special word (BossItemText.Special); the rarity itself stays Legendary.
    internal const string LegendaryTextKey = "TEXTKEY_RarityType_Legendary";

    internal static string SpecialSubtitle(string subtitle, string legendary, string special)
    {
        if (string.IsNullOrEmpty(subtitle) || string.IsNullOrEmpty(legendary) || string.IsNullOrEmpty(special)) return subtitle;
        var at = subtitle.IndexOf(legendary, StringComparison.Ordinal);
        return at < 0 ? subtitle : subtitle.Substring(0, at) + special + subtitle.Substring(at + legendary.Length);
    }

    internal static string RepairRecipeKey(string itemKey) => itemKey?.Replace("ITEM", "RECIPE");

    internal static string RestoredLine(int units, int effects)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_EFFECTS_RESTORED units={0} effects={1}", units, effects);

    // CORE_BOSS_ITEM_RECIPE_OUTPUT: a part mapped to its repair recipe in the game's output index.
    internal static string OutputLine(string key, string recipe, bool mapped)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_RECIPE_OUTPUT key={0} recipe={1} result={2}", key, recipe, mapped ? "mapped" : "kept");

    internal static string RecipeLine(string key, string template, bool found, float workload)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_RECIPE key={0} from={1} result={2} workload={3:0.#}",
            key, template, found ? "added" : "template-missing", workload);

    internal const string EffectTemplate = "AFFECTER_DevrickPendant";

    internal static string EffectKey(string itemKey) => itemKey?.Replace("ITEM_", "AFFECTER_");

    internal static string EffectIcon(string effectKey)
    {
        if (effectKey == EffectKey(GreatSwordKey)) return "AFFECTER_Bleeding";
        if (effectKey == EffectKey(ShieldKey)) return "AFFECTER_Barrier";
        if (effectKey == BossEffectRules.BloodGuardKey) return BossEffectRules.BloodGuardTemplate;
        return null;
    }

    internal const int EffectIconSize = 32;

    internal static string EffectIconFile(string effectKey)
    {
        if (effectKey == EffectKey(GreatSwordKey)) return "Aderlass_Effektsymbol_32x32.png";
        if (effectKey == EffectKey(ShieldKey) || effectKey == BossEffectRules.BloodGuardKey) return "Blutwaechter_Effektsymbol_32x32.png";
        if (effectKey == EffectKey(BowKey)) return "Falkenaugen_Effektsymbol_32x32.png";
        if (effectKey == EffectKey(StaffKey)) return "Wildwuchs_Effektsymbol_32x32.png";
        return null;
    }

    internal static bool RedIcon(string effectKey) => effectKey == EffectKey(ShieldKey) || effectKey == BossEffectRules.BloodGuardKey;

    internal const double WardenRed = 0.22;

    internal static (byte R, byte G, byte B, byte A) RedCast(byte r, byte g, byte b, byte a)
    {
        if (a == 0) return (r, g, b, a);
        return ((byte)Math.Min(255, Math.Round(r + (255 - r) * WardenRed)), (byte)Math.Round(g * (1 - WardenRed)),
            (byte)Math.Round(b * (1 - WardenRed)), a);
    }

    internal static List<string> EffectsFor(IEnumerable<string> itemKeys)
    {
        var effects = new List<string>();
        if (itemKeys == null) return effects;
        foreach (var key in itemKeys)
        {
            if (!IsBossItem(key)) continue;
            var effect = EffectKey(key);
            if (!effects.Contains(effect)) effects.Add(effect);
        }
        return effects;
    }

    internal static bool IsEffect(string key)
    {
        foreach (var (part, _) in Parts)
            if (EffectKey(part) == key) return true;
        return false;
    }

    internal static string EffectLine(string key, string template, bool ok, bool exposed)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_EFFECT key={0} from={1} result={2} exposed={3}",
            key, template, ok ? "ok" : "template-missing", exposed ? 1 : 0);

    internal const string EnergyCostStat = "SkillEnergyCostPerModifier";

    internal static bool InvertsColour(string stat, bool bossPart) => bossPart && stat == EnergyCostStat;

    internal static string StatsLine(string key, (float Physical, float Magic) nativeBase, (float Physical, float Magic) ownBase, string[] native, string[] own,
        string[] skills)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_STATS key={0} physical={1:0.###}->{2:0.###} magic={3:0.###}->{4:0.###} native={5} own={6} skills={7}",
            key, nativeBase.Physical, ownBase.Physical, nativeBase.Magic, ownBase.Magic, string.Join(",", native ?? Array.Empty<string>()), string.Join(",", own),
            string.Join(",", skills ?? Array.Empty<string>()));

    internal static string StandIn(string key)
    {
        foreach (var (own, native) in Parts)
            if (own == key) return native;
        return null;
    }

    internal const double VioletHue = 280.0;
    internal const double RedHueFrom = 330.0;
    internal const double RedHueTo = 30.0;
    internal const double StrongSaturation = 0.5;

    internal static bool IsRed(double hue) => hue >= RedHueFrom || hue <= RedHueTo;

    internal static (byte R, byte G, byte B, byte A) Violet(byte r, byte g, byte b, byte a)
    {
        if (a == 0) return (r, g, b, a);
        BanditTintRules.ToHsv(r / 255.0, g / 255.0, b / 255.0, out var h, out var s, out var v);
        if (s < BanditTintRules.MinSaturation || !IsRed(h)) return (r, g, b, a);
        if (s >= StrongSaturation) (h, s) = (VioletHue, 1.0);
        else s = 0.0;
        BanditTintRules.FromHsv(h, s, v, out var nr, out var ng, out var nb);
        return (BanditTintRules.ToByte(nr), BanditTintRules.ToByte(ng), BanditTintRules.ToByte(nb), a);
    }

    internal const double GoldHueFrom = 15.0;
    internal const double GoldHueTo = 70.0;

    internal static (byte R, byte G, byte B, byte A) Gilded(byte r, byte g, byte b, byte a)
    {
        if (a == 0) return (r, g, b, a);
        BanditTintRules.ToHsv(r / 255.0, g / 255.0, b / 255.0, out var h, out var s, out var v);
        if (s < BanditTintRules.MinSaturation || h < GoldHueFrom || h > GoldHueTo) return (r, g, b, a);
        BanditTintRules.FromHsv(VioletHue, s, v, out var nr, out var ng, out var nb);
        return (BanditTintRules.ToByte(nr), BanditTintRules.ToByte(ng), BanditTintRules.ToByte(nb), a);
    }

    internal static string DecoPart(string image, string sprite, bool active, byte r, byte g, byte b)
        => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3:X2}{4:X2}{5:X2}", image, sprite, active ? 1 : 0, r, g, b);

    internal static string DecoLine(string key, int decos, IEnumerable<string> parts)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_DECO key={0} decos={1} parts={2}", key, decos, string.Join(",", parts));

    internal static int ChosenIndex(int seed, int region, int floor, int count)
    {
        if (count <= 0) return -1;
        unchecked
        {
            var h = (uint)seed * 0x9E3779B1u ^ (uint)region * 0x85EBCA77u ^ (uint)floor * 0xC2B2AE3Du;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (int)(h % (uint)count);
        }
    }

    internal static string ChosenLine(int seed, int region, int floor, int index, string role)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_CHOSEN seed={0} region={1} floor={2} index={3} role={4}",
            seed, region, floor, index, role);

    // CORE_BOSS_ITEM_REGISTERED: an own part added to the game's item table.
    internal static string RegisteredLine(string key, string native, int rarity, bool found)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_REGISTERED key={0} from={1} rarity={2} result={3}",
            key, native, rarity, found ? "added" : "template-missing");

    internal static string LookLine(string where, string key, int width, int height)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BOSS_ITEM_LOOK at={0} key={1} size={2}x{3}", where, key, width, height);
}
