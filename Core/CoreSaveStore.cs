namespace DungeonSettlersDelvers.Core;

internal static class CoreSaveStore
{
    private const string TempSuffix = ".tmp";
    private const string SaveFolder = "Saves";
    private static readonly Dictionary<string, string> blocksByPath = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Exception> readFailures = new(StringComparer.OrdinalIgnoreCase);
    // Per file what its last read held back from the game (CoreSavePackKeys.HoldUnknown); BindLoaded adds it to Current.
    private static readonly Dictionary<string, CoreSavePackKeys.Held> heldByPath = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, HashSet<string>> waitedByPath = new(StringComparer.OrdinalIgnoreCase);
    private static HashSet<string> waitedNow = new(StringComparer.Ordinal);
    private static readonly HashSet<string> reported = new(StringComparer.Ordinal);
    private static int savesInProgress;
    private static bool copyArchiveFirst;
    private static string archiveRoot;

    internal static CoreSaveData Current { get; private set; }

    // Runs inside the game's own save just before Current is written (revive snapshots).
    internal static Action BeforeOwnSave { get; set; }

    // Whether the game knows a skill or effect key now (CoreSaveKnownKeys); set by the game side. Without it every key counts as
    // known (the offline tests).
    internal static Func<string, bool> KnownKey { get; set; }

    // The definition of a registered tree skill, null for any other key; set by the game side.
    internal static Func<string, DelversTreeSkill> TreeSkill { get; set; }

    private static DelversTreeSkill DefinitionOf(string key) => TreeSkill?.Invoke(key);
    private static int PriceOf(string key) => DefinitionOf(key)?.Points ?? 0;
    private static string PrerequisiteOf(string key) => DefinitionOf(key)?.Prerequisite;

    private static bool Known(string key) => KnownKey == null || KnownKey(key);

    internal static void ResetLifecycle()
    {
        blocksByPath.Clear();
        readFailures.Clear();
        heldByPath.Clear();
        waitedByPath.Clear();
        waitedNow = new HashSet<string>(StringComparer.Ordinal);
        lock (reported) reported.Clear();
        savesInProgress = 0;
        archiveRoot = null;
        copyArchiveFirst = false;
        BeforeOwnSave = null;
        KnownKey = null;
        TreeSkill = null;
        LegacyPresence = null;
        Current = null;
        CampaignPresenceBook.ResetLifecycle();
    }

    // Where Core keeps its own file per campaign; set by the game side before the first use.
    internal static void UseArchive(string directory)
        => archiveRoot = string.IsNullOrEmpty(directory) ? null : Path.GetFullPath(directory);

    internal static string ArchivePath(Guid campaign)
        => archiveRoot == null || campaign == Guid.Empty ? null : Path.Combine(archiveRoot, campaign.ToString("D") + ".json");

    // The archive as it was before the first save that followed a save without block; one per campaign, never replaced. Read only
    // for the items of a save without block.
    internal static string ArchiveCopyPath(Guid campaign)
        => ArchivePath(campaign) is { } path ? path + ".before" : null;

    internal static bool ForgetArchive(Guid campaign)
    {
        var path = ArchivePath(campaign);
        var copy = ArchiveCopyPath(campaign);
        if (path == null || !File.Exists(path) && !File.Exists(copy)) return false;
        try
        {
            File.Delete(path);
            File.Delete(copy);
            return true;
        }
        catch (Exception ex)
        {
            Report("archive-forget", ex);
            return false;
        }
    }

    // A save text the game is about to parse: its block is kept for the file, and Core's own items,
    // units, research, tasks and skills get back what the save text held out of the game's part
    // (CoreSaveItems, CoreSaveUnits, CoreSaveResearch, CoreSaveTasks, CoreSaveSkills), and the other
    // packs' skills and effects while the game knows them (CoreSavePackKeys). One the game does not
    // know never reaches it, also from the game's part of an older save: BindLoaded keeps it in
    // Current. Returns the text the game should read.
    internal static string Remember(string json, string path)
    {
        var waited = new HashSet<string>(StringComparer.Ordinal);
        var text = RestoreLists(json, path, waited);
        if (!string.IsNullOrEmpty(path))
        {
            if (waited.Count > 0) waitedByPath[Normalize(path)] = waited;
            else waitedByPath.Remove(Normalize(path));
        }
        var held = new CoreSavePackKeys.Held();
        text = CoreSavePackKeys.HoldUnknown(text, Known, held);
        if (string.IsNullOrEmpty(path)) return text;
        if (!held.Any)
        {
            heldByPath.Remove(Normalize(path));
            return text;
        }
        heldByPath[Normalize(path)] = held;
        DelversHost.Info($"CORE_SAVE_PACK_KEYS_HELD skills={held.Skills.Count} effects={held.Effects.Count} candidateTraits={held.Candidates.Count} learned={held.Learned.Count}");
        return text;
    }

    private static string RestoreLists(string json, string path, HashSet<string> waited)
    {
        var block = CoreSaveBlock.Extract(json);
        if (!string.IsNullOrEmpty(path))
        {
            var key = Normalize(path);
            readFailures.Remove(key);
            if (block == null) blocksByPath.Remove(key);
            else blocksByPath[key] = block;
        }
        var data = CoreSaveData.ParseAny(block);
        if (data == null) return RestorePacksFromArchive(json, waited);
        var textCampaign = CoreSaveBlock.CampaignOf(json);
        if (!CoreSaveBlock.BlockApplies(data.Campaign, textCampaign))
        {
            DelversHost.Warning($"CORE_SAVE_DATA_IGNORED reason=other-campaign stage=read campaign={textCampaign:D} block={data.Campaign:D}");
            return json;
        }
        var text = json;
        var owned = data.OwnedItems();
        var places = data.ItemPlaces();
        if (owned.Count > 0 || places.Any)
        {
            text = CoreSaveItems.FromNative(text, owned, places, out var count);
            if (count > 0) DelversHost.Info("CORE_SAVE_ITEMS_RESTORED count=" + count);
        }
        var units = data.OwnedUnits();
        if (units.Count > 0)
        {
            text = CoreSaveUnits.FromNative(text, units, out var count);
            DelversHost.Info($"CORE_SAVE_UNITS_RESTORED kept={units.Count} restored={count}");
        }
        if (GameVersionBackup.Folder != null && CoreSaveVersionCheck.Missing(text, owned, units) is var missing and > 0)
            throw new SaveFormatException("This game version writes saves in another way: " + missing + " of Core's own items and units were not found.");
        var research = data.Research();
        if (research.Count > 0)
        {
            text = CoreSaveResearch.FromNative(text, research, out var count);
            DelversHost.Info($"CORE_SAVE_RESEARCH_RESTORED kept={research.Count} restored={count}");
        }
        var tasks = data.Tasks();
        if (tasks.Count > 0)
        {
            text = CoreSaveTasks.FromNative(text, tasks, out var count);
            DelversHost.Info($"CORE_SAVE_TASKS_RESTORED kept={tasks.Count} restored={count}");
        }
        text = RestoreTreeSkills(text, data.TreeSkills(), data.OwnedSkills(), "save", waited, out var skills);
        if (skills.Count > 0)
        {
            var waiting = new List<CoreSaveSkills.Entry>();
            text = CoreSaveSkills.FromNative(text, skills, Known, out var count, waiting);
            DelversHost.Info($"CORE_SAVE_SKILLS_RESTORED kept={skills.Count} units={count} waiting={waiting.Count}");
            foreach (var entry in waiting) waited.Add(CoreSavePackKeys.IdOf(entry.Unit, entry.Key));
        }
        text = RestorePackEffects(text, data.PackEffects(), "save", waited);
        return RestoreCandidatesAndRecords(text, data, "save", waited);
    }

    // The mods' learned tree skills back into the text (CoreSaveTreeSkills); skills are the own skills that go back with them.
    private static string RestoreTreeSkills(string text, List<CoreSaveTreeSkills.Entry> learned, List<CoreSaveSkills.Entry> owned, string source,
        HashSet<string> waited, out List<CoreSaveSkills.Entry> skills)
    {
        skills = owned;
        if (learned.Count == 0) return text;
        var outcome = new CoreSaveTreeSkills.Outcome();
        text = CoreSaveTreeSkills.FromNative(text, learned, Known, PrerequisiteOf, outcome);
        skills = CoreSaveTreeSkills.Fitted(owned, outcome, DefinitionOf);
        waited.UnionWith(outcome.Waiting);
        DelversHost.Info($"CORE_SAVE_TREE_SKILLS_RESTORED source={source} kept={learned.Count} restored={outcome.Restored} refused={outcome.Refused.Count} waiting={outcome.Waiting.Count}");
        if (outcome.Broken > 0) DelversHost.Warning($"CORE_SAVE_TREE_SKILLS_BROKEN stage=read skills={outcome.Broken} reason=no-tree-or-points");
        return text;
    }

    // A mod's skill was learned in the game: the price paid is only known now.
    internal static void NoteTreeSkill(Guid unit, string key, string tree, int price)
    {
        waitedNow.Remove(CoreSavePackKeys.IdOf(unit, key));
        Current?.SetTreeSkills(CoreSaveTreeSkills.Note(Current.TreeSkills(), unit, key, tree, price));
    }

    // The other packs' traits on recruit candidates and the game's records that name Delvers keys (CoreSaveCandidates,
    // CoreSaveRecords).
    private static string RestoreCandidatesAndRecords(string text, CoreSaveData data, string source, HashSet<string> waited)
    {
        var candidates = data.CandidateTraits();
        if (candidates.Count > 0)
        {
            var waiting = new List<CoreSaveCandidates.Entry>();
            text = CoreSaveCandidates.FromNative(text, candidates, Known, out var count, waiting);
            DelversHost.Info($"CORE_SAVE_CANDIDATE_TRAITS_RESTORED source={source} kept={candidates.Count} traits={count} waiting={waiting.Count}");
            foreach (var entry in waiting) waited.Add(CoreSaveCandidates.IdOf(entry));
        }
        var records = data.Records();
        if (records.Count > 0)
        {
            text = CoreSaveRecords.FromNative(text, records, out var count);
            DelversHost.Info($"CORE_SAVE_RECORDS_RESTORED source={source} kept={records.Count} entries={count}");
        }
        return text;
    }

    // The other packs' effects back into the text; one the game does not know now waits in Core's data (CoreSavePackEffects).
    private static string RestorePackEffects(string text, List<CoreSavePackEffects.Entry> effects, string source, HashSet<string> waited)
    {
        if (effects.Count == 0) return text;
        var waiting = new List<CoreSavePackEffects.Entry>();
        text = CoreSavePackEffects.FromNative(text, effects, Known, out var count, waiting);
        DelversHost.Info($"CORE_SAVE_PACK_EFFECTS_RESTORED source={source} kept={effects.Count} units={count} waiting={waiting.Count}");
        foreach (var entry in waiting) waited.Add(CoreSavePackKeys.IdOf(entry.Unit, entry.Key));
        return text;
    }

    // A save text without Core's block was written without Core (or before it). The other packs' effects and skills it held out
    // then live on in the campaign's archive, so they come back from there. Of Core's own lists only the items and their places
    // come back (CoreSaveItemReturn); the others stay as the save has them.
    private static string RestorePacksFromArchive(string json, HashSet<string> waited)
    {
        var campaign = CoreSaveBlock.CampaignOf(json);
        if (campaign == Guid.Empty) return json;
        var archived = ParseArchive(ArchivePath(campaign), campaign);
        var text = RestoreItemsFromArchive(json, campaign, archived);
        if (archived == null) return text;
        text = RestoreTreeSkills(text, archived.TreeSkills(), PackSkillsOf(archived.OwnedSkills()), "archive", waited, out var skills);
        if (skills.Count > 0)
        {
            var waiting = new List<CoreSaveSkills.Entry>();
            text = CoreSaveSkills.FromNative(text, skills, Known, out var count, waiting);
            DelversHost.Info($"CORE_SAVE_SKILLS_RESTORED source=archive kept={skills.Count} units={count} waiting={waiting.Count}");
            foreach (var entry in waiting) waited.Add(CoreSavePackKeys.IdOf(entry.Unit, entry.Key));
        }
        text = RestorePackEffects(text, archived.PackEffects(), "archive", waited);
        return RestoreCandidatesAndRecords(text, archived, "archive", waited);
    }

    // What a campaign file holds of Core's own items: their keys, amounts and places.
    private sealed class ArchivedItems
    {
        internal Dictionary<Guid, string> Owned = new();
        internal Dictionary<Guid, int> Amounts = new();
        internal CoreSaveItems.Places Places = new();
    }

    // Not for a text with a damaged block: what that block held is unknown.
    // After the first save with Core the archive only knows that save. An older save without Core's block then finds its items in
    // the copy of the archive from before (CopyArchiveOnce): an item comes back when the archive or the copy allows it.
    private static string RestoreItemsFromArchive(string json, Guid campaign, CoreSaveData archived)
    {
        if (CoreSaveBlock.Mentions(json)) return json;
        var items = ItemsOf(archived, "archive-items");
        var copy = ItemsOf(ParseArchive(ArchiveCopyPath(campaign), campaign), "archive-copy-items");
        if (items == null && copy == null) return json;
        items ??= new ArchivedItems();
        var added = copy == null ? 0 : AddFromCopy(json, items, copy);
        var left = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var back = CoreSaveItemReturn.Select(json, items.Owned, items.Amounts, left);
        if (GameVersionBackup.Folder != null && items.Owned.Count > 0 && back.Count == 0)
            DelversHost.Warning("CORE_SAVE_ARCHIVE_ITEMS_NOT_FOUND count=" + items.Owned.Count + ": none of Core's items in the campaign's file is in this save; the file keeps them.");
        var text = CoreSaveItems.FromNative(json, back, null, out _);
        text = CoreSaveItems.FromNative(text, null, items.Places, out var places);
        text = CoreSaveItems.FromNative(text, null, copy?.Places, out var copyPlaces);
        DelversHost.Info(CoreSaveItemReturn.Line(back, items.Amounts, places + copyPlaces, left) + " fromCopy=" + added);
        return text;
    }

    private static ArchivedItems ItemsOf(CoreSaveData data, string stage)
    {
        if (data == null) return null;
        try
        {
            var items = new ArchivedItems { Owned = data.OwnedItems(), Amounts = data.ItemAmounts(), Places = data.ItemPlaces() };
            return items.Owned.Count == 0 && !items.Places.Any ? null : items;
        }
        catch (ArgumentException ex)
        {
            Report(stage, ex);
            return null;
        }
    }

    private static int AddFromCopy(string json, ArchivedItems items, ArchivedItems copy)
    {
        var ignored = new Dictionary<string, int>();
        var allowed = CoreSaveItemReturn.Select(json, items.Owned, items.Amounts, ignored);
        var added = 0;
        foreach (var pair in CoreSaveItemReturn.Select(json, copy.Owned, copy.Amounts, ignored))
        {
            if (allowed.ContainsKey(pair.Key)) continue;
            items.Owned[pair.Key] = pair.Value;
            if (copy.Amounts.TryGetValue(pair.Key, out var amount)) items.Amounts[pair.Key] = amount;
            else items.Amounts.Remove(pair.Key);
            added++;
        }
        return added;
    }

    private static List<CoreSaveSkills.Entry> PackSkillsOf(List<CoreSaveSkills.Entry> skills)
    {
        var result = new List<CoreSaveSkills.Entry>();
        foreach (var skill in skills)
            if (CoreSavePackKeys.IsPackSkill(skill.Key)) result.Add(skill);
        return result;
    }

    // Remember failed for this file: the game reads its text unchanged, and the failure waits for
    // the load of exactly this file (LoadIntegrityGuard.Begin asks ReadFailureOf). Saving stays
    // possible until then; a later successful Remember of the file forgets the failure.
    internal static void RememberFailed(string path, Exception ex)
    {
        Report("read", ex);
        if (!string.IsNullOrEmpty(path)) readFailures[Normalize(path)] = ex;
    }

    internal static Exception ReadFailureOf(string path)
        => !string.IsNullOrEmpty(path) && readFailures.TryGetValue(Normalize(path), out var failure) ? failure : null;

    private static HashSet<string> WaitedOf(string path)
        => !string.IsNullOrEmpty(path) && waitedByPath.TryGetValue(Normalize(path), out var waited)
            ? waited
            : new HashSet<string>(StringComparer.Ordinal);

    // The game applies the save at savePath (null when unknown).
    internal static void BindLoaded(Guid campaign, string savePath)
    {
        string block = null;
        if (!string.IsNullOrEmpty(savePath)) blocksByPath.TryGetValue(Normalize(savePath), out block);
        var data = CoreSaveData.Parse(block, campaign);
        if (block != null && data == null)
            DelversHost.Warning("CORE_SAVE_DATA_IGNORED reason=damaged-or-other-campaign campaign=" + campaign.ToString("D"));
        var source = "save";
        if (data == null)
        {
            data = ParseArchive(ArchivePath(campaign), campaign);
            source = data != null ? "archive" : "new";
        }
        copyArchiveFirst = source == "archive";
        Current = data ?? CoreSaveData.Create(campaign);
        DelversHost.Info($"CORE_SAVE_DATA_BOUND campaign={campaign:D} source={source} units={Current.Units().Count}");
        waitedNow = WaitedOf(savePath);
        if (string.IsNullOrEmpty(savePath))
            DelversHost.Warning($"CORE_SAVE_BOUND_WITHOUT_PATH campaign={campaign:D} waited=0 readsWithWaiting={waitedByPath.Count}");
        if (!string.IsNullOrEmpty(savePath) && heldByPath.TryGetValue(Normalize(savePath), out var held))
        {
            heldByPath.Remove(Normalize(savePath));
            Current.SetTreeSkills(CoreSaveTreeSkills.AddMissing(Current.TreeSkills(), held.Learned));
            Current.SetOwnedSkills(CoreSavePackKeys.AddMissing(Current.OwnedSkills(), held.Skills));
            Current.SetPackEffects(CoreSavePackKeys.AddMissing(Current.PackEffects(), held.Effects));
            Current.SetCandidateTraits(CoreSaveCandidates.AddMissing(Current.CandidateTraits(), held.Candidates));
        }
        AdoptPresence(campaign, savePath);
        CampaignPresenceBook.Bound(Current);
    }

    // The marker files an older Core wrote for a campaign, each id with its write time (CampaignPresence.LegacyMarkers); set by
    // the game side. Read once per block without the presence field, never written.
    internal static Func<Guid, IEnumerable<(string Id, DateTime WrittenUtc)>> LegacyPresence { get; set; }

    private static void AdoptPresence(Guid campaign, string savePath)
    {
        if (Current.HasPresence) return;
        var legacy = LegacyPresence?.Invoke(campaign);
        DateTime? saved = !string.IsNullOrEmpty(savePath) && File.Exists(savePath) ? File.GetLastWriteTimeUtc(savePath) : null;
        var (adopted, skipped) = CampaignPresenceBook.Adopt(Current, saved, legacy);
        if (adopted + skipped > 0)
            DelversHost.Info($"CORE_PRESENCE_ADOPTED campaign={campaign:D} adopted={adopted} skipped={skipped} saveTime={(saved.HasValue ? "1" : "0")}");
    }

    internal static void Unbind()
    {
        Current = null;
        copyArchiveFirst = false;
    }

    // Binding the block of the loaded file failed: Current is still the throwaway
    // campaign of the load's start, and its block must not reach the save or the campaign's file.
    internal static void BindFailed(Exception ex)
    {
        Report("load", ex);
        Unbind();
    }

    internal static void BeginNewCampaign(Guid campaign)
    {
        Current = CoreSaveData.Create(campaign);
        copyArchiveFirst = false;
        waitedNow = new HashSet<string>(StringComparer.Ordinal);
        DelversHost.Info($"CORE_SAVE_DATA_BOUND campaign={campaign:D} source=new units=0");
        CampaignPresenceBook.Bound(Current);
    }

    internal static void SaveStarted() => savesInProgress++;

    private static bool ownSaveRefused;

    // A refused rewrite of another file on disk leaves the running campaign alone.
    internal static void SaveRefused() => ownSaveRefused = savesInProgress > 0;

    // True when Core refused this save (Refuses).
    internal static bool SaveEnded()
    {
        if (savesInProgress > 0) savesInProgress--;
        var refused = ownSaveRefused;
        ownSaveRefused = false;
        return refused;
    }

    internal static bool IsCampaignSaveTemp(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".json" + TempSuffix, StringComparison.OrdinalIgnoreCase)) return false;
        try { return string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), SaveFolder, StringComparison.OrdinalIgnoreCase); }
        catch (ArgumentException) { return false; }
    }

    // The save the game is about to replace, on a game version Core has not been checked with.
    internal static void BackUp(string path)
    {
        if (IsCampaignSaveTemp(path)) GameVersionBackup.Before(Normalize(path.Substring(0, path.Length - TempSuffix.Length)), GameVersionBackup.Saves);
    }

    // What Decorate takes out of the game's part of a save.
    private sealed class Cuts
    {
        internal string Text;
        internal Dictionary<Guid, string> Owned, Units;
        internal Dictionary<Guid, int> Amounts;
        internal CoreSaveItems.Places Places;
        internal List<CoreSaveResearch.Entry> Research;
        internal List<CoreSaveTasks.Entry> Tasks;
        internal List<CoreSaveSkills.Entry> Skills;
        internal List<CoreSaveTreeSkills.Entry> LearnedBefore, Learned;
        internal List<CoreSavePackEffects.Entry> PackEffects;
        internal List<CoreSaveCandidates.Entry> Candidates;
        internal List<CoreSaveRecords.Entry> Records;
    }

    // target: the save the text belongs to.
    private static Cuts CutOut(string target, string contents)
    {
        // Core's own effects stay out of the game's part (CoreSaveEffects), and its own items are
        // written as their native stand-in (CoreSaveItems); an own key in a unit's item quick slot or in a
        // storage rule's item list is cut out and noted in Core's block instead (CoreSaveItems.Places).
        // Its own units, the first aid research and its tasks, and Core's skills on the units go into
        // Core's block, so a game without Core never meets a key it does not know. The other packs'
        // skills and effects (Frieren) go there too (CoreSavePackKeys); one that waits because its pack
        // is missing now stays in the block.
        var stripped = CoreSaveEffects.Strip(contents, out var removed);
        if (removed > 0) DelversHost.Info("CORE_SAVE_EFFECTS_KEPT_OUT count=" + removed);
        var owned = new Dictionary<Guid, string>();
        var places = new CoreSaveItems.Places();
        stripped = CoreSaveItems.ToNative(stripped, owned, places);
        var amounts = CoreSaveItemReturn.Amounts(stripped, owned);
        if (places.Any) DelversHost.Info($"CORE_SAVE_ITEMS_KEPT_OUT slots={places.QuickSlots.Count} storage={places.Storage.Count} hotbar={places.HotbarSlots.Count}");
        if (places.Missed > 0)
            DelversHost.Warning($"CORE_SAVE_ITEMS_SHAPE_UNKNOWN missed={places.Missed} "
                + (GameVersionBackup.Folder == null ? "(written as stand-ins, not restored on load)" : "(this save is not written)"));
        var units = new Dictionary<Guid, string>();
        stripped = CoreSaveUnits.ToNative(stripped, units);
        if (units.Count > 0) DelversHost.Info("CORE_SAVE_UNITS_KEPT_OUT units=" + units.Count);
        var research = new List<CoreSaveResearch.Entry>();
        stripped = CoreSaveResearch.ToNative(stripped, research);
        var tasks = new List<CoreSaveTasks.Entry>();
        stripped = CoreSaveTasks.ToNative(stripped, tasks);
        if (research.Count + tasks.Count > 0)
            DelversHost.Info($"CORE_SAVE_FIRSTAID_KEPT_OUT research={research.Count} tasks={tasks.Count}");
        blocksByPath.TryGetValue(target, out var fileBlock);
        var learnedBefore = (savesInProgress > 0 && Current != null ? Current : CoreSaveData.ParseAny(fileBlock))?.TreeSkills();
        var learned = new List<CoreSaveTreeSkills.Entry>();
        var unpaid = new List<string>();
        stripped = CoreSaveTreeSkills.ToNative(stripped, learnedBefore, PriceOf, learned, unpaid);
        if (unpaid.Count > 0) DelversHost.Warning($"CORE_SAVE_TREE_SKILLS_BROKEN stage=write skills={unpaid.Count} reason=no-tree-or-points first={unpaid[0]}");
        if (learned.Count > 0) DelversHost.Info("CORE_SAVE_TREE_SKILLS_KEPT_OUT skills=" + learned.Count);
        var skills = new List<CoreSaveSkills.Entry>();
        stripped = CoreSaveSkills.ToNative(stripped, skills);
        if (skills.Count > 0) DelversHost.Info("CORE_SAVE_SKILLS_KEPT_OUT skills=" + skills.Count);
        var packEffects = new List<CoreSavePackEffects.Entry>();
        stripped = CoreSavePackEffects.ToNative(stripped, packEffects);
        if (packEffects.Count > 0) DelversHost.Info("CORE_SAVE_PACK_EFFECTS_KEPT_OUT effects=" + packEffects.Count);
        var candidates = new List<CoreSaveCandidates.Entry>();
        stripped = CoreSaveCandidates.ToNative(stripped, candidates);
        var records = new List<CoreSaveRecords.Entry>();
        stripped = CoreSaveRecords.ToNative(stripped, records);
        if (candidates.Count + records.Count > 0)
            DelversHost.Info($"CORE_SAVE_RECORDS_KEPT_OUT candidateTraits={candidates.Count} records={records.Count}");
        return new Cuts
        {
            Text = stripped, Owned = owned, Units = units, Amounts = amounts, Places = places, Research = research, Tasks = tasks,
            Skills = skills, LearnedBefore = learnedBefore, Learned = learned, PackEffects = packEffects, Candidates = candidates, Records = records
        };
    }

    private static (string Contents, Cuts Cuts) lookedAt;

    // On a game version Core has not been checked with: keys of the mods that Core cannot take out of the game's part would stand in
    // the save as keys the game does not know without them. Such a save is not written, nor one Core cannot look through or put its
    // block into; the file from before and Core's own stay as they are. path is the save itself, not the temporary file.
    internal static bool Refuses(string path, string contents)
    {
        if (GameVersionBackup.Folder == null || string.IsNullOrEmpty(contents) || !IsCampaignSaveTemp(path + TempSuffix)) return false;
        string reason;
        try
        {
            var cuts = CutOut(Normalize(path), contents);
            var left = CoreSaveVersionCheck.Left(CoreSaveBlock.Remove(cuts.Text));
            if (left == 0 && contents.TrimEnd().EndsWith("}", StringComparison.Ordinal))
            {
                lookedAt = (contents, cuts);
                return false;
            }
            reason = left > 0 ? "count=" + left : "not an object";
        }
        catch (Exception ex) { reason = ex.GetType().Name + " " + ex.Message; }
        DelversHost.Error("CORE_SAVE_REFUSED " + reason + " file=" + Path.GetFileName(path)
            + ": this game version stores saves in another way and Core cannot keep the data of the mods apart; the file stays as it was.");
        return true;
    }

    // The text the game is about to write; unchanged unless it is a campaign save.
    internal static string Decorate(string path, string contents)
    {
        if (string.IsNullOrEmpty(contents) || !IsCampaignSaveTemp(path)) return contents;
        var target = Normalize(path.Substring(0, path.Length - TempSuffix.Length));
        var cuts = string.Equals(lookedAt.Contents, contents, StringComparison.Ordinal) ? lookedAt.Cuts : CutOut(target, contents);
        lookedAt = default;
        var (stripped, owned, places, amounts, units) = (cuts.Text, cuts.Owned, cuts.Places, cuts.Amounts, cuts.Units);
        var (research, tasks, skills) = (cuts.Research, cuts.Tasks, cuts.Skills);
        var (learnedBefore, learned) = (cuts.LearnedBefore, cuts.Learned);
        var (packEffects, candidates, records) = (cuts.PackEffects, cuts.Candidates, cuts.Records);
        var ownSave = savesInProgress > 0 && Current != null;
        blocksByPath.TryGetValue(target, out var fileBlock);
        string block;
        if (ownSave)
        {
            try { BeforeOwnSave?.Invoke(); }
            catch (Exception ex) { Report("before-save", ex); }
            Current.SetOwnedItems(owned);
            Current.SetItemAmounts(amounts);
            Current.SetItemPlaces(places);
            Current.SetOwnedUnits(units);
            Current.SetResearch(research);
            Current.SetTasks(tasks);
            Current.SetOwnedSkills(CoreSaveSkills.Carry(skills, Current.OwnedSkills(), Known, stripped, waitedNow));
            Current.SetTreeSkills(CoreSaveTreeSkills.Carry(learned, learnedBefore, Known, stripped, waitedNow));
            Current.SetPackEffects(CoreSavePackEffects.Carry(packEffects, Current.PackEffects(), Known, stripped, waitedNow));
            Current.SetCandidateTraits(CoreSaveCandidates.Carry(candidates, Current.CandidateTraits(), Known, stripped, waitedNow));
            Current.SetRecords(records);
            block = Current.Serialize();
        }
        else
        {
            block = fileBlock;
            var known = CoreSaveData.ParseAny(block);
            if (known == null && owned.Count == 0 && !places.Any && units.Count == 0 && research.Count == 0 && tasks.Count == 0 && skills.Count == 0 && learned.Count == 0
                && packEffects.Count == 0 && candidates.Count == 0 && records.Count == 0)
                return stripped;
            known ??= CoreSaveData.Create(Guid.Empty);
            known.SetOwnedItems(owned);
            known.SetItemAmounts(amounts);
            known.SetItemPlaces(places);
            known.SetOwnedUnits(units);
            known.SetResearch(research);
            known.SetTasks(tasks);
            var waited = WaitedOf(target);
            known.SetOwnedSkills(CoreSaveSkills.Carry(skills, known.OwnedSkills(), Known, stripped, waited));
            known.SetTreeSkills(CoreSaveTreeSkills.Carry(learned, learnedBefore, Known, stripped, waited));
            known.SetPackEffects(CoreSavePackEffects.Carry(packEffects, known.PackEffects(), Known, stripped, waited));
            known.SetCandidateTraits(CoreSaveCandidates.Carry(candidates, known.CandidateTraits(), Known, stripped, waited));
            known.SetRecords(records);
            block = known.Serialize();
        }
        var result = CoreSaveBlock.Append(stripped, block);
        if (ReferenceEquals(result, stripped))
        {
            Report("append", new InvalidOperationException("the save text does not end like a JSON object"));
            return stripped;
        }
        blocksByPath[target] = block;
        if (ownSave) WriteArchive(Current.Campaign, block);
        DelversHost.Info(WrittenLine(ownSave, ownSave ? Current.Campaign : Guid.Empty, Path.GetFileName(target)));
        return result;
    }

    internal static string WrittenLine(bool own, Guid campaign, string file)
        => own ? $"CORE_SAVE_WRITTEN scope=own campaign={campaign:D} file={file}" : $"CORE_SAVE_WRITTEN scope=rewrite file={file}";

    // A file that names a field twice counts as damaged, like any other text that is not a block.
    private static CoreSaveData ParseArchive(string path, Guid campaign)
    {
        try { return CoreSaveData.Parse(ReadArchive(path), campaign); }
        catch (ArgumentException ex)
        {
            Report("archive-parse", ex);
            return null;
        }
    }

    private static string ReadArchive(string path)
    {
        if (path == null || !File.Exists(path)) return null;
        try { return File.ReadAllText(path); }
        catch (Exception ex)
        {
            Report("archive-read", ex);
            return null;
        }
    }

    // Never fails the save: the block in the save itself already holds the data.
    private static void WriteArchive(Guid campaign, string block)
    {
        var path = ArchivePath(campaign);
        if (path == null) return;
        var temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            CopyArchiveOnce(campaign, path);
            GameVersionBackup.Before(path, GameVersionBackup.Campaigns);
            GameVersionBackup.Before(ArchiveCopyPath(campaign), GameVersionBackup.Campaigns);
            if (GameVersionBackup.Folder != null) block = CoreSaveVersionCheck.WithOlder(block, ParseArchive(path, campaign));
            File.WriteAllText(temp, block);
            File.Move(temp, path, true);
        }
        catch (Exception ex)
        {
            Report("archive-write", ex);
            try { if (File.Exists(temp)) File.Delete(temp); }
            catch (Exception) {  }
        }
    }

    private static void CopyArchiveOnce(Guid campaign, string path)
    {
        if (!copyArchiveFirst) return;
        copyArchiveFirst = false;
        try
        {
            var copy = ArchiveCopyPath(campaign);
            if (!File.Exists(path) || File.Exists(copy)) return;
            File.Copy(path, copy);
            DelversHost.Info("CORE_SAVE_ARCHIVE_COPIED file=" + Path.GetFileName(copy));
        }
        catch (Exception ex) { Report("archive-copy", ex); }
    }

    internal static void Report(string stage, Exception ex)
    {
        lock (reported)
            if (!reported.Add(stage)) return;
        DelversHost.Error("CORE_SAVE_DATA_FAILED stage=" + stage + ": " + ex);
    }

    private static string Normalize(string path)
    {
        try { return Path.GetFullPath(path); }
        catch (Exception) { return path; }
    }
}
