using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiSeedStay
{
    private sealed class Stay
    {
        internal string Seed;
        internal bool Healer;
        internal bool Ordered;
        internal bool Ended;
        internal bool InArea;
        internal string Step;
    }

    private static readonly Dictionary<string, Stay> stays = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int, int, int)> noSeedLogged = new(StringComparer.Ordinal);
    private static double below = SeedStayRules.BelowDefault, until = SeedStayRules.UntilDefault;
    private static int lines;

    internal static void Reset()
    {
        stays.Clear();
        noSeedLogged.Clear();
        below = SeedStayRules.Below(CoreSettings.Number(SeedStayRules.BelowKey));
        until = SeedStayRules.Until(CoreSettings.Number(SeedStayRules.UntilKey), below);
        lines = 0;
    }

    internal static bool Staying(UnitEntity unit) => Current(unit) is { } stay && !stay.Ended;

    internal static bool Holds(UnitEntity unit) => Current(unit) is { } stay && !stay.Ended && stay.InArea;

    internal static bool AnyOpen => stays.Count != 0;

    internal static void OnHealth(UnitEntity unit)
    {
        if (stays.Count == 0 || unit == null) return;
        Current(unit);
    }

    private static Stay Current(UnitEntity unit)
    {
        if (unit == null || stays.Count == 0) return null;
        var guid = unit.Guid.ToString();
        if (!stays.TryGetValue(guid, out var stay)) return null;
        var share = GroupAiRules.Share(CoreGame.Stat(unit, StatType.HealthHead), CoreGame.Stat(unit, StatType.HealthBody), CoreGame.Stat(unit, StatType.MaxHealthTotal));
        if (SeedStayRules.Stays(true, share, below, until)) return stay;
        stays.Remove(guid);
        if (!stay.Ended && stay.Step != "leave" && lines++ < SeedStayRules.LogCap)
        {
            var at = CoreGame.Position(unit);
            GroupAiPolicy.Log(stay.Healer
                ? SeedStayRules.HealSeekLine("party", guid, stay.Seed, "leave", share, at.x, at.y, Tick())
                : SeedStayRules.StayLine("party", guid, stay.Seed, "leave", share, at.x, at.y, Tick()));
        }
        return null;
    }

    internal static bool TryWalk(GroupAiSituation s)
    {
        if (s?.Owner == null || s.Self == null) return false;
        var staying = stays.TryGetValue(s.Guid, out var stay);
        var low = GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.SeedStay);
        if (staying && stay.Ended)
        {
            if (SeedStayRules.Freed(low, below)) stays.Remove(s.Guid);
            return false;
        }
        var share = staying ? s.Self.Share : SeedStayRules.EntryShare(low, s.Self.Share, until);
        if (!SeedStayRules.Stays(staying, share, below, until))
        {
            if (staying)
            {
                stays.Remove(s.Guid);
                Note(s, stay, "leave", s.Self.Position);
            }
            return false;
        }
        (int Seeds, int Party, int Usable) count = default;
        IEntity seed = null;
        GroupAiSituation.Figure healer = null;
        if (staying && stay.Healer) healer = HealerToSeek(s, stay.Seed);
        else seed = staying ? SeedByGuid(s, stay.Seed) : NearestSeed(s, out count);
        if (!staying && seed == null && SeedStayRules.SeeksHealer(HasHealSkill(s), s.Role == GroupAiRole.Heal)) healer = HealerToSeek(s, null);
        if (seed == null && healer == null)
        {
            if (staying) End(s, stay, "gone");
            else NoteNoSeed(s, count);
            return false;
        }
        if (!staying)
        {
            stay = healer != null ? new Stay { Seed = healer.Guid, Healer = true } : new Stay { Seed = seed.Guid.ToString() };
            stays[s.Guid] = stay;
        }
        List<(int X, int Y)> area;
        if (stay.Healer) area = SeedStayRules.ReachCells(healer.Position.x, healer.Position.y, SeedStayRules.HealerReach);
        else
        {
            var at = s.PositionOf(seed);
            area = GroupAiHealerSeed.AuraCells(stay.Seed, at.x, at.y);
        }
        stay.InArea = SeedStayRules.InArea(area, s.Self.Position.x, s.Self.Position.y);
        var cell = stay.InArea || stay.Ordered ? null : FreeCell(s, area);
        var step = SeedStayRules.Step(stay.InArea, stay.Ordered, cell != null, false);
        switch (step)
        {
            case "walk":
                stay.Ordered = true;
                var tile = new Vector2Int(cell.Value.X, cell.Value.Y);
                if (!GroupAiZones.OrderMove(s.Owner, tile, "seed-stay"))
                {
                    End(s, stay, "order");
                    return false;
                }
                Note(s, stay, step, tile);
                return true;
            case "hold":
                Note(s, stay, step, s.Self.Position);
                return false;
            default:
                End(s, stay, "end");
                return false;
        }
    }

    private static void End(GroupAiSituation s, Stay stay, string step)
    {
        stay.Ended = true;
        stay.InArea = false;
        Note(s, stay, step, s.Self.Position);
    }

    private static IEntity NearestSeed(GroupAiSituation s, out (int Seeds, int Party, int Usable) count)
    {
        count = (0, 0, 0);
        IEntity best = null;
        var bestDistance = int.MaxValue;
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var seed = buildings[i];
            if (seed == null || seed.IsDead || seed.Key != GroupAiHealerSeedRules.SeedBuilding) continue;
            var entity = seed.Cast<IEntity>();
            count.Seeds++;
            if (CoreFaction.IsBandit(entity) || DelversSummons.OwnerUnitOf(entity)?.Faction != FactionType.Player) continue;
            count.Party++;
            var left = GroupAiHealerSeed.SecondsLeft(seed.Guid.ToString(), out var life, out _);
            if (!SeedStayRules.SeedUsable(left, life)) continue;
            count.Usable++;
            var distance = GroupAiSituation.Distance(s.Self.Position, s.PositionOf(entity));
            if (distance >= bestDistance) continue;
            best = entity;
            bestDistance = distance;
        }
        return best;
    }

    private static GroupAiSituation.Figure HealerToSeek(GroupAiSituation s, string guid)
    {
        GroupAiSituation.Figure best = null;
        foreach (var ally in s.Allies)
        {
            if (ally.Unit == null || ally.Unit.IsDead || TacticalFormation.IsDown(ally.Unit)) continue;
            if (guid != null ? ally.Guid != guid : GroupAiRoles.Known(ally.Guid) != GroupAiRole.Heal) continue;
            if (best == null || ally.Distance < best.Distance) best = ally;
        }
        return best;
    }

    private static bool HasHealSkill(GroupAiSituation s)
    {
        foreach (var slot in s.Slots)
            if (slot != null && GroupAiRules.HealSkills.Contains(slot.Key)) return true;
        return GroupAiRules.HealSkills.Contains(s.BasicAttack);
    }

    private static IEntity SeedByGuid(GroupAiSituation s, string guid)
    {
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var seed = buildings[i];
            if (seed != null && !seed.IsDead && seed.Key == GroupAiHealerSeedRules.SeedBuilding && seed.Guid.ToString() == guid)
                return seed.Cast<IEntity>();
        }
        return null;
    }

    // The free cell of the area closest to the member: no other unit on it and the game's own nearest walkable cell.
    private static (int X, int Y)? FreeCell(GroupAiSituation s, List<(int X, int Y)> area)
    {
        var taken = new HashSet<(int X, int Y)>();
        foreach (var figure in s.Allies) taken.Add((figure.Position.x, figure.Position.y));
        foreach (var figure in s.Enemies) taken.Add((figure.Position.x, figure.Position.y));
        while (true)
        {
            var cell = SeedStayRules.PickCell(area, taken, s.Self.Position.x, s.Self.Position.y);
            if (cell == null) return null;
            var tile = new Vector2Int(cell.Value.X, cell.Value.Y);
            try
            {
                if (s.InMap.GetNearMovablePosition(tile) == tile) return cell;
            }
            catch (Exception)
            {
                return null;
            }
            taken.Add(cell.Value);
        }
    }

    private static void NoteNoSeed(GroupAiSituation s, (int Seeds, int Party, int Usable) count)
    {
        if (noSeedLogged.TryGetValue(s.Guid, out var last) && last == count) return;
        if (noSeedLogged.Count >= 64) noSeedLogged.Clear();
        noSeedLogged[s.Guid] = count;
        if (lines++ < SeedStayRules.LogCap)
            GroupAiPolicy.Log(SeedStayRules.NoSeedLine("party", s.Guid, count.Seeds, count.Party, count.Usable, s.Self.Share, Tick()));
    }

    private static void Note(GroupAiSituation s, Stay stay, string step, Vector2Int at)
    {
        if (stay.Step == step) return;
        stay.Step = step;
        if (lines++ < SeedStayRules.LogCap)
            GroupAiPolicy.Log(stay.Healer
                ? SeedStayRules.HealSeekLine("party", s.Guid, stay.Seed, step, s.Self.Share, at.x, at.y, Tick())
                : SeedStayRules.StayLine("party", s.Guid, stay.Seed, step, s.Self.Share, at.x, at.y, Tick()));
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
