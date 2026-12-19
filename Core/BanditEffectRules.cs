using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditEffectRules
{
    internal const int LogCap = 600;

    internal static string SideOf(bool party, bool bandit) => party ? "party" : bandit ? "bandit" : "other";

    internal static bool WrongSide(string kind, string side)
        => (kind == "damage" && side == "bandit") || (kind == "heal" && side == "party");

    internal static string Line(string user, string userKey, string target, string targetKey, string side, string kind, float amount, bool dead = false)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_BANDIT_EFFECT user={0} userKey={1} target={2} targetKey={3} side={4} kind={5} amount={6:0.#} wrong={7} dead={8}",
            user ?? "-", userKey ?? "-", target ?? "-", targetKey ?? "-", side ?? "-", kind ?? "-", amount, !dead && WrongSide(kind, side) ? 1 : 0, dead ? 1 : 0);
}
