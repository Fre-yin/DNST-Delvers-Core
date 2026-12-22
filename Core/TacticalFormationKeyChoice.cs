using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// The formation's key in the Delvers menu: a click on its button waits for the next key, which is kept as Core's own setting; the
// game's key settings stay untouched. A key the game binds is refused and the wait goes on; Escape or closing the menu ends it.
internal static class TacticalFormationKeyChoice
{
    private static bool waiting;
    private static int refused;

    internal static string Caption()
    {
        var key = TacticalFormationKey.Current;
        if (waiting) return refused == 0 ? MenuText.Pick(QolText.KeyWaiting) : Taken(refused);
        return TacticalFormationKey.KeyFree ? TacticalFormationKeyRules.Label(key) : Taken(key);
    }

    internal static void Begin()
    {
        waiting = true;
        refused = 0;
    }

    // Ends the wait without a change; false when nothing waited.
    internal static bool End()
    {
        var waited = waiting;
        waiting = false;
        refused = 0;
        return waited;
    }

    // Each frame while the menu is open; true when a key was taken or refused.
    internal static bool Frame()
    {
        if (!waiting) return false;
        foreach (var key in TacticalFormationKeyRules.Choosable)
        {
            if (!Input.GetKeyDown((KeyCode)key)) continue;
            if (Choose(key)) End();
            else refused = key;
            return true;
        }
        return false;
    }

    internal static bool Choose(int key)
    {
        var accepted = TacticalFormationKeyRules.Choosable.Contains(key) && TacticalFormationKey.FreeOf(key);
        DelversHost.Info($"CORE_TACTICAL_KEY_CHOICE key={TacticalFormationKeyRules.Label(key)} accepted={(accepted ? 1 : 0)}");
        if (accepted) TacticalFormationKey.Choose(key);
        return accepted;
    }

    private static string Taken(int key) => string.Format(MenuText.Pick(QolText.KeyTaken), TacticalFormationKeyRules.Label(key));
}
