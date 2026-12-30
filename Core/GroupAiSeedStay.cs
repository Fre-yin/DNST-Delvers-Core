using UnityEngine;
#if BEPINEX
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
#else
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
#endif

namespace DungeonSettlersDelvers.Core;

// - A member held in place gets no order yet, and one held on its way to a seed or a healer gets it anew: it waits (Wait) and asks everything
//   again at its first decision once it can walk. An order of the player ends the wait, the stay at that seed is over then.
// Without a formation the walk back to the group waits as long (StandsIdle), also after the fight. In a formation the stay ends after
// the fight with its seed (Look), and the formation sends the member to its place.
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
        internal bool StandLogged;
    }

    // A member that would walk to a seed or a healer but is held in place: since when, and when it was last seen held.
    private sealed class Wait
    {
        internal float Since;
        internal float HeldAt;
        internal bool Logged;
    }

    private const string WalkReason = "seed-stay";

    private static readonly Dictionary<string, Stay> stays = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Wait> waits = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (int, int, int)> noSeedLogged = new(StringComparer.Ordinal);
    private static double below = SeedStayRules.BelowDefault, until = SeedStayRules.UntilDefault;
    private static int lines;

    internal static void Reset()
    {
        stays.Clear();
        waits.Clear();
        noSeedLogged.Clear();
        below = SeedStayRules.Below(CoreSettings.Number(SeedStayRules.BelowKey));
        until = SeedStayRules.Until(CoreSettings.Number(SeedStayRules.UntilKey), below);
        lines = 0;
    }

    // While the player steers the member the stay holds it nowhere.
    internal static bool Staying(UnitEntity unit) => Current(unit) is { } stay && !stay.Ended && !GroupAiPlayerHand.Steers(unit);

    // Waiting for its walk to a seed or a healer: the formation leaves it alone while it is held and until it decided once after that.
    internal static bool Waiting(UnitEntity unit)
        => waits.Count != 0 && unit != null && waits.TryGetValue(unit.Guid.ToString(), out var wait) && !GroupAiPlayerHand.Steers(unit)
            && !Ordered(unit, wait.Since) && !GameClockRules.Elapsed(GameClock.Now, wait.HeldAt, GroupAiFormationRules.ReorderSeconds);

    internal static void EndWait(string guid) => waits.Remove(guid);

    private static bool Ordered(UnitEntity unit, float since)
        => GroupAiChase.HasOrder(CoreGame.GuidOf(unit)) || GroupAiStance.OrderedSince(unit.Guid.ToString(), since);

    internal static bool Holds(UnitEntity unit) => Staying(unit) && Current(unit) is { InArea: true };

    // Asked when the game would let the member idle without a formation: true while it stays put for its seed or healer. The place is
    // looked at now, as the last decision of the fight may be older than its arrival.
    internal static bool StandsIdle(UnitEntity unit, IInMapDataSupplier inMap)
    {
        if (inMap == null || !Staying(unit) || Current(unit) is not { } stay) return false;
        var at = inMap.GetLogicalPosition(unit.Guid);
        var area = AreaNow(inMap, stay);
        if (!SeedStayRules.StandsForSeed(true, area != null, SeedStayRules.InArea(area, at.x, at.y), GroupAiMoveWatch.Holds(unit))) return false;
        if (!stay.StandLogged && lines++ < SeedStayRules.LogCap)
        {
            stay.StandLogged = true;
            var guid = unit.Guid.ToString();
            var share = GroupAiSituation.ShareOf(unit);
            GroupAiPolicy.Log(stay.Healer
                ? SeedStayRules.HealSeekLine("party", guid, stay.Seed, "stand", share, at.x, at.y, Tick())
                : SeedStayRules.StayLine("party", guid, stay.Seed, "stand", share, at.x, at.y, Tick()));
        }
        return true;
    }

    // The cells of the seed or around the healer now; null when the seed is gone or the healer dead, down or not on this map.
    private static List<(int X, int Y)> AreaNow(IInMapDataSupplier inMap, Stay stay)
    {
        if (!stay.Healer)
        {
            if (SeedByGuid(inMap, stay.Seed) is not { } seed) return null;
            var place = inMap.GetLogicalPosition(seed.Guid);
            return GroupAiHealerSeed.AuraCells(stay.Seed, place.x, place.y);
        }
        foreach (var healer in CoreGame.PlayerUnits(false))
        {
            if (healer == null || healer.IsDead || TacticalFormation.IsDown(healer) || healer.Guid.ToString() != stay.Seed) continue;
            var place = inMap.GetLogicalPosition(healer.Guid);
            return SeedStayRules.ReachCells(place.x, place.y, SeedStayRules.HealerReach);
        }
        return null;
    }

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

    // Whether the member's next decision sends it to a seed or a healer; nothing is ordered.
    internal static bool WalkDue(GroupAiSituation s)
    {
        if (s?.Owner == null || s.Self == null || stays.ContainsKey(s.Guid)) return false;
        var low = GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.SeedStay);
        if (!SeedStayRules.Stays(false, SeedStayRules.EntryShare(low, s.Self.Share, until), below, until)) return false;
        var seed = NearestSeed(s, out _);
        var healer = seed == null && SeedStayRules.SeeksHealer(HasHealSkill(s), s.Role == GroupAiRole.Heal) ? HealerToSeek(s, null) : null;
        if (seed == null && healer == null) return false;
        // Held in place it does not walk yet, so nothing else waits for that.
        if (!GroupAiOrderReach.CanWalk(s.Owner)) return false;
        var area = AreaOf(s, seed, healer);
        return !SeedStayRules.InArea(area, s.Self.Position.x, s.Self.Position.y) && FreeCell(s, area) is { } cell
            && !GroupAiZones.MustWait(s.Owner, new Vector2Int(cell.X, cell.Y));
    }

    // The cells the member stays in: the seed's aura, or around the healer.
    private static List<(int X, int Y)> AreaOf(GroupAiSituation s, IEntity seed, GroupAiSituation.Figure healer)
    {
        if (seed == null) return SeedStayRules.ReachCells(healer.Position.x, healer.Position.y, SeedStayRules.HealerReach);
        var at = s.PositionOf(seed);
        return GroupAiHealerSeed.AuraCells(seed.Guid.ToString(), at.x, at.y);
    }

    // The same walk while the global cooldown runs: it needs no skill, so it does not wait for the cooldown's end. True when it was sent;
    // the game then lays no attack on the member.
    internal static bool WalksInCooldown(DecidePlayerCombatBehaviour decide, GroupAiSituation built = null)
    {
        if (!Concerns(decide._owner) || !SeedStayRules.WalksInCooldown(SkillUnderWay.RunsThrough(decide._owner, out _) != null)) return false;
        if (!TryWalk(built ?? GroupAiSituation.Build(decide, withSlots: true))) return false;
        GroupAiEmptyMove.Mark(decide, WalkReason);
        return true;
    }

    // Whether TryWalk has anything to do for the member, by its health alone: it stays or waits already, or it is low enough to go.
    private static bool Concerns(UnitEntity unit)
    {
        var guid = unit.Guid.ToString();
        if (stays.ContainsKey(guid) || waits.ContainsKey(guid)) return true;
        var share = GroupAiSituation.ShareOf(unit);
        return SeedStayRules.Stays(false, SeedStayRules.EntryShare(GroupAiLow.Share(unit, share, LowLine.SeedStay), share, until), below, until);
    }

    internal static bool TryWalk(GroupAiSituation s)
    {
        if (s?.Owner == null || s.Self == null) return false;
        var staying = stays.TryGetValue(s.Guid, out var stay);
        if (staying && !stay.Ended && WaitsAgain(s, stay))
        {
            stays.Remove(s.Guid);
            staying = false;
        }
        var low = GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.SeedStay);
        if (staying && stay.Ended)
        {
            if (SeedStayRules.Freed(low, below)) stays.Remove(s.Guid);
            return false;
        }
        var share = staying ? s.Self.Share : SeedStayRules.EntryShare(low, s.Self.Share, until);
        if (!SeedStayRules.Stays(staying, share, below, until))
        {
            waits.Remove(s.Guid);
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
        else seed = staying ? SeedByGuid(s.InMap, stay.Seed) : NearestSeed(s, out count);
        if (!staying && seed == null && SeedStayRules.SeeksHealer(HasHealSkill(s), s.Role == GroupAiRole.Heal)) healer = HealerToSeek(s, null);
        if (seed == null && healer == null)
        {
            waits.Remove(s.Guid);
            if (staying) End(s, stay, "gone");
            else NoteNoSeed(s, count);
            return false;
        }
        if (!staying) stay = healer != null ? new Stay { Seed = healer.Guid, Healer = true } : new Stay { Seed = seed.Guid.ToString() };
        var area = AreaOf(s, seed, healer);
        stay.InArea = SeedStayRules.InArea(area, s.Self.Position.x, s.Self.Position.y);
        if (!staying)
        {
            if (WalkWaits(s, stay, area)) return false;
            stays[s.Guid] = stay;
            if (waits.Remove(s.Guid, out var wait) && Ordered(s.Owner, wait.Since))
            {
                End(s, stay, "end");
                return false;
            }
        }
        var cell = stay.InArea || stay.Ordered ? null : FreeCell(s, area);
        var step = SeedStayRules.Step(stay.InArea, stay.Ordered, cell != null, false);
        switch (step)
        {
            case "walk":
                stay.Ordered = true;
                var tile = new Vector2Int(cell.Value.X, cell.Value.Y);
                if (!GroupAiZones.OrderMove(s.Owner, tile, WalkReason))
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

    // Held on its walk to the seed or the healer: the stay starts anew, as a wait since then.
    private static bool WaitsAgain(GroupAiSituation s, Stay stay)
    {
        if (GroupAiMoveWatch.LastHeld(s.Guid, WalkReason) is not { } heldAt || AreaNow(s.InMap, stay) is not { } area) return false;
        if (!SeedStayRules.WalkAgain(stay.Ordered, SeedStayRules.InArea(area, s.Self.Position.x, s.Self.Position.y), true)) return false;
        waits[s.Guid] = new Wait { Since = heldAt, HeldAt = heldAt };
        return true;
    }

    private static bool WalkWaits(GroupAiSituation s, Stay stay, List<(int X, int Y)> area)
    {
        var now = GameClock.Now;
        var known = waits.TryGetValue(s.Guid, out var wait);
        var held = !GroupAiOrderReach.CanWalk(s.Owner)
            || (!stay.InArea && FreeCell(s, area) is { } cell && GroupAiZones.MustWait(s.Owner, new Vector2Int(cell.X, cell.Y)));
        if (!SeedStayRules.WalkWaits(stay.InArea, held, Ordered(s.Owner, known ? wait.Since : now))) return false;
        if (!known) waits[s.Guid] = wait = new Wait { Since = now };
        wait.HeldAt = now;
        if (!wait.Logged) Note(s, stay, GroupAiRoleRules.Held, s.Self.Position);
        wait.Logged = true;
        return true;
    }

    // One look of the formation, before it reads who stays: after the fight a stay whose seed is gone is over (SeedStayRules.EndsWithSeed).
    internal static void Look(List<UnitEntity> party, bool fight)
    {
        if (!fight) waits.Clear();
        else if (waits.Count != 0)
            foreach (var unit in party)
                if (waits.TryGetValue(unit.Guid.ToString(), out var wait) && !GroupAiOrderReach.CanWalk(unit)) wait.HeldAt = GameClock.Now;
        if (fight || stays.Count == 0 || CoreGame.InMap is not { } inMap) return;
        foreach (var unit in party)
        {
            if (Current(unit) is not { Ended: false } stay) continue;
            if (!SeedStayRules.EndsWithSeed(fight, stay.Healer, stay.Healer || SeedByGuid(inMap, stay.Seed) != null)) continue;
            stay.Ended = true;
            stay.InArea = false;
            stay.Step = "gone";
            if (lines++ >= SeedStayRules.LogCap) continue;
            var at = CoreGame.Position(unit);
            GroupAiPolicy.Log(SeedStayRules.StayLine("party", unit.Guid.ToString(), stay.Seed, "gone", GroupAiSituation.ShareOf(unit), at.x, at.y, Tick()));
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

    private static IEntity SeedByGuid(IInMapDataSupplier inMap, string guid)
    {
        var buildings = inMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var seed = buildings[i];
            if (seed != null && !seed.IsDead && seed.Key == GroupAiHealerSeedRules.SeedBuilding && seed.Guid.ToString() == guid)
                return seed.Cast<IEntity>();
        }
        return null;
    }

    // The free cell of the area closest to the member: no other unit on it and the game's own nearest walkable cell. One in an announced
    // area of the party only when there is no other.
    private static (int X, int Y)? FreeCell(GroupAiSituation s, List<(int X, int Y)> area)
        => NearestFree(s, area.FindAll(c => !GroupAiZones.InOwnZone(s.Guid, c.X, c.Y))) ?? NearestFree(s, area);

    private static (int X, int Y)? NearestFree(GroupAiSituation s, List<(int X, int Y)> area)
    {
        var taken = new HashSet<(int X, int Y)>();
        foreach (var figure in s.Allies) taken.Add((figure.Position.x, figure.Position.y));
        foreach (var figure in s.Enemies.Concat(s.Asleep)) taken.Add((figure.Position.x, figure.Position.y));
        while (true)
        {
            var cell = SeedStayRules.PickCell(area, taken, s.Self.Position.x, s.Self.Position.y);
            if (cell == null) return null;
            try
            {
                if (GroupAiGround.Takes(s.InMap, cell.Value.X, cell.Value.Y)) return cell;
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
