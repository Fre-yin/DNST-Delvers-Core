using System.Text.Json.Nodes;
using DungeonSettlersDelvers.Core;
using static TestKit;

// Skills of mods in the game's skill trees: the registration's rules, and the save. The game's part of a save names none of
// them and holds their points as free ones; they come back in their old order as far as the points reach.
internal static class TreeSkillSection
{
    const string Bash = "SKILL_DelversTestBash";
    const string Throw = "SKILL_DelversTestThrow";
    const string Stance = "SKILL_DelversTestStance";
    const string Wall = "SKILL_ShieldUp";

    static readonly Guid Campaign = Guid.Parse("5b0f9f52-7d0e-4c8f-9a55-0d6f3f0a1c21");
    static readonly Guid Fighter = Guid.Parse("00000000-0000-4000-8000-000000000002");
    static readonly Guid Second = Guid.Parse("00000000-0000-4000-8000-000000000001");
    static readonly string Root = Path.Combine(Path.GetTempPath(), "delvers-tree-test-" + Guid.NewGuid().ToString("N"));
    static readonly string SavePath = Path.Combine(Root, "Saves", "Clan_AutoSave_1.json");

    static bool installed = true;

    internal static void Run()
    {
        var host = new TestDelversHost("tree-skills");
        DelversHost.Bind(host);
        try
        {
            Definitions();
            Places();
            NativePart();
            Relearning();
            Notes();
            Passives();
            Campaigns();
            OtherGameVersion();
            Waiting();
            Detour();
            HeldBack();
            Hits();
        Effects();
        FixedCooldown();
        }
        finally
        {
            CoreSaveStore.ResetLifecycle();
            DelversHost.Unbind(host);
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }

    static DelversTreeSkill Skill(string key = Bash, int row = 0, int column = 0) => new()
    {
        Key = key, Tree = "Shield", Row = row, Column = column, Template = "SKILL_Hammering", Points = 8, Cooldown = 12f, Energy = 3,
        Values = new[] { 400f }, Names = new Dictionary<string, string> { ["en"] = "Bash", ["de"] = "Schlag" },
        Descriptions = new Dictionary<string, string> { ["en"] = "Hits for {0}%." }
    };

    static bool Refuses(Action<DelversTreeSkill> change)
    {
        var skill = Skill();
        change(skill);
        return TreeSkillRules.Problem(skill) != null;
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    static void Definitions()
    {
        Check(TreeSkillRules.Problem(Skill()) == null, "tree skill: a complete definition is accepted");
        var slow = Skill();
        (slow.StartDelay, slow.EndDelay) = (0f, -1f);
        Check(TreeSkillRules.Problem(slow) != null, "tree skill: a delay of its own starts at 0");
        Check(Refuses(s => s.Key = "SKILL_ShieldBash") && Refuses(s => s.Key = "SKILL_Delvers") && Refuses(s => s.Key = "SKILL_Delvers_Bash")
            && Refuses(s => s.Key = "SKILL_DelversCoreBash") && Refuses(s => s.Key = null), "tree skill: only a key of a mod, without a further underscore");
        Check(Refuses(s => s.Row = 4) && Refuses(s => s.Row = -1) && Refuses(s => s.Column = 3) && Refuses(s => s.Tree = ""), "tree skill: the place lies inside a tree");
        Check(Refuses(s => s.Template = null) && Refuses(s => s.Visual = "Swing") && Refuses(s => s.Prerequisite = s.Key), "tree skill: template, visual and prerequisite are skills, never the skill itself");
        Check(Refuses(s => s.Points = -1) && Refuses(s => s.Cooldown = float.NaN) && Refuses(s => s.Names = null) && Refuses(s => s.Descriptions = null),
            "tree skill: no negative number and no missing English text");
        Check(Refuses(s => s.DurabilityCost = -1) && Refuses(s => s.DurabilityCost = 2) && Refuses(s => { s.DurabilityCost = 2; s.DurabilitySlot = "Head"; })
            && !Refuses(s => { s.DurabilityCost = 2; s.DurabilitySlot = "Secondary"; }) && !Refuses(s => { s.DurabilityCost = 1; s.DurabilitySlot = "Primary"; }),
            "tree skill: a durability cost names the weapon hand or the shield hand");
        Check(TreeSkillRules.TextOf(Skill().Names, "de") == "Schlag" && TreeSkillRules.TextOf(Skill().Names, "fr") == "Bash", "tree skill: a language without a text shows the English one");
        Check(TreeSkillRules.VisualOf(Skill()) == "SKILL_Hammering", "tree skill: without a visual the template's is shown");
    }

    static void Places()
    {
        Check(TreeSkillRules.IndexOf(0, 0) == 0 && TreeSkillRules.IndexOf(1, 2) == 5 && TreeSkillRules.IndexOf(3, 2) == 11, "tree skill: the places run row by row");
        Check(TreeSkillRules.CanTake("NULL", Bash) && TreeSkillRules.CanTake("", Bash) && TreeSkillRules.CanTake(Bash, Bash) && !TreeSkillRules.CanTake(Wall, Bash),
            "tree skill: the game's own skill keeps its place");

        var registry = new TreeSkillRegistry();
        var source = Skill();
        var lease = registry.Register("shield", source, null);
        source.Points = 1;
        Check(registry.Find(Bash).Points == 8 && registry.Find(Throw) == null && registry.Find(null) == null, "tree skill: a later change of the definition changes nothing");
        Check(Throws<InvalidOperationException>(() => registry.Register("other", Skill(Bash, 1), null)), "tree skill: a key is registered once");
        Check(Throws<InvalidOperationException>(() => registry.Register("other", Skill(Throw), null)), "tree skill: a place is given once");
        Check(Throws<ArgumentException>(() => registry.Register("other", new DelversTreeSkill { Key = Throw }, null)), "tree skill: an incomplete definition is refused");
        var manual = Skill(Throw, 1, 2);
        manual.AutoUse = false;
        registry.Register("other", manual, null);
        Check(Skill().AutoUse && registry.Find(Bash).AutoUse && !registry.Find(Throw).AutoUse, "tree skill: a skill starts on automatic use unless its definition says no");
        Check(registry.Snapshot().Length == 2, "tree skill: two packs share a tree on different places");
        lease.Dispose();
        Check(!registry.TryGet(Bash, out _) && registry.TryGet(Throw, out _), "tree skill: a disposed lease takes only its own skill");
    }

    // A save as the game writes it: two characters with a Shield tree, their learned skills, spent and free points.
    static string Save(string[] learned, int used, string free, string[] active = null, string[] passive = null, string trees = "\"Sword\", \"Shield\", \"Spear\"")
        => "{\n  \"CampaignGuid\": \"" + Campaign + "\",\n  \"PlayerUnitsSaveData\": {\n    \"SkillTrees\": {\n"
            + Trees(Fighter, learned, used, trees) + ",\n" + Trees(Second, new[] { Wall }, 8, "\"Shield\"") + "\n    }\n  },\n"
            + "  \"EntityComponentSaveData\": {\n    \"EntityComponents\": {\n" + Components(Fighter, free, active, passive) + ",\n"
            + Components(Second, "\"MainSkillPoint\": 2.0, ", null, null) + "\n    }\n  },\n  \"CampaignSaveHeader\": {\"SaveName\": \"Clan_AutoSave_1\"}\n}";

    static string List(string[] keys) => keys == null || keys.Length == 0 ? "[]" : "[\n            \"" + string.Join("\",\n            \"", keys) + "\"\n          ]";

    static string Trees(Guid unit, string[] learned, int used, string trees)
        => "      \"" + unit + "\": {\n        \"SkillTrees\": {\n          \"Main\": [" + trees + "],\n          \"Sub\": [\"Guardian\"],\n          \"Other\": []\n        },\n"
            + "        \"ExtraSkills\": [\n          \"SKILL_SweepingCleave\"\n        ],\n        \"UsedSkillPoints\": {\n          \"Main\": " + used
            + ",\n          \"Sub\": 6,\n          \"Other\": 0\n        },\n        \"LearnedSkills\": {\n          \"Sword\": [],\n          \"Shield\": " + List(learned)
            + ",\n          \"Guardian\": [\n            \"SKILL_Guard\"\n          ]\n        }\n      }";

    static string Components(Guid unit, string free, string[] active, string[] passive)
        => "      \"" + unit + "\": [\n        {\n          \"Type\": 0,\n          \"Data\": {\n            \"$type\": \"Refactor.StatusComponentSaveData, Assembly-CSharp\",\n"
            + "            \"SchemaVersion\": 2,\n            \"StateStats\": {\"Energy\": 0.5},\n            \"ProgressionStats\": {\"Level\": 5.0, " + free
            + "\"SubSkillPoint\": 1.0, \"Exp\": 0.0}\n          }\n        },\n        {\n          \"Type\": 8,\n          \"Data\": {\n"
            + "            \"$type\": \"Refactor.SkillComponentSaveData, Assembly-CSharp\",\n            \"ActiveSkills\": " + List(active) + ",\n            \"PassiveSkills\": " + List(passive)
            + ",\n            \"Cooldowns\": {},\n            \"SkillDurations\": {},\n            \"AutoUse\": {}\n          }\n        }\n      ]";

    static string[] Learned(string json, Guid unit) => TreeOf(json, unit)["LearnedSkills"]!["Shield"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
    static int Used(string json, Guid unit) => TreeOf(json, unit)["UsedSkillPoints"]!["Main"]!.GetValue<int>();
    static JsonNode TreeOf(string json, Guid unit) => JsonNode.Parse(json)!["PlayerUnitsSaveData"]!["SkillTrees"]![unit.ToString()]!;
    static JsonNode Component(string json, Guid unit, int index) => JsonNode.Parse(json)!["EntityComponentSaveData"]!["EntityComponents"]![unit.ToString()]![index]!["Data"]!;
    static double Free(string json, Guid unit) => Component(json, unit, 0)["ProgressionStats"]!["MainSkillPoint"]?.GetValue<double>() ?? 0;

    static CoreSaveTreeSkills.Entry Entry(string key, int price, int order, int index, string tree = "Shield")
        => new() { Unit = Fighter, Key = key, Tree = tree, Price = price, Order = order, Index = index };

    static bool Installed(string key) => installed;
    static string Prerequisite(string key) => key == Throw ? Bash : null;
    static int Price(string key) => key == Throw ? 10 : 8;

    static DelversTreeSkill Definition(string key)
        => new() { Key = key, Points = Price(key), Prerequisite = Prerequisite(key), Passive = key == Stance, AutoUse = key != Throw };

    static void NativePart()
    {
        var kept = new List<CoreSaveTreeSkills.Entry>();
        var book = new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 7, 4, 0) };
        var full = Save(new[] { Bash, Wall, Throw }, 25, "\"MainSkillPoint\": 3.0, ");
        var native = CoreSaveTreeSkills.ToNative(full, book, Price, kept);
        Check(!native.Contains("SKILL_Delvers") && Learned(native, Fighter).SequenceEqual(new[] { Wall }), "tree save: the game's part names no skill of a mod");
        Check(Used(native, Fighter) == 8 && Free(native, Fighter) == 20.0, "tree save: the price paid goes from the spent to the free points");
        Check(TreeOf(native, Fighter)["UsedSkillPoints"]!["Sub"]!.GetValue<int>() == 6 && Used(native, Second) == 8 && Free(native, Second) == 2.0,
            "tree save: the other points and the other characters stay as they were");
        Check(kept.Count == 2 && kept[0].Price == 7 && kept[0].Order == 4 && kept[0].Index == 0 && kept[1].Price == 10 && kept[1].Order == 5 && kept[1].Index == 2,
            "tree save: a noted price is kept, an unknown one comes from the registration");

        var outcome = new CoreSaveTreeSkills.Outcome();
        installed = true;
        var back = CoreSaveTreeSkills.FromNative(native, kept, Installed, Prerequisite, outcome);
        Check(JsonNode.Parse(back)!.ToJsonString() == JsonNode.Parse(full)!.ToJsonString() && outcome.Restored == 2 && outcome.Refused.Count == 0,
            "tree save: reading gives back exactly what was written");

        kept.Clear();
        var none = CoreSaveTreeSkills.ToNative(Save(new[] { Bash }, 8, ""), Array.Empty<CoreSaveTreeSkills.Entry>(), Price, kept);
        Check(Free(none, Fighter) == 8.0 && Used(none, Fighter) == 0 && Learned(none, Fighter).Length == 0, "tree save: a missing entry of free points counts as 0 and is added");
        var plain = Save(new[] { Wall }, 8, "");
        Check(ReferenceEquals(CoreSaveTreeSkills.ToNative(plain, null, Price, new List<CoreSaveTreeSkills.Entry>()), plain), "tree save: a save without such a skill is not touched");
    }

    static void Relearning()
    {
        installed = true;
        var kept = new List<CoreSaveTreeSkills.Entry> { Entry(Throw, 10, 2, 1), Entry(Bash, 8, 1, 0) };
        var outcome = new CoreSaveTreeSkills.Outcome();
        var some = CoreSaveTreeSkills.FromNative(Save(new[] { Wall }, 8, "\"MainSkillPoint\": 12.0, "), kept, Installed, Prerequisite, outcome);
        Check(Learned(some, Fighter).SequenceEqual(new[] { Bash, Wall }) && Used(some, Fighter) == 16 && Free(some, Fighter) == 4.0,
            "tree relearn: in the old order as far as the points reach, what was learned meanwhile stays");
        Check(outcome.Restored == 1 && outcome.Refused.Count == 1 && outcome.Refused.Contains(CoreSavePackKeys.IdOf(Fighter, Throw)), "tree relearn: the skill the points do not reach stays unlearned");

        outcome = new CoreSaveTreeSkills.Outcome();
        kept = new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 30, 1, 0), Entry("SKILL_DelversTestStance", 8, 2, 0), Entry(Throw, 1, 3, 0) };
        var skipped = CoreSaveTreeSkills.FromNative(Save(new[] { Wall }, 8, "\"MainSkillPoint\": 9.0, "), kept, Installed, Prerequisite, outcome);
        Check(Learned(skipped, Fighter).SequenceEqual(new[] { "SKILL_DelversTestStance", Wall }) && outcome.Refused.Count == 2,
            "tree relearn: a skill too dear is skipped with the one that needs it, the next one is tried");

        outcome = new CoreSaveTreeSkills.Outcome();
        kept = new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 8, 1, 0) };
        var text = Save(new[] { Wall }, 8, "\"MainSkillPoint\": 12.0, ", trees: "\"Sword\"");
        Check(CoreSaveTreeSkills.FromNative(text, kept, Installed, Prerequisite, outcome) == text && outcome.Refused.Count == 0
            && outcome.Broken == 1 && outcome.Waiting.Contains(CoreSavePackKeys.IdOf(Fighter, Bash)), "tree relearn: nothing in a tree the character does not have, the skill waits");
        outcome = new CoreSaveTreeSkills.Outcome();
        text = Save(new[] { Wall }, 8, "\"MainSkillPoint\": 12.0, ", trees: "\"Sword\"").Replace("\"Other\": []", "\"Other\": [\"Shield\"]");
        Check(CoreSaveTreeSkills.FromNative(text, kept, Installed, Prerequisite, outcome) == text && outcome.Broken == 1, "tree relearn: a tree of the third kind has no points, so nothing is paid there");

        installed = false;
        outcome = new CoreSaveTreeSkills.Outcome();
        text = Save(new[] { Wall }, 8, "\"MainSkillPoint\": 12.0, ");
        Check(CoreSaveTreeSkills.FromNative(text, kept, Installed, Prerequisite, outcome) == text && outcome.Refused.Count == 0, "tree relearn: a skill of a missing mod waits, nothing changes");
        installed = true;
        var twice = Save(new[] { Bash, Wall }, 16, "\"MainSkillPoint\": 12.0, ");
        Check(CoreSaveTreeSkills.FromNative(twice, kept, Installed, Prerequisite, outcome) == twice, "tree relearn: a learned skill is not learned or paid again");
    }

    static void Notes()
    {
        var book = CoreSaveTreeSkills.Note(new List<CoreSaveTreeSkills.Entry>(), Fighter, Bash, "Shield", 6);
        book = CoreSaveTreeSkills.Note(book, Fighter, Throw, "Shield", 10);
        book = CoreSaveTreeSkills.Note(book, Second, Bash, "Shield", 8);
        Check(book[0].Order == 0 && book[1].Order == 1 && book[2].Order == 0, "tree notes: each character counts its learned skills itself");
        book = CoreSaveTreeSkills.Note(book, Fighter, Bash, "Shield", 8);
        Check(book.Count == 3 && book[2].Key == Bash && book[2].Price == 8 && book[2].Order == 2, "tree notes: a skill learned again counts from its new price and place");

        var data = CoreSaveData.Create(Campaign);
        data.SetTreeSkills(book);
        var read = CoreSaveData.Parse(data.Serialize(), Campaign).TreeSkills();
        Check(read.Count == 3 && read[2].Unit == Fighter && read[2].Key == Bash && read[2].Tree == "Shield" && read[2].Price == 8 && read[2].Order == 2 && read[2].Index == -1,
            "tree notes: they come back from Core's block unchanged");

        installed = true;
        var text = Save(new[] { Wall }, 8, "");
        var gone = Guid.Parse("00000000-0000-4000-8000-000000000009");
        var before = new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 8, 0, 0), new() { Unit = gone, Key = Bash, Tree = "Shield", Price = 8 } };
        var carried = CoreSaveTreeSkills.Carry(new List<CoreSaveTreeSkills.Entry>(), before, Installed, text);
        Check(carried.Count == 0, "tree notes: a skill given up in the game is forgotten, and so is one of a character the save names nowhere");
        var named = text.Replace("{\n  \"CampaignGuid\"", "{\n  \"Graves\": [\"" + gone + "\"],\n  \"CampaignGuid\"");
        carried = CoreSaveTreeSkills.Carry(new List<CoreSaveTreeSkills.Entry>(), before, Installed, named);
        Check(carried.Count == 1 && carried[0].Unit == gone, "tree notes: a character without trees keeps its skills while the save names it anywhere");
        Check(CoreSaveTreeSkills.Carry(new List<CoreSaveTreeSkills.Entry>(), before, Installed, "{}").Count == 2, "tree notes: a text without any trees takes nothing away");
        installed = false;
        carried = CoreSaveTreeSkills.Carry(new List<CoreSaveTreeSkills.Entry>(), before, Installed, text);
        Check(carried.Count == 1 && carried[0].Unit == Fighter, "tree notes: a skill of a missing mod is kept while its character is there");
        installed = true;
    }

    static void Passives()
    {
        var text = Save(new[] { Wall }, 8, "", new[] { Wall }, new[] { "SKILL_Toughness", Throw });
        var kept = new List<CoreSaveSkills.Entry>();
        var native = CoreSaveSkills.ToNative(text, kept);
        Check(!native.Contains(Throw) && kept.Count == 1 && kept[0].Passive && !kept[0].Active, "tree save: a passive skill is kept out of the game's part too");
        var data = CoreSaveData.Create(Campaign);
        data.SetOwnedSkills(kept);
        var back = CoreSaveSkills.FromNative(native, CoreSaveData.Parse(data.Serialize(), Campaign).OwnedSkills(), key => true, out _, new List<CoreSaveSkills.Entry>());
        Check(Component(back, Fighter, 1)["PassiveSkills"]!.AsArray().Select(node => node!.GetValue<string>()).SequenceEqual(new[] { "SKILL_Toughness", Throw })
            && Component(back, Fighter, 1)["ActiveSkills"]!.AsArray().Count == 1, "tree save: a passive skill comes back as a passive one");
    }

    static void Start(string archive)
    {
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = Installed;
        CoreSaveStore.TreeSkill = Definition;
    }

    static string Write(string text)
    {
        CoreSaveStore.SaveStarted();
        var written = CoreSaveStore.Decorate(SavePath + ".tmp", text);
        CoreSaveStore.SaveEnded();
        return written;
    }

    static string Load(string archive, string written)
    {
        Start(archive);
        var text = CoreSaveStore.Remember(written, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        return text;
    }

    // On a game version Core has not been checked with, the save is looked through before it is written.
    static void OtherGameVersion()
    {
        var archive = Path.Combine(Root, "archive-other");
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        installed = true;
        Start(archive);
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.NoteTreeSkill(Fighter, Bash, "Shield", 6);
        var full = Save(new[] { Wall, Bash }, 14, "\"MainSkillPoint\": 1.0, ", new[] { Wall, Bash });
        var known = Write(full);
        GameVersionBackup.Use(Path.Combine(Root, "backups"));
        try
        {
            CoreSaveStore.SaveStarted();
            var refused = CoreSaveStore.Refuses(SavePath, full);
            var written = CoreSaveStore.Decorate(SavePath + ".tmp", full);
            CoreSaveStore.SaveEnded();
            Check(!refused && written == known && CoreSaveStore.Current.TreeSkills().Single().Price == 6,
                "tree campaign: on another game version a save in the known form is written as ever, with the price paid");
            Check(CoreSaveStore.Refuses(SavePath, full.Replace("\"UsedSkillPoints\"", "\"New\": 1, \"UsedSkillPoints\"")),
                "tree campaign: on another game version a save whose learned skills cannot be taken out is not written");
        }
        finally { GameVersionBackup.Use(null); }
    }

    // A whole campaign: learned and saved, loaded with the mod, without it, and with it again.
    static void Campaigns()
    {
        var archive = Path.Combine(Root, "archive");
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
        installed = true;
        Start(archive);
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.NoteTreeSkill(Fighter, Bash, "Shield", 6);
        var full = Save(new[] { Wall, Bash }, 14, "\"MainSkillPoint\": 1.0, ", new[] { Wall, Bash });
        var written = Write(full);
        var native = CoreSaveBlock.Remove(written);
        Check(!native.Contains("SKILL_Delvers") && Used(native, Fighter) == 8 && Free(native, Fighter) == 7.0, "tree campaign: without Core the points are free and nothing names the skill");
        var loaded = Load(archive, written);
        Check(Learned(loaded, Fighter).SequenceEqual(new[] { Wall, Bash }) && Used(loaded, Fighter) == 14 && Free(loaded, Fighter) == 1.0
            && Component(loaded, Fighter, 1)["ActiveSkills"]!.AsArray().Count == 2, "tree campaign: saving and loading keep the learned skill and its points");
        Check(CoreSaveStore.Current.TreeSkills().Count == 1 && CoreSaveStore.Current.TreeSkills()[0].Price == 6, "tree campaign: the price paid is still known after loading");

        installed = false;
        var without = Load(archive, written);
        Check(Learned(without, Fighter).SequenceEqual(new[] { Wall }) && Free(without, Fighter) == 7.0, "tree campaign: without the mod the skill is not learned and its points are free");
        var writtenWithout = Write(CoreSaveBlock.Remove(without));
        installed = true;
        var again = Load(archive, writtenWithout);
        Check(Learned(again, Fighter).Contains(Bash) && Free(again, Fighter) == 1.0, "tree campaign: with the mod back the skill is learned again for the old price");

        installed = false;
        Load(archive, written);
        writtenWithout = Write(Save(new[] { Wall }, 13, "\"MainSkillPoint\": 2.0, ", new[] { Wall }));
        installed = true;
        var poor = Load(archive, writtenWithout);
        Check(!Learned(poor, Fighter).Contains(Bash) && Component(poor, Fighter, 1)["ActiveSkills"]!.AsArray().Count == 1,
            "tree campaign: with the points spent meanwhile the skill stays unlearned and out of the active skills");
        Check(Free(poor, Fighter) == 2.0 && Used(poor, Fighter) == 13, "tree campaign: an unlearned skill costs nothing");

        var coreless = Load(archive, native);
        Check(Learned(coreless, Fighter).Contains(Bash) && Free(coreless, Fighter) == 1.0, "tree campaign: a save written without Core gets the skill back from the archive");

        Load(archive, written);
        Write(Save(Array.Empty<string>(), 0, "\"MainSkillPoint\": 15.0, "));
        Check(CoreSaveStore.Current.TreeSkills().Count == 0, "tree campaign: a reset in the game forgets the learned skill");
    }

    static string[] Active(string json) => Component(json, Fighter, 1)["ActiveSkills"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
    static string[] Passive(string json) => Component(json, Fighter, 1)["PassiveSkills"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
    static bool KnownWithoutBash(string key) => key != Bash;

    // A skill that stays out for a while takes none that builds on it down for good.
    static void Waiting()
    {
        const string last = "SKILL_DelversTestLast";
        static string Needs(string key) => key == last ? Throw : Prerequisite(key);
        var kept = new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 8, 0, 0), Entry(Throw, 10, 1, 1), Entry(last, 2, 2, 2) };
        var outcome = new CoreSaveTreeSkills.Outcome();
        var text = Save(Array.Empty<string>(), 0, "\"MainSkillPoint\": 20.0, ");
        Check(CoreSaveTreeSkills.FromNative(text, kept, KnownWithoutBash, Needs, outcome) == text && outcome.Refused.Count == 0 && outcome.Waiting.Count == 2,
            "tree waiting: without the first skill the next two wait and cost nothing");
        var carried = CoreSaveTreeSkills.Carry(new List<CoreSaveTreeSkills.Entry>(), kept, KnownWithoutBash, text, outcome.Waiting);
        Check(carried.Count == 3 && carried[1].Price == 10, "tree waiting: all three stay noted with their prices");

        var archive = Path.Combine(Root, "waiting");
        installed = true;
        Start(archive);
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.NoteTreeSkill(Fighter, Bash, "Shield", 8);
        CoreSaveStore.NoteTreeSkill(Fighter, Throw, "Shield", 10);
        var written = Write(Save(new[] { Bash, Throw }, 18, "\"MainSkillPoint\": 2.0, ", new[] { Bash, Throw }));

        Start(archive);
        CoreSaveStore.KnownKey = KnownWithoutBash;
        var blocked = CoreSaveStore.Remember(written, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        Check(Learned(blocked, Fighter).Length == 0 && Free(blocked, Fighter) == 20.0 && Active(blocked).Length == 0, "tree waiting: neither skill reaches the game while the first is locked");
        var again = Load(archive, Write(CoreSaveBlock.Remove(blocked)));
        Check(Learned(again, Fighter).SequenceEqual(new[] { Bash, Throw }) && Free(again, Fighter) == 2.0 && Used(again, Fighter) == 18 && Active(again).SequenceEqual(new[] { Bash, Throw }),
            "tree waiting: with the first skill back both are learned again, usable and paid once");

        var unpaid = new List<string>();
        var cut = new List<CoreSaveTreeSkills.Entry>();
        var broken = Save(new[] { Bash }, 8, "\"MainSkillPoint\": 1.0, ").Replace("Refactor.StatusComponentSaveData", "Refactor.Other");
        var native = CoreSaveTreeSkills.ToNative(broken, null, Price, cut, unpaid);
        Check(!native.Contains(Bash) && unpaid.Count == 1 && cut.Count == 1 && cut[0].Price == 0 && Used(native, Fighter) == 8,
            "tree waiting: points that cannot go back stay spent, are reported and are not taken a second time");
    }

    // A save whose game part names the skills itself, as after a failed write of Core's data, loaded without the mod.
    static void HeldBack()
    {
        var archive = Path.Combine(Root, "held");
        var raw = Save(new[] { Bash, Wall, Throw }, 26, "\"MainSkillPoint\": 2.0, ", new[] { Bash, Wall, Throw });
        installed = false;
        var without = Load(archive, raw);
        Check(!without.Contains("SKILL_Delvers") && Learned(without, Fighter).SequenceEqual(new[] { Wall }) && Used(without, Fighter) == 26 && Free(without, Fighter) == 2.0,
            "tree held: without the mod no learned skill of it reaches the game, and the points stay spent");
        var noted = CoreSaveStore.Current.TreeSkills();
        Check(noted.Count == 2 && noted[0].Key == Bash && noted[1].Key == Throw && noted[0].Price == 0 && noted[1].Price == 0 && noted[0].Order < noted[1].Order,
            "tree held: Core's data keeps them in their order");
        var written = Write(without);
        installed = true;
        var with = Load(archive, written);
        Check(Learned(with, Fighter).SequenceEqual(new[] { Bash, Wall, Throw }) && Used(with, Fighter) == 26 && Free(with, Fighter) == 2.0
                && Active(with).OrderBy(key => key).SequenceEqual(new[] { Bash, Wall, Throw }.OrderBy(key => key)),
            "tree held: with the mod back they are learned and usable again and paid once");

        var held = new CoreSavePackKeys.Held();
        var mixed = CoreSavePackKeys.HoldUnknown(raw, KnownWithoutBash, held);
        Check(Learned(mixed, Fighter).SequenceEqual(new[] { Wall, Throw }) && held.Learned.Count == 1 && held.Learned[0].Key == Bash, "tree held: a skill the game knows keeps its place");
        held = new CoreSavePackKeys.Held();
        Check(ReferenceEquals(CoreSavePackKeys.HoldUnknown(raw, Installed, held), raw) && !held.Any, "tree held: with the mod there the text is not touched");
        var merged = CoreSaveTreeSkills.AddMissing(new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 7, 3, 0) }, new List<CoreSaveTreeSkills.Entry> { Entry(Bash, 0, 0, 0), Entry(Throw, 0, 1, 1) });
        Check(merged.Count == 2 && merged[0].Price == 0 && merged[0].Order == 3 && merged[1].Key == Throw && merged[1].Order == 4,
            "tree held: a noted skill keeps its place and takes the held price, a held skill comes behind the noted ones");
        foreach (var free in new[] { 9.0, 2.0 }) HeldBackTwice(free);
    }

    // The skill stands in Core's archive with its price, and the next save went out without Core's data: its game part names the
    // skill, and its points are spent there.
    static void HeldBackTwice(double free)
    {
        var archive = Path.Combine(Root, "held-noted-" + (int)free);
        var raw = Save(new[] { Bash, Wall }, 16, FormattableString.Invariant($"\"MainSkillPoint\": {free:0.0}, "), new[] { Bash, Wall });
        installed = true;
        Start(archive);
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.NoteTreeSkill(Fighter, Bash, "Shield", 8);
        Write(raw);
        installed = false;
        var written = Write(Load(archive, raw));
        installed = true;
        var with = Load(archive, written);
        Check(Learned(with, Fighter).SequenceEqual(new[] { Bash, Wall }) && Used(with, Fighter) == 16 && Free(with, Fighter) == free,
            "tree held: a skill Core noted with its price comes back without being paid again, " + (int)free + " points free");
    }

    // A save that went through an older Core has lost the mark of a passive skill, or the whole entry.
    static void Detour()
    {
        var archive = Path.Combine(Root, "detour");
        installed = true;
        Start(archive);
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.NoteTreeSkill(Fighter, Bash, "Shield", 8);
        CoreSaveStore.NoteTreeSkill(Fighter, Stance, "Shield", 8);
        var written = Write(Save(new[] { Bash, Stance }, 16, "\"MainSkillPoint\": 2.0, ", new[] { Bash }, new[] { Stance }));
        foreach (var lost in new[] { "passive", "active", "ownSkills" })
        {
            var data = JsonNode.Parse(CoreSaveBlock.Extract(written)!)!.AsObject();
            if (lost == "ownSkills") data.Remove(lost);
            else foreach (var skill in data["ownSkills"]!.AsArray()) skill!.AsObject().Remove(lost);
            var back = Load(archive, CoreSaveBlock.Append(CoreSaveBlock.Remove(written), data.ToJsonString()));
            Check(Active(back).SequenceEqual(new[] { Bash }) && Passive(back).SequenceEqual(new[] { Stance }) && Free(back, Fighter) == 2.0,
                "tree detour: without " + lost + " each learned skill still comes back where its definition says");
        }
        Check(CoreSaveTreeSkills.Fitted(new List<CoreSaveSkills.Entry>(), Learned(Throw), Definition)[0].AutoUse == "false"
            && CoreSaveTreeSkills.Fitted(new List<CoreSaveSkills.Entry>(), Learned(Bash), Definition)[0].AutoUse == "true"
            && CoreSaveTreeSkills.Fitted(new List<CoreSaveSkills.Entry> { new() { Unit = Fighter, Key = Throw, AutoUse = "true" } }, Learned(Throw), Definition)[0].AutoUse == "true",
            "tree detour: a lost switch for automatic use starts as defined, the player's choice stays");
    }

    static CoreSaveTreeSkills.Outcome Learned(string key)
    {
        var outcome = new CoreSaveTreeSkills.Outcome();
        outcome.Learned.Add(Entry(key, 8, 0, 0));
        return outcome;
    }

    static void Hits()
    {
        Check(SkillHitRules.ResultOf(0, 0) == DelversHitResult.Hit && SkillHitRules.ResultOf(1, 0) == DelversHitResult.Hit && SkillHitRules.ResultOf(2, 0) == DelversHitResult.Blocked,
            "skill hits: a normal and a critical strike hit, a guarded one is blocked");
        Check(SkillHitRules.ResultOf(3, 0) == DelversHitResult.Missed && SkillHitRules.ResultOf(0, 1) == DelversHitResult.Missed && SkillHitRules.ResultOf(4, 0) == DelversHitResult.Immune,
            "skill hits: missed and immune are told apart");
        Check(new[] { 2, 3, 4 }.All(reason => SkillHitRules.ResultOf(0, reason) == DelversHitResult.Immune) && SkillHitRules.ResultOf(0, 5) == null,
            "skill hits: an invulnerable target counts as immune, a strike without data is not reported");

        var registry = new SkillHitRegistry();
        var lease = registry.Register("shield", new[] { Bash, Throw }, new object());
        var other = registry.Register("other", new[] { Bash }, new object());
        Check(registry.All.Length == 2 && registry.All[0].Skills.Contains(Throw) && !registry.All[1].Skills.Contains(Throw), "skill hits: several mods may ask for the same skill");
        lease.Dispose();
        lease.Dispose();
        Check(registry.All.Length == 1 && registry.All[0].Pack == "other", "skill hits: a disposed lease ends only its own reports");
        Check(Throws<ArgumentException>(() => registry.Register("other", Array.Empty<string>(), new object())) && Throws<ArgumentNullException>(() => registry.Register("other", new[] { Bash }, null)),
            "skill hits: a registration names its skills and its handler");
        other.Dispose();

        var basics = new PackHandlerRegistry();
        var told = 0;
        var heard = new List<string>();
        using var broken = basics.Register("broken", new Action<string>(_ => throw new InvalidOperationException()));
        using var sound = basics.Register("sound", new Action<string>(heard.Add));
        for (var i = 0; i < 2; i++)
            foreach (var entry in basics.All) PackHandlerRegistry.Run(entry, "hit" + i, (_, _) => told++);
        Check(told == 1 && heard.SequenceEqual(new[] { "hit0", "hit1" }) && basics.All.All(entry => entry.Skills == null),
            "reports: a handler that fails is told once and never keeps the others from theirs");
        Check(Throws<ArgumentNullException>(() => basics.Register("broken", null)), "reports: a registration needs its handler");
    }

    static void FixedCooldown()
    {
        var skill = Skill();
        (skill.FixedCooldown, skill.Cooldown) = (true, 0f);
        Check(TreeSkillRules.Problem(skill) != null, "fixed cooldown: it needs its seconds");
        Check(FixedCooldownRules.Start(600f, false) == 600f && FixedCooldownRules.Start(600f, true) == 0f, "fixed cooldown: starts in full, nothing adds to a running one");
        var rules = new FixedCooldownRules();
        Check(rules.Take("a", 7, 30f) == FixedCooldownRules.Step && rules.Take("a", 7, FixedCooldownRules.Step) == 0f && rules.Take("b", 7, 1f) == FixedCooldownRules.Step
            && rules.Take("a", 8, 1f) == FixedCooldownRules.Step && rules.Take("a", 9, -5f) == 0f, "fixed cooldown: one step of the game per tick and character, whoever takes time off");
        var left = 600.0;
        var ticks = 0;
        for (; left > 0.0005; ticks++) left -= rules.Take("c", ticks, FixedCooldownRules.Step);
        Check(ticks == 36000, "fixed cooldown: ten minutes are ten minutes");

        var fixedSkill = Skill();
        fixedSkill.FixedCooldown = true;
        var unit = Guid.NewGuid();
        var outcome = new CoreSaveTreeSkills.Outcome();
        outcome.Refused.Add(CoreSavePackKeys.IdOf(unit, Bash));
        var own = new List<CoreSaveSkills.Entry> { new() { Unit = unit, Key = Bash, Active = true, AutoUse = "true", Cooldown = "300.0" } };
        var kept = CoreSaveTreeSkills.Fitted(own, outcome, _ => fixedSkill);
        Check(kept.Count == 1 && kept[0].Cooldown == "300.0" && !kept[0].Active && kept[0].AutoUse == null && CoreSaveTreeSkills.Fitted(own, outcome, _ => Skill()).Count == 0,
            "fixed cooldown: a skill given up keeps the rest of it, any other skill's ends");
    }

    static DelversEffect Shielded(string key = "AFFECTER_DelversTestShielded") => new()
    {
        Key = key, Positive = true, DamageTakenFactor = 0.7f, Values = new[] { 30f },
        Names = new Dictionary<string, string> { ["en"] = "Shielded" }, Descriptions = new Dictionary<string, string> { ["en"] = "Takes {0}% less damage." }
    };

    static void Effects()
    {
        bool Refused(Action<DelversEffect> change)
        {
            var effect = Shielded();
            change(effect);
            return PackEffectRules.Problem(effect) != null;
        }
        Check(PackEffectRules.Problem(Shielded()) == null, "effects: a complete definition is accepted");
        Check(Refused(e => e.Key = "AFFECTER_Shielded") && Refused(e => e.Key = "AFFECTER_DelversCoreShielded") && Refused(e => e.Key = "AFFECTER_Delvers")
            && Refused(e => e.Key = "AFFECTER_DelversTest_Shielded") && Refused(e => e.Key = null), "effects: the key carries the mods' prefix, never Core's, and one name");
        Check(Refused(e => e.MaxStack = 0) && Refused(e => e.DamageTakenFactor = -0.1f) && Refused(e => e.DamageTakenFactor = float.NaN) && Refused(e => e.Names = null)
            && Refused(e => e.Descriptions = new Dictionary<string, string>()), "effects: stacks, factor and the English texts are checked");
        Check(Math.Abs(PackEffectRules.Under(100f, new[] { 0.7f, 0.3f }) - 21f) < 0.001f && PackEffectRules.Under(100f, Array.Empty<float>()) == 100f,
            "effects: two of them multiply what is left of the damage, none changes nothing");
        Check(CoreSavePackKeys.IsPackEffect(Shielded().Key), "effects: the game's part of a save never holds one");

        Check(Refused(e => e.StatsPerStack = new Dictionary<string, float> { [" "] = 1f }) && Refused(e => e.StatsPerStack = new Dictionary<string, float> { ["PhysicalResistance"] = float.NaN })
                && PackEffectRules.StatText("PhysicalResistance", -20f) == "PhysicalResistance_-20" && PackEffectRules.StatText("AttackSpeed", 1.5f) == "AttackSpeed_1.5",
            "effects: a stat change needs a name and a number and is written as in the game's table");
        Check(Refused(e => e.HealTakenFactor = -1f) && Refused(e => e.HealTakenFactor = float.PositiveInfinity), "effects: the heal factor is checked");

        var registry = new PackEffectRegistry();
        var own = Shielded();
        var lease = registry.Register("test", own);
        own.DamageTakenFactor = 0f;
        Check(registry.TryGet(own.Key, out var entry) && entry.Effect.DamageTakenFactor == 0.7f, "effects: a later change of the mod's object changes nothing");
        Check(Throws<InvalidOperationException>(() => registry.Register("other", Shielded())), "effects: a key belongs to one mod");
        lease.Dispose();
        Check(!registry.TryGet(own.Key, out _), "effects: a disposed lease ends the registration");
    }
}
