using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// The game side of GroupAiKiteRules. It hangs on the looks of the formation, not on the healer's decisions, which wait for the global
// cooldown while only the formation is on. An order of the player goes before all of it.
internal static class GroupAiKite
{
    private sealed class Run
    {
        internal string Foe;
        internal (int X, int Y) From;
        internal (int X, int Y) Center;
        internal bool Leader;
        // When it was last seen on its way to the tank.
        internal float WalkedAt;
    }

    private static readonly Dictionary<Guid, Run> runs = new();
    // Member and enemy: the enemy's last attack on it, and the walks because of that enemy.
    private static readonly Dictionary<(Guid Unit, string Foe), float> strikes = new();
    private static readonly HashSet<(Guid Unit, string Foe)> ran = new();
    private static readonly Dictionary<Guid, float> healsSince = new();
    // The last attack on a member by an enemy beside it, and when it was let go back to its place.
    private static readonly Dictionary<Guid, float> struck = new();
    private static readonly Dictionary<Guid, float> home = new();
    // The last reason to stay, for one line in the log each.
    private static readonly Dictionary<Guid, string> stays = new();

    internal static void Reset()
    {
        runs.Clear();
        ForgetFight();
    }

    private static void ForgetFight()
    {
        strikes.Clear();
        struck.Clear();
        home.Clear();
        ran.Clear();
        healsSince.Clear();
        stays.Clear();
    }

    // At the tank or on its way there: the formation holds it but sends it to its place only when that is over.
    internal static bool Out(Guid unit) => runs.Count > 0 && GroupAiFormation.Active && runs.ContainsKey(unit);

    // On its way back to its place: the formation does not wait until nobody shoots at it.
    internal static bool GoesHome(Guid unit) => home.ContainsKey(unit);

    private static float LastStruck(Guid unit) => struck.TryGetValue(unit, out var at) ? at : float.NegativeInfinity;

    // Every attack of an enemy on a member, whether it hurt or not.
    internal static void OnAttacked(UnitEntity attacker, UnitEntity target)
    {
        if (!GroupAiFormation.Active) return;
        var guid = CoreGame.GuidOf(target);
        strikes[(guid, attacker.Guid.ToString())] = GameClock.Now;
        if (CoreGame.InMap is not { } inMap) return;
        var at = inMap.GetLogicalPosition(target.Guid);
        if (GroupAiSituation.Distance(at, GroupAiFormation.NearestCell(inMap, at, attacker.Cast<IEntity>())) <= 1) struck[guid] = GameClock.Now;
    }

    // One look of the formation, after it sent the members to their places.
    internal static void Look(List<UnitEntity> party, bool fight, float now)
    {
        foreach (var guid in runs.Keys.ToList()) LookAtRun(party.Find(member => CoreGame.GuidOf(member) == guid), guid, runs[guid], fight, now);
        if (!fight)
        {
            ForgetFight();
            return;
        }
        foreach (var guid in home.Keys.ToList())
            if (party.Find(member => CoreGame.GuidOf(member) == guid) is not { } unit || !GroupAiKiteRules.StillHome(fight, GroupAiChase.HasOrder(guid) || GroupAiPlayerHand.Steers(unit),
                    GroupAiFormation.PlaceOf(guid) == (CoreGame.Position(unit).x, CoreGame.Position(unit).y), home[guid], LastStruck(guid))) home.Remove(guid);
        if (strikes.Count == 0 || CoreGame.InMap is not { } inMap) return;
        ForgetTurned();
        foreach (var unit in party)
            if (MayRun(unit)) TryRun(unit, party, inMap, now);
    }

    // An enemy that has had another target may bring the healer to walk again.
    private static void ForgetTurned()
    {
        if (ran.Count == 0) return;
        foreach (var foe in CoreGame.MapUnits())
            if (GroupAiMainTank.TargetOf(foe) is { } target)
            {
                var id = foe.Guid.ToString();
                ran.RemoveWhere(pair => pair.Foe == id && pair.Unit.ToString("D") != target);
            }
    }

    private static bool MayRun(UnitEntity unit)
    {
        var guid = CoreGame.GuidOf(unit);
        var id = guid.ToString("D");
        return !runs.ContainsKey(guid) && !unit.IsDead && !GroupAiFormation.Lying(unit) && GroupAiFormation.Leads(guid) && GroupAiFormation.Holds(unit)
            && GroupAiKiteRules.Kites(GroupAiRoles.PlayerOf(id), GroupAiSettings.Enabled, GroupAiRoles.KitOf(id) == GroupAiRole.Heal)
            && !GroupAiGate.WaitsForOrder(unit) && !GroupAiChase.HasOrder(guid) && !GroupAiPlayerHand.Steers(unit) && GroupAiOrderReach.CanWalk(unit)
            && !GroupAiMoveWatch.Holds(unit) && !GroupAiStance.StepsForSeed(guid) && !GroupAiSeedStay.Staying(unit) && !GroupAiSeedStay.Waiting(unit) && GroupAiRocks.Goal(unit) == null;
    }

    private static void TryRun(UnitEntity unit, List<UnitEntity> party, IInMapDataSupplier inMap, float now)
    {
        var guid = CoreGame.GuidOf(unit);
        var at = inMap.GetLogicalPosition(unit.Guid);
        var strikers = CoreGame.MapUnits().Where(foe => Strikes(foe, guid, at, inMap, now)).ToList();
        if (strikers.Count == 0)
        {
            healsSince.Remove(guid);
            stays.Remove(guid);
            return;
        }
        var tank = GroupAiMainTank.Unit;
        if (tank != null && (GroupAiFormation.Lying(tank) || CoreGame.GuidOf(tank) == guid)) tank = null;
        string why = null;
        var foe = strikers.Find(striker => (why = Stays(guid, at, tank, striker, inMap)) == null);
        if (foe == null)
        {
            NoteStay(guid, strikers[^1], tank, why);
            return;
        }
        if (Casts(unit) || HealsFirst(unit, guid, party, at, inMap, now))
        {
            NoteStay(guid, foe, tank, "heal");
            return;
        }
        var center = GroupAiFormation.Center;
        if (Cell(unit, guid, at, inMap.GetLogicalPosition(tank.Guid), center, strikers, party, inMap) is not { } to)
        {
            NoteStay(guid, foe, tank, "no-cell");
            return;
        }
        if (!GroupAiZones.OrderMove(unit, new Vector2Int(to.X, to.Y), GroupAiKiteRules.Walk))
        {
            NoteStay(guid, foe, tank, "no-order");
            return;
        }
        home.Remove(guid);
        runs[guid] = new Run { Foe = foe.Guid.ToString(), From = (at.x, at.y), Center = center, Leader = guid == GroupAiFormation.Leader, WalkedAt = now };
        foreach (var striker in strikers) ran.Add((guid, striker.Guid.ToString()));
        healsSince.Remove(guid);
        stays.Remove(guid);
        Log(guid, "begins", foe.Guid.ToString(), tank, to, null);
    }

    private static bool Strikes(UnitEntity foe, Guid unit, Vector2Int at, IInMapDataSupplier inMap, float now)
    {
        if (foe == null || !strikes.TryGetValue((unit, foe.Guid.ToString()), out var struck)) return false;
        var range = GroupAiChase.SkillRange(foe, CoreGame.Component<SkillComponent>(foe.Cast<IEntity>())?.GetBasicAttackSkill());
        return GroupAiKiteRules.Strikes(GroupAiMainTank.TargetOf(foe) == unit.ToString("D"),
            GroupAiSituation.Distance(at, GroupAiFormation.NearestCell(inMap, at, foe.Cast<IEntity>())), range, now - struck);
    }

    private static string Stays(Guid unit, Vector2Int at, UnitEntity tank, UnitEntity foe, IInMapDataSupplier inMap)
    {
        var known = ran.Contains((unit, foe.Guid.ToString()));
        if (known || tank == null) return GroupAiKiteRules.Stays(known, tank != null, false, false, false, false, false);
        var from = inMap.GetLogicalPosition(tank.Guid);
        return GroupAiKiteRules.Stays(false, true, HasTaunt(tank), GroupAiSituation.Distance(at, from) <= 1, GroupAiSecondTank.MainTaunts(tank, foe, inMap), Comes(tank, from, foe, inMap),
            GroupAiSecondTank.Helps(foe, inMap));
    }

    // A taunt on the bar that the tank uses by itself.
    private static bool HasTaunt(UnitEntity tank)
        => CoreGame.Component<SkillComponent>(tank.Cast<IEntity>()) is { } skills && GroupAiMainTank.BarOf(tank).Exists(key => GroupAiRoleRules.IsTaunt(key) && skills.GetAutoSkillData(key));

    // The tank stands beside that enemy, steps in to it, or walks up to strike it.
    private static bool Comes(UnitEntity tank, Vector2Int from, UnitEntity foe, IInMapDataSupplier inMap)
    {
        var id = foe.Guid.ToString();
        if (GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())) <= 1) return true;
        if (GroupAiMoveWatch.Goal(tank) != null) return GroupAiRoleMoves.GoesTo(tank, id);
        var target = GroupAiChase.OrderedTarget(tank) ?? CoreGame.Component<CombatInfoComponent>(tank.Cast<IEntity>())?.GetCombatTarget();
        return target?.Guid.ToString() == id && GroupAiPlayerAction.Brain(tank)?.Move?.HasPath() == true;
    }

    // A skill or a heal that has begun runs to its end; a strike does not count.
    internal static bool Casts(UnitEntity unit)
        => SkillUnderWay.Of(unit, out _, out var phase) is { } skill && GroupAiZoneRules.RunsThrough(skill.IsBasicAttackSkill && skill.Key != GroupAiFillUpRules.TouchSkill, (int)phase);

    private static bool HealsFirst(UnitEntity unit, Guid guid, List<UnitEntity> party, Vector2Int at, IInMapDataSupplier inMap, float now)
    {
        if (GroupAiHealFirst.Member(unit, party, at, inMap, inNeed: false) == null)
        {
            healsSince.Remove(guid);
            return false;
        }
        if (!healsSince.TryGetValue(guid, out var since)) healsSince[guid] = since = now;
        return now - since < GroupAiKiteRules.HealSeconds;
    }

    private static (int X, int Y)? Cell(UnitEntity unit, Guid guid, Vector2Int at, Vector2Int tank, (int X, int Y) center, List<UnitEntity> strikers, List<UnitEntity> party,
        IInMapDataSupplier inMap)
    {
        var id = guid.ToString("D");
        var from = (at.x, at.y);
        var others = new List<(int X, int Y)>();
        foreach (var foe in CoreGame.MapUnits())
            if (foe != null && !foe.IsDead && foe.Faction == FactionType.Enemy && !strikers.Exists(striker => striker.Guid == foe.Guid)) others.AddRange(GroupAiCrowd.Cells(inMap, foe.Cast<IEntity>()));
        var places = new HashSet<(int X, int Y)>();
        foreach (var member in party)
            if (CoreGame.GuidOf(member) is var other && other != guid && GroupAiFormation.PlaceOf(other) is { } place) places.Add(place);
        return GroupAiKiteRules.Cell(from, (tank.x, tank.y), center, others, (x, y) => GroupAiGround.Passes(inMap, x, y),
            (x, y) => !GroupAiZones.InOwnZone(id, x, y) && !GroupAiZones.InEnemyAreaCell(x, y) && !GroupAiAreaRules.WalkEntersZone(from, (x, y), GroupAiZones.InEnemyAreaCell)
                && !GroupAiMoveWatch.Refuses(id, at, x, y) && GroupAiGround.Takes(inMap, x, y),
            (x, y) => places.Contains((x, y)));
    }

    private static void LookAtRun(UnitEntity unit, Guid guid, Run run, bool fight, float now)
    {
        // The player leads it, or the middle of the formation went on: it stays where it is, or follows.
        var over = unit == null || unit.IsDead || GroupAiFormation.Lying(unit) ? "down"
            : GroupAiChase.HasOrder(guid) || GroupAiPlayerHand.Steers(unit) ? "order"
            : !fight ? "fight-end"
            : GroupAiFormation.Center != run.Center ? "moved"
            : GroupAiSeedStay.Staying(unit) || GroupAiSeedStay.Waiting(unit) ? "seed"
            : !GroupAiFormation.Holds(unit) ? "released" : null;
        if (over != null)
        {
            End(guid, run, "ends", over);
            return;
        }
        var goal = GroupAiMoveWatch.Goal(unit);
        if (goal?.Reason == GroupAiKiteRules.Walk) run.WalkedAt = now;
        if (!GroupAiKiteRules.GoesBack(fight, now, run.WalkedAt, LastStruck(guid), goal != null || Casts(unit))) return;
        // The formation or the cell the player chose fetches the others; nobody sends the leader, whose place is where it set out.
        var at = CoreGame.Position(unit);
        if (run.Leader && (at.x, at.y) != run.From && !GroupAiHandPlace.Holds(unit)
            && (!GroupAiOrderReach.CanWalk(unit) || !GroupAiZones.OrderMove(unit, new Vector2Int(run.From.X, run.From.Y), GroupAiAreaWaitRules.GatherBack))) return;
        if (!run.Leader) home[guid] = now;
        End(guid, run, "back", "quiet");
    }

    private static void End(Guid guid, Run run, string step, string reason)
    {
        runs.Remove(guid);
        Log(guid, step, run.Foe, GroupAiMainTank.Unit, null, reason);
    }

    private static void NoteStay(Guid guid, UnitEntity foe, UnitEntity tank, string why)
    {
        var id = foe.Guid.ToString();
        if (stays.TryGetValue(guid, out var last) && last == id + "|" + why) return;
        stays[guid] = id + "|" + why;
        Log(guid, "stays", id, tank, null, why);
    }

    private static void Log(Guid guid, string step, string foe, UnitEntity tank, (int X, int Y)? cell, string reason)
        => GroupAiPolicy.Log(GroupAiKiteRules.Line(guid.ToString("D"), step, foe, tank?.Guid.ToString(), cell, reason, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}
