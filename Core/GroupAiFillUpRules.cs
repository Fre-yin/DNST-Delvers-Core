using System.Globalization;

namespace DungeonSettlersDelvers.Core;

// Filling the party up after a fight: healers turn energy into health, so the bandages are kept for the wounds. Who is filled up and
// how far, which skill a healer takes, and when a bandage stands in. Pure, for the tests; GroupAiFillUp reads the game.
internal static class GroupAiFillUpRules
{
    // A member below this share of its whole health (head and body) is filled up, until it is at the second one. The AI also puts a bandage
    // on for its heal alone only below it; the player's bandages have no such limit.
    internal const double BeginsBelow = 0.75;
    internal const double EndsAt = 0.90;
    // This share of a healer's energy is left for the next fight. A skill without a cost is not bound to it.
    internal const float Reserve = 0.30f;
    internal const float LookSeconds = 0.5f;
    // A seed stands on its cell, so it is only set once the party stood this long.
    internal const float StandSeconds = 1.5f;
    // An order whose skill was not seen this long after it did not come about.
    internal const float StartSeconds = 1.2f;
    // A skill that did not come about on a member is left out there for this long.
    internal const float LostSeconds = 6f;
    internal const int LogCap = 600;

    internal const string TouchSkill = "SKILL_HealingTouchAttack";
    // The walk to a hurt member, and the reason in CORE_AI_FORMATION_SKIP.
    internal const string Walk = "fill-up";
    internal const string Why = "heal";

    // The healing skills in the order they are taken: the one that costs nothing, then the one on a member, then the one on a cell.
    internal static readonly string[] Order = { TouchSkill, LifebloomRules.SkillKey, GroupAiHealerSeedRules.SeedSkill };

    // What a healer can do now. Later: something that passes by itself, a cooldown for one, so nobody takes a bandage meanwhile.
    internal enum Can { No, Later, Walk, Cast }

    internal static bool Fills(bool filling, double share) => share < (filling ? EndsAt : BeginsBelow);

    // Whether a bandage that is put on now is used up for its heal alone. order: null the player's, at any health; else Core's own, true for
    // the heal, false against a wound or bleeding (GroupAiBandageUse.OrderOf).
    internal static bool UsesForHeal(bool? order, double life, double maxLife)
        => order is not { } forHeal || (forHeal && maxLife > 0 && life < BeginsBelow * maxLife);

    // What already heals the member is enough.
    internal static bool Covered(double life, double maxLife, double onItsWay) => maxLife > 0 && onItsWay > 0 && life + onItsWay >= EndsAt * maxLife;

    // The first skill that can be cast or walked for, else the first one worth waiting for, else why there is none: the energy kept
    // for the fight before every other reason.
    internal static (Can Can, int Index, string Why) Choose(IReadOnlyList<(Can Can, string Why)> skills)
    {
        for (var i = 0; i < skills.Count; i++)
            if (skills[i].Can >= Can.Walk) return (skills[i].Can, i, skills[i].Why);
        for (var i = 0; i < skills.Count; i++)
            if (skills[i].Can == Can.Later) return (Can.Later, i, skills[i].Why);
        var why = "noskill";
        for (var i = skills.Count - 1; i >= 0; i--)
            if (why != ReserveWhy) why = skills[i].Why;
        return (Can.No, -1, why);
    }

    // The healer herself is the hurt one and the skill cannot be cast on its caster: the next skill, without a try that would be lost.
    internal const string CasterWhy = "caster";

    internal static bool Refuses(bool onItself, Func<bool> takesCaster) => onItself && !takesCaster();

    internal const string ReserveWhy = "reserve";
    // The player holds back a healer that could: it does nothing, and nobody takes a bandage for it.
    internal const string HoldWhy = "healer-hold";
    // The game itself heals the member already.
    internal const string GameWhy = "game";
    // The game's healing touch counts so long after it was last seen, so the moment between two of them is no gap.
    internal const float GameSeconds = 1.5f;

    // A healer that is held up is waited for only when it could heal afterwards: with a skill, the energy for it and, while the player
    // holds it back, a way as well. One that is on its way somewhere may get one.
    internal static (Can Can, string Why) WhileHeld(string held, Can best, string reason)
        => best == Can.No && (held == HoldWhy || reason is ReserveWhy or "noskill") ? (Can.No, reason) : (Can.Later, held);

    // The healer only finishes its last step or its last cast, so it is about to heal the member it went to.
    internal static bool ArrivesOnly(string held) => held is WalksWhy or CastsWhy;

    internal const string WalksWhy = "walks";
    internal const string CastsWhy = "casts";

    internal static bool GameHeals(float? seenAt, float now) => seenAt is { } at && now >= at && now - at <= GameSeconds;

    // The nearest cell the healer can cast from, over at most so many steps; null without one. The first of the nearest in the fixed order.
    // open: a cell the way may lead over, one a unit stands on too, as units walk past each other. reaches: one it may end on.
    internal static (int X, int Y)? WalkCell((int X, int Y) from, int steps, Func<int, int, bool> open, Func<int, int, bool> reaches)
    {
        var seen = new HashSet<(int X, int Y)> { from };
        var ring = new List<(int X, int Y)> { from };
        for (var step = 0; step < steps && ring.Count > 0; step++)
        {
            var next = new List<(int X, int Y)>();
            foreach (var cell in ring)
                for (var dx = -1; dx <= 1; dx++)
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        var to = (X: cell.X + dx, Y: cell.Y + dy);
                        if (seen.Contains(to) || !open(to.X, to.Y)) continue;
                        // No step between two corners.
                        if (dx != 0 && dy != 0 && !open(cell.X + dx, cell.Y) && !open(cell.X, cell.Y + dy)) continue;
                        if (reaches(to.X, to.Y)) return to;
                        seen.Add(to);
                        next.Add(to);
                    }
            ring = next;
        }
        return null;
    }

    // A bandage for the heal alone: the smallest that brings the member to the share where it needs none any more, else the largest there is.
    internal static BandageRules.Kind? Bandage(double life, double maxLife, Func<BandageRules.Kind, bool> ready)
    {
        BandageRules.Kind? largest = null;
        foreach (var kind in Bandages)
        {
            if (!ready(kind)) continue;
            if (life + BandageHealRules.Total(kind, maxLife) >= BeginsBelow * maxLife) return kind;
            largest = kind;
        }
        return largest;
    }

    private static readonly BandageRules.Kind[] Bandages =
        { BandageRules.Kind.Light, BandageRules.Kind.Heavy, BandageRules.Kind.Herbal, BandageRules.Kind.Salve };

    internal static string BandageName(BandageRules.Kind kind) => kind.ToString().ToLowerInvariant();

    // Why a unit's own task keeps it, null when it is free for this: idle, on a walk or with a skill. Sleeping, eating, work and the rest go on.
    internal static string BusyWith(int? taskType) => taskType is null or -1 or 0 or 1 or 15 ? null : taskType == 4 ? "sleeps" : "work";

    // CORE_AI_FILLUP: one decision. result: cast, walk, bandage, wait (something passes), none (nobody can) or lost (the skill never began).
    internal static string Line(string healer, string target, double share, string result, string item, float energy, float maxEnergy, string why, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_FILLUP healer={0} target={1} life={2:0.00} result={3} with={4} energy={5} why={6} tick={7}",
            healer ?? "-", target ?? "-", share, result, item ?? "-", maxEnergy > 0 ? FormattableString.Invariant($"{energy:0}/{maxEnergy:0}") : "-", why ?? "-", tick);

    internal static string StartLine(int members, long tick) => FormattableString.Invariant($"CORE_AI_FILLUP_START members={members} tick={tick}");

    internal static string EndLine(string why, int casts, int bandages, long tick)
        => FormattableString.Invariant($"CORE_AI_FILLUP_END why={why} casts={casts} bandages={bandages} tick={tick}");
}
