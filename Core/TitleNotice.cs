using System.Collections;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DungeonSettlersDelvers.Core;

// The game's own confirm dialog with one of our texts, once in the title. The game has one such dialog for everything, so a second
// notice, also one of the other mod that carries this file (Extended Hotbar), waits until the first is closed.
internal static class TitleNotice
{
    private const float DelaySeconds = 1f;
    private const float WaitSeconds = 180f;
    private const string TitleScene = "1_Title";
    private const string OpenName = "DungeonSettlersDelvers.TitleNotice.Open";
    private static Il2CppSystem.Action close;
    private static Action onClosed;

    private static bool Open
    {
        get => AppDomain.CurrentDomain.GetData(OpenName) != null;
        set => AppDomain.CurrentDomain.SetData(OpenName, value ? "1" : null);
    }

    // The notice about a game version our mods do not know: once for each version, and by one of them only (VersionNoticeTurn; forAll:
    // with the text that speaks for all of them). It counts as seen when the player closed it. null: nothing to show.
    internal static IEnumerator OncePerVersion(string key, bool forAll, Action prepare, Action<string> log)
    {
        var folder = GameVersionBackup.Folder;
        if (folder == null) return null;
        if (File.Exists(VersionNoticeTurn.Mark(folder))) return null;
        if (forAll) VersionNoticeTurn.Reserve();
        return Show(key, prepare, (shown, reason) => log("shown=" + (shown ? "1" : "0") + " reason=" + reason), () =>
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(VersionNoticeTurn.Mark(folder), "");
            }
            catch (Exception ex) { log("mark failed: " + ex.Message); }
        }, () => VersionNoticeTurn.Take(folder, forAll));
    }

    private static bool InTitle => SceneManager.GetActiveScene().name == TitleScene;

    // Waits until the title and the game's view dispatcher are ready and no other notice is open, then shows the text. prepare makes
    // sure the game knows the text's key; done hears whether it was shown and why, closed that the player closed it. wanted is asked last, right before it opens.
    internal static IEnumerator Show(string key, Action prepare, Action<bool, string> done, Action closed = null, Func<bool> wanted = null)
    {
        var waited = 0f;
        var delay = 0f;
        MainFlow flow = null;
        while (delay < DelaySeconds)
        {
            if (waited >= WaitSeconds)
            {
                done(false, "no-title");
                yield break;
            }
            flow = InTitle && !Open && DataSheetManager.Instance?._text?._textTable != null ? UnityEngine.Object.FindObjectOfType<MainFlow>() : null;
            var ready = flow?._viewDispatcher != null;
            delay = ready ? delay + Time.unscaledDeltaTime : 0f;
            if (!ready && !Open) waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (Open)
        {
            var again = Show(key, prepare, done, closed, wanted);
            while (again.MoveNext()) yield return again.Current;
            yield break;
        }
        if (wanted != null && !wanted())
        {
            done(false, "told by another mod");
            yield break;
        }
        if (!Dispatch(flow, key, prepare, closed, out var reason))
        {
            done(false, reason);
            yield break;
        }
        done(true, "title");
        while (Open && InTitle) yield return null;
        Open = false;
    }

    private static bool Dispatch(MainFlow flow, string key, Action prepare, Action closed, out string reason)
    {
        reason = "title";
        try
        {
            prepare();
            close ??= DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(new Action(Closed));
            onClosed = closed;
            Open = true;
            flow._viewDispatcher.DispatchViewUpdateImmediate(new ViewCallbackData(UpdateType.CommonNotice_ShowConfirm,
                key, close, close).Cast<IViewUpdateData>());
            return true;
        }
        catch (Exception ex)
        {
            Open = false;
            onClosed = null;
            reason = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
    }

    private static void Closed()
    {
        var closed = onClosed;
        onClosed = null;
        Open = false;
        closed?.Invoke();
    }
}
