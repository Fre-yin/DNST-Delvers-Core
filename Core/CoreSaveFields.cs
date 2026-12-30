namespace DungeonSettlersDelvers.Core;

// The fields of the game's save classes that Core looks for by name in the text of a save (the CoreSave classes). The text carries the
// name of the field, so nothing in the code refers to it. From here they get into GameBaseline.txt: when an update renames one, Core
// stays off at the start instead of missing its own data while saving. A new field beside them does no harm in
// most places. Between two that Core reads as neighbours (Guid and Key, the four of a skill tree) it does; then the look through the
// save before writing finds the keys left over, and the save is not written (CoreSaveStore.Refuses).
internal static class CoreSaveFields
{
    internal static readonly (Type Owner, string[] Names)[] Searched =
    {
        (typeof(EntitySaveData), new[] { "Guid", "Key" }),
        (typeof(ItemHolder), new[] { "Guid", "Key", "Amount" }),
        (typeof(ComponentSaveData), new[] { "Type", "Data" }),
        (typeof(SkillComponentSaveData), new[] { "ActiveSkills", "Cooldowns", "SkillDurations", "AutoUse" }),
        (typeof(AffecterComponentSaveData), new[] { "AffecterHolders", "InactiveMoodCauseHolders" }),
        (typeof(AffecterHolder), new[] { "Key", "Stack", "Duration", "InitialDuration" }),
        (typeof(SkillTreeSaveData), new[] { "SkillTrees", "ExtraSkills", "UsedSkillPoints", "LearnedSkills" }),
        (typeof(StatusComponentSaveData), new[] { "ProgressionStats" }),
        (typeof(QuickSlotSaveData), new[] { "QuickSlots", "ItemQuickSlotKey" }),
        (typeof(StorageAllowBanSaveData), new[] { "AvailableItems" }),
        (typeof(ResearchSaveData), new[] { "ResearchDatas", "ResearchKeyQueue" }),
        (typeof(TaskContainerSaveData), new[] { "AllTasks" }),
        (typeof(CraftingTaskSaveData), new[] { "RecipeKey" }),
        (typeof(ClanSaveData), new[] { "CampaignGuid", "AvailableRecruitCandidates" }),
        (typeof(RecruitCandidateData), new[] { "UnitProfileKey", "NameTextKey", "BackgroundTrait", "IndividualTraits" }),
        (typeof(ExpeditionItemSaveData), new[] { "NetChanges" }),
        (typeof(InGameRecordSaveData), new[] { "States", "Times", "Counts", "Bools" }),
        (typeof(ReportSaveData), new[] { "InGameRecordData" }),
        (typeof(CampaignSaveData), new[] { "CombatLogSaveData" })
    };

    // The same for values of the game's enums: a save names the free skill points and the two kinds of skill trees by them
    // (CoreSaveTreeSkills).
    internal static readonly string[] SearchedValues =
    {
        nameof(StatType.MainSkillPoint), nameof(StatType.SubSkillPoint), nameof(SkillTreeType.Main), nameof(SkillTreeType.Sub)
    };
}
