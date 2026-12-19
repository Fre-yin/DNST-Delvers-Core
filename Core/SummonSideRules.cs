using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class SummonSideRules
{
    internal const string UnitPrefix = "UNIT_";
    internal const int LogCap = 40;

    // Whether the rule acts for this summon: a unit and an owner of Core's. Player summons stay the game's.
    internal static bool Applies(bool ownerIsCore, string key)
        => ownerIsCore && !string.IsNullOrEmpty(key) && key.StartsWith(UnitPrefix, StringComparison.Ordinal);

    internal const int EffectCap = 12;
    internal const int EffectSummons = 256;

    internal static string EffectLine(string summon, string ownerKind, string target, string side, string kind, float amount)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_EFFECT summon={0} owner-kind={1} target={2} side={3} kind={4} amount={5:0.#}",
            summon ?? "-", ownerKind ?? "-", target ?? "-", side ?? "-", kind ?? "-", amount);

    internal static bool CountsTogether(bool summonIsCore, bool otherIsCore) => summonIsCore == otherIsCore;

    internal const int LimitLogCap = 40;

    internal static string LimitLine(string summon, string key, string leftOut, bool summonIsCore)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_LIMIT summon={0} key={1} left-out={2} side={3}",
            summon ?? "-", key ?? "-", leftOut ?? "-", summonIsCore ? "core" : "party");

    internal static string LimitDeathLine(string key, string dies, bool summonIsCore, bool diesIsCore, bool perSide)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_LIMIT death key={0} dies={1} dies-side={2} summon-side={3} per-side={4}",
            key ?? "-", dies ?? "-", diesIsCore ? "core" : "party", summonIsCore ? "core" : "party", perSide ? "1" : "0");

    internal static string SaveLine(int left)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_SIDE stage=save dead-left-out={0}", left);

    internal static string DeathLine(string owner, int summons)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_SIDE stage=death owner={0} summons={1}", owner ?? "-", summons);

    internal static string Line(string stage, string summon, string key, string owner, int faction, int sub, bool changed)
        => string.Format(CultureInfo.InvariantCulture, "CORE_SUMMON_SIDE stage={0} summon={1} key={2} owner={3} faction={4} sub={5} changed={6}",
            stage, summon ?? "-", key ?? "-", owner ?? "-", faction, sub, changed ? 1 : 0);

    internal static string Entry(string id, string key, int faction, int sub, bool dead, int cells, string relationToParty, bool hostileToParty,
        string relationToOwner, int hitsParty, int hitsCore, string registered)
        => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3}:{4}:{5}:{6}:{7}:{8}:{9}:{10}:{11}",
            id, key, faction, sub, dead ? 1 : 0, cells, relationToParty ?? "-", hostileToParty ? 1 : 0, relationToOwner ?? "-", hitsParty, hitsCore,
            registered ?? "-");

    internal static string Pair(int faction, int sub) => faction.ToString(CultureInfo.InvariantCulture) + "," + sub.ToString(CultureInfo.InvariantCulture);
}
