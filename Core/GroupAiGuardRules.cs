namespace DungeonSettlersDelvers.Core;

// Whom a tank helps while several members are attacked, without the game. The weakest one (GroupAiRoleRules.GuardVictim) as long as the
// tank gets to one of its attackers, by a taunt or on foot. Else first the member whose attacker it gets to, the nearest of them. Once
// that attacker turned to the tank or is dead, the tank is free for the weakest one again.
internal static class GroupAiGuardRules
{
    // An enemy on a member with the role damage or support.
    internal sealed class Attack
    {
        internal string Member { get; init; }
        internal string Attacker { get; init; }
        internal int Distance { get; init; }
        internal float Share { get; init; }
        // It attacks the tank now, and hit the member only just before.
        internal bool OnTank { get; init; }
    }

    // The attack the tank turns to instead of the weakest member's, null while it stays with that one. begun: the attacker it already went
    // to this way; it stays with that one, so it does not walk to and fro when the weakest member's attacker comes into reach meanwhile.
    // Only a free taunt that reaches that attacker from here goes before, it needs no walk.
    internal static Attack Instead(string weakest, IReadOnlyList<Attack> attacks, string begun, Func<Attack, bool> taunted, Func<Attack, bool> reached)
    {
        if (weakest == null || attacks == null) return null;
        var own = attacks.Where(attack => attack.Member == weakest).ToList();
        if (own.Exists(attack => taunted(attack))) return null;
        var others = attacks.Where(attack => attack.Member != weakest && !attack.OnTank)
            .OrderBy(attack => attack.Attacker == begun ? 0 : 1).ThenBy(attack => attack.Distance).ThenBy(attack => attack.Share).ToList();
        if (others.Count == 0) return null;
        if (others[0].Attacker == begun && Gets(others[0])) return others[0];
        return own.Exists(Gets) ? null : others.Find(Gets);
        bool Gets(Attack attack) => taunted(attack) || reached(attack);
    }

    // The attacker a skill of a mod may fetch from afar: one the tank gets to neither on foot nor into the reach of a taunt, on the weakest
    // member first, then the nearest. Null while an attacker it gets to is still on a member: that one comes first.
    internal static Attack Unreached(string weakest, IReadOnlyList<Attack> attacks, Func<Attack, bool> gets)
    {
        var open = attacks?.Where(attack => !attack.OnTank).ToList();
        if (weakest == null || open == null || open.Count == 0 || open.Exists(attack => gets(attack))) return null;
        return open.OrderBy(attack => attack.Member == weakest ? 0 : 1).ThenBy(attack => attack.Distance).First();
    }

    // Whether the tank strikes this attacker of a member with its basic attack because that taunts it: in reach, not on the tank yet.
    internal static bool StrikesToTaunt(bool basicTaunts, int distance, int range, bool onTank, bool breaks, bool mayAim)
        => basicTaunts && !onTank && !breaks && mayAim && distance <= Math.Max(1, range);

    // Whether such a strike is worth it now: not while the tank's taunt lies on the enemy, whomever it still looks at (a stunned one keeps its
    // target), and not right after a strike that brought none. The tank's other skills get that turn.
    internal static bool StrikeHelps(bool taunted, string struckLast, string attacker) => !taunted && struckLast != attacker;

    // Whether a mod's attack that takes several enemies off other members at once comes before the walk to one attacker and the strike at it.
    // Only without a taunt ready, and only for a kit whose own choice asks the mod.
    internal static bool LeavesToAttack(bool shieldKit, bool tauntReady, bool turnsSeveral) => shieldKit && !tauntReady && turnsSeveral;

    // Whether a tank with no taunt ready stays at the attacker it stepped in to: it lives, attacks somebody of the group, stands within the grid
    // and the tank gets to it.
    internal static bool StaysAt(bool alive, bool attacksGroup, bool inGrid, bool reached) => alive && attacksGroup && inGrid && reached;

    // Whether it waits at the edge of the grid instead: the same enemy stands beyond the grid. With a taunt ready that gets to the enemy from
    // within the grid (TauntServes) it does not wait.
    internal static bool WaitsAtEdge(bool alive, bool attacksGroup, bool inGrid, bool reached, bool tauntReady)
        => alive && attacksGroup && !inGrid && reached && !tauntReady;

    // Whether the taunt ready now keeps the tank from waiting: not one that reaches the enemy from no cell the tank could still go to.
    internal static bool TauntServes(bool tauntReady, bool noCell) => tauntReady && !noCell;

    // Whether a tank without a taunt ready stays at the attacker the player's order left it beside, not sent to its place first.
    internal static bool StandsBeside(bool first, int tauntReach, int foeReach, (int X, int Y) at, (int X, int Y) center)
        => first && tauntReach == 0 && foeReach <= 1 && InGrid(at, center, 0);

    // The way back of a tank that stands beyond the grid: the free cell of the grid nearest to it, the straight way first, then the one nearest to its enemy.
    // Null within the grid or without a free cell.
    internal static (int X, int Y)? EdgeCell((int X, int Y) at, (int X, int Y) foe, (int X, int Y) center, Func<int, int, bool> free)
    {
        if (InGrid(at, center, 0)) return null;
        (int X, int Y)? best = null;
        var bestWay = (int.MaxValue, int.MaxValue, int.MaxValue);
        for (var x = center.X - GroupAiRoleRules.GridReach; x <= center.X + GroupAiRoleRules.GridReach; x++)
        for (var y = center.Y - GroupAiRoleRules.GridReach; y <= center.Y + GroupAiRoleRules.GridReach; y++)
        {
            var way = (GroupAiRules.Distance(x, y, at.X, at.Y), GroupAiRules.Manhattan(x, y, at.X, at.Y), GroupAiRules.Distance(x, y, foe.X, foe.Y));
            if (way.CompareTo(bestWay) >= 0 || !free(x, y)) continue;
            best = (x, y);
            bestWay = way;
        }
        return best;
    }

    // Whether the game's own walk to this enemy may end beyond the grid: it takes any cell next to it, so from the outermost cells on.
    internal static bool WalkMayLeave((int X, int Y) foe, (int X, int Y) center) => !InGrid(foe, center, -1);

    // The free cell of the grid from which the enemy is struck over this range, the one nearest to the tank first. Null without one.
    internal static (int X, int Y)? StrikeCell((int X, int Y) at, (int X, int Y) foe, (int X, int Y) center, int range, Func<int, int, bool> free)
    {
        (int X, int Y)? best = null;
        var bestWay = (int.MaxValue, int.MaxValue);
        for (var x = foe.X - range; x <= foe.X + range; x++)
        for (var y = foe.Y - range; y <= foe.Y + range; y++)
        {
            var way = (GroupAiRules.Distance(x, y, at.X, at.Y), GroupAiRules.Manhattan(x, y, at.X, at.Y));
            if (way.CompareTo(bestWay) >= 0 || (x, y) == foe || !InGrid((x, y), center, 0) || !free(x, y)) continue;
            best = (x, y);
            bestWay = way;
        }
        return best;
    }

    // Whether an enemy can be struck over this range from a cell of the grid around its middle.
    internal static bool InGrid((int X, int Y) foe, (int X, int Y) center, int range)
        => GroupAiRules.Distance(foe.X, foe.Y, center.X, center.Y) <= GroupAiRoleRules.GridReach + range;

    // Whether a skill turns to the attacker the tank stays at: the basic attack always, another skill when its own target is out of reach,
    // so the tank never walks away for it. taunts: a basic attack at another attacker beside the tank that taunts that one (StrikesToTaunt).
    internal static bool TurnsToOwn(bool basicAttack, bool targetInReach, bool taunts = false) => (basicAttack && !taunts) || !targetInReach;

    // The cell the tank protects from: one outside the announced areas of its own side; with none there it can do something from, any free
    // one, as protecting comes first.
    internal static (int X, int Y)? OutsideFirst(Func<Func<int, int, bool>, (int X, int Y)?> choose, Func<int, int, bool> free, Func<int, int, bool> inArea,
        (int X, int Y) foe, int tauntReach)
    {
        var outside = choose((x, y) => !inArea(x, y) && free(x, y));
        if (outside is { } cell && Serves(cell, foe, tauntReach)) return outside;
        var any = choose(free);
        return any is { } within && Serves(within, foe, tauntReach) ? any : outside ?? any;
    }

    // Whether the tank walks into a running area of its own side: only to protect another one from a cell in it. Attacked itself it waits.
    internal static bool MayEnterArea(string tank, string attacked, bool inArea, bool serves) => attacked != null && attacked != tank && inArea && serves;

    // Whether the tank can do something about the attacker from this cell: taunt it, or with no taunt strike it from the next cell.
    internal static bool Serves((int X, int Y) cell, (int X, int Y) foe, int tauntReach)
        => tauntReach > 0 ? GroupAiRules.Manhattan(cell.X, cell.Y, foe.X, foe.Y) <= tauntReach : GroupAiRules.Distance(cell.X, cell.Y, foe.X, foe.Y) <= 1;
}
