namespace DungeonSettlersDelvers.Core;

// Which parts of a campaign run on Apocalypse. The save itself keeps the native Downfall level,
// so a save without Core loads as Downfall and no unknown level reaches the save or the game's
// analytics. The mark lives in Core's block of the save (CoreSaveData) and travels with it, Steam
// Cloud included.
internal readonly struct ApocalypseMark
{
    internal ApocalypseMark(bool combat, bool management) { Combat = combat; Management = management; }

    internal bool Combat { get; }
    internal bool Management { get; }
    internal bool Any => Combat || Management;
}

// The pure part of ApocalypseDifficulty, so the offline tests cover it: what the
// campaign screen has selected, what is remembered when the player starts, which Apocalypse parts the
// loaded or newly created campaign has, and whether a creation may use up the "next campaign is a test
// campaign" marker. ApocalypseDifficulty keeps one State and does the game side (panel, log, save data).
internal static class ApocalypseDifficultyRules
{
    // The game's highest level. Apocalypse is the step above it: the screen shows it while the game's
    // own value stays Downfall.
    internal const int Downfall = 4;

    // The difficulties of a campaign the game is about to create from the campaign screen.
    internal readonly record struct RequestedDifficulty(int Combat, int Management);

    // The result of one arrow step for one part: whether Core handled it (the game's step is then
    // skipped), the selection afterwards, and whether the selection changed.
    internal readonly record struct StepResult(bool Handled, bool Selected, bool Changed);

    internal readonly record struct State(bool CombatSelected, bool ManagementSelected,
        bool PendingCombat, bool PendingManagement, bool CreatingFromScreen, bool ActiveCombat, bool ActiveManagement)
    {
        internal bool Selected(bool combat) => combat ? CombatSelected : ManagementSelected;

        // True while the screen shows Apocalypse in place of the game's Downfall step.
        internal bool Shows(bool combat, int difficulty) => difficulty == Downfall && Selected(combat);

        internal State WithSelected(bool combat, bool selected)
            => combat ? this with { CombatSelected = selected } : this with { ManagementSelected = selected };

        internal State SelectionCleared()
            => this with { CombatSelected = false, ManagementSelected = false, PendingCombat = false, PendingManagement = false };

        internal State ActiveCleared() => this with { ActiveCombat = false, ActiveManagement = false };

        // The screen's last call before the game creates the campaign.
        internal State Remembered(int combatDifficulty, int managementDifficulty)
            => this with
            {
                PendingCombat = CombatSelected && combatDifficulty == Downfall,
                PendingManagement = ManagementSelected && managementDifficulty == Downfall,
            };

        // The game begins a new campaign. Without a request (the game also does this at the start of
        // every load, with a throwaway campaign) nothing of an earlier campaign may stay active, and
        // the creation is not the screen's.
        internal State Begun(RequestedDifficulty? request)
        {
            var combat = request is { } asked && PendingCombat && asked.Combat == Downfall;
            var management = request is { } other && PendingManagement && other.Management == Downfall;
            return SelectionCleared() with { ActiveCombat = combat, ActiveManagement = management, CreatingFromScreen = request != null };
        }

        internal State Loaded(ApocalypseMark mark) => this with { ActiveCombat = mark.Combat, ActiveManagement = mark.Management };

        internal bool ClaimsTestMark(NextCampaignTest next) => CreatingFromScreen && next.Consume();

        internal State Created() => this with { CreatingFromScreen = false };
    }

    // Hell, the step above Downfall that the mod hell-difficulty gives the game itself (its own value 5).
    internal const int Hell = 5;

    internal static StepResult Step(int current, bool selected, bool increase, bool available, bool hell = false)
    {
        if (current == Hell && hell && !increase && available) return new StepResult(false, true, true);
        if (current != Downfall) return new StepResult(false, false, false);
        if (increase)
        {
            if (selected) return hell ? new StepResult(false, false, true) : new StepResult(true, true, false);
            return available ? new StepResult(true, true, true) : new StepResult(false, false, false);
        }
        return selected ? new StepResult(true, false, true) : new StepResult(false, false, false);
    }

    internal static ApocalypseMark Checked(ApocalypseMark mark, (int Combat, int Management)? game, bool testCampaign = false)
        => game is { } values && !testCampaign
            ? new ApocalypseMark(mark.Combat && values.Combat == Downfall, mark.Management && values.Management == Downfall) : mark;

    internal static string IgnoredLine(Guid campaign, ApocalypseMark mark, ApocalypseMark kept, (int Combat, int Management) game)
        => "CORE_APOCALYPSE_MARK_IGNORED campaign=" + campaign.ToString("D")
            + " combat=" + (mark.Combat && !kept.Combat ? game.Combat.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-")
            + " management=" + (mark.Management && !kept.Management ? game.Management.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-");
}
