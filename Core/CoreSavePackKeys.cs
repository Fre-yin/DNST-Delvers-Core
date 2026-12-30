namespace DungeonSettlersDelvers.Core;

internal static class CoreSavePackKeys
{
    internal const string AffecterPrefix = "AFFECTER_Delvers";
    internal const string SkillPrefix = "SKILL_Delvers";
    private const string CoreSkillPrefix = "SKILL_DelversCore";

    internal static bool IsPackEffect(string key)
        => key != null && key.StartsWith(AffecterPrefix, StringComparison.Ordinal) && !key.StartsWith(CoreSaveEffects.Prefix, StringComparison.Ordinal);

    internal static bool IsPackSkill(string key)
        => key != null && key.StartsWith(SkillPrefix, StringComparison.Ordinal) && !key.StartsWith(CoreSkillPrefix, StringComparison.Ordinal)
            && key != LifebloomRules.SkillKey;

    internal static bool MentionsPackSkill(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        var quoted = "\"" + SkillPrefix;
        for (var at = json.IndexOf(quoted, StringComparison.Ordinal); at >= 0; at = json.IndexOf(quoted, at + 1, StringComparison.Ordinal))
        {
            var end = json.IndexOf('"', at + 1);
            if (end > at && IsPackSkill(json.Substring(at + 1, end - at - 1))) return true;
        }
        return false;
    }

    // Whether an earlier entry stays in Core's data after a save although this text no longer holds it: the game could not take
    // it back (it does not know the key now, or the last read found no place for it: waited), and its unit still stands in the
    // text. Only an entry the last read did put back and the game then gave up (a skill unlearned, an effect ended) is dropped;
    // in doubt it is carried. present holds "unit|key" of every entry already kept and gets this one.
    internal static bool Carries(Guid unit, string key, bool known, HashSet<string> present, string json, ISet<string> waited = null)
    {
        if (known && (waited == null || !waited.Contains(IdOf(unit, key)))) return false;
        if (string.IsNullOrEmpty(json)) return false;
        var id = unit.ToString("D");
        if (json.IndexOf(id, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return present.Add(id + "|" + key);
    }

    internal static string IdOf(Guid unit, string key) => unit.ToString("D") + "|" + key;

    // What a read held back from the game: the packs' skills and effects it does not know now.
    internal sealed class Held
    {
        internal readonly List<CoreSaveTreeSkills.Entry> Learned = new();
        internal readonly List<CoreSaveSkills.Entry> Skills = new();
        internal readonly List<CoreSavePackEffects.Entry> Effects = new();
        internal readonly List<CoreSaveCandidates.Entry> Candidates = new();
        internal bool Any => Learned.Count > 0 || Skills.Count > 0 || Effects.Count > 0 || Candidates.Count > 0;
    }

    // Reading: a pack's skill or effect the game does not know now never reaches it, also when the save holds it in the game's
    // part (written before Core kept these keys, 0.5.2 and older): it goes into held, for Core's data of the loaded campaign.
    // Everything the game knows stays; the text is the same instance when nothing is held. What a skill learned in a tree cost is
    // not known without its mod: the points stay spent, and it is learned again for nothing.
    internal static string HoldUnknown(string json, Func<string, bool> known, Held held)
    {
        var text = CoreSaveTreeSkills.ToNative(json, null, NoPrice, held.Learned, null, known);
        var skills = new List<CoreSaveSkills.Entry>();
        var withoutSkills = CoreSaveSkills.ToNative(text, skills);
        if (AnyUnknown(skills, known)) text = CoreSaveSkills.FromNative(withoutSkills, skills, known, out _, held.Skills);
        var effects = new List<CoreSavePackEffects.Entry>();
        var withoutEffects = CoreSavePackEffects.ToNative(text, effects);
        if (AnyUnknown(effects, known)) text = CoreSavePackEffects.FromNative(withoutEffects, effects, known, out _, held.Effects);
        var candidates = new List<CoreSaveCandidates.Entry>();
        var withoutCandidates = CoreSaveCandidates.ToNative(text, candidates);
        if (CoreSaveCandidates.AnyUnknown(candidates, known))
            text = CoreSaveCandidates.FromNative(withoutCandidates, candidates, known, out _, held.Candidates);
        return text;
    }

    private static int NoPrice(string key) => 0;

    internal static List<CoreSaveSkills.Entry> AddMissing(List<CoreSaveSkills.Entry> list, List<CoreSaveSkills.Entry> held)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in list) present.Add(IdOf(entry.Unit, entry.Key));
        foreach (var entry in held)
            if (present.Add(IdOf(entry.Unit, entry.Key))) list.Add(entry);
        return list;
    }

    internal static List<CoreSavePackEffects.Entry> AddMissing(List<CoreSavePackEffects.Entry> list, List<CoreSavePackEffects.Entry> held)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in list) present.Add(IdOf(entry.Unit, entry.Key));
        foreach (var entry in held)
            if (present.Add(IdOf(entry.Unit, entry.Key))) list.Add(entry);
        return list;
    }

    private static bool AnyUnknown(List<CoreSaveSkills.Entry> entries, Func<string, bool> known)
    {
        foreach (var entry in entries)
            if (IsPackSkill(entry.Key) && !known(entry.Key)) return true;
        return false;
    }

    private static bool AnyUnknown(List<CoreSavePackEffects.Entry> entries, Func<string, bool> known)
    {
        foreach (var entry in entries)
            if (!known(entry.Key)) return true;
        return false;
    }
}
