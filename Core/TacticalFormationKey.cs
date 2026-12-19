using HarmonyLib;
using UnityEngine;
#if BEPINEX
using InputDispatcher = global::Refactor.Main.InputModule.InputDispatcher;
using InputFilter = global::Refactor.Main.InputModule.InputFilter;
using KeyInputDispatcher = global::Refactor.Main.InputModule.KeyInputDispatcher;
using KeyInputType = global::Refactor.Main.InputModule.KeyInputType;
#else
using InputDispatcher = Il2CppRefactor.Main.InputModule.InputDispatcher;
using InputFilter = Il2CppRefactor.Main.InputModule.InputFilter;
using KeyInputDispatcher = Il2CppRefactor.Main.InputModule.KeyInputDispatcher;
using KeyInputType = Il2CppRefactor.Main.InputModule.KeyInputType;
#endif

namespace DungeonSettlersDelvers.Core;

// The game side of TacticalFormationKeyRules. The game reads its keys once a frame in InputDispatcher.Update; right after it Core
// looks at J. Whether the game would take a key now is its own gate for the option row's keys (InputFilter, the condition of
// BehaviourOption_RestFirst, H: no popup, campaign running, no cheat console) and KeyInputDispatcher.IsTextInputFocused, so J
// rests wherever H rests. A binding of the game with J (a player may bind it) takes the key; KeySetting.RebuildInputIndex runs on
// every change of the bindings, never per frame. The gate and the bindings belong to the game's input, not to a campaign: no reset
// on a load.
internal static class TacticalFormationKey
{
    private static InputFilter filter;
    private static bool keyFree = true;
    private static bool? loggedFree;

    internal static bool KeyFree => keyFree;

    internal static void TakeFilter(InputFilter gate) => filter = gate;

    internal static void ReadBindings(KeySetting setting)
    {
        var index = setting?._inputsByKeyInput;
        if (index == null) return;
        var keys = new List<int>();
        foreach (var pair in index) keys.Add((int)pair.Key.KeyCode);
        keyFree = TacticalFormationKeyRules.Free(keys);
        if (loggedFree == keyFree) return;
        loggedFree = keyFree;
        DelversHost.Info($"CORE_TACTICAL_KEY_BINDING key={TacticalFormationKeyRules.Label} free={(keyFree ? 1 : 0)}");
        TacticalFormationButton.ShowKeyAll();
    }

    internal static void Frame()
    {
        if (!Input.GetKeyDown((KeyCode)TacticalFormationKeyRules.Key)) return;
        Press(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    internal static string Press(bool shift)
    {
        var outcome = TacticalFormationKeyRules.Of(CoreSettings.TacticalEnabled, TacticalFormationButton.Shown, GameAllows(), keyFree,
            TacticalFormationWindow.IsOpen || DelversMenuWindow.IsOpen, shift);
        var members = outcome.Press switch
        {
            TacticalFormationKeyRules.Press.Switch => TacticalFormationButton.SwitchByKey(),
            TacticalFormationKeyRules.Press.Open => TacticalFormationButton.OpenByKey(),
            _ => 0,
        };
        DelversHost.Info(TacticalFormationKeyRules.Line(outcome, shift, members));
        return outcome.Press.ToString();
    }

    private static bool GameAllows()
        => filter != null && filter.KeyInputFilter.IsInputAllowed(KeyInputType.BehaviourOption_RestFirst) && !KeyInputDispatcher.IsTextInputFocused();
}

[HarmonyPatch(typeof(InputFilter), nameof(InputFilter.InitializeInputConditions))]
internal static class TacticalFormationKeyGatePatch
{
    private static void Postfix(InputFilter __instance)
    {
        try { TacticalFormationKey.TakeFilter(__instance); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_KEY_FAILED stage=gate: " + ex.Message); }
    }
}

[HarmonyPatch(typeof(KeySetting), nameof(KeySetting.RebuildInputIndex))]
internal static class TacticalFormationKeyBindingPatch
{
    private static void Postfix(KeySetting __instance)
    {
        try { TacticalFormationKey.ReadBindings(__instance); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_KEY_FAILED stage=bindings: " + ex.Message); }
    }
}

[HarmonyPatch(typeof(InputDispatcher), nameof(InputDispatcher.Update))]
internal static class TacticalFormationKeyFramePatch
{
    private static void Postfix()
    {
        try { TacticalFormationKey.Frame(); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_KEY_FAILED stage=frame: " + ex.Message); }
    }
}
