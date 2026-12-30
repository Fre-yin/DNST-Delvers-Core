namespace DungeonSettlersDelvers.Core;

// Where a healing seed goes when no foe stands beside the member it is for: on a free cell next to the member, whose cell then lies
// in the seed's area (GroupAiHealerSeedRules.AroundCells). Never on a cell someone stands on, as the seed knocks a unit off its cell.
// Rules without the game.
internal static class GroupAiSeedCellRules
{
    // What the map says about a cell: a wall or a building shuts it out, and so does a narrow place the seed would close
    // (GroupAiNarrowRules); a body lying there only makes it the second choice.
    internal enum Ground { Shut, Body, Clear }

    // blocked: a wall or no floor. building: any building, a seed too. clear: the game finds nothing at all on the cell; it counts the
    // dead there as well, so without it the cell can still take a seed.
    internal static Ground GroundOf(bool blocked, bool building, bool clear)
        => blocked || building ? Ground.Shut : clear ? Ground.Clear : Ground.Body;

    // Whether a unit can take a cell to stand on: one the game finds free, or one with nothing but the dead on it. stood: whether a living
    // unit is there, one that lies unconscious too.
    internal static bool CanStand(bool clear, Func<Ground> ground, Func<bool> stood) => clear || (ground() == Ground.Body && !stood());

    // What a priority place with the seed does while a member is in an emergency: as laid, at the foe beside the member, on a cell beside
    // it, or nothing, so the seed never goes to a foe elsewhere meanwhile.
    internal enum PlaceSeed { AsLaid, Foe, Cell, Waits }

    // Whether a healer without a role of the player's sets the seed beside a member in an emergency. The role support has its own rule
    // for a critical member; an attack order of the player comes first.
    internal static bool HealerSeeds(TacticalRole player, bool heals, bool ordered) => player == TacticalRole.Neutral && heals && !ordered;

    // The choices that throw the seed at an enemy because a hurt member stands beside it.
    private static readonly HashSet<string> MemberSeeds = new(StringComparer.Ordinal)
    {
        "tankheal-seed", "support-seed", "support-seed-critical", "support-seed-critical-second",
        "heal-seed", "heal-emergency-seed", "heal-emergency-place-seed",
    };

    // So long after the choice its target is asked for at the latest; an older choice belongs to another cast.
    private const float SameDecisionSeconds = 1f;

    // Whether the seed being cast is meant for a hurt member, by the healer's last choice and its age. The seed kept up without anybody hurt
    // is not.
    internal static bool ForMember(string rule, float age) => rule != null && age < SameDecisionSeconds && MemberSeeds.Contains(rule);

    // Whether the slot lets the seed go to a cell: free, or only without a foe in reach (GroupAiPriority), as the cell has its own range
    // check. Cooldown, energy and every other reason still hold.
    internal static bool Castable(string state) => state is "free" or "noreach";

    // The free cell next to the member within the caster's range, or null for none. taken: cells units stand on. seeds: the caster's
    // seeds that already cover the member, the new one goes as far from them as it can, as with a foe (GroupAiRoleRules.SecondSeedFoe).
    // A cell without a body on it comes before all that. Then a cell that is nobody's place in the
    // formation before one that is, then the nearest to the caster, then the fixed order.
    internal static (int X, int Y)? Pick((int X, int Y) member, (int X, int Y) caster, int range, ISet<(int X, int Y)> taken,
        IReadOnlyList<(int X, int Y)> seeds, ISet<(int X, int Y)> places, Func<int, int, Ground> ground)
    {
        (int X, int Y)? best = null;
        var bestRank = (Body: 0, Gap: 0, Place: 0, Distance: 0);
        foreach (var cell in GroupAiHealerSeedRules.AroundCells(member.X, member.Y))
        {
            if (cell == member || cell == caster || taken.Contains(cell)) continue;
            var distance = GroupAiRules.Distance(caster.X, caster.Y, cell.X, cell.Y);
            if (!GroupAiRules.InRangeExact(distance, range)) continue;
            var gap = Gap(cell, seeds);
            if (gap == 0) continue;
            var under = ground(cell.X, cell.Y);
            if (under == Ground.Shut) continue;
            var rank = (under == Ground.Body ? 1 : 0, -gap, places.Contains(cell) ? 1 : 0, distance);
            if (best != null && rank.CompareTo(bestRank) >= 0) continue;
            best = cell;
            bestRank = rank;
        }
        return best;
    }

    // The free cell in the caster's range next to the most of these members, or on one's own cell once it has left; null when none
    // reaches more than `more` of them. Then the same order as in Pick: no body, nobody's place, the nearest to the caster.
    internal static (int X, int Y)? PickAmong(IReadOnlyList<(int X, int Y)> members, int more, (int X, int Y) caster, int range,
        ISet<(int X, int Y)> taken, ISet<(int X, int Y)> places, Func<int, int, Ground> ground)
    {
        (int X, int Y)? best = null;
        var bestRank = (Reached: 0, Body: 0, Place: 0, Distance: 0);
        var seen = new HashSet<(int X, int Y)>();
        foreach (var member in members)
            foreach (var cell in GroupAiHealerSeedRules.AroundCells(member.X, member.Y))
            {
                if (cell == caster || taken.Contains(cell) || !seen.Add(cell)) continue;
                var distance = GroupAiRules.Distance(caster.X, caster.Y, cell.X, cell.Y);
                if (!GroupAiRules.InRangeExact(distance, range)) continue;
                var reached = 0;
                foreach (var other in members)
                    if (GroupAiRules.Distance(cell.X, cell.Y, other.X, other.Y) <= 1) reached++;
                if (reached <= more) continue;
                var under = ground(cell.X, cell.Y);
                if (under == Ground.Shut) continue;
                var rank = (-reached, under == Ground.Body ? 1 : 0, places.Contains(cell) ? 1 : 0, distance);
                if (best != null && rank.CompareTo(bestRank) >= 0) continue;
                best = cell;
                bestRank = rank;
            }
        return best;
    }

    // The cell of a choice (Pick, PickAmong) that takes the cells a member the player sent comes through soon as stood on, in an emergency
    // too: the landing seed would push it off its way. without: the cell it would have been, null when nobody's way changes the choice.
    internal static (int X, int Y)? Beside(ISet<(int X, int Y)> stood, ISet<(int X, int Y)> crossed,
        Func<ISet<(int X, int Y)>, (int X, int Y)?> pick, out (int X, int Y)? without)
    {
        without = null;
        var usual = pick(stood);
        if (usual is not { } cell || !crossed.Contains(cell)) return usual;
        without = usual;
        var taken = new HashSet<(int X, int Y)>(stood);
        taken.UnionWith(crossed);
        return pick(taken);
    }

    // So long a caster writes no second line about a cell on a sent member's way.
    internal const float CrossedLineSeconds = 1f;

    internal static string CrossedLine(string unit, (int X, int Y) cell, (int X, int Y)? instead, string by, long tick)
        => $"CORE_AI_SEED_CROSSED unit={unit} cell={cell.X},{cell.Y} instead={(instead is { } to ? to.X + "," + to.Y : "none")} by={by} tick={tick}";

    // Why no seed went to a cell beside the member: where the caster stands, the seed's range, and each neighbour cell with what is on it.
    internal static string NoneLine(string unit, string member, string why, (int X, int Y) caster, int range, IEnumerable<string> cells, long tick)
        => $"CORE_AI_SEED_CELL unit={unit} member={member} result=none why={why} at={caster.X},{caster.Y} range={range} cells={string.Join("|", cells)} tick={tick}";

    // One neighbour cell in that line: a unit on it, shut, else too far for the caster, else what the map says about it.
    internal static string CellWord((int X, int Y) cell, (int X, int Y) caster, int range, bool stood, Ground ground)
    {
        var word = stood ? "unit"
            : ground != Ground.Shut && !GroupAiRules.InRangeExact(GroupAiRules.Distance(caster.X, caster.Y, cell.X, cell.Y), range) ? "far"
            : ground.ToString().ToLowerInvariant();
        return $"{cell.X},{cell.Y}:{word}";
    }

    // To the nearest of the seeds, the larger of the two axes; the same for every cell without seeds.
    private static int Gap((int X, int Y) cell, IReadOnlyList<(int X, int Y)> seeds)
    {
        var gap = int.MaxValue;
        foreach (var seed in seeds) gap = Math.Min(gap, GroupAiRules.Distance(cell.X, cell.Y, seed.X, seed.Y));
        return gap;
    }
}
