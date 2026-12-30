using System.Globalization;
using System.Text.RegularExpressions;

namespace DungeonSettlersDelvers.Core;

// The mods' skills a character learned in a skill tree. The game's part of a save never names one: on writing each is taken off
// the learned list, and its price goes from the spent to the free points, so a game without the mod shows free points and a
// reset there pays nothing twice. On reading the skills are learned again in their old order as far as the points reach.
// Pure, so the offline tests cover it. No lambdas (see CoreSaveItems).
internal static class CoreSaveTreeSkills
{
    internal sealed class Entry
    {
        internal Guid Unit;
        internal string Key = "";
        internal string Tree = "";
        // What the character paid; its aptitude makes it differ from the table.
        internal int Price;
        // The character's running number of learned skills, and the place in the tree's learned list.
        internal int Order;
        internal int Index = -1;
    }

    // What a reading did, each skill as "unit|key": the learned ones, those the character gives up because its points do not reach,
    // and those that wait in Core's data because something they need is missing just now. Broken counts the waiting ones whose
    // character has no points or no such tree in the text.
    internal sealed class Outcome
    {
        internal int Restored;
        internal int Broken;
        internal readonly List<Entry> Learned = new();
        internal readonly HashSet<string> Refused = new(StringComparer.Ordinal);
        internal readonly HashSet<string> Waiting = new(StringComparer.Ordinal);
    }

    private enum Relearned { Yes, Refused, Waiting, Broken }

    // The two pools of points as the game names them; the free points of one stand under its name with Pool behind it. All four
    // names are in CoreSaveFields too.
    internal const string Main = "Main";
    internal const string Sub = "Sub";
    internal const string Pool = "SkillPoint";

    private static readonly Regex Units = new(
        "\"(" + CoreSaveText.GuidText + ")\"\\s*:\\s*\\{\\s*\"SkillTrees\"\\s*:\\s*\\{(?<trees>[^{}]*)\\}\\s*,\\s*\"ExtraSkills\"\\s*:\\s*\\[[^\\[\\]]*\\]\\s*,"
            + "\\s*\"UsedSkillPoints\"\\s*:\\s*\\{(?<used>[^{}]*)\\}\\s*,\\s*\"LearnedSkills\"\\s*:\\s*\\{(?<learned>[^{}]*)\\}",
        RegexOptions.CultureInvariant);

    private static readonly Regex NamedList = new("\"(?<name>[^\"\\\\]*)\"\\s*:\\s*\\[(?<list>[^\\[\\]]*)\\]", RegexOptions.CultureInvariant);

    private static readonly Regex Status = new(
        "\"\\$type\"\\s*:\\s*\"Refactor\\.StatusComponentSaveData[^\"]*\"(?:[^{}]|\\{[^{}]*\\})*?\"ProgressionStats\"\\s*:\\s*\\{(?<stats>[^{}]*)\\}",
        RegexOptions.CultureInvariant);

    private static readonly Regex Number = new("\"(?<name>[^\"\\\\]*)\"\\s*:\\s*(?<value>-?[0-9][0-9.eE+-]*)", RegexOptions.CultureInvariant);

    // One character's tree data while it is changed.
    private sealed class Sheet
    {
        internal Match Text;
        internal Group Stats;
        internal string Trees;
        internal string Used;
        internal string Learned;
        internal string Points;
    }

    private static Dictionary<Guid, Group> StatsByUnit(string json)
    {
        var result = new Dictionary<Guid, Group>();
        var lists = CoreSaveText.UnitLists(json);
        foreach (Match status in Status.Matches(json))
            if (CoreSaveText.TryOwner(lists, status.Index, out var unit)) result.TryAdd(unit, status.Groups["stats"]);
        return result;
    }

    private static Sheet Open(Match text, Dictionary<Guid, Group> stats, Guid unit)
    {
        stats.TryGetValue(unit, out var points);
        return new Sheet
        {
            Text = text, Stats = points, Trees = text.Groups["trees"].Value, Used = text.Groups["used"].Value,
            Learned = text.Groups["learned"].Value, Points = points?.Value
        };
    }

    private static void Close(Sheet sheet, List<(int Start, int End, string Text)> edits)
    {
        Replace(sheet.Text.Groups["used"], sheet.Used, edits);
        Replace(sheet.Text.Groups["learned"], sheet.Learned, edits);
        if (sheet.Stats != null) Replace(sheet.Stats, sheet.Points, edits);
    }

    private static void Replace(Group group, string text, List<(int Start, int End, string Text)> edits)
    {
        if (text != group.Value) edits.Add((group.Index, group.Index + group.Length, text));
    }

    // Writing: the text without the mods' learned skills. book holds what is known of them so far; a skill it does not know costs
    // what price says. unpaid takes the skills whose price found no way back to the free points. With stays given, a skill it names
    // keeps its place. The same instance when nothing is cut.
    internal static string ToNative(string json, IReadOnlyList<Entry> book, Func<string, int> price, List<Entry> kept, List<string> unpaid = null,
        Func<string, bool> stays = null)
    {
        if (!CoreSavePackKeys.MentionsPackSkill(json)) return json;
        var edits = new List<(int Start, int End, string Text)>();
        Dictionary<Guid, Group> stats = null;
        foreach (Match text in Units.Matches(json))
        {
            if (!CoreSavePackKeys.MentionsPackSkill(text.Groups["learned"].Value) || !Guid.TryParse(text.Groups[1].Value, out var unit)) continue;
            stats ??= StatsByUnit(json);
            var sheet = Open(text, stats, unit);
            Strip(sheet, unit, book, price, kept, unpaid, stays);
            Close(sheet, edits);
        }
        return edits.Count == 0 ? json : CoreSaveSkills.Apply(json, edits);
    }

    private static void Strip(Sheet sheet, Guid unit, IReadOnlyList<Entry> book, Func<string, int> price, List<Entry> kept, List<string> unpaid,
        Func<string, bool> stays)
    {
        var next = NextOrder(book, unit);
        var learned = sheet.Learned;
        foreach (Match tree in NamedList.Matches(learned))
        {
            if (!CoreSavePackKeys.MentionsPackSkill(tree.Groups["list"].Value)) continue;
            var name = tree.Groups["name"].Value;
            var items = CoreSaveSkills.Items(tree.Groups["list"].Value);
            var rest = new List<string>();
            for (var i = 0; i < items.Count; i++)
            {
                var key = CoreSaveSkills.Unquote(items[i]);
                if (!CoreSavePackKeys.IsPackSkill(key) || stays != null && stays(key))
                {
                    rest.Add(items[i]);
                    continue;
                }
                var known = Find(book, unit, key);
                var entry = new Entry { Unit = unit, Key = key, Tree = name, Price = known?.Price ?? price(key), Order = known?.Order ?? next++, Index = i };
                kept.Add(entry);
                if (Pay(sheet, PoolOf(sheet.Trees, name), -entry.Price)) continue;
                entry.Price = 0;
                unpaid?.Add(CoreSavePackKeys.IdOf(unit, key));
            }
            if (rest.Count < items.Count) sheet.Learned = SetList(sheet.Learned, name, rest);
        }
    }

    // Reading: the kept skills learned again. A skill the game does not know now stays out and stays kept (Carry). So does one
    // whose prerequisite waits, or whose character has no such tree or no points in the text. Refused is one whose price the free
    // points do not reach or whose prerequisite was given up; the next one is tried.
    internal static string FromNative(string json, IReadOnlyList<Entry> kept, Func<string, bool> known, Func<string, string> prerequisite, Outcome outcome)
    {
        if (string.IsNullOrEmpty(json) || kept == null || kept.Count == 0) return json;
        var byUnit = new Dictionary<Guid, List<Entry>>();
        foreach (var entry in kept)
        {
            if (!known(entry.Key)) continue;
            if (!byUnit.TryGetValue(entry.Unit, out var own)) byUnit[entry.Unit] = own = new List<Entry>();
            own.Add(entry);
        }
        if (byUnit.Count == 0) return json;
        var edits = new List<(int Start, int End, string Text)>();
        var stats = StatsByUnit(json);
        foreach (Match text in Units.Matches(json))
        {
            if (!Guid.TryParse(text.Groups[1].Value, out var unit) || !byUnit.TryGetValue(unit, out var own)) continue;
            own.Sort(CompareOrder);
            var sheet = Open(text, stats, unit);
            foreach (var entry in own)
            {
                if (IsLearned(sheet.Learned, entry.Key))
                {
                    outcome.Learned.Add(entry);
                    continue;
                }
                var id = CoreSavePackKeys.IdOf(unit, entry.Key);
                var needed = prerequisite(entry.Key);
                switch (Learn(sheet, entry, needed, needed != null && (!known(needed) || outcome.Waiting.Contains(CoreSavePackKeys.IdOf(unit, needed)))))
                {
                    case Relearned.Yes:
                        outcome.Restored++;
                        outcome.Learned.Add(entry);
                        break;
                    case Relearned.Broken:
                        outcome.Broken++;
                        outcome.Waiting.Add(id);
                        break;
                    case Relearned.Waiting:
                        outcome.Waiting.Add(id);
                        break;
                    default:
                        outcome.Refused.Add(id);
                        break;
                }
            }
            Close(sheet, edits);
        }
        return edits.Count == 0 ? json : CoreSaveSkills.Apply(json, edits);
    }

    private static Relearned Learn(Sheet sheet, Entry entry, string prerequisite, bool prerequisiteWaits)
    {
        var pool = PoolOf(sheet.Trees, entry.Tree);
        var items = ListOf(sheet.Learned, entry.Tree);
        if (pool == null || items == null || sheet.Points == null) return Relearned.Broken;
        if (!TreeSkillRules.IsFree(prerequisite) && !IsLearned(sheet.Learned, prerequisite)) return prerequisiteWaits ? Relearned.Waiting : Relearned.Refused;
        if (NumberOf(sheet.Points, pool + Pool) < entry.Price) return Relearned.Refused;
        var at = entry.Index >= 0 && entry.Index < items.Count ? entry.Index : items.Count;
        items.Insert(at, CoreSaveSkills.Quote(entry.Key));
        sheet.Learned = SetList(sheet.Learned, entry.Tree, items);
        Pay(sheet, pool, entry.Price);
        return Relearned.Yes;
    }

    // price points from the pool's free ones to its spent ones; a negative price goes back. False when the text has no place for
    // them.
    private static bool Pay(Sheet sheet, string pool, int price)
    {
        if (price == 0) return true;
        if (pool == null || sheet.Points == null) return false;
        sheet.Used = SetNumber(sheet.Used, pool, Math.Max(0, NumberOf(sheet.Used, pool) + price), false);
        sheet.Points = SetNumber(sheet.Points, pool + Pool, Math.Max(0, NumberOf(sheet.Points, pool + Pool) - price), true);
        return true;
    }

    // What stays noted after a save: the skills cut out of this text, those the game does not know now, those the last read left
    // waiting (waited) and those of characters the text names without trees. Any other one the text no longer has was given up in
    // the game. A character the text names nowhere has left the campaign, and its skills go with it; a text without any trees
    // proves nothing, so there everything stays.
    internal static List<Entry> Carry(List<Entry> cut, IReadOnlyList<Entry> before, Func<string, bool> known, string json, ISet<string> waited = null)
    {
        var result = new List<Entry>(cut);
        if (before == null || before.Count == 0) return result;
        var units = new HashSet<Guid>();
        foreach (Match text in Units.Matches(json ?? ""))
            if (Guid.TryParse(text.Groups[1].Value, out var unit)) units.Add(unit);
        foreach (var entry in before)
        {
            if (Find(cut, entry.Unit, entry.Key) != null) continue;
            var hasTrees = units.Contains(entry.Unit);
            if (!hasTrees && units.Count > 0 && json.IndexOf(entry.Unit.ToString("D"), StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (!hasTrees || !known(entry.Key) || waited != null && waited.Contains(CoreSavePackKeys.IdOf(entry.Unit, entry.Key))) result.Add(entry);
        }
        return result;
    }

    // The held skills added to the noted ones, each unit and key once and behind the unit's own. A noted one stays, but takes the
    // held one's price: the game's part of this save still named the skill, so its points are spent there already.
    internal static List<Entry> AddMissing(List<Entry> book, List<Entry> held)
    {
        foreach (var entry in held)
        {
            if (Find(book, entry.Unit, entry.Key) is { } noted)
            {
                noted.Price = entry.Price;
                continue;
            }
            entry.Order = NextOrder(book, entry.Unit);
            book.Add(entry);
        }
        return book;
    }

    // A skill just learned in the game, with the price paid; the same skill learned before is replaced.
    internal static List<Entry> Note(IReadOnlyList<Entry> book, Guid unit, string key, string tree, int price)
    {
        var result = new List<Entry>();
        foreach (var entry in book)
            if (entry.Unit != unit || entry.Key != key) result.Add(entry);
        result.Add(new Entry { Unit = unit, Key = key, Tree = tree, Price = price, Order = NextOrder(result, unit) });
        return result;
    }

    // The own skills as the learned ones need them. One that stays unlearned is on no quick slot either. A learned one stands among
    // the character's active or passive skills as its definition says, whatever the entry holds or lacks: an older Core does not
    // keep the mark of a passive skill, and the game does not fill the list from the tree.
    internal static List<CoreSaveSkills.Entry> Fitted(List<CoreSaveSkills.Entry> skills, Outcome outcome, Func<string, DelversTreeSkill> definition)
    {
        var result = new List<CoreSaveSkills.Entry>();
        foreach (var skill in skills)
        {
            var id = CoreSavePackKeys.IdOf(skill.Unit, skill.Key);
            if (!outcome.Refused.Contains(id) && !outcome.Waiting.Contains(id)) result.Add(skill);
            // Giving a skill up does not end a fixed cooldown.
            else if (outcome.Refused.Contains(id) && skill.Cooldown != null && definition(skill.Key)?.FixedCooldown == true)
                result.Add(new CoreSaveSkills.Entry { Unit = skill.Unit, Key = skill.Key, Cooldown = skill.Cooldown });
        }
        foreach (var learned in outcome.Learned)
        {
            var defined = definition(learned.Key);
            if (defined == null) continue;
            var entry = FindSkill(result, learned.Unit, learned.Key);
            if (entry == null) result.Add(entry = new CoreSaveSkills.Entry { Unit = learned.Unit, Key = learned.Key });
            entry.Active = !defined.Passive;
            entry.Passive = defined.Passive;
            if (!defined.Passive) entry.AutoUse ??= defined.AutoUse ? "true" : "false";
        }
        return result;
    }

    private static CoreSaveSkills.Entry FindSkill(List<CoreSaveSkills.Entry> skills, Guid unit, string key)
    {
        foreach (var skill in skills)
            if (skill.Unit == unit && skill.Key == key) return skill;
        return null;
    }

    private static int NextOrder(IReadOnlyList<Entry> book, Guid unit)
    {
        var next = 0;
        if (book != null)
            foreach (var entry in book)
                if (entry.Unit == unit && entry.Order >= next) next = entry.Order + 1;
        return next;
    }

    private static Entry Find(IReadOnlyList<Entry> book, Guid unit, string key)
    {
        if (book != null)
            foreach (var entry in book)
                if (entry.Unit == unit && entry.Key == key) return entry;
        return null;
    }

    // The pool of points a tree is paid from, Main or Sub; null when the character does not have the tree there. The game's third
    // list, Other, has no points of its own.
    private static string PoolOf(string trees, string tree)
    {
        foreach (Match pool in NamedList.Matches(trees))
            if (pool.Groups["name"].Value is Main or Sub && Holds(CoreSaveSkills.Items(pool.Groups["list"].Value), tree)) return pool.Groups["name"].Value;
        return null;
    }

    private static bool IsLearned(string learned, string key)
    {
        foreach (Match tree in NamedList.Matches(learned))
            if (Holds(CoreSaveSkills.Items(tree.Groups["list"].Value), key)) return true;
        return false;
    }

    private static bool Holds(List<string> items, string text)
    {
        foreach (var item in items)
            if (CoreSaveSkills.Unquote(item) == text) return true;
        return false;
    }

    private static List<string> ListOf(string lists, string name)
    {
        foreach (Match list in NamedList.Matches(lists))
            if (list.Groups["name"].Value == name) return CoreSaveSkills.Items(list.Groups["list"].Value);
        return null;
    }

    private static string SetList(string lists, string name, List<string> items)
    {
        foreach (Match match in NamedList.Matches(lists))
        {
            if (match.Groups["name"].Value != name) continue;
            var list = match.Groups["list"];
            return lists.Substring(0, list.Index) + CoreSaveSkills.ListText(items) + lists.Substring(list.Index + list.Length);
        }
        return lists;
    }

    // The game leaves a value of 0 out in places, so a missing one is 0.
    private static double NumberOf(string pairs, string name)
    {
        foreach (Match pair in Number.Matches(pairs))
            if (pair.Groups["name"].Value == name
                && double.TryParse(pair.Groups["value"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return value;
        return 0;
    }

    private static string SetNumber(string pairs, string name, double value, bool real)
    {
        var text = value.ToString(real ? "0.0########" : "0", CultureInfo.InvariantCulture);
        foreach (Match pair in Number.Matches(pairs))
        {
            if (pair.Groups["name"].Value != name) continue;
            var old = pair.Groups["value"];
            return pairs.Substring(0, old.Index) + text + pairs.Substring(old.Index + old.Length);
        }
        var added = CoreSaveSkills.Quote(name) + ": " + text;
        return string.IsNullOrWhiteSpace(pairs) ? " " + added + " " : " " + added + "," + pairs;
    }

    private static int CompareOrder(Entry a, Entry b) => a.Order.CompareTo(b.Order);
}
