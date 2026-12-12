namespace DungeonSettlersDelvers.Core;

// Whether the game knows a skill or effect key now, for the keys Core keeps out of a save (CoreSavePackKeys): a pack's key the
// game does not know goes not back into the text it reads. The data sheets are read at boot, before any campaign loads.
internal static class CoreSaveKnownKeys
{
    internal static bool Known(string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        try
        {
            var sheets = DataSheetManager.Instance;
            if (sheets == null) return false;
            return key.StartsWith("SKILL_", StringComparison.Ordinal) ? sheets.GetSkillData(key) != null : sheets.GetAffecterData(key) != null;
        }
        catch (Exception)
        {
            // The sheet throws for a key it never had.
            return false;
        }
    }
}
