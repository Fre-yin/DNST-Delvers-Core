using System.Globalization;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiBandits
{
    internal const int KiteStep = 3;
    internal const float KiteSeconds = 1f;

    internal const string VinesSkill = BanditKitKeys.Vines;

    private static readonly Dictionary<string, float> kiteSince = new(StringComparer.Ordinal);

    private static Choice Kite(Situation s)
    {
        if (!ProtectHealer || s.Kit != Kit.Healer) return null;
        if (!GroupAiReachRules.KiteAllowed(s.Hostiles.Count - DownedAmongHostiles(s))) return null;
        if (s.Taunter != null && !GroupAiRules.TauntAllows(true, "move")) return null;
        var closest = s.ClosestHostile;
        var threat = s.HealerAttacker;
        if (threat == null)
        {
            threat = closest;
            if (threat == null || threat.Distance > KiteOf(s)) return null;
        }
        var vines = s.Find(VinesSkill);
        if (vines != null && vines.Free && vines.Data != null && closest != null && closest.Distance <= GroupAiRules.VinesNearCells)
        {
            var cast = VinesChoice(s, vines, threat);
            if (cast != null) return cast;
        }
        var now = GameClock.Now;
        var unmoved = GroupAiMoveWatch.LastUnmoved(s.Guid);
        var throttled = kiteSince.TryGetValue(s.Guid, out var since) && !GameClockRules.Elapsed(now, since, KiteSeconds)
            && !GroupAiRules.KiteAgainNow(unmoved, closest?.Distance ?? int.MaxValue);
        var held = GroupAiMoveWatch.IsHeld(s.Unit);
        if (throttled || held) NoteKiteSkip(s, held ? "held" : "throttled");
        if (!throttled && !held)
        {
            var tile = KiteTile(s, threat);
            if (tile.HasValue)
            {
                kiteSince[s.Guid] = now;
                if (GroupAiBanditMoves.TryOrder(s.Unit, tile.Value, "kite", s.InMap))
                {
                    kiteSkips.Remove(s.Guid);
                    return NewChoice("", null, "kite");
                }
            }
            else
            {
                NoteKiteSkip(s, "blocked");
            }
        }
        var bloom = s.Find(LifebloomSkill);
        if (bloom != null && bloom.Free && s.Self.Share < SelfHealShare && LifebloomUseful(s.Self)
            && GroupAiRules.SelfBloomAllowed(closest?.Distance ?? int.MaxValue, 1))
        {
            return NewChoice(bloom.Key, s.Self.Unit.Cast<IEntity>(), "kite-lifebloom-self");
        }
        return null;
    }

    private static List<EscapeRules.Foe> FoesOf(Situation s)
        => s.Hostiles.FindAll(h => s.Downed == null || !s.Downed.Contains(h))
            .ConvertAll(h => new EscapeRules.Foe(h.Position.x, h.Position.y, h.Share < WeakShare || GroupAiMoveWatch.IsHeld(h.Unit)));

    private static HashSet<(int, int)> Occupied(Situation s)
    {
        var occupied = new HashSet<(int, int)>();
        foreach (var h in s.Hostiles) occupied.Add((h.Position.x, h.Position.y));
        foreach (var a in s.Allies) occupied.Add((a.Position.x, a.Position.y));
        return occupied;
    }

    private static int FightSeed(Situation s)
        => EscapeRules.SeedOf(s.Guid, combatSince.TryGetValue(s.Guid, out var since) ? (long)(since * 1000) : 0);

    private static Choice HealPathMove(Situation s, Figure lowest, Figure closest)
    {
        if (lowest == null || lowest == s.Self || GroupAiMoveWatch.IsHeld(s.Unit)) return null;
        var slot = s.Find(LifebloomSkill);
        if (slot?.Data == null) return null;
        var owner = CoreGame.GuidOf(s.Unit);
        var healSoon = (slot.Free && Lifebloom.ChargesOf(owner) > 0) || Lifebloom.SecondsUntilCharges(owner, 1) <= GroupAiRules.HealWaitSeconds;
        var reach = (int)slot.Data.Range;
        var mode = GroupAiRules.HealPath(GroupAiLow.Share(lowest.Unit, lowest.Share, LowLine.Emergency), healBelow, healSoon, lowest.Distance, reach, s.HealerAttacker != null,
            closest?.Distance ?? int.MaxValue, s.Taunter != null);
        if (mode == null) return null;
        var (steps, passFoes, minFoe) = GroupAiRules.HealPathLimits(mode);
        var occupied = Occupied(s);
        var cell = EscapeRules.Approach(s.Self.Position.x, s.Self.Position.y, lowest.Position.x, lowest.Position.y, reach, FoesOf(s), steps,
            passFoes, minFoe, (x, y) => !occupied.Contains((x, y)) && StepsOn(s, x, y), FightSeed(s), closer: true);
        if (cell == null || !GroupAiBanditMoves.TryOrder(s.Unit, new Vector2Int(cell.X, cell.Y), "healpath", s.InMap)) return null;
        StartHealPath(s, lowest, cell.X, cell.Y, cell.Steps, reach);
        Log(string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_HEALPATH unit={0} target={1} share={2:0.00} mode={3} from={4},{5} to={6},{7} steps={8} distance={9} tick={10}",
            s.Guid, lowest.Guid, lowest.Share, mode, s.Self.Position.x, s.Self.Position.y, cell.X, cell.Y, cell.Steps, lowest.Distance, Tick()));
        return NewChoice("", null, "healer-healpath");
    }

    private sealed class HealPathRun
    {
        internal UnitEntity Target;
        internal string TargetGuid;
        internal int ToX, ToY, FromX, FromY, Steps, Reach;
        internal double Start;
    }

    private static readonly Dictionary<string, HealPathRun> healPaths = new(StringComparer.Ordinal);

    private static void StartHealPath(Situation s, Figure target, int toX, int toY, int steps, int reach)
    {
        var now = GameNow();
        if (healPaths.TryGetValue(s.Guid, out var running)) EndHealPath(s.Guid, running, "replaced", s.Self.Position.x, s.Self.Position.y, now);
        arrivals.Remove(s.Guid);
        healPaths[s.Guid] = new HealPathRun
        {
            Target = target.Unit, TargetGuid = target.Guid, ToX = toX, ToY = toY,
            FromX = s.Self.Position.x, FromY = s.Self.Position.y, Steps = steps, Reach = reach, Start = now
        };
    }

    private static void CheckHealPath(string guid, UnitEntity unit, long tick)
    {
        if (!healPaths.TryGetValue(guid, out var run)) return;
        try
        {
            var at = CoreGame.Position(unit);
            var gone = run.Target == null || run.Target.IsDead || IsDowned(run.Target);
            var distance = gone ? int.MaxValue : GroupAiSituation.Distance(at, CoreGame.Position(run.Target));
            var now = GameNow();
            // As the order itself counts it, which ends one cell before a longer way's last one: else such a way would read as aborted.
            var there = GroupAiRules.MoveArrived(GroupAiRules.Distance(at.x, at.y, run.ToX, run.ToY), GroupAiRules.Distance(run.FromX, run.FromY, run.ToX, run.ToY));
            var result = GroupAiRules.HealPathResult(there, distance, run.Reach, gone,
                !gone && GroupAiSituation.ShareOf(run.Target) >= healBelow, GroupAiMoveWatch.Holds(unit), (float)(now - run.Start));
            if (result != null) EndHealPath(guid, run, result, at.x, at.y, now, tick);
        }
        catch (Exception ex)
        {
            healPaths.Remove(guid);
            Warn("CORE_AI_BANDIT_HEALPATH_END_FAILED unit=" + guid + ": " + ex.Message);
        }
    }

    private static void EndHealPath(string guid, HealPathRun run, string result, int x, int y, double now, long tick = -1)
    {
        healPaths.Remove(guid);
        if (result is "arrived" or "inrange") arrivals[guid] = new Arrival { Target = run.TargetGuid };
        Log(GroupAiRules.HealPathEndLine(guid, run.TargetGuid, result, run.Steps, GroupAiRules.Distance(run.FromX, run.FromY, x, y),
            (float)(now - run.Start), tick < 0 ? Tick() : tick));
    }

    // The comrade at the end of a heal path, per herbalist, until its one heal is given or left out.
    private sealed class Arrival
    {
        internal string Target;
        // Since when she stands there: her first decision after the walk.
        internal double Since = double.NaN;
    }

    private static readonly Dictionary<string, Arrival> arrivals = new(StringComparer.Ordinal);

    // One Lifebloom for the comrade she walked to, before the vines and the step away (GroupAiRules.AtHealPathEnd). Null without such
    // a walk or when the heal is left out.
    private static Choice HealAtPathEnd(Situation s)
    {
        // She decides as soon as the walk is over, which may be before the tick that notes its end.
        CheckHealPath(s.Guid, s.Unit, Tick());
        if (!arrivals.TryGetValue(s.Guid, out var arrival)) return null;
        var now = GameNow();
        if (double.IsNaN(arrival.Since)) arrival.Since = now;
        var ally = s.Allies.Find(a => a.Guid == arrival.Target);
        var slot = s.Find(LifebloomSkill);
        var gone = ally == null || IsDowned(ally.Unit) || slot?.Data == null;
        var step = GroupAiRules.AtHealPathEnd(new GroupAiRules.HealArrival
        {
            Gone = gone,
            Over = !gone && !GroupAiRules.HealerHeals(ally.Share, healBelow),
            Taunted = s.Taunter != null,
            Held = GroupAiMoveWatch.IsHeld(s.Unit),
            Adjacent = s.Hostiles.Exists(h => h.Distance <= 1 && s.Downed?.Contains(h) != true),
            InReach = !gone && ally.Distance <= slot.Data.Range,
            Useful = !gone && LifebloomUseful(ally),
            Free = slot?.Free == true,
            Cooling = slot?.State == "cd",
            SecondsLeft = Math.Max(slot?.CooldownLeft ?? 0f, Lifebloom.SecondsUntilCharges(CoreGame.GuidOf(s.Unit), 1)),
            Waited = Math.Max(0, now - arrival.Since)
        });
        if (step == GroupAiRules.ArrivalWait) return Hold();
        if (step == GroupAiRules.ArrivalHeal)
        {
            arrivals.Remove(s.Guid);
            return SingleAlly(s, LifebloomSkill, ally, GroupAiRules.PathHealRule, withRange: true, exact: true);
        }
        DropArrival(s, step);
        return null;
    }

    private static void DropArrival(Situation s, string why)
    {
        if (!arrivals.Remove(s.Guid, out var arrival)) return;
        Log(GroupAiRules.HealPathSkipLine(s.Guid, arrival.Target, why, s.Find(LifebloomSkill)?.State ?? "-",
            double.IsNaN(arrival.Since) ? 0 : Math.Max(0, GameNow() - arrival.Since), Tick()));
    }

    private static readonly Dictionary<string, double> supportSince = new(StringComparer.Ordinal);

    private static Choice SupportMove(Situation s, Figure closest, bool execute)
    {
        if (s.Allies.Count == 0) return null;
        if (!GroupAiRules.SupportSafe(closest?.Distance ?? int.MaxValue, s.Taunter != null, GroupAiMoveWatch.IsHeld(s.Unit))) return null;
        var now = GameNow();
        if (execute && supportSince.TryGetValue(s.Guid, out var last) && !GameClockRules.Elapsed((float)now, (float)last, (float)GroupAiRules.SupportSeconds)) return null;
        var comrades = s.Allies.ConvertAll(a => (a.Guid, a.Share,
            CoreGame.Component<CombatInfoComponent>(a.Unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat));
        var targetGuid = GroupAiRules.SupportTarget(comrades, healBelow);
        Vector2Int at;
        var target = targetGuid != null ? s.Allies.Find(a => a.Guid == targetGuid) : null;
        if (target != null) at = target.Position;
        else
        {
            var sx = 0;
            var sy = 0;
            foreach (var a in s.Allies)
            {
                sx += a.Position.x;
                sy += a.Position.y;
            }
            at = new Vector2Int((int)Math.Round((double)sx / s.Allies.Count), (int)Math.Round((double)sy / s.Allies.Count));
        }
        var reach = (int)(s.Find(LifebloomSkill)?.Data?.Range ?? LifebloomRules.Range);
        if (GroupAiSituation.Distance(s.Self.Position, at) <= reach) return null;
        var occupied = Occupied(s);
        var cell = EscapeRules.Approach(s.Self.Position.x, s.Self.Position.y, at.x, at.y, reach, FoesOf(s), GroupAiRules.HealPathNormalSteps,
            0, GroupAiRules.SupportMinFoeDistance, (x, y) => !occupied.Contains((x, y)) && StepsOn(s, x, y), FightSeed(s), closer: true);
        if (cell == null) return null;
        if (!execute) return NewChoice("", null, "healer-regroup");
        if (!GroupAiBanditMoves.TryOrder(s.Unit, new Vector2Int(cell.X, cell.Y), "support", s.InMap)) return null;
        supportSince[s.Guid] = now;
        Log(string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_SUPPORT unit={0} target={1} from={2},{3} to={4},{5} steps={6} tick={7}",
            s.Guid, targetGuid ?? "centre", s.Self.Position.x, s.Self.Position.y, cell.X, cell.Y, cell.Steps, Tick()));
        return NewChoice("", null, "healer-regroup");
    }

    internal static bool HealerKeepsAway(IEntity owner)
    {
        var unit = owner?.TryCast<UnitEntity>();
        return unit != null && ProtectHealer && CoreUnitRules.IsCoreUnit(unit.Key) && GroupAiRules.HealerKeepsAway(KitOf(unit) == Kit.Healer);
    }

    private static readonly Dictionary<string, string> kiteSkips = new(StringComparer.Ordinal);

    private static void NoteKiteSkip(Situation s, string reason)
    {
        if (kiteSkips.TryGetValue(s.Guid, out var last) && last == reason) return;
        kiteSkips[s.Guid] = reason;
        Log($"CORE_AI_BANDIT_KITE_SKIP unit={s.Guid} reason={reason} tick={Tick().ToString(CultureInfo.InvariantCulture)}");
    }

    private static Choice VinesChoice(Situation s, Slot vines, Figure threat)
    {
        var tick = Tick();
        if (!GroupAiRules.VinesAllowed(vines.Free, GroupAiVines.Provoked(s.Unit)))
        {
            Log(GroupAiRules.VinesLine(false, s.Guid, "provoked", 0, 0, "-", false, 0, tick));
            return null;
        }
        var near = new List<(IEntity Entity, Vector2Int Position)>();
        foreach (var hostile in s.Hostiles)
        {
            if (hostile.Distance > GroupAiRules.VinesNearCells || (s.Downed != null && s.Downed.Contains(hostile))) continue;
            near.Add((hostile.Unit.Cast<IEntity>(), hostile.Position));
        }
        var friends = s.Allies.ConvertAll(ally => ally.Position);
        var pick = GroupAiVines.Choose(s.InMap, s.Self.Position, near, threat?.Unit.Cast<IEntity>(), friends);
        if (pick == null)
        {
            Log(GroupAiRules.VinesLine(false, s.Guid, "none", 0, 0, "-", false, near.Count, tick));
            return null;
        }
        Log(GroupAiRules.VinesLine(false, s.Guid, "cast", pick.Direction.X, pick.Direction.Y, pick.Target.Guid.ToString(),
            pick.HitsThreat, pick.NearHits, tick));
        return NewChoice(vines.Key, pick.Target, "kite-vines");
    }

    internal const float WeakShare = 0.3f;

    private static Vector2Int? KiteTile(Situation s, Figure threat)
    {
        var reach = s.Find(LifebloomSkill)?.Data?.Range ?? LifebloomRules.Range;
        var here = NearestHostile(s, s.Self.Position);
        var speed = GroupAiRules.MoveSpeedFactor(CoreGame.Stat(s.Unit, StatType.MovementSpeedPerModifier));
        var maxStep = GroupAiRules.KiteStepFor(speed, KiteStep);
        var foes = FoesOf(s);
        var friends = s.Allies.ConvertAll(a => (a.Position.x, a.Position.y));
        var hurt = s.Allies.FindAll(a => GroupAiRules.HealerHeals(a.Share, healBelow));
        hurt.Sort((a, b) => a.Share.CompareTo(b.Share));
        var healTargets = hurt.ConvertAll(a => (a.Position.x, a.Position.y));
        var occupied = Occupied(s);
        var pick = EscapeRules.Choose(s.Self.Position.x, s.Self.Position.y, foes, friends, (int)reach, maxStep,
            (x, y) => !occupied.Contains((x, y)) && StepsOn(s, x, y), FightSeed(s), healTargets);
        if (pick == null) return null;
        var tile = new Vector2Int(pick.X, pick.Y);
        Log(string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_KITE unit={0} from={1},{2} to={3},{4} hostile={5}->{6} exits={7} leash={8} healTargets={9}/{10} reach={11} step={12} speed={13:0.00} mode={14}",
            s.Guid, s.Self.Position.x, s.Self.Position.y, tile.x, tile.y, here, pick.Away, pick.Exits, pick.Leash, pick.HealTargets, healTargets.Count,
            reach, maxStep, speed, pick.Mode));
        return tile;
    }

    // A cell to walk to: the way neither ends in another bandit's announced area nor leads through one.
    private static bool StepsOn(Situation s, int x, int y) => Walkable(s, x, y) && !GroupAiZones.WayCrosses(s.Unit, new Vector2Int(x, y));

    private static bool Walkable(Situation s, int x, int y)
    {
        try
        {
            return GroupAiGround.Takes(s.InMap, x, y);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static int NearestHostile(Situation s, Vector2Int at)
    {
        var nearest = int.MaxValue;
        foreach (var hostile in s.Hostiles)
            nearest = Math.Min(nearest, GroupAiSituation.Distance(at, hostile.Position));
        return nearest;
    }
}
