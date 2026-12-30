using HarmonyLib;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

public static partial class DelversCoreRuntime
{
    // static readonly, not const: a const would be baked into every pack at its build time, so an older pack would report its
    // own Core version after a Core update. The minimum versions below stay const on purpose: they are the pack's own
    // requirement. The version goes up with every change of the public API.
    public static readonly string ApiVersion = "1.41.0";
    public const string MinimumApiVersionForUniqueCandidatePredicates = "1.1.0";
    public const string MinimumApiVersionForFixedTraits = "1.2.0";
    public const string MinimumApiVersionForLoadIntegrations = "1.3.0";
    public const string MinimumApiVersionForNativeValueLists = "1.4.0";
    public const string MinimumApiVersionForSaveKeyRenames = "1.4.0";
    public const string MinimumApiVersionForMenuPages = "1.5.0";
    // Test campaigns by GUID, central uniqueness, "recruitment free", forced founder offers.
    public const string MinimumApiVersionForTestCampaigns = "1.6.0";
    public const string MinimumApiVersionForTreeSkills = "1.38.0";
    public const string MinimumApiVersionForCampaignGuid = CampaignGuidRules.ApiVersion;
    public const string MinimumApiVersionForSettingsCopy = CoreSettingsCopyRules.ApiVersion;
    public const string MelonAssemblyName = "DungeonSettlersDelvers.Core.MelonLoader";
    public const string BepInExPluginId = "fre-yin.dungeonsettlers.delvers.core";
    public static readonly string SupportedBuilds = GameVersionGate.Builds;
    private static readonly object Gate = new();
    private static string loaderProfile;
    private static string harmonyOwner;
    private static bool initialized;
    private static readonly PackIntegrationRegistry<RecruitHelper> Integrations = CoreRegistries.Track(new PackIntegrationRegistry<RecruitHelper>());
    private static readonly UniqueCandidatePredicateRegistry<RecruitCandidateData> UniqueCandidatePredicates = CoreRegistries.Track(new UniqueCandidatePredicateRegistry<RecruitCandidateData>());
    internal static readonly FixedTraitRegistry FixedTraits = CoreRegistries.Track(new FixedTraitRegistry());
    private static readonly PackLoadIntegrationRegistry LoadIntegrations = CoreRegistries.Track(new PackLoadIntegrationRegistry());
    internal static readonly SaveKeyRenameRegistry SaveKeyRenames = CoreRegistries.Track(new SaveKeyRenameRegistry());
    internal static readonly DelversMenuRegistry MenuPages = CoreRegistries.Track(new DelversMenuRegistry());
    private static readonly TestCampaignSwitches TestSwitches = CoreRegistries.Track(
        new TestCampaignSwitches(CampaignPresence.IsTestCampaign));
    private static IDisposable corePage;

    public static bool IsReady { get { lock (Gate) return initialized; } }
    public static string LoaderProfile { get { lock (Gate) return loaderProfile; } }
    internal static string HarmonyOwner { get { lock (Gate) return harmonyOwner; } }
    public static bool IsSaveAllowed => LoadIntegrityGuard.IsSaveAllowed;
    public static string SaveBlockReason => LoadIntegrityGuard.SaveBlockReason;

    public static bool SupportsApi(string minimumVersion)
    {
        if (!Version.TryParse(ApiVersion, out var actual) || !Version.TryParse(minimumVersion, out var minimum))
            return false;
        return actual.Major == minimum.Major && actual >= minimum;
    }

    public static IDisposable RegisterRecruitmentIntegration(string packId,
        Action<RecruitHelper> onCampaignRefreshed, Func<bool> suppressNativeFounderRolls)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return Integrations.Register(packId, onCampaignRefreshed, suppressNativeFounderRolls);
        }
    }

    public static IDisposable RegisterUniqueCandidatePredicate(string packId,
        Func<RecruitCandidateData, bool> predicate)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return UniqueCandidatePredicates.Register(packId, predicate);
        }
    }

    // Traits a pack character always has, in the order a fresh unit stores them.
    // If a save was written while the pack was inactive, Core restores missing
    // ones from the surviving profile ID when the save is loaded again.
    public static IDisposable RegisterFixedTraits(string packId, string profileKey,
        IEnumerable<string> orderedTraitKeys)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return FixedTraits.Register(packId, profileKey, orderedTraitKeys);
        }
    }

    // IDs a pack renamed although players' saves still contain the old ones (old key to new
    // key). Core rewrites them in the save text before the game parses it. Keys may use
    // letters, digits and underscores; an old key belongs to one pack; chains are rejected.
    public static IDisposable RegisterSaveKeyRenames(string packId,
        IReadOnlyDictionary<string, string> renames)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return SaveKeyRenames.Register(packId, renames);
        }
    }

    // Whether a basic attack of the unit that taunts whom it hits may do so on this enemy. False only for a second tank of the formation, while
    // another one holds the enemies of the fight: it takes an enemy on itself to help a member or by an order of the player. Since API 1.41.0.
    public static bool MayTaunt(IEntity unit, IEntity foe) => GroupAiSecondTank.MayTaunt(unit, foe);

    public static IReadOnlyList<string> GetFixedTraits(string profileKey)
        => FixedTraits.TryGet(profileKey, out _, out var traits) ? traits : null;

    // A page of the Delvers menu, the entry under "Quit" in the title menu. Rows are dictionaries, built with DelversMenuRows or
    // by hand, so mods without a reference to Core can register through reflection. The menu asks for the rows whenever the page
    // is opened. Since API 1.5.0.
    public static IDisposable RegisterMenuPage(string packId, string title,
        Func<IEnumerable<IReadOnlyDictionary<string, object>>> rows)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return MenuPages.Register(packId, title, rows);
        }
    }

    // Opens the Delvers menu, on the page of the given pack if it has one.
    public static void OpenMenu(string packId = null)
    {
        if (!IsReady) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
        DelversMenuWindow.Open(packId);
    }

    public static bool IsMenuOpen => DelversMenuWindow.IsOpen;

    public static void CloseMenu() => DelversMenuWindow.Close();

    public static IDisposable RegisterLoadIntegration(string packId,
        BeforeComponentsDeserializeHandler beforeComponentsDeserialize = null,
        BeforeUnitProfileDeserializeHandler beforeUnitProfileDeserialize = null,
        AfterUnitProfileDeserializeHandler afterUnitProfileDeserialize = null,
        AfterCampaignLoadedHandler afterCampaignLoaded = null)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return LoadIntegrations.Register(packId, beforeComponentsDeserialize,
                beforeUnitProfileDeserialize, afterUnitProfileDeserialize, afterCampaignLoaded);
        }
    }

    public static void AuditFixedTraitRestore()
    {
        if (!IsReady) throw new InvalidOperationException("Core fixed-trait restore is not active.");
        FixedTraitRestore.RunAudit();
    }

    public static void AuditNativeFounders()
    {
        if (!IsReady) throw new InvalidOperationException("Core founder registration is not active.");
        NativeFoundersAudit.Run();
    }

    internal static bool SuppressNativeFounderRolls
    {
        get
        {
            return Integrations.AnyPolicy((packId, ex) =>
                DelversHost.Warning("CORE_PACK_POLICY_FAILED pack=" + packId + ": " + ex.Message));
        }
    }

    internal static UniqueCandidateLockPolicy GetUniqueCandidateLockPolicy(RecruitCandidateData candidate)
    {
        if (candidate == null) return UniqueCandidateLockPolicy.None;
        if (NativeFounders.IsUniqueCandidate(candidate)) return UniqueCandidateLockPolicy.PrimaryTraits;
        return UniqueCandidatePredicates.IsUnique(candidate, (packId, ex) =>
                DelversHost.Warning("CORE_UNIQUE_CANDIDATE_PREDICATE_FAILED pack=" + packId + ": " + ex.Message))
            ? UniqueCandidateLockPolicy.ProfileOrPrimaryTraits
            : UniqueCandidateLockPolicy.None;
    }

    internal static void NotifyCampaignRefreshed(RecruitHelper helper)
    {
        try { NativeFoundersGuild.ObservePlayerUnits(helper); }
        catch (Exception ex) { DelversHost.Warning("CORE_CAMPAIGN_REFRESH_FAILED: " + ex.Message); }
        Integrations.Notify(helper, (packId, ex) =>
            DelversHost.Warning("CORE_PACK_CAMPAIGN_REFRESH_FAILED pack=" + packId + ": " + ex.Message));
        try { NativeFoundersGuild.LoosenExistingForTest(helper); }
        catch (Exception ex) { DelversHost.Warning("CORE_TEST_RECRUITMENT_FREE_FAILED: " + ex.Message); }
    }

    internal static void NotifyBeforeComponentsDeserialize(
        ComponentSaveList saved,
        IEntity entity)
        => LoadIntegrations.NotifyBeforeComponents(saved, entity, ReportLoadIntegrationFailure);

    internal static void NotifyBeforeUnitProfileDeserialize(ComponentSaveBaseData saved, IEntity entity)
        => LoadIntegrations.NotifyBeforeProfile(saved, entity, ReportLoadIntegrationFailure);

    internal static void NotifyAfterUnitProfileDeserialize(UnitProfileComponent profile)
        => LoadIntegrations.NotifyAfterProfile(profile, ReportLoadIntegrationFailure);

    internal static void NotifyAfterCampaignLoaded(CampaignDataContainer campaign)
    {
        LoadIntegrations.NotifyAfterCampaign(campaign, ReportLoadIntegrationFailure);
        ReviveCampaign.OnCampaignLoaded();
    }

    internal static void AuditLoadPatches()
        => LoadPatchAudit.Run(harmonyOwner);

    private static void ReportLoadIntegrationFailure(string packId, string stage, Exception exception)
    {
        DelversHost.Error("CORE_PACK_LOAD_CALLBACK_FAILED pack=" + packId
            + " stage=" + stage + " error=" + exception);
        LoadIntegrityGuard.ReportFailure("pack=" + packId + ":" + stage, exception);
    }
}

[HarmonyPatch(typeof(RecruitHelper), nameof(RecruitHelper.RefreshExist))]
internal static class DelversRecruitmentRefreshPatch
{
    private static void Postfix(RecruitHelper __instance)
        => DelversCoreRuntime.NotifyCampaignRefreshed(__instance);
}
