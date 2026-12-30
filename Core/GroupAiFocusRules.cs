namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal const int FocusReach = 6;
    internal const int FocusMeleeExtra = 3;
    internal const float FocusKeepShare = 0.25f;
    internal const float FocusHoldSeconds = 2f;
    internal const string FocusNativeHealersKey = "groupai.focus.native-healers";

    internal const string EnemyHeal = "heal", EnemyRanged = "ranged", EnemyMelee = "melee", EnemyGuard = "guard";

    // The range is that of its basic attack: a skill it charges, flees or throws with makes no enemy a ranged one.
    internal static string EnemyRoleFrom(string coreRole, bool healsAllies, bool shield, int basicRange)
        => coreRole switch
        {
            "healer" => EnemyHeal,
            "archer" => EnemyRanged,
            "blade" => EnemyMelee,
            "guard" => EnemyGuard,
            _ => healsAllies ? EnemyHeal : shield ? EnemyGuard : basicRange > 1 ? EnemyRanged : EnemyMelee
        };

    // Whether an enemy fights from afar for a tank. The order of targets goes by the range of its basic attack; here one that hits
    // in melee over two cells, as with a chain, is none.
    internal static bool FightsFromAfar(string enemyRole, bool meleeAttack) => enemyRole == EnemyRanged && !meleeAttack;

    internal static bool HealsAllies(int affectTarget, string skillKey)
        => (affectTarget == 7 || affectTarget == 8) && skillKey != null
           && (skillKey.Contains("Heal") || skillKey.Contains("Resurrection") || skillKey.Contains("Revive") || skillKey.Contains("Cure"));

    // The game's patterns that look for the lowest ally (FemaleGloth) or a dead one to raise (GoblinChiefShaman).
    internal static bool HealerPattern(string pattern)
        => pattern != null && (pattern.Contains("FemaleGloth") || pattern.Contains("GoblinChiefShaman"));

    internal static int FocusRank(string enemyRole, bool physicalAttacker)
        => enemyRole switch
        {
            EnemyHeal => 0,
            EnemyRanged => 1,
            EnemyGuard => physicalAttacker ? 3 : 2,
            _ => 2
        };

    internal sealed class FocusCandidate
    {
        internal string Guid;
        internal int Rank;
        internal float Share;
        internal int Distance;
        internal bool Reachable;
    }

    internal static string FocusPick(IReadOnlyList<FocusCandidate> candidates, long fightSeed)
    {
        FocusCandidate best = null;
        var bestTie = 0;
        if (candidates == null) return null;
        foreach (var c in candidates)
        {
            if (c?.Guid == null) continue;
            var tie = EscapeRules.SeedOf(c.Guid, fightSeed);
            if (best == null || FocusBefore(c, tie, best, bestTie))
            {
                best = c;
                bestTie = tie;
            }
        }
        return best?.Guid;
    }

    // Whether a damage dealer strikes an enemy beside it with a skill that does not reach its chosen target. An order of the player and an
    // enemy's taunt keep the target, the healer keeps its own too, and a tank while it is after an attacker of somebody else (hunts).
    internal static bool StrikesBeside(GroupAiRole role, bool ordered, bool forced, bool hunts = false)
        => (role is GroupAiRole.Melee or GroupAiRole.Ranged or GroupAiRole.Caster || (role == GroupAiRole.Shield && !hunts)) && !ordered && !forced;

    // The enemy in the skill's reach it strikes then: the one its role goes for, else by the same order as every other choice; a boss that
    // waits for its adds only when nothing else is in reach.
    internal static string BesidePick(IReadOnlyList<FocusCandidate> foes, string goesFor, string waitingBoss, long fightSeed)
    {
        var near = new List<FocusCandidate>();
        foreach (var foe in foes)
        {
            if (!foe.Reachable) continue;
            if (foe.Guid == goesFor) return foe.Guid;
            near.Add(foe);
        }
        return FocusPick(near.FindAll(foe => foe.Guid != waitingBoss), fightSeed) ?? FocusPick(near, fightSeed);
    }

    internal const string GridReason = "grid";

    // Whether the enemy in the tactical grid a member goes for is the target of its attacks too. chosen: it goes for one there. keepsPlace: the
    // formation leads it. inSeed: it stays in a seed and strikes what it reaches from there. refused: it did not get to that enemy.
    internal static bool TakesGridFoe(bool damageRole, bool chosen, bool keepsPlace, bool inSeed, bool refused)
        => damageRole && chosen && keepsPlace && !inSeed && !refused;

    // Whether a skill stays on its target although the member goes for another enemy: the skill reaches the one and not the other.
    internal static bool KeepsBeside(bool basicAttack, bool reachesTarget, bool reachesOther) => !basicAttack && reachesTarget && !reachesOther;

    private static bool FocusBefore(FocusCandidate a, int aTie, FocusCandidate b, int bTie)
    {
        if (a.Reachable != b.Reachable) return a.Reachable;
        if (a.Rank != b.Rank) return a.Rank < b.Rank;
        if (Math.Abs(a.Share - b.Share) > 0.0001f) return a.Share < b.Share;
        if (a.Distance != b.Distance) return a.Distance < b.Distance;
        return aTie < bTie;
    }

    internal static bool FocusReachable(bool melee, int distance, int skillRange, int nearestDistance)
        => distance <= FocusReach && (melee ? distance <= nearestDistance + FocusMeleeExtra : distance <= Math.Max(1, skillRange));

    internal static bool MeleeSwitchAllowed(bool foeOnLine, float? currentShare, bool candidateHeals)
        => !foeOnLine && (candidateHeals || currentShare is not { } share || share >= FocusKeepShare);

    internal static List<(int X, int Y)> CellsBetween(int fromX, int fromY, int toX, int toY)
    {
        var cells = new List<(int X, int Y)>();
        int dx = Math.Abs(toX - fromX), dy = -Math.Abs(toY - fromY), sx = fromX < toX ? 1 : -1, sy = fromY < toY ? 1 : -1, err = dx + dy;
        int x = fromX, y = fromY;
        while (true)
        {
            if (x == toX && y == toY) break;
            var e2 = 2 * err;
            if (e2 >= dy) { err += dy; x += sx; }
            if (e2 <= dx) { err += dx; y += sy; }
            if (x == toX && y == toY) break;
            cells.Add((x, y));
        }
        return cells;
    }

    internal static bool FoeOnLine(int fromX, int fromY, int toX, int toY, IEnumerable<(int X, int Y)> otherFoes)
    {
        var line = CellsBetween(fromX, fromY, toX, toY);
        if (line.Count == 0 || otherFoes == null) return false;
        foreach (var foe in otherFoes)
            foreach (var cell in line)
                if (Distance(foe.X, foe.Y, cell.X, cell.Y) <= 1) return true;
        return false;
    }

    internal static bool FocusHolds(float now, float holdSince, bool targetValid, bool healerNewlyReachable)
        => targetValid && !healerNewlyReachable && !GameClockRules.Elapsed(now, holdSince, FocusHoldSeconds);
}
