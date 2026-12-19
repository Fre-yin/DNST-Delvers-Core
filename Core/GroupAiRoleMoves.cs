using UnityEngine;
#if BEPINEX
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiRoleMoves
{
    private sealed class Gather
    {
        internal float Since;
        internal (int X, int Y) From;
        internal bool Leader;
        internal bool Back;
        internal float BackAt;
    }

    private static readonly Dictionary<Guid, Gather> gathers = new();
    private static readonly Dictionary<Guid, float> idleSince = new();
    private static readonly Dictionary<Guid, Guid> roamFoe = new();
    private static readonly Dictionary<Guid, float> roamOrderAt = new();
    private static readonly Dictionary<Guid, int> reach = new();

    internal static void Reset()
    {
        gathers.Clear();
        idleSince.Clear();
        roamFoe.Clear();
        roamOrderAt.Clear();
        reach.Clear();
    }

    internal static bool Out(Guid unit) => gathers.ContainsKey(unit);

    internal static string Status(Guid unit)
        => $"reach={(reach.TryGetValue(unit, out var cells) ? cells : 0)} out={(gathers.ContainsKey(unit) ? 1 : 0)} roam={(roamFoe.ContainsKey(unit) ? 1 : 0)}";

    internal static (int X, int Y)? LeaderAnchor(Guid leader) => gathers.TryGetValue(leader, out var g) && g.Leader ? g.From : null;

    internal static void NoteReach(GroupAiSituation s)
    {
        if (s?.Owner == null) return;
        var range = Math.Max(1, GroupAiRoles.Sheet(s.BasicAttack)?.Range ?? 1);
        foreach (var slot in s.Slots)
            if (slot.Data?.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile && TakesPart(s.Owner, slot.Key))
                range = Math.Max(range, slot.Data.Range);
        reach[CoreGame.GuidOf(s.Owner)] = range;
    }

    private static bool TakesPart(UnitEntity owner, string skill)
    {
        try { return TacticalFormation.CastTakesPart(owner, skill); }
        catch (Exception) { return true; }
    }

    internal static bool TryGather(GroupAiSituation s, GroupAiSituation.Figure foe, string victim, out string why)
    {
        why = "no-formation";
        if (s?.Owner == null || foe == null || !GroupAiFormation.Active) return false;
        var guid = CoreGame.GuidOf(s.Owner);
        gathers.TryGetValue(guid, out var g);
        why = GroupAiSeedStay.Staying(s.Owner) ? "seed-stay" : g == null && !GroupAiFormation.Holds(s.Owner) ? "not-holding" : GroupAiMoveWatch.Holds(s.Owner) ? "walking" : "";
        if (why.Length != 0) return false;
        var tauntReach = GroupAiCounterTank.GatherReach(s);
        var attacked = s.Allies.Find(ally => ally.Guid == victim);
        why = "no-victim";
        if (tauntReach == 0 && attacked == null) return false;
        var leader = guid == GroupAiFormation.Leader;
        var self = (s.Self.Position.x, s.Self.Position.y);
        var center = g != null && g.Leader ? g.From : leader ? self : GroupAiFormation.Center;
        var free = GroupAiFormation.Walkable(new HashSet<(int, int)>(), s.InMap);
        var foeCell = (foe.Position.x, foe.Position.y);
        var cell = tauntReach > 0
            ? GroupAiRoleRules.GatherCell(self, foeCell, tauntReach, center, free)
            : GroupAiRoleRules.StepInCell(self, foeCell, (attacked.Position.x, attacked.Position.y), center, free);
        why = cell == null ? "no-cell" : "order-failed";
        if (cell == null || !GroupAiZones.OrderMove(s.Owner, new Vector2Int(cell.Value.X, cell.Value.Y), "gather")) return false;
        why = "";
        var now = GameClock.Now;
        if (g == null) gathers[guid] = new Gather { Since = now, From = self, Leader = leader };
        else
        {
            g.Since = now;
            g.Back = false;
        }
        GroupAiPolicy.Log(GroupAiRoleRules.TankLine(s.Guid, tauntReach > 0 ? "gather" : "step-in", victim, foe.Guid, cell, Tick()));
        return true;
    }

    internal static void Look(List<UnitEntity> party, bool fight, float now, Func<Guid, float> lastHit)
    {
        foreach (var guid in new List<Guid>(gathers.Keys))
        {
            var g = gathers[guid];
            var unit = party.Find(member => CoreGame.GuidOf(member) == guid);
            if (unit == null || unit.IsDead || GroupAiSeedStay.Staying(unit))
            {
                gathers.Remove(guid);
                continue;
            }
            var at = CoreGame.Position(unit);
            if (g.Back)
            {
                if ((at.x, at.y) == g.From || (!GroupAiMoveWatch.Holds(unit) && now - g.BackAt >= 2f * GroupAiFormationRules.LookSeconds))
                    gathers.Remove(guid);
                continue;
            }
            if (!GroupAiRoleRules.GatherEnds(fight, now, g.Since, lastHit(guid))) continue;
            var sent = GroupAiRoleRules.GathersBack(g.Leader, (at.x, at.y) == g.From, GroupAiChase.HasOrder(guid))
                && GroupAiZones.OrderMove(unit, new Vector2Int(g.From.X, g.From.Y), "gather-back");
            GroupAiPolicy.Log(GroupAiRoleRules.TankLine(guid.ToString("D"), "back", null, null, sent ? g.From : null, Tick()));
            if (!sent)
            {
                gathers.Remove(guid);
                continue;
            }
            g.Back = true;
            g.BackAt = now;
        }
        if (fight) return;
        idleSince.Clear();
        foreach (var guid in new List<Guid>(roamFoe.Keys))
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "back", null, false, 0f, Tick()));
        roamFoe.Clear();
        roamOrderAt.Clear();
    }

    internal static bool Roams(UnitEntity unit, Guid guid, bool fight, float now)
    {
        if (!fight || GroupAiRoles.PlayerOf(guid.ToString("D")) != TacticalRole.Damage)
        {
            idleSince.Remove(guid);
            if (fight && roamFoe.Remove(guid))
            {
                roamOrderAt.Remove(guid);
                GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "back", null, false, 0f, Tick()));
            }
            return false;
        }
        var range = reach.TryGetValue(guid, out var known) ? known : 1;
        if (!roamFoe.ContainsKey(guid))
        {
            if (GroupAiFormation.FoeInReach(unit, range))
            {
                idleSince.Remove(guid);
                return false;
            }
            if (!idleSince.TryGetValue(guid, out var since)) idleSince[guid] = since = now;
            if (!GroupAiRoleRules.RoamDue(fight, now, since)) return false;
        }
        var foe = FoeOf(guid, unit, out var onNonTank);
        if (foe == null) return roamFoe.ContainsKey(guid);
        var first = !roamFoe.TryGetValue(guid, out var before) || before != CoreGame.GuidOf(foe);
        roamFoe[guid] = CoreGame.GuidOf(foe);
        if (first)
            GroupAiPolicy.Log(GroupAiRoleRules.DamageLine(guid.ToString("D"), "roam", CoreGame.GuidOf(foe).ToString("D"), onNonTank,
                idleSince.TryGetValue(guid, out var idle) ? now - idle : 0f, Tick()));
        var from = CoreGame.Position(unit);
        var to = CoreGame.Position(foe);
        if (GroupAiFormationRules.InReach(from.x, from.y, to.x, to.y, range) || GroupAiMoveWatch.Holds(unit)) return true;
        if (!first && roamOrderAt.TryGetValue(guid, out var sent) && now - sent < GroupAiFormationRules.ReorderSeconds) return true;
        var cell = GroupAiRoleRules.ApproachCell((from.x, from.y), (to.x, to.y), range,
            GroupAiFormation.Walkable(new HashSet<(int, int)>(), CoreGame.InMap));
        if (cell != null && GroupAiZones.OrderMove(unit, new Vector2Int(cell.Value.X, cell.Value.Y), "roam")) roamOrderAt[guid] = now;
        return true;
    }

    internal static IEntity Retarget(UnitEntity owner, IEntity target)
    {
        if (owner == null || target == null || target.Faction == owner.Faction || !roamFoe.TryGetValue(CoreGame.GuidOf(owner), out var foe)) return null;
        if (GroupAiSeedStay.Staying(owner))
        {
            roamFoe.Remove(CoreGame.GuidOf(owner));
            return null;
        }
        if (target.Guid.ToString() == foe.ToString("D")) return null;
        foreach (var unit in CoreGame.MapUnits())
            if (unit != null && !unit.IsDead && CoreGame.GuidOf(unit) == foe) return unit.Cast<IEntity>();
        return null;
    }

    private static UnitEntity FoeOf(Guid member, UnitEntity self, out bool onNonTank)
    {
        onNonTank = false;
        var at = CoreGame.Position(self);
        var foes = new List<UnitEntity>();
        var marks = new List<(int Distance, bool OnNonTank)>();
        foreach (var unit in CoreGame.MapUnits())
        {
            if (unit == null || unit.IsDead || unit.Faction != FactionType.Enemy) continue;
            var info = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>());
            if (info?.GetCombatState() != CombatState.InCombat) continue;
            var target = info.GetCombatTarget()?.TryCast<UnitEntity>();
            var nonTank = target != null && target.Faction == FactionType.Player
                          && GroupAiRoles.PlayerOf(CoreGame.GuidOf(target).ToString("D")) != TacticalRole.Tank;
            if (roamFoe.TryGetValue(member, out var kept) && CoreGame.GuidOf(unit) == kept)
            {
                onNonTank = nonTank;
                return unit;
            }
            var p = CoreGame.Position(unit);
            foes.Add(unit);
            marks.Add((GroupAiRules.Distance(at.x, at.y, p.x, p.y), nonTank));
        }
        var pick = GroupAiRoleRules.RoamTarget(marks);
        if (pick < 0) return null;
        onNonTank = marks[pick].OnNonTank;
        return foes[pick];
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
