using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// The formation's key, J by default, beside F G H, the keys of the other buttons in the same option row: the key switches the
// formation of the selection like a left click on the button, Shift and the key open the formation window like a right click. The
// player may choose another one in the Delvers menu (TacticalFormationKeyChoice). Pure: the game side (TacticalFormationKey) reads
// the key, the game's own input gate and the bindings.
internal static class TacticalFormationKeyRules
{
    // UnityEngine.KeyCode.J.
    internal const int Default = 106;
    internal const string SettingKey = "qol.tactical-key";

    // The keys offered, as UnityEngine.KeyCode: letters, digits, F1 to F12, the number pad's digits and the two side buttons of the
    // mouse. Escape, Shift and the other modifiers, Enter, Space and the main mouse buttons keep their own meaning.
    internal static readonly IReadOnlyList<int> Choosable = Enumerable.Range(97, 26).Concat(Enumerable.Range(48, 10))
        .Concat(Enumerable.Range(282, 12)).Concat(Enumerable.Range(256, 10)).Concat(Enumerable.Range(326, 2)).ToArray();

    // The saved number as a key; a missing or unknown one is the default.
    internal static int Of(double? saved)
        => saved is { } number && number == Math.Floor(number) && Choosable.Any(key => key == number) ? (int)number : Default;

    internal static string Label(int key) => key switch
    {
        >= 97 and <= 122 => ((char)(key - 32)).ToString(),
        >= 48 and <= 57 => ((char)key).ToString(),
        >= 282 and <= 293 => "F" + Number(key - 281),
        >= 256 and <= 265 => "Num " + Number(key - 256),
        >= 326 and <= 327 => "M" + Number(key - 322),
        _ => "?"
    };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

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
    internal static bool Free(int key, IEnumerable<int> boundKeys) => !boundKeys.Contains(key);

    internal static string Line(Outcome outcome, bool shift, int members)
        => $"CORE_TACTICAL_KEY press={outcome.Press} shift={(shift ? 1 : 0)} members={members}" + (outcome.Why.Length == 0 ? "" : " why=" + outcome.Why);
}
