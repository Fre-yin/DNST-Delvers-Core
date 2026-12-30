using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// What an enemy under Core's silence (EnemyAbilityRules.SilenceKey) does when its pattern wants a skill the silence blocks. The game
// asks for silence only when the skill begins, so the enemy would choose the same skill again and again and stand. Rules without the
// game.
internal static class SilencedEnemyRules
{
    internal enum Answer
    {
        // The pattern's choice stays.
        Keep,
        // The basic attack instead.
        Basic,
        // It has no basic attack, so it goes on standing.
        NoBasic
    }

    internal const int LogCap = 300;

    // Who runs away hurt or leaves the fight does not strike instead. The game's patterns of the first run only with little health;
    // all others that run do it because someone came near, so they strike.
    private static readonly HashSet<string> running = new(StringComparer.Ordinal) { "SKILL_Run", "SKILL_GoblinRun" };
    private static readonly HashSet<string> fleeing = new(StringComparer.Ordinal) { "Pattern_GoblinWorker", "Pattern_GoblinBrawler", "Pattern_GoblinRider" };
    private const string LeaveFight = "SKILL_NoneAttack";

    // An enemy with a target in reach that did nothing for this long is noted in the log.
    internal const float IdleSeconds = 1.5f;

    // free: a basic attack or an item, which silence leaves. basic: the enemy's basic attack, empty for none. pattern: the class
    // of its game pattern.
    internal static Answer Choose(bool enemy, bool silenced, string skill, bool free, string basic, string pattern)
        => !enemy || !silenced || free || skill == LeaveFight || (running.Contains(skill ?? "") && fleeing.Contains(pattern ?? "")) ? Answer.Keep : string.IsNullOrEmpty(basic) ? Answer.NoBasic : Answer.Basic;

    // The chosen target stays for a skill on one enemy; one on itself, an ally or a cell says nothing about whom to strike.
    internal static bool KeepsTarget(bool onEntity, bool onAlly) => onEntity && !onAlly;

    internal static string IdleLine(string unit, string key, string wanted, string target, float seconds, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SILENCED_IDLE unit={0} key={1} wanted={2} target={3} seconds={4:0.0} tick={5}",
            unit ?? "-", key ?? "-", wanted ?? "-", target ?? "-", seconds, tick);

    internal static string Line(string unit, string key, string skill, string basic, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SILENCED_ATTACK unit={0} key={1} skill={2} basic={3} tick={4}",
            unit ?? "-", key ?? "-", skill ?? "-", string.IsNullOrEmpty(basic) ? "none" : basic, tick);
}

// How long a silenced enemy has done nothing with a target in reach; told once per standstill.
internal sealed class SilencedIdle
{
    private float? since;
    private bool told;

    internal bool Step(float now, bool idle)
    {
        if (!idle)
        {
            since = null;
            told = false;
            return false;
        }
        since ??= now;
        if (told || now - since.Value <= SilencedEnemyRules.IdleSeconds) return false;
        return told = true;
    }

    internal float Seconds(float now) => since is { } from ? now - from : 0f;
}
