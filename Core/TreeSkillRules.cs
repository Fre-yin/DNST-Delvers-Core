namespace DungeonSettlersDelvers.Core;

// A skill of a mod in one of the game's skill trees: where it stands, what it costs and what it looks like. Register it with
// DelversCoreRuntime.RegisterTreeSkill while the mod starts, before the game reads its tables.
public sealed class DelversTreeSkill
{
    // The skill's key, SKILL_Delvers and a name of its own without further underscores. A save refers to it and to the tree, so
    // neither ever changes; the place in the tree may.
    public string Key { get; set; }
    // The game's name of the tree, for example Shield.
    public string Tree { get; set; }
    // The place in the tree, counted from 0: four rows of three columns.
    public int Row { get; set; }
    public int Column { get; set; }
    // The game skill whose table row this one starts from, an active one for an active skill and a passive one for a passive
    // skill. Without an effect of its own the skill also acts like it. A passive skill whose effect the mod builds itself takes a
    // template that does nothing by itself, for example SKILL_FrostWhip, and the mod asks whether the character has the skill.
    public string Template { get; set; }
    // The game skill whose animation, effect and sound an active skill shows; the template's when empty.
    public string Visual { get; set; }
    public bool Passive { get; set; }
    // Whether it is a basic attack: it stands in no tree and is never learned, RegisterSecondShield hands it out. Tree, Row and Column
    // stay empty. Since API 1.22.0.
    public bool BasicAttack { get; set; }
    // Whether the skill starts on automatic use when it is learned, as the game's own skills do; false starts it switched off. The
    // player's later choice stays either way. For active skills only. Since API 1.18.0.
    public bool AutoUse { get; set; } = true;
    // The price in skill points before the character's aptitude, and the level the character needs.
    public int Points { get; set; }
    public int Level { get; set; }
    // The key of the skill that must be learned first; empty for none.
    public string Prerequisite { get; set; }
    // The game's name of the equipment the skill needs, for example Equipment_Shield; empty for none.
    public string RequiredEquipment { get; set; }
    public float Cooldown { get; set; }
    // Whether the cooldown always lasts that long: no bonus shortens it, nothing takes time off it and no reset ends it. Since API
    // 1.21.0.
    public bool FixedCooldown { get; set; }
    // Whether nothing stops the skill: silence does not keep the unit from using it, and once begun neither silence nor stun nor any
    // other interruption ends it. Who is stunned before cannot begin it. For active skills only. Since API 1.26.0.
    public bool Unstoppable { get; set; }
    public int Energy { get; set; }
    // What one use costs the item in the slot DurabilitySlot, Primary for the weapon hand or Secondary for the shield hand; 0 for
    // nothing.
    public int DurabilityCost { get; set; }
    public string DurabilitySlot { get; set; }
    // The reach in cells; 0 keeps the template's.
    public int Range { get; set; }
    // The seconds before the effect begins and those the unit stands still after it; the template's when null. Since API 1.20.0.
    public float? StartDelay { get; set; }
    public float? EndDelay { get; set; }
    // The numbers of the skill; a description shows them as {0}, {1} and so on.
    public float[] Values { get; set; }
    // Full path of the icon, a PNG of 32x32; the template's icon while it is missing.
    public string IconFile { get; set; }
    // Name and description by language: en, ko, fr, de, ru, zh-Hans, zh-Hant, ja, es, pt-BR. English is needed, the others fall
    // back to it.
    public IReadOnlyDictionary<string, string> Names { get; set; }
    public IReadOnlyDictionary<string, string> Descriptions { get; set; }
}

// The rules of skills in the game's trees, without the game.
internal static class TreeSkillRules
{
    internal const int Rows = 4;
    internal const int Columns = 3;
    internal const string None = "NULL";
    // The game's names of the two hands (EquipmentType).
    internal const string WeaponHand = "Primary";
    internal const string ShieldHand = "Secondary";
    private const string GameSkillPrefix = "SKILL_";

    internal static int IndexOf(int row, int column) => row * Columns + column;

    // A place the game leaves empty: no entry, or the table's word for none.
    internal static bool IsFree(string entry) => string.IsNullOrEmpty(entry) || entry == None;

    // The entry of a tree place after the skill was put there; false when the place is missing or taken. The game's own skill
    // always keeps its place.
    internal static bool CanTake(string entry, string key) => IsFree(entry) || entry == key;

    internal static string NameKey(string skill) => "TEXTKEY_" + skill + "_NAME";
    internal static string DescriptionKey(string skill) => "TEXTKEY_" + skill + "_DESC";

    internal static string VisualOf(DelversTreeSkill skill) => string.IsNullOrEmpty(skill.Visual) ? skill.Template : skill.Visual;

    internal static string TextOf(IReadOnlyDictionary<string, string> texts, string language)
    {
        if (texts == null) return null;
        if (texts.TryGetValue(language, out var text) && !string.IsNullOrWhiteSpace(text)) return text;
        return texts.TryGetValue("en", out var english) ? english : null;
    }

    // Why a definition cannot be registered; null when it can.
    internal static string Problem(DelversTreeSkill skill)
    {
        if (skill == null) return "the definition is missing";
        if (!IsKey(skill.Key)) return "the key must be " + CoreSavePackKeys.SkillPrefix + " and a name of letters and digits";
        if (skill.BasicAttack ? !string.IsNullOrEmpty(skill.Tree) || skill.Passive : string.IsNullOrWhiteSpace(skill.Tree))
            return skill.BasicAttack ? "a basic attack is active and stands in no tree" : "the tree is missing";
        if (skill.Row < 0 || skill.Row >= Rows || skill.Column < 0 || skill.Column >= Columns) return "the place is outside the tree";
        if (!IsSkill(skill.Template)) return "the template must be a skill of the game";
        if (!string.IsNullOrEmpty(skill.Visual) && !IsSkill(skill.Visual)) return "the visual must be a skill of the game";
        if (!string.IsNullOrEmpty(skill.Prerequisite) && (!IsSkill(skill.Prerequisite) || skill.Prerequisite == skill.Key))
            return "the prerequisite must be another skill";
        if (skill.Points < 0 || skill.Level < 0 || skill.Energy < 0 || skill.Range < 0 || skill.DurabilityCost < 0)
            return "points, level, energy, range and durability cost start at 0";
        if (skill.DurabilityCost > 0 && skill.DurabilitySlot != WeaponHand && skill.DurabilitySlot != ShieldHand)
            return "the durability slot must be " + WeaponHand + " or " + ShieldHand;
        if (!(skill.Cooldown >= 0f) || float.IsInfinity(skill.Cooldown)) return "the cooldown starts at 0";
        if (skill.FixedCooldown && !(skill.Cooldown > 0f)) return "a fixed cooldown needs its seconds";
        if (skill.Unstoppable && skill.Passive) return "only an active skill can be stopped";
        if (skill.StartDelay is { } start && !(start >= 0f) || skill.EndDelay is { } end && !(end >= 0f)) return "the delays start at 0";
        if (string.IsNullOrWhiteSpace(TextOf(skill.Names, "en"))) return "the English name is missing";
        if (string.IsNullOrWhiteSpace(TextOf(skill.Descriptions, "en"))) return "the English description is missing";
        return null;
    }

    private static bool IsSkill(string key) => key != null && key.Length > GameSkillPrefix.Length && key.StartsWith(GameSkillPrefix, StringComparison.Ordinal);

    private static bool IsKey(string key)
    {
        if (!CoreSavePackKeys.IsPackSkill(key) || key.Length == CoreSavePackKeys.SkillPrefix.Length) return false;
        for (var i = GameSkillPrefix.Length; i < key.Length; i++)
            if (!(key[i] is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9')) return false;
        return true;
    }
}

// The registered skills: each key and each place of a tree once. The effect stays an object here, only the game side knows its type.
internal sealed class TreeSkillRegistry : ICoreRegistry
{
    internal sealed class Entry
    {
        internal string Pack;
        internal DelversTreeSkill Skill;
        internal object Effect;
    }

    private readonly LeaseRegistry<string, Entry> entries = new(DuplicateRegistration.Reject, null, StringComparer.Ordinal);

    internal IDisposable Register(string packId, DelversTreeSkill skill, object effect)
    {
        PackIds.Require(packId, nameof(packId));
        var problem = TreeSkillRules.Problem(skill);
        if (problem != null) throw new ArgumentException("Tree skill " + (skill?.Key ?? "-") + ": " + problem + ".", nameof(skill));
        if (skill.Passive && effect != null) throw new ArgumentException("Tree skill " + skill.Key + ": a passive skill acts through its template.", nameof(effect));
        var entry = new Entry { Pack = packId, Skill = Copy(skill), Effect = effect };
        return entries.RegisterAll(new[] { new KeyValuePair<string, Entry>(skill.Key, entry) }, taken => RequireFree(taken, skill));
    }

    private static void RequireFree(IReadOnlyCollection<Entry> taken, DelversTreeSkill skill)
    {
        foreach (var other in taken)
        {
            if (other.Skill.Key == skill.Key)
                throw new InvalidOperationException("Tree skill " + skill.Key + " is already registered by " + other.Pack + ".");
            if (!skill.BasicAttack && other.Skill.Tree == skill.Tree && other.Skill.Row == skill.Row && other.Skill.Column == skill.Column)
                throw new InvalidOperationException("Tree skill " + skill.Key + ": the place is taken by " + other.Skill.Key + " of " + other.Pack + ".");
        }
    }

    // A copy, so a later change of the mod's object changes nothing here.
    private static DelversTreeSkill Copy(DelversTreeSkill s) => new()
    {
        Key = s.Key, Tree = s.Tree, Row = s.Row, Column = s.Column, Template = s.Template, Visual = s.Visual, Passive = s.Passive,
        BasicAttack = s.BasicAttack,
        AutoUse = s.AutoUse,
        Points = s.Points, Level = s.Level, Prerequisite = s.Prerequisite, RequiredEquipment = s.RequiredEquipment,
        Cooldown = s.Cooldown, FixedCooldown = s.FixedCooldown, Energy = s.Energy, DurabilityCost = s.DurabilityCost, DurabilitySlot = s.DurabilitySlot, Range = s.Range,
        Unstoppable = s.Unstoppable, StartDelay = s.StartDelay, EndDelay = s.EndDelay,
        Values = s.Values == null ? Array.Empty<float>() : (float[])s.Values.Clone(),
        IconFile = s.IconFile, Names = new Dictionary<string, string>(s.Names), Descriptions = new Dictionary<string, string>(s.Descriptions)
    };

    internal bool TryGet(string key, out Entry entry) => entries.TryGet(key, out entry);

    internal Entry[] Snapshot() => entries.Snapshot();

    // What saving asks: the definition of a key, null for one that is not registered.
    internal DelversTreeSkill Find(string key) => key != null && entries.TryGet(key, out var entry) ? entry.Skill : null;

    public void Clear() => entries.Clear();
}
