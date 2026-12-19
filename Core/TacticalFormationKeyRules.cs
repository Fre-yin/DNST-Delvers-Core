namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationKeyRules
{
    internal const int Key = 106;
    internal const string Label = "J";

    internal enum Press { None, Switch, Open }

    internal readonly record struct Outcome(Press Press, string Why);

    // comfortOn: the comfort option tactical formation; shown: the button is on screen for a selection with party members;
    // gameAllows: the game would take its own option key now (no popup, console or text input); keyFree: no binding of the game
    // uses the key; windowOpen: the formation window or Core's menu is open.
    internal static Outcome Of(bool comfortOn, bool shown, bool gameAllows, bool keyFree, bool windowOpen, bool shift)
    {
        if (!comfortOn) return new(Press.None, "comfort-off");
        if (!keyFree) return new(Press.None, "key-bound");
        if (!shown) return new(Press.None, "no-button");
        if (!gameAllows) return new(Press.None, "game-blocks");
        if (windowOpen) return new(Press.None, "window-open");
        return new(shift ? Press.Open : Press.Switch, "");
    }

    // A binding of the game with the key, with or without a modifier, takes it: the game would act on the press as well.
    internal static bool Free(IEnumerable<int> boundKeys) => !boundKeys.Contains(Key);

    internal static string Line(Outcome outcome, bool shift, int members)
        => $"CORE_TACTICAL_KEY press={outcome.Press} shift={(shift ? 1 : 0)} members={members}" + (outcome.Why.Length == 0 ? "" : " why=" + outcome.Why);
}
