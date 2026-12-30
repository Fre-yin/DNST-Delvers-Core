using System.Text.RegularExpressions;
using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class GameVersionSection
{
    private const string OpenSignature = "System.Void(System.Int32 speed)";
    private static readonly Dictionary<string, string> Sizes = new() { ["Small"] = "0", ["Large"] = "1", ["Max"] = "2" };
    private static readonly string Sample = "build AB12\nunity 1.2.3\n[Core]\nP Game|A.Door|Open|" + GameBaselineFile.Short(OpenSignature + "!") + "|7\nN Game|A.Door|Close|"
        + GameBaselineFile.Short("System.Void()") + "\nS Game|A.Door/Turn|0123456789ABCDEF|3\nT Game|A.Key\nE Game|A.Colour|Red=0,Blue=1\nH Game|A.Size|1|"
        + GameBaselineFile.ChecksumOf(Sizes, 1) + "\n";

    internal static void Run()
    {
        Baseline();
        Differences();
        Shipped();
        Running();
        SavesCounted();
        var host = new TestDelversHost("game-version");
        DelversHost.Bind(host);
        var root = Path.Combine(Path.GetTempPath(), "delvers-game-version-" + Guid.NewGuid().ToString("N"));
        try { Backups(root); NoticeTurn(root); }
        finally
        {
            GameVersionBackup.Use(null);
            DelversHost.Unbind(host);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void Baseline()
    {
        var file = GameBaselineFile.Parse(Sample.Replace("\n", "\r\n"));
        var section = file.Sections["Core"];
        Check(file.Build == "AB12" && section.Members.Count == 2 && section.Members[0].Patched && !section.Members[1].Patched
                && section.Members[0].Type == "A.Door" && section.Members[0].Name == "Open" && section.Enums[0].Values["Blue"] == "1"
                && file.Unity == "1.2.3" && section.Members[0].Calls == 7 && section.Routines[0].Calls == 3 && section.Types[0].Type == "A.Key"
                && section.Enums[1].Highest == 1 && section.Count == 7 && file.SectionFor("Core.BepInEx") == section && file.SectionFor("Other") == null,
            "game baseline: build, patched and looked up methods and enum numbers are read, with either line ending");
        Check(Fails("") && Fails("build X\n") && Fails("[Core]\n") && Fails(Sample + "P Game|A.Door\n") && Fails(Sample + "E Game|A.Colour|Red\n")
                && Fails("build X\nP Game|A|B|C\n") && Fails(Sample + "? something\n")
                && Fails(Sample + "H Game|A.Size|x|0123456789ABCDEF\n") && Fails(Sample + "S Game|A.Door|1\n") && Fails(Sample.Replace("unity 1.2.3\n", "")),
            "game baseline: an empty or damaged list is an error, never a shorter list");
    }

    private static void Differences()
    {
        var section = GameBaselineFile.Parse(Sample).Sections["Core"];
        var colour = section.Enums[0];
        Check(!GameBaselineFile.Moved(colour, new Dictionary<string, string> { ["Red"] = "0", ["Blue"] = "1", ["Green"] = "2" }).Any(),
            "game baseline: a new enum value at the end is fine");
        Check(GameBaselineFile.Moved(colour, new Dictionary<string, string> { ["Red"] = "0", ["Green"] = "1", ["Blue"] = "2" })
                .SequenceEqual(new[] { "A.Colour.Blue was 1, is 2" })
                && GameBaselineFile.Moved(colour, new Dictionary<string, string> { ["Red"] = "0" }).SequenceEqual(new[] { "A.Colour.Blue is gone" }),
            "game baseline: a moved and a vanished enum value are named");
        var size = section.Enums[1];
        Check(!GameBaselineFile.Moved(size, new Dictionary<string, string> { ["Small"] = "0", ["Large"] = "1", ["Huge"] = "2", ["Max"] = "3" }).Any(),
            "game baseline: an enum used as a whole may grow at the end");
        Check(GameBaselineFile.Moved(size, new Dictionary<string, string> { ["Small"] = "0", ["Medium"] = "1", ["Large"] = "2", ["Max"] = "3" }).Count() == 1
                && GameBaselineFile.Moved(size, new Dictionary<string, string> { ["Tiny"] = "0", ["Large"] = "1", ["Max"] = "2" }).Count() == 1
                && GameBaselineFile.Moved(size, new Dictionary<string, string>()).Count() == 1,
            "game baseline: in an enum used as a whole a value moved, renamed or gone is a difference");
        var data = GameBaselineFile.Parse(Sample + "R Game|A.Door|Save|" + GameBaselineFile.Short("System.Void()!") + "|4\nD Game|A.DoorData|0123456789ABCDEF\n").Sections["Core"];
        Check(data.Members[^1].Patched && data.Members[^1].Replaced && !data.Members[0].Replaced && data.Routines[^1].Type == "A.DoorData"
                && data.Routines[^1].Calls == GameBaselineFile.NoSteps,
            "game baseline: a method our patch replaces and the types it copies are read");
        var free = GameBaselineFile.Parse(Sample + "F Game|A.Size|90|99\n").Sections["Core"].Enums[2];
        Check(!GameBaselineFile.Moved(free, new Dictionary<string, string> { ["Small"] = "0", ["Large"] = "89", ["Max"] = "90" }).Any()
                && GameBaselineFile.Moved(free, new Dictionary<string, string> { ["Small"] = "0", ["Large"] = "90" }).Single().StartsWith("A.Size.Large is 90", StringComparison.Ordinal)
                && GameBaselineFile.Moved(free, new Dictionary<string, string>()).Any() && Fails(Sample + "F Game|A.Size|9|1\n"),
            "game baseline: a number our mods add to an enum must stay free");
        var open = section.Members[0];
        const string same = OpenSignature;
        Check(GameBaselineFile.Changed(open, 1, new[] { same + "!" }) == null
                && GameBaselineFile.Changed(open, 1, Array.Empty<string>()) == "A.Door.Open is gone"
                && GameBaselineFile.Changed(open, 1, new[] { "System.Void(System.Single speed)!" }).EndsWith("has another signature, found System.Void(System.Single speed)!", StringComparison.Ordinal)
                && GameBaselineFile.Changed(open, 1, new[] { same, "System.Void()" }) != null,
            "game baseline: a method that is gone, has other parameters or got a second one of its name is named");
        Check(GameBaselineFile.Changed(section.Members[1], 1, new[] { "System.Void()", "System.Void(System.Int32 a)" }) == null,
            "game baseline: a method that already had others of its name may get more");
        Check(GameBaselineFile.Plain("<Open>b__0") == "_Open_b__0" && GameBaselineFile.Plain(".ctor") == "_ctor" && GameBaselineFile.Plain(null) == "",
            "game baseline: a game name is spelled the way the interop DLLs spell it");
    }

    private static void Shipped()
    {
        var core = Path.Combine(SourceTree.Current.Root, "Core");
        var file = GameBaselineFile.Parse(File.ReadAllText(Path.Combine(core, "GameBaseline.txt")));
        var hash = Regex.Match(File.ReadAllText(Path.Combine(core, "GameVersionGate.cs")), "GameAssemblySha256 = \"([0-9A-F]{64})\"").Groups[1].Value;
        Check(hash.Length == 64 && file.Build == hash, "game baseline: written from the game version Core is checked with");
        Check(file.Sections.TryGetValue("DungeonSettlersDelvers.Core", out var own) && own.Members.Count(member => member.Patched) > 100
                && own.Enums.Any(values => values.Type.EndsWith(".VFXID", StringComparison.Ordinal) && values.Checksum != null && values.Values.Count == 0)
                && own.Routines.Count > 10 && file.Unity.Length > 0
                && file.Sections.ContainsKey("DungeonSettlersDelvers.Frieren") && file.Sections.ContainsKey("DungeonSettlersDelvers.ShieldTree"),
            "game baseline: covers Core's patches, the effect numbers, the Frieren pack and the shield tree");
        foreach (var name in new[] { "Combat.AffectTarget", "Combat.ExecutionAreaType", "Combat.DamageType", "ItemSubType", "Map.GridFlag", "Map.DecorationType" })
            Check(own.Enums.Any(values => values.Type == "Refactor." + name && values.Checksum != null), "game baseline: every value counts in " + name);
        Check(own.Enums.Any(values => values.Type == "Util.Sheet.IdleType" && values.Checksum != null), "game baseline: every value counts in IdleType");
        foreach (var pool in new[] { CoreSaveTreeSkills.Main, CoreSaveTreeSkills.Sub })
            Check(own.Enums.Any(values => values.Type == "Refactor.Main.SkillTreeType" && values.Values.ContainsKey(pool))
                    && own.Enums.Any(values => values.Type == "Refactor.StatType" && values.Values.ContainsKey(pool + CoreSaveTreeSkills.Pool)),
                "game baseline: the skill points and trees of the pool " + pool + " as a save names them");
        Check(own.Enums.Any(values => values.Type.EndsWith("InteractionType", StringComparison.Ordinal) && values.Free?.From == CorpseRules.UndressInteraction)
                && own.Enums.Any(values => values.Type.EndsWith("GameGuideType", StringComparison.Ordinal) && values.Free?.From == GuideTopicText.First)
                && file.Sections["DungeonSettlersDelvers.Frieren"].Enums.Any(values => values.Type.EndsWith("HairType", StringComparison.Ordinal) && values.Free != null),
            "game baseline: the numbers the mods add themselves must stay free");
    }

    private static void Running()
    {
        Check(GameVersionRules.KeepsOldInterop("[IL2CPP]\r\nUpdateInteropAssemblies = false\r\n") && !GameVersionRules.KeepsOldInterop("UpdateInteropAssemblies = true\n")
                && !GameVersionRules.KeepsOldInterop("# UpdateInteropAssemblies = false\n") && !GameVersionRules.KeepsOldInterop(null),
            "game version: a loader told to keep old interop files is seen");
        Check(GameVersionRules.IsTiny(Code(0xC2, 0, 0, 0xCC)) && GameVersionRules.IsTiny(Code(0xC3)) && GameVersionRules.IsTiny(Code(0xB0, 1, 0xC3, 0xCC, 0xCC))
                && !GameVersionRules.IsTiny(Code(0x40, 0x53, 0x48, 0x83, 0xEC, 0x20, 0x80, 0x3D)) && !GameVersionRules.IsTiny(Code(0x48, 0xC3, 0x10)),
            "game version: a method that is empty or one line long is seen by its code");
    }

    private static byte[] Code(params byte[] start) => start.Concat(Enumerable.Repeat((byte)0x90, 16)).Take(16).ToArray();

    private static void SavesCounted()
    {
        var unit = Guid.NewGuid();
        var own = CoreUnitRules.Prefix + "ForestBanditGuard";
        var units = new Dictionary<Guid, string> { [unit] = own };
        var none = new Dictionary<Guid, string>();
        var known = CoreUnitRules.TryGet(own, out _);
        Check(known && CoreSaveVersionCheck.Missing("{\"Guid\": \"" + unit + "\", \"Key\": \"" + own + "\"}", none, units) == 0
                && CoreSaveVersionCheck.Missing("{\"Guid\": \"" + unit + "\", \"Key\": \"" + CoreUnitRules.StandIn + "\"}", none, units) == 1
                && CoreSaveVersionCheck.Missing("{\"Id\": \"" + unit + "\", \"Kind\": \"" + own + "\"}", none, units) == 1
                && CoreSaveVersionCheck.Missing("{}", none, new Dictionary<Guid, string> { [unit] = "UNIT_DelversOfAnotherPack" }) == 0,
            "game version: own units that did not come back from a save in another format are counted");
        Check(CoreSaveVersionCheck.Left("{\"Key\": \"ITEM_DelversCoreX\", \"Name\": \"Delvers\"}") == 1 && CoreSaveVersionCheck.Left("{\"Key\": \"ITEM_Cloth\"}") == 0,
            "game version: a key of the mods left in the game's part is seen");
        foreach (var key in new[] { "RECIPE_DelversCoreAidKit", "RESEARCH_DelversCoreFirstAid", "SKILL_DelversZoltraak", "AFFECTER_DelversBooklover", "npc.dead.UNIT_DelversCoreX" })
            Check(CoreSaveVersionCheck.Left("{\"Renamed\": {\"" + key + "\": 1}, \"List\": [\"" + key + "\"]}") == 2, "game version: left in another form: " + key);
        const string profile = "\"ProfileKey\": \"UNITVISUAL_ElfSlimUnisex_10_DelversFrieren\", \"UnitBioTextKey\": \"TEXTKEY_UNITBIO_DelversFrieren\"";
        const string places = "{\"CombatLogSaveData\": {\"Entries\": [{\"PublisherKey\": \"SKILL_DelversZoltraak\"}]}, \"InactiveMoodCauseHolders\": [{\"Key\": "
            + "\"AFFECTER_DelversBookloverMood\"}], \"BackgroundTrait\": \"AFFECTER_DelversElfArchmage\", " + profile;
        Check(CoreSaveVersionCheck.Left(places + "}") == 0 && CoreSaveVersionCheck.Left(places + ", \"Other\": \"SKILL_DelversZoltraak\"}") == 1
                && CoreSaveVersionCheck.Left("{\"Other\": \"SKILL_DelversZoltraak\", " + places.Substring(1) + "}") == 1
                && CoreSaveVersionCheck.Left("{\"CombatLogSaveData\": {\"PublisherKey\": \"SKILL_DelversZoltraak\"") == 1,
            "game version: keys the known form has in the combat log, a blocked mood, a recruit's background and Frieren's profile do not count");
    }

    private static void NoticeTurn(string root)
    {
        var folder = Path.Combine(root, "notice-turn");
        Directory.CreateDirectory(folder);
        string Start(params string[] loaded)
        {
            AppDomain.CurrentDomain.SetData(VersionNoticeTurn.Name, null);
            foreach (var mod in loaded) if (mod == "core") VersionNoticeTurn.Reserve();
            var forward = string.Join(",", loaded.Where(mod => VersionNoticeTurn.Take(folder, mod == "core")));
            AppDomain.CurrentDomain.SetData(VersionNoticeTurn.Name, null);
            foreach (var mod in loaded) if (mod == "core") VersionNoticeTurn.Reserve();
            var backward = string.Join(",", loaded.Reverse().Where(mod => VersionNoticeTurn.Take(folder, mod == "core")));
            AppDomain.CurrentDomain.SetData(VersionNoticeTurn.Name, null);
            return forward == backward ? forward : forward + "|" + backward;
        }
        Check(Start("hotbar", "core") == "core" && Start("core", "hotbar") == "core",
            "version notice: with Core and the hotbar only Core speaks, whoever loads first and whoever comes first in the title");
        Check(Start("hotbar") == "hotbar" && Start("core") == "core",
            "version notice: the hotbar speaks where Core is missing or stays off, and Core alone as well");
        File.WriteAllText(VersionNoticeTurn.Mark(folder), "");
        Check(Start("hotbar", "core") == "" && Start("hotbar") == "" && Start("core") == "",
            "version notice: seen once on this version, nobody speaks again");
    }

    private static void Backups(string root)
    {
        var save = Path.Combine(root, "Saves", "Clan_1.json");
        var folder = Path.Combine(root, "backups", GameVersionBackup.FolderName("DS_B.0.4.43", "0123456789ABCDEF"));
        var copy = Path.Combine(folder, "saves", "Clan_1.json");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        File.WriteAllText(save, "old");
        GameVersionBackup.Use(null);
        CoreSaveStore.BackUp(save + ".tmp");
        Check(!Directory.Exists(Path.Combine(root, "backups")), "version backup: nothing is copied on the checked game version");
        GameVersionBackup.Use(folder);
        CoreSaveStore.BackUp(save);
        CoreSaveStore.BackUp(Path.Combine(root, "UserSetting.json.tmp"));
        Check(!Directory.Exists(Path.GetDirectoryName(copy)), "version backup: only the game's write of a campaign save counts");
        CoreSaveStore.BackUp(save + ".tmp");
        File.WriteAllText(save, "new");
        CoreSaveStore.BackUp(save + ".tmp");
        Check(File.ReadAllText(copy) == "old", "version backup: the save from before is copied once and stays");
        GameVersionBackup.Use(folder);
        CoreSaveStore.BackUp(save + ".tmp");
        Check(File.ReadAllText(copy) == "old", "version backup: a later start with the same game version keeps the first copy");
        LateCopies(root, folder, Path.Combine(root, "Saves", "Clan_2.json"));
        SameName(root);
        var game = Path.Combine(root, "game");
        Directory.CreateDirectory(game);
        var data = Path.Combine(root, "data");
        Check(GameVersionBackup.Root(data, game).StartsWith(data, StringComparison.Ordinal), "version backup: the player's copies stand in the player's data folder");
        var mark = Path.Combine(game, GameVersionBackup.TestCopyMark);
        File.WriteAllText(mark, Path.Combine(root, "elsewhere") + "\r\nsecond line\r\n");
        var named = GameVersionBackup.Root(data, game);
        File.WriteAllText(mark, "");
        var unnamed = GameVersionBackup.Root(data, game);
        File.WriteAllText(mark, "relative");
        Check(named == Path.Combine(root, "elsewhere") && unnamed == Path.Combine(game, "DelversData") && GameVersionBackup.Root(data, game) == unnamed,
            "version backup: a marked test copy never writes its copies into the player's data folder");
        Check(Path.GetFileName(folder) == "DS_B.0.4.43_01234567" && GameVersionBackup.FolderName("../a b", "0123456789") == "_a_b_01234567"
                && GameVersionBackup.FolderName("", "0123456789") == "game_01234567",
            "version backup: one plainly named folder for each game version");
    }

    private static void LateCopies(string root, string folder, string save)
    {
        File.WriteAllText(save, "old");
        File.SetLastWriteTimeUtc(save, DateTime.UtcNow.AddDays(-1));
        var copy = Path.Combine(folder, "saves", "Clan_2.json");
        Directory.CreateDirectory(copy + ".part");
        CoreSaveStore.BackUp(save + ".tmp");
        Directory.Delete(copy + ".part");
        File.WriteAllText(save, "new");
        File.SetLastWriteTimeUtc(save, DateTime.UtcNow.AddMinutes(1));
        GameVersionBackup.Use(folder);
        CoreSaveStore.BackUp(save + ".tmp");
        var late = !File.Exists(copy) && File.ReadAllText(copy + GameVersionBackup.Late) == "new";
        File.Move(copy + GameVersionBackup.Late, copy);
        GameVersionBackup.Use(folder);
        CoreSaveStore.BackUp(save + ".tmp");
        Check(late && Directory.GetFiles(Path.GetDirectoryName(copy)!, "Clan_2*").Length == 1, "version backup: a copy made too late is named so, and there is none beside the one from before");
    }

    private static void SameName(string root)
    {
        var usual = Path.Combine(root, "data", "Saves", "Clan_3.json");
        var other = Path.Combine(root, "profile", "Saves", "Clan_3.json");
        foreach (var save in new[] { usual, other })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(save)!);
            File.WriteAllText(save, save);
        }
        var folder = Path.Combine(root, "two");
        GameVersionBackup.Use(folder, null, null, Path.Combine(root, "data"));
        foreach (var save in new[] { other, usual }) CoreSaveStore.BackUp(save + ".tmp");
        var copies = Directory.GetFiles(Path.Combine(folder, "saves"));
        Check(copies.Length == 2 && File.ReadAllText(Path.Combine(folder, "saves", "Clan_3.json")) == usual
                && copies.Any(copy => copy.Contains("Clan_3.json.from-") && File.ReadAllText(copy) == other),
            "version backup: two saves of the same name in different folders get two copies");
    }

    private static bool Fails(string text)
    {
        try { GameBaselineFile.Parse(text); return false; }
        catch (FormatException) { return true; }
    }
}
