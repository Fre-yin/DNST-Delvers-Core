using System.Text.Json;
using System.Text.RegularExpressions;
using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class ArchiveItemsSection
{
    const string Scroll = "ITEM_DelversCoreReviveScroll";
    const string Book = "ITEM_DelversCoreTestBook";
    const string Shield = "ITEM_DelversCoreTestShield";
    const string Bandage = "ITEM_DelversCoreTestBandage";
    const string NativeScroll = "ITEM_ReturnScroll";
    const string Cloth = "ITEM_Textile";
    const string NativeShield = "ITEM_BloodWoodShield";

    static readonly Guid Campaign = Guid.Parse("7d0c1c5e-3a55-4f0e-9a53-0d5f6b1f2a10");
    static readonly Guid UnitA = Guid.Parse("0a4a7c1e-6a0d-4c57-8f63-5f7d0a1b2c01");
    static readonly Guid UnitB = Guid.Parse("0a4a7c1e-6a0d-4c57-8f63-5f7d0a1b2c02");
    static readonly Guid Rule = Guid.Parse("0a4a7c1e-6a0d-4c57-8f63-5f7d0a1b2c03");
    static readonly Guid ScrollStack = Guid.Parse("11111111-0000-4000-8000-000000000001");
    static readonly Guid BookItem = Guid.Parse("11111111-0000-4000-8000-000000000002");
    static readonly Guid ShieldItem = Guid.Parse("11111111-0000-4000-8000-000000000003");
    static readonly Guid BandageStack = Guid.Parse("11111111-0000-4000-8000-000000000004");
    static readonly Guid RealScroll = Guid.Parse("11111111-0000-4000-8000-000000000005");
    static readonly Guid RealCloth = Guid.Parse("11111111-0000-4000-8000-000000000006");
    static readonly Guid NewPiece = Guid.Parse("11111111-0000-4000-8000-000000000007");

    static readonly string Root = Path.Combine(Path.GetTempPath(), "delvers-archive-items-" + Guid.NewGuid().ToString("N"));
    static readonly string Archive = Path.Combine(Root, "campaigns");
    static readonly string SavePath = Path.Combine(Root, "Saves", "Clan_AutoSave_1.json");

    private sealed record Item(Guid Id, string Key, int Amount);

    internal static void Run()
    {
        var host = new TestDelversHost("archive-items");
        DelversHost.Bind(host);
        try
        {
            Register();
            Unchanged(host);
            SoldUsedSplitMixed(host);
            WithoutAmounts(host);
            OlderSave();
            TwoLoads();
            OnlyWithoutBlock();
            CopyOnce(host);
            OldSaveAgain(host);
            OldArchiveAgain();
            SecondTimeWithout();
            NamedTwice(host);
            TwoAmounts();
            OtherFormat(host);
        }
        finally
        {
            CoreSaveStore.ResetLifecycle();
            CoreSaveItems.Clear();
            DelversHost.Unbind(host);
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }

    static void Register()
    {
        CoreSaveItems.Clear();
        CoreSaveItems.Register(Scroll, NativeScroll);
        CoreSaveItems.Register(Book, Cloth);
        CoreSaveItems.Register(Shield, NativeShield);
        CoreSaveItems.Register(Bandage, Cloth);
    }

    static Item[] Usual() => new[]
    {
        new Item(ScrollStack, Scroll, 3), new Item(BookItem, Book, 1), new Item(ShieldItem, Shield, 1), new Item(BandageStack, Bandage, 5),
        new Item(RealScroll, NativeScroll, 2), new Item(RealCloth, Cloth, 20)
    };

    static string Save(IEnumerable<Item> items, string slotA = "null", string slotB = "null", string rule = "\"ITEM_Wood\": true")
    {
        var list = items.ToList();
        return "{\n  \"ItemSaveData\": [" + string.Join(", ", list.Select(i => $"{{\"Guid\": \"{i.Id:D}\", \"Key\": \"{i.Key}\"}}"))
            + "],\n  \"ItemSlots\": [" + string.Join(", ", list.Select(i => $"{{\n \"Guid\": \"{i.Id:D}\",\n \"Key\": \"{i.Key}\",\n \"Amount\": {i.Amount},\n \"AutoFixed\": false }}"))
            + $"],\n  \"Units\": {{\"{UnitA:D}\": {{\"ItemQuickSlotKey\": {slotA}}}, \"{UnitB:D}\": {{\"ItemQuickSlotKey\": {slotB}}}}},"
            + $"\n  \"Rules\": {{\"{Rule:D}\": {{\"AvailableItems\": {{{rule}}}}}}},"
            + $"\n  \"ClanSaveData\": {{\"CampaignGuid\": \"{Campaign:D}\"}}\n}}";
    }

    static string ArchiveCopy => CoreSaveStore.ArchiveCopyPath(Campaign);

    static void Restart()
    {
        CoreSaveStore.ResetLifecycle();
        CoreSaveStore.UseArchive(Archive);
    }

    static string Write(string game)
    {
        CoreSaveStore.SaveStarted();
        try { return CoreSaveStore.Decorate(SavePath + ".tmp", game); }
        finally { CoreSaveStore.SaveEnded(); }
    }

    static string SavedThenWithoutCore(string game)
    {
        if (Directory.Exists(Archive)) Directory.Delete(Archive, true);
        Restart();
        CoreSaveStore.BeginNewCampaign(Campaign);
        var native = CoreSaveBlock.Remove(Write(game));
        Check(!native.Contains(CoreSaveItems.Prefix), "archive items: the game's part holds no own key");
        Restart();
        return native;
    }

    static string Load(string save)
    {
        var text = CoreSaveStore.Remember(save, SavePath);
        CoreSaveStore.BindLoaded(Campaign, SavePath);
        return text;
    }

    static string ItemOf(string save, Guid id)
    {
        using var document = JsonDocument.Parse(save);
        string Key(string list) => document.RootElement.GetProperty(list).EnumerateArray()
            .Where(i => i.GetProperty("Guid").GetGuid() == id).Select(i => i.GetProperty("Key").GetString()).SingleOrDefault();
        var key = Key("ItemSlots");
        if (key != Key("ItemSaveData")) return "record and slot differ";
        return key == null ? null : key + "*" + document.RootElement.GetProperty("ItemSlots").EnumerateArray()
            .Single(i => i.GetProperty("Guid").GetGuid() == id).GetProperty("Amount").GetInt32();
    }

    static void Unchanged(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual(), $"\"{Scroll}\"", $"\"{Scroll}\"", $"\"ITEM_Wood\": true, \"{Scroll}\": false"));
        native = native.Replace($"\"{UnitB:D}\": {{\"ItemQuickSlotKey\": null}}", $"\"{UnitB:D}\": {{\"ItemQuickSlotKey\": \"ITEM_AidKit\"}}");
        var back = Load(native);
        Check(ItemOf(back, ScrollStack) == Scroll + "*3" && ItemOf(back, BookItem) == Book + "*1" && ItemOf(back, ShieldItem) == Shield + "*1",
            "archive items: untouched scroll stack, book and boss item have their own key again");
        Check(ItemOf(back, BandageStack) == Bandage + "*5" && ItemOf(back, RealScroll) == NativeScroll + "*2" && ItemOf(back, RealCloth) == Cloth + "*20",
            "archive items: bandages come back, native items stay native");
        Check(back.Contains($"\"{UnitA:D}\": {{\"ItemQuickSlotKey\": \"{Scroll}\"}}") && back.Contains($"\"{UnitB:D}\": {{\"ItemQuickSlotKey\": \"ITEM_AidKit\"}}")
                && back.Contains($"\"{Scroll}\": false"),
            "archive items: an empty quick slot and the storage rule's entry come back, a filled slot stays");
        Check(host.AllMessages.Any(m => m.Contains("CORE_SAVE_ITEMS_RESTORED source=archive items=4 places=2 restored=" + Scroll + "*1," + Bandage + "*1," + Book + "*1,"
                + Shield + "*1 unknownAmount=none left=none")),
            "archive items: one line names what came back and what was left, with the reason");
    }

    static void SoldUsedSplitMixed(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var used = CoreSaveStore.Remember(Rewrite(native, new Item(ScrollStack, NativeScroll, 2), new Item(RealCloth, Cloth, 20)), SavePath);
        Check(ItemOf(used, ScrollStack) == Scroll + "*2" && ItemOf(used, BookItem) == null && ItemOf(used, ShieldItem) == null && Count(used, Scroll) == 2
                && Count(used, Book) + Count(used, Shield) == 0,
            "archive items: sold items do not return, a used stack comes back with what is left");
        Check(host.AllMessages.Any(m => m.Contains("left=" + Bandage + ":gone*1," + Book + ":gone*1," + Shield + ":gone*1")),
            "archive items: the line counts gone items");
        var split = CoreSaveStore.Remember(Rewrite(native, new Item(ScrollStack, NativeScroll, 1), new Item(NewPiece, NativeScroll, 2)), SavePath);
        Check(ItemOf(split, ScrollStack) == Scroll + "*1" && ItemOf(split, NewPiece) == NativeScroll + "*2",
            "archive items: of a split stack only the piece with the known GUID comes back");
        var mixed = CoreSaveStore.Remember(Rewrite(native, new Item(ScrollStack, NativeScroll, 5), new Item(BookItem, Cloth, 11), new Item(BandageStack, Cloth, 6)), SavePath);
        Check(Count(mixed, Scroll) + Count(mixed, Book) + Count(mixed, Bandage) == 0 && host.AllMessages.Any(m => m.Contains(Bandage + ":larger*1") && m.Contains(Book + ":larger*1") && m.Contains(Scroll + ":larger*1")),
            "archive items: a stack larger than before holds native pieces and stays native");
        var other = CoreSaveStore.Remember(Rewrite(native, new Item(ShieldItem, "ITEM_Wood", 1)), SavePath);
        Check(ItemOf(other, ShieldItem) == "ITEM_Wood*1", "archive items: a GUID with another item than the stand-in stays");
        var bare = CoreSaveStore.Remember(Rewrite(native, new Item(ShieldItem, NativeShield, 1)).Replace("\"Amount\": 1", "\"Count\": 1"), SavePath);
        Check(Count(bare, Shield) == 0, "archive items: an item without a readable amount stays native");
    }

    static string Rewrite(string native, params Item[] items)
    {
        Check(CoreSaveBlock.Extract(native) == null, "archive items: the save without Core has no block");
        return Save(items);
    }

    static int Count(string save, string key) => save.Split("\"" + key + "\"").Length - 1;

    static void WithoutAmounts(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var path = CoreSaveStore.ArchivePath(Campaign);
        var data = CoreSaveData.Parse(File.ReadAllText(path), Campaign);
        Check(data.ItemAmounts().Count == 4 && data.ItemAmounts()[ScrollStack] == 3 && data.ItemAmounts()[ShieldItem] == 1
            && data.ItemAmounts()[BandageStack] == 5, "archive items: the block names the amount of every own item");
        data.SetItemAmounts(new Dictionary<Guid, int>());
        File.WriteAllText(path, data.Serialize());
        var mixed = Rewrite(native, new Item(ScrollStack, NativeScroll, 3), new Item(BookItem, Cloth, 1), new Item(BandageStack, Cloth, 9),
            new Item(NewPiece, NativeScroll, 1), new Item(RealCloth, Cloth, 20));
        var back = CoreSaveStore.Remember(mixed, SavePath);
        Check(ItemOf(back, ScrollStack) == Scroll + "*3" && ItemOf(back, BookItem) == Book + "*1" && ItemOf(back, BandageStack) == Bandage + "*9"
                && ItemOf(back, NewPiece) == NativeScroll + "*1" && ItemOf(back, RealCloth) == Cloth + "*20",
            "archive items: without known amounts whole stacks come back, items with another GUID stay");
        Check(host.AllMessages.Any(m => m.Contains("items=3 places=0 restored=none unknownAmount=" + Scroll + "*1," + Bandage + "*1," + Book
                + "*1 left=" + Shield + ":gone*1")),
            "archive items: the line names items without a known amount apart");
        var owned = new Dictionary<Guid, string> { [ScrollStack] = Scroll, [BookItem] = Book };
        var left = new Dictionary<string, int>();
        var strict = CoreSaveItemReturn.Select(native, owned, new Dictionary<Guid, int>(), left, unknownComesBack: false);
        Check(strict.Count == 1 && strict.ContainsKey(BookItem) && left[Scroll + ":unknown-amount"] == 1,
            "archive items: with the switch off a stack without a known amount stays native");
        data.SetItemAmounts(new Dictionary<Guid, int> { [ScrollStack] = 2 });
        File.WriteAllText(path, data.Serialize());
        var partly = CoreSaveStore.Remember(native, SavePath);
        Check(ItemOf(partly, ScrollStack) == NativeScroll + "*3" && ItemOf(partly, BandageStack) == Bandage + "*5",
            "archive items: a known amount stays the limit");
        var single = CoreSaveStore.Remember(Save(new[] { new Item(ScrollStack, NativeScroll, 1) }), SavePath);
        Check(ItemOf(single, ScrollStack) == Scroll + "*1", "archive items: a single scroll comes back without a known amount");
    }

    static void OlderSave()
    {
        SavedThenWithoutCore(Save(Usual()));
        var before = Save(new[] { new Item(RealScroll, NativeScroll, 2), new Item(RealCloth, Cloth, 20) });
        Check(CoreSaveStore.Remember(before, SavePath) == before, "archive items: an older save without these items stays as it is");
        var own = Save(new[] { new Item(ScrollStack, Scroll, 3) });
        Check(CoreSaveStore.Remember(own, SavePath) == own, "archive items: own keys an older save still names stay");
    }

    static void TwoLoads()
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var first = Load(native);
        var second = Load(native);
        Check(first == second && Count(second, Scroll) == 2 && Count(second, Shield) == 2, "archive items: two loads in a row give the same save, nothing twice");
        var saved = Write(second);
        Check(CoreSaveBlock.Extract(saved) != null && !CoreSaveBlock.Remove(saved).Replace(CoreSaveBlock.Extract(saved)!, "").Contains(CoreSaveItems.Prefix),
            "archive items: the next save keeps them in the block, the game's part stays native");
        Restart();
        Check(Load(native) == first, "archive items: the old save loaded again after a save with Core gives the same");
        Restart();
        Check(CoreSaveBlock.Remove(CoreSaveStore.Remember(saved, SavePath)).TrimEnd() == CoreSaveBlock.Remove(CoreSaveBlock.Append(first, "{}")).TrimEnd(),
            "archive items: the new save restores them from its own block");
    }

    static void OnlyWithoutBlock()
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var empty = CoreSaveBlock.Append(native, CoreSaveData.Create(Campaign).Serialize());
        Check(CoreSaveStore.Remember(empty, SavePath) == empty, "archive items: a save with a block takes nothing from the archive");
        var damaged = native.TrimEnd().TrimEnd('}') + ",\n  \"DelversCore\": {\"items\": \n}";
        Check(CoreSaveBlock.Extract(damaged) == null && CoreSaveStore.Remember(damaged, SavePath) == damaged,
            "archive items: a save with a damaged block takes no items from the archive");
        var foreign = native.Replace(Campaign.ToString("D"), Guid.NewGuid().ToString("D"));
        Check(CoreSaveStore.Remember(foreign, SavePath) == foreign, "archive items: another campaign's save takes nothing");
    }

    static void CopyOnce(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var path = CoreSaveStore.ArchivePath(Campaign);
        var copy = CoreSaveStore.ArchiveCopyPath(Campaign);
        var before = File.ReadAllText(path);
        var back = Load(Rewrite(native, new Item(ScrollStack, NativeScroll, 3), new Item(ShieldItem, NativeShield, 1)));
        Check(!File.Exists(copy), "archive copy: loading writes none");
        Write(back);
        Check(File.Exists(copy) && File.ReadAllText(copy) == before && File.ReadAllText(path) != before
                && host.AllMessages.Any(m => m.Contains("CORE_SAVE_ARCHIVE_COPIED file=" + Campaign.ToString("D") + ".json.before")),
            "archive copy: the first save after a save without block keeps the archive as it was");
        Write(Save(Array.Empty<Item>()));
        Restart();
        Write(Load(native));
        Check(File.ReadAllText(copy) == before && Directory.GetFiles(Archive).Length == 2, "archive copy: one per campaign, never replaced");
        Check(CoreSaveStore.ForgetArchive(Campaign) && Directory.GetFiles(Archive).Length == 0, "archive copy: forgetting the campaign removes both files");
        Restart();
        CoreSaveStore.BeginNewCampaign(Campaign);
        var saved = Write(Save(Usual()));
        Restart();
        Write(CoreSaveBlock.Remove(Load(saved)));
        Check(Directory.GetFiles(Archive).Length == 1, "archive copy: none for a campaign saved with Core all along");
    }

    static string CopiedTexts() => File.ReadAllText(CoreSaveStore.ArchiveCopyPath(Campaign));

    static void OldSaveAgain(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual(), $"\"{Scroll}\"", "null", $"\"ITEM_Wood\": true, \"{Scroll}\": false"));
        var first = Load(native);
        Write(Save(new[] { new Item(ScrollStack, Scroll, 2), new Item(BandageStack, Bandage, 4), new Item(RealCloth, Cloth, 20) }));
        Restart();
        Check(Load(native) == first, "archive copy: the old save loaded again after a save with less gives the same as the first time");
        Check(host.AllMessages.Any(m => m.Contains("items=4 places=2") && m.Contains("left=none fromCopy=4")), "archive copy: the line counts the items only the copy allows");
        Write(Save(new[] { new Item(RealCloth, Cloth, 20) }));
        Restart();
        Check(Load(native) == first && Load(first) == first, "archive copy: also when the archive has no own items left, and nothing comes twice");
        var mixed = CoreSaveStore.Remember(Rewrite(native, new Item(BandageStack, Cloth, 6), new Item(NewPiece, NativeScroll, 1)), SavePath);
        Check(ItemOf(mixed, BandageStack) == Cloth + "*6" && ItemOf(mixed, NewPiece) == NativeScroll + "*1",
            "archive copy: a stack larger than in both files and a piece with a new GUID stay native");
        var block = CoreSaveBlock.Append(native, CoreSaveData.Create(Campaign).Serialize());
        Check(CoreSaveStore.Remember(block, SavePath) == block, "archive copy: a save with a block takes nothing from it");
    }

    static void OldArchiveAgain()
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var path = CoreSaveStore.ArchivePath(Campaign);
        var data = CoreSaveData.Parse(File.ReadAllText(path), Campaign);
        data.SetItemAmounts(new Dictionary<Guid, int>());
        File.WriteAllText(path, data.Serialize());
        var first = Load(native);
        Write(Save(new[] { new Item(ScrollStack, Scroll, 1) }));
        Check(!CopiedTexts().Contains("itemAmounts") && File.ReadAllText(path).Contains("itemAmounts"), "archive copy: the copy knows no amounts, the new archive does");
        Restart();
        Check(Load(native) == first && ItemOf(first, ScrollStack) == Scroll + "*3", "archive copy: whole stacks come back from a copy without amounts");
    }

    static void SecondTimeWithout()
    {
        var native = SavedThenWithoutCore(Save(new[] { new Item(ScrollStack, Scroll, 3) }));
        Load(native);
        var saved = Write(Save(new[] { new Item(ScrollStack, Scroll, 1), new Item(BookItem, Book, 1) }));
        Restart();
        var again = Load(CoreSaveBlock.Remove(saved));
        Check(ItemOf(again, ScrollStack) == Scroll + "*1" && ItemOf(again, BookItem) == Book + "*1", "archive copy: newer items come back from the archive");
        Write(Save(Array.Empty<Item>()));
        Restart();
        var older = Load(CoreSaveBlock.Remove(saved));
        Check(ItemOf(older, ScrollStack) == Scroll + "*1" && ItemOf(older, BookItem) == Cloth + "*1",
            "archive copy: an item newer than the copy stays native once the archive no longer knows it");
    }

    static void NamedTwice(TestDelversHost host)
    {
        var native = SavedThenWithoutCore(Save(Usual()));
        var path = CoreSaveStore.ArchivePath(Campaign);
        var good = File.ReadAllText(path);
        string Twice(string field, string value) => Regex.Replace(good, "(\"" + field + "\"\\s*:\\s*\\{)", "$1\"" + BookItem.ToString("D") + "\": " + value + ",");
        foreach (var bad in new[] { Twice("items", "\"" + Book + "\""), Twice("itemAmounts", "1") })
        {
            Restart();
            File.WriteAllText(path, bad);
            Check(bad != good && Load(native) == native, "archive items: a file that names an item twice gives nothing back and the load goes on");
            File.WriteAllText(CoreSaveStore.ArchiveCopyPath(Campaign), good);
            Check(ItemOf(Load(native), ScrollStack) == Scroll + "*3", "archive items: a good copy still helps");
            File.WriteAllText(path, good);
            File.WriteAllText(CoreSaveStore.ArchiveCopyPath(Campaign), bad);
            Check(ItemOf(Load(native), ScrollStack) == Scroll + "*3", "archive items: a damaged copy changes nothing");
            File.WriteAllText(path, bad);
            Load(native);
            Check(CoreSaveBlock.Extract(Write(Save(Usual()))) != null && CoreSaveData.Parse(File.ReadAllText(path), Campaign).OwnedItems().Count == 4,
                "archive items: the next save writes a sound file again");
            File.Delete(CoreSaveStore.ArchiveCopyPath(Campaign));
        }
        Restart();
        File.WriteAllText(path, good[..good.LastIndexOf('}')] + ", \"campaign\": \"x\", \"campaign\": \"y\" }");
        Check(Load(native) == native, "archive items: a file with a field named twice counts as damaged");
        File.WriteAllText(ArchiveCopy, good);
        Check(ItemOf(Load(native), ScrollStack) == Scroll + "*3", "archive copy: it brings the items back when the archive cannot be read");
        File.Delete(path);
        Restart();
        var back = Load(native);
        Check(ItemOf(back, ScrollStack) == Scroll + "*3" && ItemOf(back, BookItem) == Book + "*1", "archive copy: also when the archive is gone");
        Write(back);
        Check(File.Exists(path) && File.ReadAllText(ArchiveCopy) == good, "archive copy: the next save writes the archive anew and leaves the copy");
        File.Delete(path);
        Check(CoreSaveStore.ForgetArchive(Campaign) && Directory.GetFiles(Archive).Length == 0, "archive copy: forgetting the campaign removes a copy that stands alone");
        Check(host.AllMessages.Any(m => m.Contains("stage=archive-items")) && host.AllMessages.Any(m => m.Contains("stage=archive-copy-items"))
            && host.AllMessages.Any(m => m.Contains("stage=archive-parse")), "archive items: damaged files are reported");
    }

    static void TwoAmounts()
    {
        var owned = new Dictionary<Guid, string> { [ScrollStack] = Scroll };
        var text = Save(new[] { new Item(ScrollStack, NativeScroll, 4), new Item(ScrollStack, NativeScroll, 2) });
        var amounts = CoreSaveItemReturn.Amounts(text, owned);
        Check(amounts[ScrollStack] == 2 && CoreSaveItemReturn.Select(text, owned, amounts, new Dictionary<string, int>()).Count == 0,
            "archive items: two amounts for one item never give more back than the smaller one");
    }

    static void NetChangesOfExpedition()
    {
        string With(string name, string key) => "{\"ExpeditionItemSaveData\": {\"State\": 1, \"" + name + "\": {\"ITEM_WoodArrow\": -22, \"" + key
            + "\": -1}, \"AmmoConsumed\": {}}," + Save(Usual()).TrimStart()[1..];
        var folder = GameVersionBackup.Folder;
        var unknown = CoreSaveBlock.Remove(Write(With("NetChanges", Scroll)));
        var refused = CoreSaveStore.Refuses(SavePath, With("NetChanges", Scroll));
        var other = CoreSaveStore.Refuses(SavePath, With("Changes", Scroll));
        GameVersionBackup.Use(null);
        var known = CoreSaveBlock.Remove(Write(With("NetChanges", Scroll)));
        GameVersionBackup.Use(folder);
        Check(!refused && unknown == known && unknown.Contains("\"NetChanges\": {\"ITEM_WoodArrow\": -22, \"" + NativeScroll + "\": -1}"),
            "other save format: an own item in an expedition's net changes becomes its stand-in and does not stop the save");
        Check(other, "other save format: net changes under another name are not written");
    }

    static void OtherFormat(TestDelversHost host)
    {
        SavedThenWithoutCore(Save(Usual()));
        CoreSaveStore.BeginNewCampaign(Campaign);
        var save = Write(Save(Usual()));
        var archive = File.ReadAllText(CoreSaveStore.ArchivePath(Campaign));
        string Other(string text) => text.Replace("\"Key\": \"ITEM_", "\"ItemKey\": \"ITEM_");
        GameVersionBackup.Use(Path.Combine(Root, "backups"));
        try
        {
            Restart();
            var stopped = false;
            try { CoreSaveStore.Remember(Other(save), SavePath); }
            catch (SaveFormatException) { stopped = true; }
            Check(stopped, "other save format: a read that does not find Core's own items is a failed load");
            Check(File.ReadAllText(CoreSaveStore.ArchivePath(Campaign)) == archive, "other save format: the archive stays as it was");
            CoreSaveStore.BeginNewCampaign(Campaign);
            var warnings = host.AllMessages.Count;
            Check(CoreSaveStore.Refuses(SavePath, Other(Save(Usual()))) && !CoreSaveStore.Refuses(SavePath, Save(Usual())) && !CoreSaveStore.Refuses(SavePath, Load(save))
                    && !CoreSaveStore.Refuses(Path.Combine(Root, "Other.json"), Other(Save(Usual())))
                    && host.AllMessages.Skip(warnings).Count(line => line.Contains("CORE_SAVE_REFUSED")) == 1
                    && File.ReadAllText(CoreSaveStore.ArchivePath(Campaign)) == archive,
                "other save format: a save whose own items cannot be taken out is not written, the archive stays, and the log says so");
            Check(CoreSaveStore.Refuses(SavePath, Save(Usual()) + ",") && CoreSaveStore.Refuses(SavePath, "[" + Save(Usual()) + "]"),
                "other save format: a text that does not end like an object has no place for Core's block and is not written");
            host.FailInfo = true;
            var broken = CoreSaveStore.Refuses(SavePath, Save(Usual(), slotA: "\"" + Scroll + "\""));
            host.FailInfo = false;
            Check(broken && host.AllMessages[^1].Contains("InvalidOperationException"), "other save format: a save Core cannot look through is not written");
            var known = Write(Save(Usual()));
            Check(CoreSaveBlock.Remove(known) == CoreSaveBlock.Remove(save) && !CoreSaveBlock.Remove(known).Contains(CoreSaveItems.Prefix),
                "other save format: a save in the known form is written as on the checked version, whether Core looked at it before or not");
            NetChangesOfExpedition();
            CoreSaveStore.SaveStarted();
            CoreSaveStore.SaveRefused();
            Check(CoreSaveStore.SaveEnded(), "other save format: a refused save of the campaign turns saving off");
            CoreSaveStore.SaveRefused();
            CoreSaveStore.SaveStarted();
            Check(!CoreSaveStore.SaveEnded(), "other save format: a refused rewrite of another file does not");
            Restart();
            warnings = host.AllMessages.Count;
            CoreSaveStore.Remember(Other(CoreSaveBlock.Remove(save)), SavePath);
            CoreSaveStore.BindLoaded(Campaign, SavePath);
            Write(CoreSaveBlock.Remove(save));
            Check(host.AllMessages.Skip(warnings).Any(line => line.Contains("CORE_SAVE_ARCHIVE_ITEMS_NOT_FOUND"))
                    && Usual().Where(item => item.Key.StartsWith(CoreSaveItems.Prefix)).All(item => File.ReadAllText(CoreSaveStore.ArchivePath(Campaign)).Contains(item.Id.ToString("D"))),
                "other save format: a save without Core's block loads, and the next save keeps the items it did not show in the archive");
            Restart();
            Check(ItemOf(CoreSaveStore.Remember(CoreSaveBlock.Remove(save), SavePath), BookItem) == Book + "*1",
                "other save format: a save without Core's block in the known form gets its items back from the kept archive");
        }
        finally { GameVersionBackup.Use(null); }
        Restart();
        var back = Load(save);
        Check(Usual().All(item => ItemOf(back, item.Id) == item.Key + "*" + item.Amount) && Count(CoreSaveBlock.Remove(back), Scroll) == 2,
            "other save format: once it fits again every own item is there once");
        var used = Write(Save(Usual().Where(item => item.Id != ScrollStack)));
        Check(!File.ReadAllText(CoreSaveStore.ArchivePath(Campaign)).Contains(ScrollStack.ToString("D")) && !CoreSaveBlock.Extract(used).Contains(ScrollStack.ToString("D")),
            "other save format: on the checked version a used item leaves block and archive as before");
    }
}
