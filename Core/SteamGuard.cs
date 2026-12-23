using HarmonyLib;

namespace DungeonSettlersDelvers.Core;

internal static class SteamGuard
{
    private static readonly Type[] MenuPatchClasses =
    {
        typeof(DelversMenuOptionsTabInitPatch), typeof(DelversMenuOptionsTabRefreshPatch), typeof(DelversMenuEscapePatch)
    };
    private static IDisposable page;

    internal static bool Active { get; private set; }

    internal static bool Engage(Harmony harmony)
    {
        if (!SteamGuardRules.IsOff(Environment.GetEnvironmentVariable(ModLoaderRules.SteamVariable))) return false;
        Active = true;
        DelversHost.Warning(SteamGuardRules.Line(ModLoader.Release()));
        foreach (var type in MenuPatchClasses) harmony.CreateClassProcessor(type).Patch();
        page ??= DelversCoreRuntime.MenuPages.Register(DelversCoreMenuPage.PackId, DelversCoreMenuPage.Title, Rows);
        DelversHost.StartCoroutine(TitleNotice.Show(SteamGuardText.NoticeKey, () => UniqueCandidateLocalization.EnsureRow(SteamGuardText.NoticeKey),
            (shown, reason) => DelversHost.Info(SteamGuardRules.NoticeLine(shown, reason))));
        return true;
    }

    private static IEnumerable<IReadOnlyDictionary<string, object>> Rows()
    {
        yield return DelversMenuRows.Section(DelversCoreMenuPage.Title);
        yield return DelversMenuRows.Text(() => MenuText.Pick(SteamGuardText.MenuLine));
    }
}
