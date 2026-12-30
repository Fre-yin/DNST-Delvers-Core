namespace DungeonSettlersDelvers.Core;

// The cell the player sent a healer, a ranged or a melee member to, once it arrives in a fight. With the group AI on, and a melee member with the role damage
// with the tactical formation alone too, it stays there as long as it has something
// to do from that cell, and fights from there like a member on its place in the formation. A melee member strikes only the enemies beside it
// meanwhile; the main tank keeps its own rules, and a second tank leaves the cell to take an enemy off a member. Out of a fight any member without a formation waits on the
// cell it was sent to, or where its last work ended, until a fight begins. Rules without the game.
internal static class GroupAiHandPlaceRules
{
    // The walk back to the cell after a step out of an area or a heal in an emergency.
    internal const string BackWalk = "hand-back";

    // This long without an enemy to strike or a member to heal from the cell, and the cell counts no longer.
    internal const float IdleSeconds = 1f;
    // The member stands this long before it walks back.
    internal const float StandSeconds = 0.5f;
    // One that left to heal in an emergency gets this long for its heal.
    internal const float HealSeconds = 5f;
    // A walk back that did not arrive is tried again after this time.
    internal const float RetrySeconds = 2f;

    internal const string NothingLeft = "nothing-to-do";

    // The reason in the log when a melee member takes one of the enemies beside it.
    internal const string BesideReason = "hand";

    // Whether a member with this role strikes the next cell: a shield too, and magic damage only when its basic attack reaches no farther.
    internal static bool IsMelee(GroupAiRole? role, int basicRange) => role is GroupAiRole.Melee or GroupAiRole.Shield || (role == GroupAiRole.Caster && basicRange <= 1);

    // Whether a member with this role stays on such a cell in a fight.
    internal static bool Suits(GroupAiRole? role, int basicRange, bool mainTank) => role is GroupAiRole.Heal or GroupAiRole.Ranged || (IsMelee(role, basicRange) && !mainTank);

    // Whether the cell counts at all. Without the group AI only in a fight, for a melee member the formation leads by the role damage, a
    // second tank among them.
    internal static bool Keeps(bool groupAi, bool waits, bool led, bool damage, bool melee) => groupAi || (!waits && led && damage && melee);

    // Whether the member goes on to the enemy the player ordered before, once nobody is left to strike from the cell. The group AI does so by
    // its own choice of targets. struck: somebody was in reach of the cell before.
    internal static bool ThenOrdered(bool groupAi, string ended, bool struck, bool ordered) => !groupAi && ended == NothingLeft && struck && ordered;

    // Whether a skill meant for another enemy goes to the one beside the member. A taunt works from the cell and keeps its enemy, and a
    // shield keeps the one it chose beside it, for the sake of somebody else.
    internal static bool Turns(bool taunt, bool shield, bool targetBeside) => !taunt && !(shield && targetBeside);

    // The enemy a melee member on its cell strikes, of those its basic attack hits from where it stands: the one the player ordered, else by
    // the same choice as in the grid. One it went for elsewhere is not among them.
    internal static GroupAiGridTargetRules.Foe Strikes(IReadOnlyList<GroupAiGridTargetRules.Foe> beside, string ordered, string begun, bool combo, bool bossLast)
        => beside.FirstOrDefault(foe => foe.Guid == ordered) ?? GroupAiGridTargetRules.Choose(beside, begun, combo, bossLast).Foe;

    // Whether the end of a walk of the player makes a cell of it: true for one the member only waits on, false for one it fights from, null
    // for none. fight: one is on at the end of the walk, whether or not it was at the order. away: as below. formation: a formation leads
    // the member.
    internal static bool? Begins(bool fight, bool away, bool formation, bool dungeon)
        => fight ? (!away ? false : null) : (dungeon && !formation ? true : null);

    // Whether the member waits where this work ends. The game does not tell what it picks up by itself from what the player marked, so with
    // that switch on only an item ordered from the member itself counts.
    internal static bool WorkCounts(int kind, bool picksUpItself, bool ordered) => kind != GroupAiNearestWorkRules.PickUp || !picksUpItself || ordered;

    // Why a member waits there no longer, null while it does.
    internal static string WaitEnds(bool groupAi, bool down, bool fight, bool formation, bool sameMap)
        => !groupAi ? "off" : down ? "down" : fight ? "fight" : formation ? "away" : !sameMap ? "map" : null;

    // Why the cell counts no longer, null while it does. down: dead or unconscious. away: a place in the formation holds the member now, or
    // its role is another one. idle: since when nothing was to do from the cell.
    internal static string Ends(bool groupAi, bool down, bool fight, bool away, float idle)
        => !groupAi ? "off" : down ? "down" : !fight ? "fight-end" : away ? "away" : idle >= IdleSeconds ? NothingLeft : null;

    // An enemy counts when it fights and stands in reach of the cell; the game lets a shot through a wall, so a wall shuts nobody out. A
    // hurt member counts for a healer with a heal ready that reaches it from there.
    internal static bool HasWork(bool foeInReach, bool heals, bool hurtInReach) => foeInReach || (heals && hurtInReach);

    // Whether the member goes back to its cell now. busy: it walks, casts, or stays in a seed; a strike does not keep it. stands: how long it has done none of that.
    internal static bool GoesBack(bool onCell, bool busy, bool canWalk, bool leftToHeal, float stands, float sinceSent)
        => !onCell && !busy && canWalk && stands >= (leftToHeal ? HealSeconds : StandSeconds) && sinceSent >= RetrySeconds;

    internal static string Line(string unit, (int X, int Y) cell, string step, string reason, long tick)
        => $"CORE_AI_HAND_PLACE unit={unit} cell={cell.X},{cell.Y} step={step} reason={reason} tick={tick}";
}
