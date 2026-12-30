using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// When a mod's skill is refused because something stands between the unit and its target. Without the game.
internal static class SkillReachRules
{
    // A unit that chooses by itself leaves a refused skill alone for this long, so its other skills get their turn.
    internal const float PauseSeconds = 1f;
    internal const int LogCap = 300;

    // Out of range the unit still has to walk; whether the way is free is asked where it would use the skill.
    internal static bool RefusesChoice(bool asked, int distance, int range, Func<bool> free) => asked && distance <= range && !free();

    internal static string Line(string skill, string user, string target, bool byPlayer, bool started, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SKILL_NO_WAY skill={0} user={1} target={2} by={3} step={4} tick={5}",
            skill ?? "-", user ?? "-", target ?? "-", byPlayer ? "player" : "itself", started ? "start" : "choice", tick);
}

// The skills units were refused a moment ago.
internal sealed class SkillPause
{
    private readonly Dictionary<(string Unit, string Skill), float> since = new();

    internal void Note(string unit, string skill, float now) => since[(unit ?? "", skill ?? "")] = now;

    internal bool Holds(string unit, string skill, float now)
    {
        var key = (unit ?? "", skill ?? "");
        if (!since.TryGetValue(key, out var at)) return false;
        if (now >= at && now - at < SkillReachRules.PauseSeconds) return true;
        since.Remove(key);
        return false;
    }

    internal void Clear() => since.Clear();
}
