using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// When the healer of the group AI grows her solar bloom into the sun heart bloom: a solar bloom strikes one enemy at a time, the sun heart
// bloom every enemy in its circle, and it ends the solar bloom. Worth it with many enemies, with fewer once the solar bloom is nearly over.
// Rules without the game.
internal static class GroupAiSunHeartRules
{
    internal const string SkillKey = "SKILL_SunHeartBloom";
    internal const int Foes = 5;
    internal const int LateFoes = 3;
    internal const float LateSeconds = 20f;
    private const float LineSeconds = 1f;

    // How many enemies in the circle it takes with so many seconds of the solar bloom left.
    internal static int Needed(float left) => left <= LateSeconds ? LateFoes : Foes;

    // Why the solar bloom stays as it is, null when it is grown. heals: a member needs healing. seen: its time and its circle are known.
    internal static string Refuses(bool heals, bool seen, bool inReach, int foes, int asleep, float left)
        => heals ? "heal" : !seen ? "unseen" : !inReach ? "reach" : asleep > 0 ? "asleep" : foes < Needed(left) ? "few" : null;

    // Whether an enemy counts for the circle: with any cell it holds.
    internal static bool InCircle(ISet<(int X, int Y)> circle, IEnumerable<(int X, int Y)> held)
    {
        foreach (var cell in held)
            if (circle.Contains(cell)) return true;
        return false;
    }

    // The result of a skill that goes out.
    internal const string Cast = "cast";

    // A cast always, else at most once a second for each healer; without a solar bloom only when that is new.
    internal static bool LineDue(string last, float since, string result, bool bloom) => last == null || result == Cast || (since >= LineSeconds && (bloom || result != last));

    // CORE_AI_SUNHEART: result cast, or why not (Refuses; none: no solar bloom of hers stands; reserve: too little energy).
    internal static string Line(string unit, string bloom, string result, int foes, int asleep, float left, int distance, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_SUNHEART unit={0} bloom={1} result={2} foes={3} asleep={4} left={5:0.0} need={6} distance={7} tick={8}",
            unit, bloom ?? "-", result, foes, asleep, left, Needed(left), distance, tick);
}
