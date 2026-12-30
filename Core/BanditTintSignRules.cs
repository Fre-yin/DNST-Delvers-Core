using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Whose a state's sign is (the picture the game shows on a unit while a state such as Slow lasts). The game shows one sign per unit
// and picture, however many states and givers stand behind it, and counts them. So a sign is orange only while every one of its
// givers is a bandit; one other or unknown giver turns it back to the game's colours until it ends. Rules without the game.
internal sealed class BanditTintSigns
{
    internal const int Cap = 512;
    // A request the game never drew (a unit on a map that is not shown) counts this long, in seconds.
    internal const float AskedSeconds = 5f;

    internal enum Look { None, Orange, Mixed, Game }

    private sealed class Asking
    {
        internal string Bandit;
        internal string Bearer;
        internal readonly HashSet<string> States = new(StringComparer.Ordinal);
        internal string State;
        internal bool Others;
        internal float At;
    }

    internal sealed class Sign
    {
        internal string Bandit;
        internal string Bearer;
        // Every state behind the sign, and the last one for the log.
        internal readonly HashSet<string> States = new(StringComparer.Ordinal);
        internal string State;
        internal bool Others;
    }

    private readonly Dictionary<string, Asking> asked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Sign> signs = new(StringComparer.Ordinal);

    internal void Reset()
    {
        asked.Clear();
        signs.Clear();
    }

    internal Sign Of(string fx) => fx != null && signs.TryGetValue(fx, out var sign) ? sign : null;

    // The game asked for the sign of a state. bandit: the bandit that gave it, null for anyone else or an unknown giver.
    internal void Ask(string fx, string bandit, string bearer, string state, float now)
    {
        if (!asked.TryGetValue(fx, out var ask) || now - ask.At > AskedSeconds || now < ask.At)
        {
            if (asked.Count >= Cap) asked.Clear();
            asked[fx] = ask = new Asking();
        }
        ask.At = now;
        ask.Bearer = bearer;
        ask.State = state;
        ask.States.Add(state);
        if (bandit == null) ask.Others = true;
        else ask.Bandit = bandit;
    }

    // The game drew an effect. already: it stood before, so only its count went up. None: no sign of a state.
    internal Look Drawn(string fx, bool already)
    {
        var known = signs.TryGetValue(fx, out var sign);
        if (!asked.Remove(fx, out var ask))
        {
            if (!known) return Look.None;
            sign.Others = true;
            return Look.Mixed;
        }
        if (!already || !known)
        {
            if (signs.Count >= Cap) signs.Clear();
            // A sign that stood before Core knew it has an unknown giver.
            signs[fx] = sign = new Sign { Others = already };
        }
        sign.Others |= ask.Others;
        sign.Bandit = ask.Bandit ?? sign.Bandit;
        sign.Bearer = ask.Bearer;
        sign.State = ask.State;
        sign.States.UnionWith(ask.States);
        return !sign.Others ? Look.Orange : sign.Bandit != null ? Look.Mixed : Look.Game;
    }

    // A state was given again, which may only lengthen it without a new effect. The signs that lose their orange by it.
    internal List<string> Given(string bearer, string state, string bandit)
    {
        List<string> turned = null;
        if (bandit != null) return null;
        foreach (var pair in signs)
        {
            var sign = pair.Value;
            if (sign.Others || sign.Bearer != bearer || !sign.States.Contains(state)) continue;
            sign.Others = true;
            (turned ??= new List<string>()).Add(pair.Key);
        }
        return turned;
    }

    internal bool Any => signs.Count > 0;

    // The game takes one from the sign's count. True when the sign stays.
    internal bool Stays(string fx, int count)
    {
        if (!signs.ContainsKey(fx)) return false;
        if (count > 1) return true;
        signs.Remove(fx);
        return false;
    }
}

internal static class BanditTintSignRules
{
    internal const int LogCap = 200;
    internal const string Awared = "AFFECTER_Awared";
    internal const string Surprised = "AFFECTER_Surprised";

    // Noticing and surprise are no state a skill gives. Signs on the player's side keep the game's colours.
    internal static bool Takes(string state, bool onPlayerSide)
        => state != null && state != Awared && state != Surprised && !onPlayerSide;

    // CORE_SEED_TINT_SIGN: the picture, the state, who gave it and who bears it, and what Core made of it.
    internal static string Line(string result, int id, string fx, string state, string caster, string key, string bearer, string bearerKey)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SEED_TINT_SIGN result={0} id={1} fx={2} state={3} caster={4} key={5} bearer={6} bearerKey={7}",
            result, id, fx ?? "-", state ?? "-", caster ?? "-", key ?? "-", bearer ?? "-", bearerKey ?? "-");
}
