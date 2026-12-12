using System.Text.Json;
using DungeonSettlersDelvers.Core;
using static TestKit;

// The other Delvers packs' keys in a save (Frieren): never in the game's part, kept in Core's block and archive, back while the
// game knows them: one unknown effect empties the unit's effect list on load, and saving then loses it for good.
internal static class PackSaveKeysSection
{
    const string Archmage = "AFFECTER_DelversElfArchmage";
    const string Booklover = "AFFECTER_DelversBooklover";
    const string Mood = "AFFECTER_DelversBookloverMood";
    const string Zoltraak = "SKILL_DelversZoltraak";

    static readonly Guid Campaign = Guid.Parse("b334aca1-43d8-4103-b647-7f8e3916d816");
    static readonly Guid Frieren = Guid.Parse("92f54e91-1575-4f33-bf86-fd395d3d330d");
    static readonly Guid Other = Guid.Parse("59c784de-e519-4793-a53e-322c60afd70b");
    static readonly string SaveRoot = Path.Combine(Path.GetTempPath(), "delvers-pack-test-" + Guid.NewGuid().ToString("N"), "Saves");
    static readonly string SavePath = Path.Combine(SaveRoot, "Clan_AutoSave_1.json");

    internal static void Run()
    {
        var host = new TestDelversHost("pack-save-keys");
        DelversHost.Bind(host);
        try
        {
            Rules();
            EffectsRoundTrip();
            SkillsWait();
            CandidatesAndRecords();
            ArchiveBeforeFirstBind();
            KnownButNotPlaced();
            LoadAndSaveWithoutFrieren(host);
            OlderSaveWithoutFrieren(host);
        }
        finally
        {
            CoreSaveStore.ResetLifecycle();
            DelversHost.Unbind(host);
            var root = Path.GetDirectoryName(SaveRoot);
            if (root != null && Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    static string Holder(string key, double duration = 0.0)
        => "{\n                \"Key\": \"" + key + "\",\n                \"Stack\": 1,\n                \"Duration\": " + duration.ToString("0.0###", System.Globalization.CultureInfo.InvariantCulture)
            + ",\n                \"InitialDuration\": 0.0\n              }";

    static string Unit(Guid unit, IEnumerable<string> holders, IEnumerable<string> skills)
        => "\"" + unit + "\": [\n        {\n          \"Type\": 1,\n          \"Data\": {\n            \"$type\": \"Refactor.EntityInfoComponentSaveData, Assembly-CSharp\",\n            \"Faction\": 1\n          }\n        },\n"
            + "        {\n          \"Type\": 3,\n          \"Data\": {\n            \"$type\": \"Refactor.AffecterComponentSaveData, Assembly-CSharp\",\n            \"AffecterHolders\": [\n              "
            + string.Join(",\n              ", holders) + "\n            ]\n          }\n        },\n"
            + "        {\n          \"Type\": 5,\n          \"Data\": {\n            \"$type\": \"Refactor.SkillComponentSaveData, Assembly-CSharp\",\n            \"ActiveSkills\": ["
            + string.Join(", ", skills.Select(s => "\"" + s + "\"")) + "],\n            \"Cooldowns\": {},\n            \"SkillDurations\": {},\n            \"AutoUse\": {"
            + string.Join(", ", skills.Select(s => "\"" + s + "\": true")) + "}\n          }\n        }\n      ]";

    // A campaign save as the game writes it: Frieren with her traits and Zoltraak, a second unit without pack keys.
    static string Save(bool withFrieren)
    {
        var holders = new List<string> { Holder("AFFECTER_Elf") };
        var skills = new List<string> { "SKILL_FireMissile" };
        if (withFrieren)
        {
            holders.AddRange(new[] { Holder(Archmage), Holder(Booklover), Holder(Mood, 42.5) });
            skills.Add(Zoltraak);
        }
        holders.Add(Holder("AFFECTER_BlessOfWorldTree"));
        var slots = withFrieren ? "\"SKILL_FireMissile\", \"" + Zoltraak + "\", \"\"" : "\"SKILL_FireMissile\", \"\", \"\"";
        return "{\n  \"CampaignGuid\": \"" + Campaign + "\",\n  \"EntityContainerSaveData\": {\n    \"Components\": {\n      "
            + Unit(Frieren, holders, skills) + ",\n      " + Unit(Other, new[] { Holder("AFFECTER_Lycan") }, new[] { "SKILL_SweepingCleave" })
            + "\n    }\n  },\n  \"Slots\": {\"" + Frieren + "\": {\"QuickSlots\": [" + slots + "]}},\n"
            + Candidates(withFrieren) + Records
            + "  \"CampaignSaveHeader\": {\"SaveName\": \"Clan_AutoSave_1\"}\n}";
    }

    // The recruit candidates as the game writes them: Booklover is one of the individual traits an ordinary candidate rolls.
    static string Candidates(bool withFrieren)
        => "  \"ClanSaveData\": {\n    \"AvailableRecruitCandidates\": [\n"
            + "      {\n        \"Level\": 2,\n        \"UnitProfileKey\": \"UNITVISUAL_LizardMan_7\",\n        \"NameTextKey\": \"TEXTKEY_PLAYERNAME_LizardMan_Male_20\",\n"
            + "        \"BackgroundTrait\": \"AFFECTER_Hunter\",\n        \"IndividualTraits\": [\n          \"AFFECTER_Shooter\"\n        ],\n        \"InscriptionsTraits\": []\n      },\n"
            + "      {\n        \"Level\": 1,\n        \"UnitProfileKey\": \"UNITVISUAL_LycanFemale_0\",\n        \"NameTextKey\": \"TEXTKEY_PLAYERNAME_Lycan_Female_3\",\n"
            + "        \"BackgroundTrait\": \"AFFECTER_Miner\",\n        \"IndividualTraits\": [\n          \"AFFECTER_Blessed\",\n"
            + (withFrieren ? "          \"" + Booklover + "\",\n" : "") + "          \"AFFECTER_Curious\"\n        ],\n        \"InscriptionsTraits\": []\n      }\n"
            + "    ]\n  },\n";

    // The game's records with Core's forest bandits among them.
    const string Records = "  \"ReportSaveData\": {\n    \"InGameRecordData\": {\n      \"States\": [\n        \"npc.dead.UNIT_Goblin\",\n"
        + "        \"npc.dead.UNIT_DelversCoreForestBanditArcher\"\n      ],\n      \"Times\": {\n        \"dungeon.clear.VeilSilence.1\": 790717\n      },\n"
        + "      \"Counts\": {\n        \"unit.killed.UNIT_Goblin\": 3,\n        \"unit.killed.UNIT_DelversCoreForestBanditArcher\": 2\n      }\n    }\n  },\n";

    // The first load after the game's start: the game reads the save's text before Core binds any campaign. A save written
    // without Core then gets its pack keys from the archive already on that read, because Core finds the archive at its start.
    static void ArchiveBeforeFirstBind()
    {
        var archive = Path.Combine(Path.GetDirectoryName(SaveRoot)!, "archive-first");
        Directory.CreateDirectory(SaveRoot);
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => true;
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.SaveStarted();
        var withoutCore = CoreSaveBlock.Remove(CoreSaveStore.Decorate(SavePath + ".tmp", Save(true)));
        CoreSaveStore.SaveEnded();

        // A fresh start without the archive found: the first read gives nothing back.
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.KnownKey = key => true;
        var unread = CoreSaveStore.Remember(withoutCore, SavePath);
        // A fresh start with the archive found at Core's start: the first read, before any bind, gives everything back.
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => true;
        var read = CoreSaveStore.Remember(withoutCore, SavePath);
        Check(!Mentions(unread) && HolderKeys(read, Frieren).Contains(Mood) && CoreSaveStore.Current == null,
            "pack rule: a save written without Core gets its pack keys from the archive on its first read, before any campaign is bound");
        var start = SourceTree.Current.Files(SourceFolders.Core).FirstOrDefault(file => file.Name == "DelversCoreRuntimeLifecycle.cs")?.Code ?? "";
        var known = start.IndexOf("CoreSaveStore.KnownKey = CoreSaveKnownKeys.Known;", StringComparison.Ordinal);
        var ensure = start.IndexOf("CoreSavePaths.EnsureArchive();", StringComparison.Ordinal);
        Check(known > 0 && ensure > known,
            "pack rule: Core finds its archive at its start, so the game's first read of a save already has it");
        CoreSaveStore.ForgetArchive(Campaign);
    }

    // A known key the read could not put back (here: the game wrote Frieren's effect list in a shape the pattern misses) waits and is
    // carried in Core's block, never dropped; only an entry put back and then given up in the game is dropped.
    static void KnownButNotPlaced()
    {
        Directory.CreateDirectory(SaveRoot);
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.KnownKey = key => true;
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.SaveStarted();
        var first = CoreSaveStore.Decorate(SavePath + ".tmp", Save(true));
        CoreSaveStore.SaveEnded();
        const string Shape = "\"$type\": \"Refactor.AffecterComponentSaveData, Assembly-CSharp\",\n";
        var at = first.IndexOf(Shape, StringComparison.Ordinal);
        var odd = first.Substring(0, at + Shape.Length) + "            \"Version\": 2,\n" + first.Substring(at + Shape.Length);

        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.KnownKey = key => true;
        var read = CoreSaveStore.Remember(odd, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        CoreSaveStore.SaveStarted();
        var written = CoreSaveStore.Decorate(SavePath + ".tmp", CoreSaveBlock.Remove(read));
        CoreSaveStore.SaveEnded();
        var kept = CoreSaveData.Parse(CoreSaveBlock.Extract(written), Campaign);
        Check(!HolderKeys(read, Frieren).Contains(Archmage) && kept != null && kept.PackEffects().Count == 3,
            "pack rule: a known key the read found no place for waits and is carried in Core's block, never dropped");

        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.KnownKey = key => true;
        var back = CoreSaveStore.Remember(first, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        var ended = CoreSaveBlock.Remove(back);
        var moodAt = ended.IndexOf("\"" + Mood + "\"", StringComparison.Ordinal);
        var moodOpen = ended.LastIndexOf('{', moodAt);
        var moodClose = ended.IndexOf('}', moodAt) + 1;
        var moodComma = ended.LastIndexOf(',', moodOpen);
        ended = ended.Substring(0, moodComma) + ended.Substring(moodClose);
        CoreSaveStore.SaveStarted();
        var after = CoreSaveStore.Decorate(SavePath + ".tmp", ended);
        CoreSaveStore.SaveEnded();
        var left = CoreSaveData.Parse(CoreSaveBlock.Extract(after), Campaign);
        Check(HolderKeys(back, Frieren).Contains(Mood) && !ended.Contains(Mood) && left != null && left.PackEffects().Count == 2
                && left.PackEffects().All(e => e.Key != Mood),
            "pack rule: an effect put back and then ended in the game is dropped from Core's block");
        CoreSaveStore.ResetLifecycle();
    }

    static List<string> CandidateTraits(string json, int index)
        => JsonDocument.Parse(json).RootElement.GetProperty("ClanSaveData").GetProperty("AvailableRecruitCandidates")[index]
            .GetProperty("IndividualTraits").EnumerateArray().Select(t => t.GetString()).ToList();

    static void CandidatesAndRecords()
    {
        var save = Save(true);
        var cut = new List<CoreSaveCandidates.Entry>();
        var native = CoreSaveCandidates.ToNative(save, cut);
        Check(cut.Count == 1 && cut[0].Index == 1 && cut[0].Slot == 1 && cut[0].Profile == "UNITVISUAL_LycanFemale_0"
                && CandidateTraits(native, 1).SequenceEqual(new[] { "AFFECTER_Blessed", "AFFECTER_Curious" })
                && CandidateTraits(native, 0).SequenceEqual(new[] { "AFFECTER_Shooter" }) && HolderKeys(native, Frieren).Contains(Booklover),
            "candidate traits: Booklover leaves an ordinary candidate's traits, every other trait and candidate stays");
        var waiting = new List<CoreSaveCandidates.Entry>();
        var without = CoreSaveCandidates.FromNative(native, cut, key => false, out var none, waiting);
        var back = CoreSaveCandidates.FromNative(native, cut, key => true, out var count, null);
        var twice = CoreSaveCandidates.FromNative(back, cut, key => true, out var again, null);
        Check(without == native && none == 0 && waiting.Count == 1 && count == 1 && again == 0 && twice == back
                && CandidateTraits(back, 1).SequenceEqual(new[] { "AFFECTER_Blessed", Booklover, "AFFECTER_Curious" }),
            "candidate traits: without Frieren it waits, with Frieren it is back at its place, never twice");
        var rolled = native.Replace("TEXTKEY_PLAYERNAME_Lycan_Female_3", "TEXTKEY_PLAYERNAME_Lycan_Female_9");
        Check(CoreSaveCandidates.FromNative(rolled, cut, key => true, out var gone, null) == rolled && gone == 0
                && CoreSaveCandidates.Carry(new List<CoreSaveCandidates.Entry>(), cut, key => false, rolled).Count == 0
                && CoreSaveCandidates.Carry(new List<CoreSaveCandidates.Entry>(), cut, key => false, native).Count == 1,
            "candidate traits: a candidate list rolled anew drops the kept trait; a waiting one stays while its candidate does");

        var records = new List<CoreSaveRecords.Entry>();
        var clean = CoreSaveRecords.ToNative(save, records);
        var root = JsonDocument.Parse(clean).RootElement.GetProperty("ReportSaveData").GetProperty("InGameRecordData");
        Check(records.Count == 2 && !clean.Contains("UNIT_DelversCore") && clean.Contains("\"unit.killed.UNIT_Goblin\": 3")
                && root.GetProperty("States").GetArrayLength() == 1 && root.GetProperty("Times").EnumerateObject().Count() == 1
                && records.Any(r => r.List == "Counts" && r.Value == "2") && records.Any(r => r.List == "States" && r.Value == null),
            "records: the game's records of Core's bandits leave its lists and counters, every other record stays");
        var restored = CoreSaveRecords.FromNative(clean, records, out var entries);
        var restoredAgain = CoreSaveRecords.FromNative(restored, records, out var more);
        Check(entries == 2 && more == 0 && restoredAgain == restored && restored.Contains("\"unit.killed.UNIT_DelversCoreForestBanditArcher\": 2")
                && restored.Contains("\"npc.dead.UNIT_DelversCoreForestBanditArcher\"") && JsonDocument.Parse(restored) != null
                && ReferenceEquals(CoreSaveRecords.ToNative(clean, new List<CoreSaveRecords.Entry>()), clean),
            "records: they come back with their counts, never twice; a text without them is written unchanged");
    }

    static List<string> HolderKeys(string json, Guid unit)
    {
        var components = JsonDocument.Parse(json).RootElement.GetProperty("EntityContainerSaveData").GetProperty("Components").GetProperty(unit.ToString());
        foreach (var component in components.EnumerateArray())
            if (component.GetProperty("Type").GetInt32() == 3)
                return component.GetProperty("Data").GetProperty("AffecterHolders").EnumerateArray().Select(h => h.GetProperty("Key").GetString()).ToList();
        return new List<string>();
    }

    static bool Mentions(string json) => json.Contains("AFFECTER_DelversElf") || json.Contains(Booklover) || json.Contains(Zoltraak);

    static void Rules()
    {
        Check(CoreSavePackKeys.IsPackEffect(Archmage) && CoreSavePackKeys.IsPackEffect(Booklover) && CoreSavePackKeys.IsPackEffect(Mood)
                && CoreSavePackKeys.IsPackEffect("AFFECTER_DelversZoltraakBreak") && !CoreSavePackKeys.IsPackEffect(CoreSaveEffects.Prefix + "RevivalSickness")
                && !CoreSavePackKeys.IsPackEffect("AFFECTER_Elf") && !CoreSavePackKeys.IsPackEffect(null),
            "pack keys: Frieren's effects are a pack's, Core's own and the game's are not");
        Check(CoreSavePackKeys.IsPackSkill(Zoltraak) && CoreSaveSkills.IsOwn(Zoltraak) && !CoreSavePackKeys.IsPackSkill(LifebloomRules.SkillKey)
                && !CoreSavePackKeys.IsPackSkill(BanditSerratedRules.SkillKey) && !CoreSavePackKeys.IsPackSkill("SKILL_FireMissile")
                && CoreSavePackKeys.MentionsPackSkill("[\"" + Zoltraak + "\"]") && !CoreSavePackKeys.MentionsPackSkill("[\"" + BanditSerratedRules.SkillKey + "\"]"),
            "pack keys: Zoltraak is kept like Core's skills; Core's own skills keep their own way");
    }

    static void EffectsRoundTrip()
    {
        var save = Save(true);
        var cut = new List<CoreSavePackEffects.Entry>();
        var native = CoreSavePackEffects.ToNative(save, cut);
        var keys = HolderKeys(native, Frieren);
        Check(cut.Count == 3 && cut.All(e => e.Unit == Frieren) && keys.SequenceEqual(new[] { "AFFECTER_Elf", "AFFECTER_BlessOfWorldTree" })
                && HolderKeys(native, Other).SequenceEqual(new[] { "AFFECTER_Lycan" }) && !native.Contains("AFFECTER_DelversElf"),
            "pack effects: Frieren's three traits leave her effect list, every other effect and unit stays");
        var plain = Save(false);
        Check(ReferenceEquals(CoreSavePackEffects.ToNative(plain, new List<CoreSavePackEffects.Entry>()), plain),
            "pack effects: a save without pack effects is written unchanged");
        var waiting = new List<CoreSavePackEffects.Entry>();
        var unknown = CoreSavePackEffects.FromNative(native, cut, key => false, out var none, waiting);
        Check(unknown == native && none == 0 && waiting.Count == 3,
            "pack effects: without the pack nothing goes back, the three wait");
        var restored = CoreSavePackEffects.FromNative(native, cut, key => true, out var units, null);
        var again = CoreSavePackEffects.FromNative(restored, cut, key => true, out var twice, null);
        Check(units == 1 && HolderKeys(restored, Frieren).SequenceEqual(new[] { "AFFECTER_Elf", "AFFECTER_BlessOfWorldTree", Archmage, Booklover, Mood })
                && restored.Contains("\"Duration\": 42.5") && again == restored && twice == 0,
            "pack effects: with the pack each trait comes back with its values, never twice");
    }

    static void SkillsWait()
    {
        var cut = new List<CoreSaveSkills.Entry>();
        var native = CoreSaveSkills.ToNative(Save(true), cut);
        var entry = cut.SingleOrDefault();
        var waiting = new List<CoreSaveSkills.Entry>();
        var without = CoreSaveSkills.FromNative(native, cut, key => key != Zoltraak, out var none, waiting);
        var with = CoreSaveSkills.FromNative(native, cut, key => true, out var units, null);
        Check(entry != null && entry.Key == Zoltraak && entry.Active && entry.QuickSlot == 1 && !native.Contains(Zoltraak)
                && without == native && none == 0 && waiting.Count == 1 && units == 1 && with.Contains("\"" + Zoltraak + "\"")
                && JsonDocument.Parse(with).RootElement.GetProperty("Slots").GetProperty(Frieren.ToString()).GetProperty("QuickSlots")[1].GetString() == Zoltraak,
            "pack skills: Zoltraak leaves the save, waits without the pack and comes back to its quick slot with it");
        var carried = CoreSaveSkills.Carry(new List<CoreSaveSkills.Entry>(), cut, key => false, native);
        var dropped = CoreSaveSkills.Carry(new List<CoreSaveSkills.Entry>(), cut, key => true, native);
        var gone = CoreSaveSkills.Carry(new List<CoreSaveSkills.Entry>(), cut, key => false, native.Replace(Frieren.ToString(), Guid.NewGuid().ToString()));
        Check(carried.Count == 1 && dropped.Count == 0 && gone.Count == 0,
            "pack skills: a waiting skill stays in Core's data while its unit is there; one the game knows and lost is dropped");
    }

    // The rule a campaign saved with Frieren, then loaded and saved without Frieren and without Core, and loaded
    // with Frieren again, gives Frieren her traits and Zoltraak back.
    static void LoadAndSaveWithoutFrieren(TestDelversHost host)
    {
        var archive = Path.Combine(Path.GetDirectoryName(SaveRoot)!, "archive");
        Directory.CreateDirectory(SaveRoot);
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => true;
        // 1. Saved with Core and Frieren.
        CoreSaveStore.BeginNewCampaign(Campaign);
        CoreSaveStore.SaveStarted();
        var first = CoreSaveStore.Decorate(SavePath + ".tmp", Save(true));
        CoreSaveStore.SaveEnded();
        var firstGame = CoreSaveBlock.Remove(first);
        Check(!Mentions(firstGame) && CoreSaveBlock.Extract(first)!.Contains("packEffects") && File.Exists(CoreSaveStore.ArchivePath(Campaign)),
            "pack rule: saved with Frieren, the game's part holds none of her keys; block and archive hold them");

        // 2. Loaded with Core but without Frieren: nothing of hers goes back, the game reads a clean text; saved again, the block keeps them.
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => !key.StartsWith("AFFECTER_Delvers", StringComparison.Ordinal) && !key.StartsWith("SKILL_DelversZ", StringComparison.Ordinal);
        var readWithout = CoreSaveStore.Remember(first, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        Check(!Mentions(CoreSaveBlock.Remove(readWithout)), "pack rule: loaded without Frieren, the game reads none of her keys");
        CoreSaveStore.SaveStarted();
        var second = CoreSaveStore.Decorate(SavePath + ".tmp", CoreSaveBlock.Remove(readWithout));
        CoreSaveStore.SaveEnded();
        var kept = CoreSaveData.Parse(CoreSaveBlock.Extract(second), Campaign);
        Check(kept != null && kept.PackEffects().Count == 3 && kept.OwnedSkills().Any(s => s.Key == Zoltraak),
            "pack rule: saved without Frieren, Core's block keeps her traits and Zoltraak");

        // 3. Saved by the game without Core at all: the block is gone, only the archive has them.
        var third = CoreSaveBlock.Remove(second);

        // 4. Loaded with Core and Frieren again: the archive gives everything back.
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => true;
        var back = CoreSaveStore.Remember(third, SavePath);
        Check(HolderKeys(back, Frieren).SequenceEqual(new[] { "AFFECTER_Elf", "AFFECTER_BlessOfWorldTree", Archmage, Booklover, Mood })
                && JsonDocument.Parse(back).RootElement.GetProperty("Slots").GetProperty(Frieren.ToString()).GetProperty("QuickSlots")[1].GetString() == Zoltraak
                && host.AllMessages.Any(m => m.Contains("CORE_SAVE_PACK_EFFECTS_RESTORED source=archive"))
                && CandidateTraits(back, 1).SequenceEqual(new[] { "AFFECTER_Blessed", Booklover, "AFFECTER_Curious" })
                && back.Contains("\"unit.killed.UNIT_DelversCoreForestBanditArcher\": 2"),
            "pack rule: loaded with Frieren after saves without her and without Core, she has her traits and Zoltraak again, the candidate its Booklover, the records Core's bandits");
        CoreSaveStore.ForgetArchive(Campaign);
    }

    // A save as Core wrote it up to 0.5.2 (Frieren's keys in the game's part) loaded with Core but without Frieren: the game
    // reads none of her keys, the load stays whole and the save is allowed; Core's block keeps them, and a load with Frieren
    // gives them back.
    static void OlderSaveWithoutFrieren(TestDelversHost host)
    {
        var archive = Path.Combine(Path.GetDirectoryName(SaveRoot)!, "archive-older");
        Directory.CreateDirectory(SaveRoot);
        var older = CoreSaveBlock.Append(Save(true), CoreSaveData.Create(Campaign).Serialize());
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => !key.StartsWith("AFFECTER_Delvers", StringComparison.Ordinal) && !key.StartsWith("SKILL_DelversZ", StringComparison.Ordinal);
        var read = CoreSaveStore.Remember(older, SavePath);
        var game = CoreSaveBlock.Remove(read);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        Check(!Mentions(game) && HolderKeys(game, Frieren).SequenceEqual(new[] { "AFFECTER_Elf", "AFFECTER_BlessOfWorldTree" })
                && JsonDocument.Parse(read) != null && CoreSaveStore.Current.PackEffects().Count == 3
                && CoreSaveStore.Current.OwnedSkills().Any(s => s.Key == Zoltraak)
                && host.AllMessages.Any(m => m.Contains("CORE_SAVE_PACK_KEYS_HELD skills=1 effects=3 candidateTraits=1")),
            "pack rule: an older save loaded without Frieren gives the game none of her keys, Core's data holds them");
        CoreSaveStore.SaveStarted();
        var written = CoreSaveStore.Decorate(SavePath + ".tmp", game);
        CoreSaveStore.SaveEnded();
        var kept = CoreSaveData.Parse(CoreSaveBlock.Extract(written), Campaign);
        Check(!Mentions(CoreSaveBlock.Remove(written)) && kept != null && kept.PackEffects().Count == 3 && kept.OwnedSkills().Any(s => s.Key == Zoltraak)
                && kept.CandidateTraits().Count == 1 && kept.Records().Count == 2 && !CoreSaveBlock.Remove(written).Contains("UNIT_DelversCore"),
            "pack rule: saved again without Frieren, her traits, Zoltraak, the candidate's Booklover and the bandits' records stay in Core's block");
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(archive);
        CoreSaveStore.KnownKey = key => true;
        var back = CoreSaveBlock.Remove(CoreSaveStore.Remember(written, SavePath));
        Check(HolderKeys(back, Frieren).SequenceEqual(new[] { "AFFECTER_Elf", "AFFECTER_BlessOfWorldTree", Archmage, Booklover, Mood })
                && back.Contains("\"Duration\": 42.5") && back.Split("\"" + Zoltraak + "\"").Length - 1 == 3
                && CandidateTraits(back, 1).SequenceEqual(new[] { "AFFECTER_Blessed", Booklover, "AFFECTER_Curious" }),
            "pack rule: loaded with Frieren again, the older save's traits and Zoltraak are back with their values");
        CoreSaveStore.ForgetArchive(Campaign);
    }
}
