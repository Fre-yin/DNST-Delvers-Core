using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class CorpseRules
{
    internal const string BurialWarningKey = "corpse.burial.warning";
    internal const int ClearDeadUnitType = 9;
    internal const int ClearDeadBodyTask = 9;

    internal static bool BurialWarns(bool enabled, int interactionType, bool partyCorpse, int equipped)
        => enabled && interactionType == ClearDeadUnitType && partyCorpse && equipped > 0;

    internal static bool BurialStillValid(bool sameCampaign, bool targetThere, bool sameCorpseCarried, bool corpseDead, int equipped)
        => sameCampaign && targetThere && sameCorpseCarried && corpseDead && equipped > 0;

    internal static string BurialLine(string result, string corpse, int equipped, string way = null)
        => "CORE_CORPSE_BURIAL_WARNING result=" + result + " corpse=" + (string.IsNullOrEmpty(corpse) ? "-" : corpse) + " equipped=" + equipped
            + (way == null ? "" : " way=" + way);

    internal const double BurialQuestionSeconds = 120;

    internal static bool BurialBusy(bool open, double openedAt, double now) => open && now - openedAt < BurialQuestionSeconds;


    internal const int UndressTask = 9101;

    internal static readonly string[] BanditDeathLoot = Array.Empty<string>();

    // The game drops a dying unit's whole equipment (DropAllEquipItem); a party member keeps it on the
    // body. Only while the game's death of that very unit runs: retirement calls the same drop without a
    // death and stays as it is.
    internal static bool KeepsEquipment(bool deathRuns, bool sameUnit, bool player) => deathRuns && sameUnit && player;

    internal static string Keys(IEnumerable<string> keys)
    {
        var list = new List<string>();
        if (keys != null)
            foreach (var key in keys)
                if (!string.IsNullOrEmpty(key)) list.Add(key);
        return list.Count == 0 ? "-" : string.Join("+", list);
    }

    internal static bool CanUndress(bool dead, bool carried, bool player, int items, bool bandit, bool undressed, bool humanoid)
        => humanoid && dead && !carried && items > 0 && (player || (bandit && !undressed));

    internal const int UndressInteraction = 90;

    internal static string UndressLine(string unit, string by, string kind, int items, string keys)
        => string.Format(CultureInfo.InvariantCulture, "CORE_CORPSE_UNDRESS unit={0} by={1} kind={2} items={3} keys={4}", unit, by, kind, items, keys);

    internal static bool LeaveWarns(int dressed, bool dungeonMap) => dressed > 0 && dungeonMap;

    internal static int DressedFallenParty(IEnumerable<(bool Dead, int Items)> members)
    {
        var count = 0;
        if (members != null)
            foreach (var member in members)
                if (member.Dead && member.Items > 0) count++;
        return count;
    }

    internal static int DressedBanditCorpses(IEnumerable<(bool OnMap, bool Undressed)> corpses)
    {
        var count = 0;
        if (corpses != null)
            foreach (var corpse in corpses)
                if (corpse.OnMap && !corpse.Undressed) count++;
        return count;
    }

    internal static string LeaveWarningLine(string hook, string map, int party, int bandits, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_CORPSE_LEAVE_WARNING hook={0} map={1} dressed={2} party={3} bandits={4} tick={5}",
            hook, map, party + bandits, party, bandits, tick);

    internal static string KeepLine(string unit, int items, string keys)
        => string.Format(CultureInfo.InvariantCulture, "CORE_CORPSE_KEEP unit={0} items={1} keys={2}", unit, items, keys);

    internal static string BanditLine(string unit, string key, string map, int kit)
        => string.Format(CultureInfo.InvariantCulture, "CORE_CORPSE_BANDIT unit={0} key={1} map={2} kit={3}", unit, key, map, kit);

    internal static string StatusLine(string unit, bool found, bool dead, bool player, int items, string keys, bool carried, bool undressed, bool listed)
        => found
            ? string.Format(CultureInfo.InvariantCulture, "unit={0} found=1 dead={1} player={2} items={3} keys={4} carried={5} undressed={6} listed={7}",
                unit, Flag(dead), Flag(player), items, keys, Flag(carried), Flag(undressed), Flag(listed))
            : "unit=" + unit + " found=0";

    internal static string ProbeOptionLine(string where, string user, string target, bool dead, bool userCarries, int index,
        string type, string input, int task, bool possible, string text, string invalid)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_CORPSE_PROBE_OPTION where={0} user={1} target={2} dead={3} carries={4} index={5} type={6} input={7} task={8} possible={9} text=\"{10}\" invalid=\"{11}\"",
            where, user, target, Flag(dead), Flag(userCarries), index, type, input, task, Flag(possible), Clean(text), Clean(invalid));

    internal static string ProbeLeaveLine(string hook, string map, int dead, int dressed, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_CORPSE_PROBE_LEAVE hook={0} map={1} dead={2} dressed={3} tick={4}", hook, map, dead, dressed, tick);

    private static string Flag(bool value) => value ? "1" : "0";

    private static string Clean(string text) => string.IsNullOrEmpty(text) ? "" : text.Replace("\"", "'").Replace("\n", " ").Replace("\r", "");
}
