using HarmonyLib;
#if BEPINEX
using IExecutionData = global::Refactor.Combat.IExecutionData;
#else
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
#endif

namespace DungeonSettlersDelvers.Core;

// After the game processed an execution: a landed hit on the bandits' healer is kept for her protection
// (GroupAiBandits.OnDamage). Arguments bound by name.
[HarmonyPatch(typeof(TickEvent), "CallOnAfterProcess")]
internal static class GroupAiBanditDamagePatch
{
    private static void Postfix(IExecutionData data)
    {
        try { GroupAiBandits.OnDamage(data); }
        catch (Exception ex) { ApocalypseHooks.Report("bandit-healer-damage", ex); }
        try { GroupAiPartyHits.OnDamage(data); }
        catch (Exception ex) { ApocalypseHooks.Report("party-hits", ex); }
        try { GroupAiLeave.OnDamage(data); }
        catch (Exception ex) { ApocalypseHooks.Report("formation-left", ex); }
        try { GroupAiLow.OnProcessed(data); }
        catch (Exception ex) { ApocalypseHooks.Report("ai-low", ex); }
    }
}

// Every game tick: the bandits' taunts start and end on time (GroupAiBandits.OnGameTick) and the group AI's move orders are
// followed to their end (GroupAiMoveWatch.OnGameTick). TickFlowHandler.Tick has its own address and one caller (TickFlow.Tick);
// without bandits that decided and without open move orders both return at once.
[HarmonyPatch(typeof(TickFlowHandler), nameof(TickFlowHandler.Tick))]
internal static class GroupAiBanditTickPatch
{
    private static int failures;

    private static void Postfix(TickFlowHandler __instance)
    {
        try { Wounds.OnQueueRan(__instance); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_WOUND_QUEUE_FAILED: " + ex.Message);
        }
        try { GroupAiBandits.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_BANDIT_TICK_FAILED: " + ex.Message);
        }
        try { BanditSummons.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BANDIT_SUMMONS_FAILED: " + ex.Message);
        }
        try { BanditSeedTally.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_SEED_TALLY_FAILED: " + ex.Message);
        }
        try { SilencedEnemies.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_SILENCED_WATCH_FAILED: " + ex.Message);
        }
        try { BandageOtherWatch.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BANDAGE_WATCH_FAILED: " + ex.Message);
        }
        try { GroupAiBandits.DropAnnouncements(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_BANDIT_ANNOUNCED_DROP_FAILED: " + ex.Message);
        }
        try { GroupAiLedArea.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_LED_AREA_FAILED: " + ex.Message);
        }
        try { GroupAiPolicy.DropAnnouncements(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ANNOUNCED_DROP_FAILED: " + ex.Message);
        }
        try { GroupAiMoveWatch.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_MOVE_WATCH_FAILED: " + ex.Message);
        }
        try { GroupAiHoldAttack.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_HOLD_ATTACK_FAILED: " + ex.Message);
        }
        try { GroupAiHealFirst.OnGameTick(CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_HEAL_FIRST_FAILED: " + ex.Message);
        }
        try { GroupAiFormation.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FORMATION_FAILED: " + ex.Message);
        }
        // Walks whose path leads into a running area of their own side (GroupAiZones.WatchWays); without one it returns at once.
        try { GroupAiZones.WatchWays(CoreGame.InMap, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ZONE_WAYS_FAILED: " + ex.Message);
        }
        try { GroupAiLeave.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FORMATION_LEFT_FAILED: " + ex.Message);
        }
        try { GroupAiRockWatch.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ROCK_WATCH_FAILED: " + ex.Message);
        }
        try { GroupAiAftercare.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_AFTERCARE_FAILED: " + ex.Message);
        }
        // The healers fill the party up after a fight, with the group AI or the formation.
        try { GroupAiFillUp.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_FILLUP_FAILED: " + ex.Message);
        }
        try { GroupAiAreaDodge.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ZONE_WATCH_FAILED: " + ex.Message);
        }
        try { LifebloomSlotIcon.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_ICON_TICK_FAILED: " + ex.Message);
        }
        try { Lifebloom.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_BLOOM_TICK_FAILED: " + ex.Message);
        }
        // The heal of the bandages put on.
        try { BandageHeal.OnGameTick(); }
        catch (Exception ex) { ApocalypseHooks.Report("bandage-heal", ex); }
        try { LifebloomSlotCooldown.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_LIFEBLOOM_CD_TICK_FAILED: " + ex.Message);
        }
        EquipmentMarker.OnGameTick();
        BanditRoomFeatureView.OnGameTick();
        try { WoundFloor.OnGameTick(); }
        catch (Exception ex) { ApocalypseHooks.Report("wound-floor", ex); }
        try
        {
            BanditCampFurnish.OnGameTick();
            BanditCampWake.OnGameTick();
            BanditCampHome.OnGameTick();
            BanditGroupWake.FlushDelayed();
            CampGuardianStones.OnGameTick();
        }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BANDITS_CAMP_FURNISH_FAILED: " + ex.Message);
        }
        try { WoundBodyArt.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_WOUND_FX_BODYART_TICK_FAILED: " + ex.Message);
        }
        // Effects on places: who walked in or out since the last tick.
        try { GroundEffects.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_GROUND_EFFECT_TICK_FAILED: " + ex.Message);
        }
        try { BossEffects.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_BOSS_EFFECT_TICK_FAILED: " + ex.Message);
        }
        try { Wounds.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_WOUND_GAME_TICK_FAILED: " + ex.Message);
        }
        try { GroupAiBandageUse.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_BANDAGE_TICK_FAILED: " + ex.Message);
        }
        try { GroupAiStunnedOrder.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ORDER_HELD_TICK_FAILED: " + ex.Message);
        }
        try { GroupAiRoles.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_ROLE_TICK_FAILED: " + ex.Message);
        }
        try { GroupAiStance.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_STANCE_TICK_FAILED: " + ex.Message);
        }
        try { GroupAiHandPlace.OnGameTick(); }
        catch (Exception ex)
        {
            if (++failures <= 3) DelversHost.Warning("CORE_AI_HAND_PLACE_FAILED: " + ex.Message);
        }
    }
}