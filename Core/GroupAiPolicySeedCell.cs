using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// GroupAiPolicy, the healing seed without a foe beside the member it is for: on a free cell next to the member (GroupAiSeedCellRules),
// given as an order on that cell (GroupAiSummonCast.CastAt), as the game's skill choice knows no cell. Used by the role support for a
// critical member (RoleHeal), and by a healer without a role for one in an emergency (Heal, and her priority places). Both also use it
// when the enemy they would throw the seed at stands in a narrow place the seed would close (SeedAmong).
internal static partial class GroupAiPolicy
{
    // The members a seed found no cell for, once for each reason until one goes out (CORE_AI_SEED_CELL).
    private static readonly HashSet<string> seedCellLogged = new(StringComparer.Ordinal);

    // When each caster last wrote that a cell lay on a sent member's way (CORE_AI_SEED_CROSSED).
    private static readonly Dictionary<string, float> crossedLogged = new(StringComparer.Ordinal);

    // The seed of this decision went to a cell by an order, so the unit lays no skill.
    internal static bool SeedOrdered => summoned;

    // The last priority place planned its target itself (PlaceSeed); the patch keeps that plan.
    internal static bool PlacePlanned { get; private set; }

    private static bool HealerSeeds(GroupAiSituation s)
        => GroupAiSeedCellRules.HealerSeeds(GroupAiRoles.PlayerOf(s.Guid), s.Role == GroupAiRole.Heal, GroupAiChase.HasOrder(CoreGame.GuidOf(s.Owner)));

    // Without a foe in reach beside the member in an emergency: the seed on a free cell next to it. Null when none went out.
    private static Choice SeedCell(GroupAiSituation s, GroupAiSituation.Figure urgent)
    {
        if (!HealerSeeds(s)) return null;
        var over = OwnSeedsOver(s, urgent);
        if (!GroupAiRoleRules.CriticalSeed(true, over.Count) || !SeedBeside(s, urgent, over)) return null;
        summoned = true;
        return NewChoice("", null, "heal-emergency-seed-cell");
    }

    // The seed on a priority place of a healer without a role: in an emergency it goes beside that member (GroupAiSeedCellRules.PlaceSeed).
    internal static GroupAiSeedCellRules.PlaceSeed SeedFromPlace(GroupAiSituation s)
    {
        PlacePlanned = false;
        if (!HealerSeeds(s) || s.Find(SeedSkill) is not { Data: not null } slot || !GroupAiSeedCellRules.Castable(slot.State)
            || EmergencyTarget(s) is not { } urgent) return GroupAiSeedCellRules.PlaceSeed.AsLaid;
        var over = OwnSeedsOver(s, urgent);
        if (!GroupAiRoleRules.CriticalSeed(true, over.Count)) return GroupAiSeedCellRules.PlaceSeed.Waits;
        if (Seed(s, over.Count == 0 ? EnemyNextTo(s, urgent) : EnemyBesideSeeds(s, urgent, over), "heal-emergency-place-seed") is { } atFoe)
        {
            Record(s, atFoe);
            PlacePlanned = true;
            return GroupAiSeedCellRules.PlaceSeed.Foe;
        }
        if (!SeedBeside(s, urgent, over)) return GroupAiSeedCellRules.PlaceSeed.Waits;
        summoned = true;
        return GroupAiSeedCellRules.PlaceSeed.Cell;
    }

    // True when the seed went out; the unit then lays no skill of its own in this decision.
    private static bool SeedBeside(GroupAiSituation s, GroupAiSituation.Figure figure, List<(int X, int Y)> seeds)
    {
        var slot = s.Find(SeedSkill);
        if (slot == null || slot.Data == null || !GroupAiSeedCellRules.Castable(slot.State) || figure == null || s.InMap == null) return false;
        var self = s.Self.Position;
        var stood = StoodOn(s);
        var places = Places(s);
        var cell = OffSentWays(s, stood, taken => GroupAiSeedCellRules.Pick((figure.Position.x, figure.Position.y), (self.x, self.y), slot.Data.Range, taken,
            seeds, places, (x, y) => GroundAt(s, x, y)), out var crossed);
        if (cell is not { } at)
        {
            if (!crossed) NoteNoCell(s, figure, "cell", slot.Data.Range, stood);
            return false;
        }
        if (!GroupAiSummonCast.CastAt(s, SeedSkill, new Vector2Int(at.X, at.Y)))
        {
            NoteNoCell(s, figure, "order", slot.Data.Range, stood);
            return false;
        }
        // The order lock right after this cast is no failure to note.
        seedCellLogged.Remove(s.Guid + "|" + figure.Guid + "|cell");
        seedCellLogged.Add(s.Guid + "|" + figure.Guid + "|order");
        GroupAiPolicy.seeds++;
        return true;
    }

    // A support whose seed is ready but does not reach the critical member steps to where it does (GroupAiStance.StepToSeed). Not for a
    // summon, and not while another heal gets there from its place.
    private static bool StepForSeed(GroupAiSituation s, GroupAiSituation.Figure member, List<(int X, int Y)> seeds)
    {
        if (s.Find(SeedSkill) is not { Data: not null } slot || !GroupAiSeedCellRules.Castable(slot.State) || s.InMap == null || member.Guid == s.Guid
            || !string.IsNullOrEmpty(CoreGame.SummonerGuid(member.Unit.Cast<IEntity>())) || OtherHealReaches(s, member)) return false;
        var range = slot.Data.Range;
        var stood = StoodOn(s);
        var places = Places(s);
        var known = new Dictionary<(int X, int Y), GroupAiSeedCellRules.Ground>();
        GroupAiSeedCellRules.Ground Ground(int x, int y) => known.TryGetValue((x, y), out var ground) ? ground : known[(x, y)] = GroundAt(s, x, y);
        var foe = seeds.Count == 0 ? null : EnemyBesideSeeds(s, member, seeds);
        bool Throws((int X, int Y) cell)
        {
            foreach (var enemy in s.Enemies)
                if ((seeds.Count == 0 || (foe != null && enemy.Guid == foe.Guid.ToString())) && GroupAiSituation.Distance(enemy.Position, member.Position) <= 1
                    && GroupAiRules.InRangeExact(GroupAiRules.Distance(cell.X, cell.Y, enemy.Position.x, enemy.Position.y), range) && TakesSeed(s, enemy)) return true;
            return false;
        }
        return GroupAiStance.StepToSeed(s, member, cell => Throws(cell)
            || GroupAiSeedCellRules.Pick((member.Position.x, member.Position.y), cell, range, stood, seeds, places, Ground) != null);
    }

    private static bool OtherHealReaches(GroupAiSituation s, GroupAiSituation.Figure member)
    {
        foreach (var slot in s.Slots)
            if (slot is { Free: true, Data: not null } && slot.Key != SeedSkill && GroupAiRules.HealSkills.Contains(slot.Key) && InReach(s, member.Distance, slot.Data.Range)) return true;
        return GroupAiRules.HealSkills.Contains(s.BasicAttack) && InReach(s, member.Distance, GroupAiRoles.Sheet(s.BasicAttack)?.Range ?? 0);
    }

    // The cell of a seed for a member out of a fight; null without one. crossed: a member the player sent comes through a cell for it.
    internal static (int X, int Y)? IdleSeedCell(GroupAiSituation s, Vector2Int member, int range, out bool crossed)
    {
        var places = Places(s);
        return OffSentWays(s, StoodOn(s), taken => GroupAiSeedCellRules.Pick((member.x, member.y), (s.Self.Position.x, s.Self.Position.y), range, taken,
            new List<(int X, int Y)>(), places, (x, y) => GroundAt(s, x, y)), out crossed);
    }

    // The choice of a free cell without those a member the player sent comes through within the next second (GroupAiPlayerHand.CellsSoon).
    // Null with crossed set: the seed waits for a later decision.
    private static (int X, int Y)? OffSentWays(GroupAiSituation s, HashSet<(int X, int Y)> stood, Func<ISet<(int X, int Y)>, (int X, int Y)?> pick, out bool crossed)
    {
        var ways = SentWays(s);
        var cell = GroupAiSeedCellRules.Beside(stood, new HashSet<(int X, int Y)>(ways.Keys), pick, out var without);
        crossed = without != null;
        if (without is { } lost && (!crossedLogged.TryGetValue(s.Guid, out var at) || GameClockRules.Elapsed(GameClock.Now, at, GroupAiSeedCellRules.CrossedLineSeconds)))
        {
            crossedLogged[s.Guid] = GameClock.Now;
            Log(GroupAiSeedCellRules.CrossedLine(s.Guid, lost, cell, ways[lost], Tick()));
        }
        return cell;
    }

    // Only members on an order of the player's; a walk of the group AI or the formation does not count.
    private static Dictionary<(int X, int Y), string> SentWays(GroupAiSituation s)
    {
        var ways = new Dictionary<(int X, int Y), string>();
        var units = s.InMap?.GetAllPlayerUnits();
        for (var i = 0; units != null && i < units.Count; i++)
        {
            var unit = units[i];
            if (unit == null || unit.IsDead) continue;
            var guid = unit.Guid.ToString();
            if (guid == s.Guid || !(GroupAiPlayerAction.Walks(guid) || GroupAiPlayerAction.Ordered(guid))) continue;
            foreach (var cell in GroupAiPlayerHand.CellsSoon(unit, s.InMap)) ways.TryAdd(cell, guid);
        }
        return ways;
    }

    private static GroupAiSeedCellRules.Ground GroundAt(GroupAiSituation s, int x, int y)
    {
        var cell = new Vector2Int(x, y);
        var ground = GroupAiGround.Of(s.InMap, cell);
        return ground != GroupAiSeedCellRules.Ground.Shut && Closes(s, cell) ? GroupAiSeedCellRules.Ground.Shut : ground;
    }

    // A seed on this cell would close the way between the cells beside it (GroupAiNarrowRules).
    private static bool Closes(GroupAiSituation s, Vector2Int cell)
        => s.InMap != null && GroupAiNarrowRules.Closes((cell.x, cell.y), (x, y) => Walkable(s.InMap, new Vector2Int(x, y)));

    private static bool Walkable(IInMapDataSupplier inMap, Vector2Int cell) => inMap.GetGrid(cell) != null && !inMap.IsBlocked(cell);

    // A seed thrown at an enemy lands on the enemy's own cell: never at one in a narrow place.
    private static bool TakesSeed(GroupAiSituation s, GroupAiSituation.Figure enemy) => !Closes(s, enemy.Position);

    // Whether a priority place with the seed has an enemy the seed may go to: one of those in reach, with none in reach the nearest.
    internal static bool SeedHasFoe(GroupAiSituation s)
    {
        var range = GroupAiRoles.Sheet(SeedSkill)?.Range ?? 0;
        var inReach = false;
        foreach (var enemy in s.Enemies)
        {
            if (!InReach(s, enemy.Reach, range)) continue;
            if (TakesSeed(s, enemy)) return true;
            inReach = true;
        }
        return !inReach && (s.ClosestEnemy == null || TakesSeed(s, s.ClosestEnemy));
    }

    // The enemy with the most of these members beside it stands in a narrow place: the seed on a free cell that reaches more of them than
    // the next enemy does (reachedInstead). True when it went out.
    private static bool SeedAmong(GroupAiSituation s, List<GroupAiSituation.Figure> members, int reachedInstead)
    {
        var slot = s.Find(SeedSkill);
        if (members == null || slot?.Data == null || !GroupAiSeedCellRules.Castable(slot.State) || s.InMap == null) return false;
        var at = new List<(int X, int Y)>();
        foreach (var member in members) at.Add((member.Position.x, member.Position.y));
        var self = s.Self.Position;
        var places = Places(s);
        var cell = OffSentWays(s, StoodOn(s), taken => GroupAiSeedCellRules.PickAmong(at, reachedInstead, (self.x, self.y), slot.Data.Range, taken, places,
            (x, y) => GroundAt(s, x, y)), out _);
        if (cell is not { } free || !GroupAiSummonCast.CastAt(s, SeedSkill, new Vector2Int(free.X, free.Y))) return false;
        GroupAiPolicy.seeds++;
        summoned = true;
        return true;
    }

    private static void NoteNoCell(GroupAiSituation s, GroupAiSituation.Figure figure, string why, int range, HashSet<(int X, int Y)> stood)
    {
        if (!seedCellLogged.Add(s.Guid + "|" + figure.Guid + "|" + why)) return;
        var caster = (X: s.Self.Position.x, Y: s.Self.Position.y);
        var cells = new List<string>();
        foreach (var (x, y) in GroupAiHealerSeedRules.AroundCells(figure.Position.x, figure.Position.y))
            cells.Add(GroupAiSeedCellRules.CellWord((x, y), caster, range, stood.Contains((x, y)), GroundAt(s, x, y)));
        Log(GroupAiSeedCellRules.NoneLine(s.Guid, figure.Guid, why, caster, range, cells, Tick()));
    }

    private static HashSet<(int X, int Y)> StoodOn(GroupAiSituation s) => GroupAiGround.Stood(s.InMap);

    // The members' places in the formation.
    private static HashSet<(int X, int Y)> Places(GroupAiSituation s)
    {
        var cells = new HashSet<(int X, int Y)>();
        foreach (var figure in Party(s))
            if (GroupAiFormation.PlaceOf(CoreGame.GuidOf(figure.Unit)) is { } place) cells.Add(place);
        return cells;
    }
}
