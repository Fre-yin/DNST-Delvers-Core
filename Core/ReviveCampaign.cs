using System.Collections;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class ReviveCampaign
{
    private const float StartTimeoutSeconds = 300f;
    private const float StopAfterSeconds = 60f;
    private static bool clockRunning;
    private static bool reported;

    internal static void ResetLifecycle()
    {
        ReviveService.ResetLifecycle();
        ReviveSnapshots.ResetLifecycle();
        ReviveSicknessBars.ResetLifecycle();
        ReviveSicknessHudPatch.ResetScene();
        WoundBars.ResetLifecycle();
        CoreGame.ResetLifecycle();
        reported = false;
    }

    internal static void OnCampaignBound()
    {
        EquipmentMarker.OnCampaignBound();
        BanditRoomFeatureView.ResetCampaign();
        KitDrops.ResetCampaign();
        BossEffects.ResetCampaign();
        ReviveService.ResetCampaign();
        ReviveSnapshots.ResetCampaign();
        ReviveSickness.ResetCampaign();
        ReviveSicknessBars.ResetCampaign();
        ReviveSicknessHudPatch.ResetScene();
        Wounds.ResetCampaign();
        ShieldFlight.ResetCampaign();
        GroundEffects.ResetCampaign();
    }

    // The game has finished loading a save: the units exist. The sickness comes back first, so
    // the snapshot afterwards already sees it.
    internal static void OnCampaignLoaded()
    {
        Guard("restore", ReviveSickness.Restore);
        ApocalypseHooks.Run("wound-load", Wounds.OnLoaded);
        Guard("lifebloom-load", Lifebloom.OnLoaded);
        Guard("bandage-heal-load", BandageHeal.OnLoaded);
        Guard("boss-effects", BossItems.RestoreEffects);
        Guard("ground-effects", GroundEffects.OnLoaded);
        Guard("bandit-difficulty", BanditDifficulty.RestoreLoaded);
        Guard("formation-sleep", TacticalFormationSleep.OnLoaded);
        Guard("loaded", () => { ReviveSnapshots.TakeAll("load"); });
        Guard("price", ReviveScroll.ApplyPrice);
        StartClock();
    }

    internal static void OnNewCampaign()
    {
        Guard("price", ReviveScroll.ApplyPrice);
        StartClock();
    }

    // Inside the game's own save, just before Core's block is written. Autosaves run at every map
    // change, so this also makes sure the clock runs after one.
    internal static void BeforeSave()
    {
        Guard("save", () => { ReviveSnapshots.TakeAll("save"); });
        Guard("sickness-save", ReviveSickness.SyncToSave);
        Guard("lifebloom-save", Lifebloom.SyncToSave);
        Guard("bandage-heal-save", BandageHeal.SyncToSave);
        StartClock();
    }

    private static void StartClock()
    {
        if (clockRunning) return;
        clockRunning = true;
        try { DelversHost.StartCoroutine(Clock()); }
        catch (Exception ex)
        {
            clockRunning = false;
            Report("clock-start", ex);
        }
    }

    private static IEnumerator Clock()
    {
        var idleSince = Time.unscaledTime;
        var started = false;
        var next = 0f;
        try
        {
            while (true)
            {
                yield return null;
                if (Time.unscaledTime < next) continue;
                next = Time.unscaledTime + 1f;
                var flow = CoreGame.Flow;
                if (flow == null || !flow.IsCampaignStarted)
                {
                    var limit = started ? StopAfterSeconds : StartTimeoutSeconds;
                    if (Time.unscaledTime - idleSince > limit) yield break;
                    continue;
                }
                started = true;
                idleSince = Time.unscaledTime;
                if (!CoreGame.CampaignReady) continue;
                Guard("near-death", ReviveSnapshots.CheckNearDeath);
                Guard("sickness", ReviveSickness.Tick);
                ApocalypseHooks.Run("wound-tick", Wounds.Tick);
                Guard("wound-tooltip", WoundTooltip.Refresh);
                ApocalypseHooks.Run("lifebloom-tick", Lifebloom.Tick);
                Guard("skill-upkeep", SkillUpkeepClock.Tick);
                Guard("second-shield", SecondShield.Tick);
                Guard("hints", FirstHints.Tick);
                Guard("wound-probe", WoundProbe.Clock);
            }
        }
        finally { clockRunning = false; }
    }

    private static void Guard(string stage, Action action)
    {
        try { action(); }
        catch (Exception ex) { Report(stage, ex); }
    }

    private static void Report(string stage, Exception ex)
    {
        if (reported) return;
        reported = true;
        DelversHost.Error("CORE_REVIVE_CAMPAIGN_FAILED stage=" + stage + ": " + ex);
    }
}
