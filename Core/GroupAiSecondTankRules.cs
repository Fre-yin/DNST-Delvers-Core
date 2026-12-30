namespace DungeonSettlersDelvers.Core;

// What a second tank does beyond the role damage (GroupAiSecondTank). Pure, for the tests.
internal static class GroupAiSecondTankRules
{
    internal const string ShieldUpSkill = "SKILL_ShieldUp";

    // With heals in its kit it heals as the main tank with such a kit does, before its damage. All else it does by the role damage.
    internal static bool Heals(bool second, GroupAiRole? kit) => second && kit == GroupAiRole.Heal;

    // A taunt of the main tank that is ready but for the global cooldown is waited for at most this long.
    internal const float MainTauntSeconds = 1f;

    // A skill with the global cooldown would keep its own taunt back that long, so during a rescue one that is ready within it goes first.
    internal const float TauntSoonSeconds = 5f;
    // Why such a skill is left out, in the slots and the passed skills of the log.
    internal const string Rescuing = "rescue";

    // usable: the game lets it cast the taunt but for the cooldown. left: what is left of the taunt's own cooldown.
    internal static bool TauntSoon(bool auto, bool usable, float left) => auto && usable && left <= TauntSoonSeconds;

    // Everything but its own taunts, Shield Up and Iron Clad in need and what has no global cooldown waits for the rescue. share: its own health.
    internal static bool WaitsForRescue(string skill, bool shieldsUp, float share)
        => !(shieldsUp && skill == ShieldUpSkill) && !GroupAiRoleRules.DamageIronClad(TacticalRole.Damage, skill, share) && !LifebloomRules.SkipsGlobalCooldown(skill);

    // The same for the game's own pick without the group AI, unless the player put the skill on a priority place.
    internal static bool DropsForRescue(bool groupAi, bool formation, bool inPriority, string skill, string basic, bool shieldsUp, float share, Func<bool> holds)
        => !groupAi && formation && !inPriority && skill != basic && WaitsForRescue(skill, shieldsUp, share) && holds();

    // In need it keeps Shield Up, below the share of Iron Clad and with an enemy on it.
    // attacked is asked last and only for such a tank: it looks at every unit of the map.
    internal static bool ShieldsUp(string skill, bool second, float share, Func<bool> attacked)
        => skill == ShieldUpSkill && second && share < GroupAiRoleRules.IronCladShare && attacked();

    // An enemy on a member with the role damage or support. Kept: the one it already goes for. MainTaunts: the main tank takes it off
    // that member by itself.
    internal sealed class Attack
    {
        internal string Foe;
        internal float VictimShare;
        internal int Distance;
        internal bool MainTaunts;
    }

    // The enemy the second tank takes off a member: the one it goes for already, else the one on the weakest member, the nearest of those.
    // Null while the main tank does it.
    internal static Attack Pick(IReadOnlyList<Attack> attacks, string kept)
    {
        Attack best = null;
        foreach (var attack in attacks)
        {
            if (attack.MainTaunts) continue;
            if (attack.Foe == kept) return attack;
            if (best == null || attack.VictimShare < best.VictimShare || (attack.VictimShare == best.VictimShare && attack.Distance < best.Distance)) best = attack;
        }
        return best;
    }

    internal enum Step { Walk, Single, Area }

    // The taunt on that one enemy first. The one on all around only when no enemy of the main tank comes along. Else on foot, with damage.
    internal static Step Rescue(bool singleReaches, bool areaReaches, bool takesFromMain)
        => singleReaches ? Step.Single : areaReaches && !takesFromMain ? Step.Area : Step.Walk;

    // Whether the main tank's taunt can take an enemy now: it acts by itself, and the taunt reaches and is ready within the wait.
    internal static bool MainTaunts(bool acts, bool ready, float globalLeft) => acts && ready && globalLeft <= MainTauntSeconds;

    // Whether a basic attack that taunts whom it hits may do so: a second tank only takes the enemy it rescues somebody from or the one the
    // player sent it at.
    internal static bool MayTaunt(bool second, bool rescues, bool ordered) => !second || rescues || ordered;

    internal static string Line(string unit, string action, string foe, string victim, string main, long tick)
        => $"CORE_AI_SECOND_TANK unit={unit} action={action} foe={foe ?? "-"} victim={victim ?? "-"} main={main ?? "-"} tick={tick.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
}
