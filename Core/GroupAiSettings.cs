namespace DungeonSettlersDelvers.Core;

internal static class GroupAiSettings
{
    private static bool? testOverride;
    private static bool? lastLocked;

    internal static bool Enabled
    {
        get
        {
            if (testOverride.HasValue) return testOverride.Value;
            if (!CoreSettings.GroupAiEnabled) return false;
            return !LockedNow();
        }
    }

    internal static bool AddsFirst => CoreSettings.GroupAiAddsFirst;

    internal static bool Locked => GroupAiLockRules.Locked((int)CoreGame.CombatLevel());

    internal static bool SetForTest(bool on)
    {
        testOverride = on;
        GroupAiPolicy.ResetCampaign();
        DelversHost.Info("CORE_AI_TEST enabled=" + (on ? "true" : "false"));
        return true;
    }

    internal static void ResetLifecycle()
    {
        testOverride = null;
        lastLocked = null;
        GroupAiRocks.ResetLifecycle();
        GroupAiPolicy.ResetCampaign();
    }

    private static bool LockedNow()
    {
        var level = (int)CoreGame.CombatLevel();
        var locked = GroupAiLockRules.Locked(level);
        if (lastLocked != locked)
        {
            lastLocked = locked;
            DelversHost.Info(GroupAiLockRules.Line(locked, level));
            if (locked) GroupAiPolicy.ResetCampaign();
        }
        return locked;
    }
}
