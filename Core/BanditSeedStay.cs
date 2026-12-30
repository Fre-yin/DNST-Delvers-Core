using UnityEngine;
#if BEPINEX
using AffectTarget = global::Refactor.Combat.AffectTarget;
using TargetType = global::Refactor.Combat.TargetType;
#else
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiBandits
{
    private sealed class Stay
    {
        internal string Seed;
        internal bool Healer;
        internal bool Ordered;
        internal bool Ended;
        internal string Step;
    }

    private static readonly Dictionary<string, Stay> stays = new(StringComparer.Ordinal);
    private const string SeedWalk = "seed-stay";
    private static double stayBelow = SeedStayRules.BelowDefault, stayUntil = SeedStayRules.UntilDefault;
    private static int stayLines;

    private static void ResetSeedStay()
    {
        stays.Clear();
        noSeedLogged.Clear();
        stayBelow = SeedStayRules.Below(CoreSettings.Number(SeedStayRules.BelowKey));
        stayUntil = SeedStayRules.Until(CoreSettings.Number(SeedStayRules.UntilKey), stayBelow);
        stayLines = 0;
    }

    private static double SeedLineOf(UnitEntity unit, string guid)
        => (double)Math.Clamp((float)stayBelow + TraitsOf(unit, guid).CourageDelta, 0f, (float)stayUntil);

    private static Choice SeedStay(Situation s)
    {
        var staying = stays.TryGetValue(s.Guid, out var stay);
        var below = SeedLineOf(s.Unit, s.Guid);
        var low = GroupAiLow.Share(s.Self.Unit, s.Self.Share, LowLine.SeedStay, (float)below);
        if (staying && stay.Ended)
        {
            if (SeedStayRules.Freed(low, below)) stays.Remove(s.Guid);
            return null;
        }
        var share = staying ? s.Self.Share : SeedStayRules.EntryShare(low, s.Self.Share, stayUntil);
        if (!SeedStayRules.Stays(staying, share, below, stayUntil))
        {
            if (staying)
            {
                stays.Remove(s.Guid);
                NoteStay(s, stay, "leave", s.Self.Position);
            }
            return null;
        }
        (int Seeds, int Bandit, int Usable) count = default;
        IEntity seed = null;
        Figure healer = null;
        if (staying && stay.Healer) healer = HealerToSeek(s, stay.Seed);
        else seed = staying ? SeedByGuid(s, stay.Seed) : NearestSeed(s, out count);
        if (!staying && seed == null && SeedStayRules.SeeksHealer(HasHealSkill(s), s.Kit == Kit.Healer)) healer = HealerToSeek(s, null);
        if (seed == null && healer == null)
        {
            if (staying) End(s, stay, "gone");
            else NoteNoSeed(s, count);
            return null;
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
        var inArea = SeedStayRules.InArea(area, s.Self.Position.x, s.Self.Position.y);
        var cell = inArea || stay.Ordered ? null : FreeCell(s, area);
        var attack = inArea ? StayAttack(s) : null;
        var step = SeedStayRules.Step(inArea, stay.Ordered, cell != null, attack != null);
        switch (step)
        {
            case "walk":
                var tile = new Vector2Int(cell.Value.X, cell.Value.Y);
                // The walk waits for an area of the own side and is not lost.
                if (GroupAiZones.MustWait(s.Unit, tile)) return null;
                stay.Ordered = true;
                if (!GroupAiBanditMoves.TryOrder(s.Unit, tile, SeedWalk, s.InMap))
                {
                    End(s, stay, "order");
                    return null;
                }
                NoteStay(s, stay, step, tile);
                return NewChoice("", null, "seed-walk");
            case "attack":
                NoteStay(s, stay, step, s.Self.Position);
                return attack;
            case "hold":
                NoteStay(s, stay, step, s.Self.Position);
                return NewChoice("", null, SeedStayRules.HoldRule);
            default:
                End(s, stay, "end");
                return null;
        }
    }

    private static void End(Situation s, Stay stay, string step)
    {
        stay.Ended = true;
        NoteStay(s, stay, step, s.Self.Position);
    }

    private static IEntity NearestSeed(Situation s, out (int Seeds, int Bandit, int Usable) count)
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
            if (!CoreFaction.IsBandit(entity)) continue;
            count.Bandit++;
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

    private static Figure HealerToSeek(Situation s, string guid)
    {
        var healer = s.Healer;
        if (healer == null || healer == s.Self || healer.Unit == null || healer.Unit.IsDead || IsDowned(healer.Unit)) return null;
        return guid == null || healer.Guid == guid ? healer : null;
    }

    private static bool HasHealSkill(Situation s)
    {
        foreach (var slot in s.Slots)
            if (slot != null && GroupAiRules.HealSkills.Contains(slot.Key)) return true;
        return GroupAiRules.HealSkills.Contains(s.BasicAttack);
    }

    private static IEntity SeedByGuid(Situation s, string guid)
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

    // The free cell of the area closest to the bandit: no other unit on it and nothing but the dead (GroupAiGround).
    private static (int X, int Y)? FreeCell(Situation s, List<(int X, int Y)> area)
    {
        var taken = new HashSet<(int X, int Y)>();
        foreach (var figure in s.Allies) taken.Add((figure.Position.x, figure.Position.y));
        foreach (var figure in s.Hostiles) taken.Add((figure.Position.x, figure.Position.y));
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

    private static Choice StayAttack(Situation s)
    {
        if (s.Kit == Kit.Healer)
        {
            var lowest = LowestOnLine(s, LowLine.Emergency, out var lowestShare);
            var own = HealerSeedUpgrade(s)
                ?? (lowestShare < EmergencyShare ? SingleAlly(s, LifebloomSkill, lowest, "seed-lifebloom", withRange: true, exact: true) : null);
            if (own != null) return own;
        }
        var foes = new List<Figure>(s.Hostiles);
        foes.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var basic = GroupAiRoles.Sheet(s.BasicAttack);
        foreach (var foe in foes)
        {
            if (s.Downed != null && s.FinishReason == null && s.Downed.Exists(d => d.Guid == foe.Guid)) continue;
            foreach (var slot in s.Slots)
            {
                if (!slot.Free || slot.Data == null || slot.Data.TargetType == TargetType.SelfTarget) continue;
                if (slot.Data.AffectTarget is AffectTarget.SingleAlly or AffectTarget.MultipleAlly) continue;
                if (GroupAiRules.CanHitAllies((int)slot.Data.AffectTarget)) continue;
                if (GroupAiRules.InRangeExact(foe.Distance, slot.Data.Range)) return NewChoice(slot.Key, foe.Unit.Cast<IEntity>(), "seed-attack");
            }
            if (basic != null && GroupAiRules.InRangeExact(foe.Distance, basic.Range)) return NewChoice("", foe.Unit.Cast<IEntity>(), "seed-attack-basic");
        }
        return null;
    }

    private static readonly Dictionary<string, (int, int, int)> noSeedLogged = new(StringComparer.Ordinal);

    private static void NoteNoSeed(Situation s, (int Seeds, int Bandit, int Usable) count)
    {
        if (noSeedLogged.TryGetValue(s.Guid, out var last) && last == count) return;
        if (noSeedLogged.Count >= 64) noSeedLogged.Clear();
        noSeedLogged[s.Guid] = count;
        if (stayLines++ < SeedStayRules.LogCap)
            Log(SeedStayRules.NoSeedLine("bandit", s.Guid, count.Seeds, count.Bandit, count.Usable, s.Self.Share, Tick()));
    }

    private static void NoteStay(Situation s, Stay stay, string step, Vector2Int at)
    {
        if (stay.Step == step) return;
        stay.Step = step;
        if (stayLines++ < SeedStayRules.LogCap)
            Log(stay.Healer
                ? SeedStayRules.HealSeekLine("bandit", s.Guid, stay.Seed, step, s.Self.Share, at.x, at.y, Tick())
                : SeedStayRules.StayLine("bandit", s.Guid, stay.Seed, step, s.Self.Share, at.x, at.y, Tick()));
    }
}
