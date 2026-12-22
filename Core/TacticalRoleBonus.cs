using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace DungeonSettlersDelvers.Core;

// The game side of TacticalRoleBonusRules: Core's effects in the game's table and, with every look of the formation, on the party.
// The look reads what each unit carries and changes only the difference, so an effect never stands twice and goes with the
// formation, the role, the dungeon or the unit's death. The effects never reach the game's part of a save (CoreSaveEffects); after
// a load the first look puts them back.
internal static class TacticalRoleBonus
{
    private const string Template = "AFFECTER_IronWall";

    private static readonly Dictionary<Guid, TacticalRole> logged = new();
    private static bool reported;

    internal static void ResetLifecycle() => logged.Clear();

    // The effects' rows: shown, positive, unstackable, without duration and categories, so no cleanse or immunity takes them.
    internal static void Register(AffecterSheet sheet)
    {
        if (sheet?._affecterTable == null) return;
        foreach (var (role, key) in TacticalRoleBonusRules.Effects)
        {
            var (ok, row) = CoreAffecterRows.Add(sheet, key, Template, "Role bonus in the formation: " + TacticalRoles.Word(role), null, false,
                TacticalRoleBonusRules.MaxStack, false, Array.Empty<string>(), positive: true);
            if (!ok)
            {
                DelversHost.Warning("CORE_TACTICAL_ROLE_BONUS_REGISTER_FAILED template=" + Template);
                return;
            }
            if (row == null) continue;
            var entries = new List<string>();
            foreach (var (stat, value) in TacticalRoleBonusRules.Values(role))
            {
                row.AdjustStats[Enum.Parse<StatType>(stat)] = value;
                entries.Add(TacticalRoleBonusRules.Entry(stat, value));
            }
            row.AdjustStatsData = new Il2CppStringArray(entries.ToArray());
            DelversHost.Info($"CORE_TACTICAL_ROLE_BONUS_REGISTERED key={key} values={string.Join("|", entries)}");
        }
    }

    internal static void Look()
    {
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return;
        var book = TacticalFormation.Book();
        var set = book.Sets[book.Active];
        foreach (var pair in maps)
        {
            var units = CoreGame.PlayerUnits(pair.Key, true);
            var members = pair.Key == MapType.Dungeon ? MembersOf(set, units) : null;
            foreach (var unit in units)
            {
                var guid = CoreGame.GuidOf(unit);
                var role = TacticalRoleBonusRules.Wanted(members != null, members?.Contains(guid) == true, TacticalFormation.IsOn(guid), unit.IsDead,
                    set?.RoleOf(guid) ?? TacticalRole.Neutral);
                Carry(unit, guid, pair.Key, role);
            }
        }
    }

    // The members the formation applies to among the units of the dungeon, null when it does not apply: the comfort option off,
    // fewer than two members there, no formation, or none of its members there.
    private static HashSet<Guid> MembersOf(TacticalFormationBook.Set set, List<UnitEntity> units)
    {
        if (!CoreSettings.TacticalEnabled || set == null) return null;
        var party = new List<Guid>();
        foreach (var unit in units)
            if (!unit.IsDead && string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>()))) party.Add(CoreGame.GuidOf(unit));
        if (party.Count < 2 || !TacticalFormationBook.Apply(set, party, out var leader, out var slots)) return null;
        var members = new HashSet<Guid> { leader };
        foreach (var slot in slots) members.Add(slot.Unit);
        return members;
    }

    private static void Carry(UnitEntity unit, Guid guid, MapType map, TacticalRole role)
    {
        var affecters = CoreGame.Affecters(unit);
        if (affecters == null) return;
        var changes = TacticalRoleBonusRules.Changes(role, key => affecters.Has(key) ? Math.Max(1, affecters.GetStack(key)) : 0);
        foreach (var (key, delta) in changes)
            CoreGame.Apply(map, new AffecterApplyData(unit.Cast<IEntity>(), key, delta, 0f, false, null).Cast<IApplyData>());
        if (changes.Count == 0 || (logged.TryGetValue(guid, out var last) && last == role)) return;
        logged[guid] = role;
        DelversHost.Info(TacticalRoleBonusRules.Line(guid.ToString("D"), role, changes.Count));
    }

    // What a healer's role adds to its heals: read from the effect it carries, so bonus and symbol always agree.
    internal static double HealBonusOf(IEntity healer)
    {
        var unit = healer?.TryCast<UnitEntity>();
        return unit != null && CoreGame.Affecters(unit)?.Has(TacticalRoleBonusRules.SupportKey) == true ? TacticalRoleBonusRules.SupportHealBonus : 0.0;
    }

    // For the test hook: "<unit>=<role>:<stacks>" for every effect on the party of every loaded map, "-" for none.
    internal static string Status()
    {
        var found = new List<string>();
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return "-";
        foreach (var pair in maps)
            foreach (var unit in CoreGame.PlayerUnits(pair.Key, true))
                foreach (var (role, key) in TacticalRoleBonusRules.Effects)
                    if (CoreGame.Affecters(unit) is { } affecters && affecters.Has(key))
                        found.Add($"{CoreGame.GuidOf(unit):D}={TacticalRoles.Word(role)}:{affecters.GetStack(key)}");
        return found.Count == 0 ? "-" : string.Join("|", found);
    }

    internal static void Report(Exception ex)
    {
        if (reported) return;
        reported = true;
        DelversHost.Error("CORE_TACTICAL_ROLE_BONUS_FAILED: " + ex);
    }
}
