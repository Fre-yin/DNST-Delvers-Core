using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using MoveTask = global::Refactor.Task.MoveTask;
using SharedTask = global::Refactor.Task.SharedTask_Base;
using TaskBase = global::Refactor.Task.Task_Base;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using MoveTask = Il2CppRefactor.Task.MoveTask;
using SharedTask = Il2CppRefactor.Task.SharedTask_Base;
using TaskBase = Il2CppRefactor.Task.Task_Base;
#endif

namespace DungeonSettlersDelvers.Core;

// The game side of GroupAiHandPlaceRules. GroupAiFormation.Holds counts such a member as held, so the healer's distance, the ranged step and
// the choice of targets treat its cell like a place in the formation. Out of a fight the same cell only keeps a member without a formation
// from going back to the group; at work the cell goes along with it, so that it waits where the last work ended. With the group AI
// on; with the tactical formation alone only the cell in a fight of a melee member with the role damage.
internal static class GroupAiHandPlace
{
    private const float LookSeconds = 0.5f;

    private sealed class Place
    {
        internal UnitEntity Unit;
        internal (int X, int Y) Cell;
        // The last look that found something to do from the cell.
        internal float WorkedAt;
        // Since when the member stands off its cell with nothing under way; NaN while it is on it or busy.
        internal float StandsSince = float.NaN;
        internal float SentAt = float.NegativeInfinity;
        // Chosen out of a fight, on this map: the member only waits there.
        internal bool Waits;
        internal IntPtr Map;
        // At work as of the last tick.
        internal bool Works;
        // A second tank out for the enemy it takes off a member, as of the last look; the cell counts again afterwards.
        internal bool Rescues;
        // Something was to do from the cell at a look.
        internal bool Worked;
    }

    // Members whose walk the player ordered, until it is over.
    private static readonly Dictionary<Guid, UnitEntity> walking = new();
    private static readonly Dictionary<Guid, Place> places = new();
    // The work a member still did when the player ordered something else; it no longer counts.
    private static readonly Dictionary<Guid, string> dropped = new();
    // Members done on their cell that go on to the enemy the player ordered before (GroupAiHandPlaceRules.ThenOrdered).
    private static readonly HashSet<Guid> onward = new();
    // The party as of the last look.
    private static readonly List<UnitEntity> crew = new();
    private static float nextLook;

    internal static void Reset()
    {
        walking.Clear();
        places.Clear();
        dropped.Clear();
        onward.Clear();
        crew.Clear();
        nextLook = 0f;
    }

    internal static bool Holds(UnitEntity unit)
        => places.Count > 0 && unit != null && PlaceOf(unit) is { Waits: false, Rescues: false };

    // Out of a fight and without a formation the member stands where the player sent it.
    internal static bool Waits(UnitEntity unit) => places.Count > 0 && unit != null && PlaceOf(unit) is { Waits: true };

    private static Place PlaceOf(UnitEntity unit)
        => CoreGame.GuidOf(unit) is var guid && places.TryGetValue(guid, out var place) && Keeps(unit, guid, place.Waits) ? place : null;

    private static bool Keeps(UnitEntity unit, Guid guid, bool waits)
        => GroupAiSettings.Enabled || GroupAiHandPlaceRules.Keeps(false, waits, GroupAiFormation.Leads(guid), GroupAiRoles.PlayerOf(guid.ToString("D")) == TacticalRole.Damage, IsMelee(unit));

    // Where such a member stands while it is idle, null for one that is not sent anywhere. Off its cell it goes back there, but stays where it
    // is while the cell is taken or an area of the own side lies in the way.
    internal static (int X, int Y)? IdleCell(UnitEntity unit, (int X, int Y) at, IInMapDataSupplier inMap)
    {
        if (places.Count == 0 || PlaceOf(unit) is not { } place) return null;
        return place.Waits && at != place.Cell && GroupAiGround.Takes(inMap, place.Cell.X, place.Cell.Y) && !GroupAiZones.WayCrosses(unit, new Vector2Int(place.Cell.X, place.Cell.Y))
            ? place.Cell : at;
    }

    // Whether the member may be turned to this enemy: one placed by hand leaves those alone that do not fight.
    internal static bool Counts(UnitEntity unit, UnitEntity foe) => !Holds(unit) || Fights(foe);

    private static bool IsMelee(UnitEntity unit) => GroupAiHandPlaceRules.IsMelee(GroupAiRoles.Known(unit.Guid.ToString()), BasicRange(unit));

    private static int BasicRange(UnitEntity unit) => GroupAiChase.SkillRange(unit, CoreGame.Component<SkillComponent>(unit.Cast<IEntity>())?.GetBasicAttackSkill());

    // Whether a second tank placed by hand may still take an enemy off a member.
    internal static bool MayRescue(UnitEntity unit) => places.Count > 0 && unit != null && IsMelee(unit) && PlaceOf(unit) is { Waits: false };

    // Whether the member strikes only the enemies beside it.
    internal static bool StrikesBeside(UnitEntity unit) => Holds(unit) && IsMelee(unit);

    // The enemy beside it such a member strikes, null for every other member, under a taunt and with nobody beside it.
    internal static UnitEntity FoeBeside(UnitEntity unit)
    {
        if (!StrikesBeside(unit) || CoreGame.InMap is not { } inMap || CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>()) is not { } info || info.GetForceAttackTarget() != null) return null;
        var from = inMap.GetLogicalPosition(unit.Guid);
        var range = BasicRange(unit);
        var units = new Dictionary<string, UnitEntity>(StringComparer.Ordinal);
        var beside = new List<GroupAiGridTargetRules.Foe>();
        foreach (var foe in CoreGame.MapUnits())
        {
            if (!Fights(foe) || GroupAiAsleep.LeavesAlone(unit, foe)) continue;
            var at = GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>());
            var distance = GroupAiSituation.Distance(from, at);
            if (distance > range) continue;
            var guid = foe.Guid.ToString();
            units[guid] = foe;
            beside.Add(new GroupAiGridTargetRules.Foe
            {
                Guid = guid,
                At = (at.x, at.y),
                Distance = distance,
                Struck = true,
                Finishable = true,
                FinishKept = true,
                Share = GroupAiSituation.ShareOf(foe),
                Boss = !CoreUnitRules.IsCoreUnit(foe.Key) && GroupAiSituation.HasAffecter(foe, CoreUnitRules.BossTrait),
                Heals = GroupAiFocus.RoleOf(foe) == GroupAiRules.EnemyHeal,
                OnNonTank = OnNonTank(foe)
            });
        }
        if (beside.Count == 0) return null;
        var begun = GroupAiFocus.HeldTarget(unit.Guid.ToString()) ?? info.GetCombatTarget()?.Guid.ToString();
        return units[GroupAiHandPlaceRules.Strikes(beside, GroupAiChase.OrderedTarget(unit)?.Guid.ToString(), begun,
            StrikeTarget.FinishesOn(unit.Guid.ToString(), begun), GroupAiSettings.AddsFirst).Guid];
    }

    private static bool OnNonTank(UnitEntity foe)
        => GroupAiMainTank.TargetOf(foe) is { } target && GroupAiRoles.Known(target) is { } role && role != GroupAiRole.Shield && GroupAiRoles.ChosenOf(target) != TacticalRole.Tank;

    // The same enemy when a skill was meant for another one, else null.
    internal static IEntity Turns(UnitEntity unit, IEntity target, ActiveSkill_Base skill)
        => target != null && target.Faction != unit.Faction && !GroupAiPolicy.KeepsSeed(unit, skill)
            && GroupAiHandPlaceRules.Turns(GroupAiRoleRules.IsTaunt(skill?.Key), GroupAiRoles.Known(unit.Guid.ToString()) == GroupAiRole.Shield, IsBeside(unit, target)) && FoeBeside(unit) is { } foe && foe.Guid != target.Guid ? foe.Cast<IEntity>() : null;

    // The enemy the player ordered before the walk to the cell, once nobody is left beside it; null for none, under a taunt and without a way.
    internal static IEntity Onward(UnitEntity unit, IEntity target, ActiveSkill_Base skill)
    {
        if (onward.Count == 0 || unit == null || target == null || target.Faction == unit.Faction || !onward.Contains(CoreGame.GuidOf(unit))) return null;
        if (GroupAiChase.OrderedTarget(unit)?.TryCast<UnitEntity>() is not { } foe || !Keeps(unit, CoreGame.GuidOf(unit), false))
        {
            onward.Remove(CoreGame.GuidOf(unit));
            return null;
        }
        if (foe.Guid == target.Guid || GroupAiPolicy.KeepsSeed(unit, skill) || GroupAiRoleRules.IsTaunt(skill?.Key)
            || CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetForceAttackTarget() != null) return null;
        var ordered = foe.Cast<IEntity>();
        return IsBeside(unit, ordered) || (GroupAiOrderReach.CanWalk(unit) && GroupAiOrderReach.CanGetTo(unit, ordered, BasicRange(unit))) ? ordered : null;
    }

    private static bool IsBeside(UnitEntity unit, IEntity target)
    {
        if (CoreGame.InMap is not { } inMap) return false;
        var from = inMap.GetLogicalPosition(unit.Guid);
        return GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, target)) <= BasicRange(unit);
    }

    // Every order of the player ends the place. A walk makes a new one where it ends.
    internal static void NoteOrder(UnitEntity unit, TaskBase task)
    {
        var guid = CoreGame.GuidOf(unit);
        End(guid, "order");
        walking.Remove(guid);
        dropped.Remove(guid);
        onward.Remove(guid);
        if (IdOf(GroupAiFormation.TaskOf(unit)) is { } runs && runs != IdOf(task)) dropped[guid] = runs;
        if (task?.TryCast<MoveTask>() == null) return;
        GroupAiRoles.Read(unit);
        if (Keeps(unit, guid, false) && string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>()))) walking[guid] = unit;
    }

    internal static void OnGameTick()
    {
        if (walking.Count == 0 && places.Count == 0 && !(GroupAiSettings.Enabled && TacticalFormation.InDungeon)) return;
        var now = GameClock.Now;
        foreach (var guid in walking.Keys.ToList())
        {
            if (GroupAiPlayerAction.Walks(guid.ToString("D"))) continue;
            walking.Remove(guid, out var unit);
            Begin(guid, unit, now);
        }
        foreach (var unit in crew) LookAtWork(unit, now);
        if (now < nextLook && nextLook - now <= LookSeconds) return;
        nextLook = now + LookSeconds;
        var fight = AnyFight();
        crew.Clear();
        if (!fight && GroupAiSettings.Enabled && TacticalFormation.InDungeon) crew.AddRange(TacticalFormation.Group(null));
        foreach (var guid in places.Keys.ToList()) Look(guid, places[guid], fight, now);
    }

    private static void Begin(Guid guid, UnitEntity unit, float now)
    {
        if (unit == null || unit.IsDead || GroupAiFormation.Lying(unit)) return;
        // A member may be sent before it has chosen anything in this campaign, and it may have changed its weapon on the way.
        GroupAiRoles.Read(unit);
        if (!Keeps(unit, guid, false)) return;
        if (GroupAiHandPlaceRules.Begins(AnyFight(), Away(unit, guid), GroupAiFormation.Leads(guid), TacticalFormation.InDungeon) is not { } waits) return;
        var at = CoreGame.Position(unit);
        places[guid] = new Place { Unit = unit, Cell = (at.x, at.y), WorkedAt = now, Waits = waits, Map = MapOf(unit) };
        Log(guid, (at.x, at.y), "begins", waits ? "waits" : "walk-over");
    }

    // The player's switch for picking up by itself.
    private static bool PicksUpItself => CoreGame.Flow?._campaignSetting?.CampaignItemSetting?.IsAutoPickUp() == true;

    private static string IdOf(TaskBase task) => task?.TryCast<SharedTask>()?.SharedTaskData?.TaskGuid.ToString();

    // The game hands out released work by itself, so the work shows only in the member's task. Every tick, as picking up is over at once.
    // Work the member never got to moves no cell.
    private static void LookAtWork(UnitEntity unit, float now)
    {
        if (unit == null || unit.IsDead || GroupAiFormation.Lying(unit)) return;
        var guid = CoreGame.GuidOf(unit);
        var place = places.TryGetValue(guid, out var known) ? known : null;
        var task = GroupAiFormation.TaskOf(unit);
        if (dropped.TryGetValue(guid, out var old) && old != IdOf(task)) dropped.Remove(guid);
        var at = CoreGame.Position(unit);
        var works = GroupAiFormation.WorkOf(task) is { } kind && !walking.ContainsKey(guid) && !dropped.ContainsKey(guid) && GroupAiPlayerAction.AtTarget(unit, task, at)
            && GroupAiHandPlaceRules.WorkCounts(kind, PicksUpItself, GroupAiPlayerAction.Ordered(unit.Guid.ToString()));
        if (!works && place is not { Works: true }) return;
        if (GroupAiHandPlaceRules.Begins(false, false, GroupAiFormation.Leads(guid), true) != true) return;
        if (place is not { Waits: true })
        {
            places[guid] = place = new Place { Unit = unit, WorkedAt = now, Waits = true, Map = MapOf(unit) };
            Log(guid, (at.x, at.y), "begins", "work");
        }
        if (works) place.Cell = (at.x, at.y);
        if (place.Works && !works) Log(guid, place.Cell, "waits", "work-over");
        place.Works = works;
    }

    // The map the unit is on; every floor has its own.
    internal static IntPtr MapOf(UnitEntity unit) => CoreGame.TryMapOfUnit(unit, out var map) && CoreGame.InMapOf(map) is { } inMap ? inMap.Pointer : IntPtr.Zero;

    private static void Look(Guid guid, Place place, bool fight, float now)
    {
        var unit = place.Unit;
        var down = unit == null || unit.IsDead || GroupAiFormation.Lying(unit);
        if (place.Waits)
        {
            if (GroupAiHandPlaceRules.WaitEnds(GroupAiSettings.Enabled, down, fight, GroupAiFormation.Leads(guid), down || MapOf(unit) == place.Map) is { } over) End(guid, over);
            return;
        }
        // A clicked building it goes for ends the place, or the way there and the way back would take turns.
        if (!down && GroupAiChase.OrderedBuilding(unit) != null)
        {
            End(guid, "building");
            return;
        }
        place.Rescues = !down && MayRescue(unit) && GroupAiGate.OpenFor(unit) && GroupAiRoleMoves.GoesToRescue(unit, guid, now);
        var work = !down && HasWork(unit, place.Cell);
        place.Worked |= work;
        if (place.Rescues || work) place.WorkedAt = now;
        if (GroupAiHandPlaceRules.Ends(down || Keeps(unit, guid, false), down, fight, down || Away(unit, guid), now - place.WorkedAt) is { } why)
        {
            End(guid, why);
            if (GroupAiHandPlaceRules.ThenOrdered(GroupAiSettings.Enabled, why, place.Worked, GroupAiChase.HasOrder(guid))) onward.Add(guid);
            return;
        }
        var at = CoreGame.Position(unit);
        var onCell = (at.x, at.y) == place.Cell;
        var busy = place.Rescues || GroupAiMoveWatch.Holds(unit) || GroupAiPlayerHand.Steers(unit) || GroupAiStance.StepsForSeed(guid) || GroupAiKite.Out(guid) || GroupAiSeedStay.Staying(unit)
            || GroupAiSeedStay.Waiting(unit) || GroupAiKite.Casts(unit);
        if (onCell || busy)
        {
            place.StandsSince = float.NaN;
            return;
        }
        if (float.IsNaN(place.StandsSince)) place.StandsSince = now;
        if (!GroupAiHandPlaceRules.GoesBack(onCell, busy, GroupAiGate.OpenFor(unit) && GroupAiOrderReach.CanWalk(unit), GroupAiStance.LeftToHeal(unit.Guid.ToString()),
                now - place.StandsSince, now - place.SentAt)) return;
        if (CoreGame.InMap is not { } inMap || !GroupAiGround.Takes(inMap, place.Cell.X, place.Cell.Y)
            || !GroupAiZones.OrderMove(unit, new Vector2Int(place.Cell.X, place.Cell.Y), GroupAiHandPlaceRules.BackWalk)) return;
        place.SentAt = now;
        Log(guid, place.Cell, "back", "from=" + at.x + "," + at.y);
    }

    // The main tank or a role that keeps no cell, or held on its place in the formation.
    private static bool Away(UnitEntity unit, Guid guid)
        => !GroupAiHandPlaceRules.Suits(GroupAiRoles.Known(guid.ToString("D")), BasicRange(unit), GroupAiMainTank.Counts(guid.ToString("D"))) || (GroupAiFormation.Leads(guid) && guid != GroupAiFormation.Leader && !GroupAiFormation.PlacedByHand(guid));

    private static bool HasWork(UnitEntity unit, (int X, int Y) cell)
    {
        if (CoreGame.InMap is not { } inMap || CoreGame.Component<SkillComponent>(unit.Cast<IEntity>()) is not { } skills) return true;
        var from = new Vector2Int(cell.X, cell.Y);
        var basic = skills.GetBasicAttackSkill();
        var bar = GroupAiMainTank.BarOf(unit);
        var range = basic == GroupAiFillUpRules.TouchSkill ? 0 : GroupAiChase.SkillRange(unit, basic);
        // A rock it goes for from the cell is work as well, struck with the basic attack alone.
        if (GroupAiRocks.Goal(unit) is { } rock && GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, rock)) <= range) return true;
        if (range == 0)
            foreach (var key in bar)
                if (Ready(unit, skills, key) is { AffectTarget: AffectTarget.SingleHostile or AffectTarget.MultipleHostile } data && !GroupAiRoles.OnItself(key)) range = Math.Max(range, GroupAiChase.SkillRange(unit, key));
        foreach (var foe in CoreGame.MapUnits())
            if (Fights(foe) && !GroupAiAsleep.LeavesAlone(unit, foe) && GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())) <= range) return true;
        var heals = GroupAiRoles.Known(unit.Guid.ToString()) == GroupAiRole.Heal;
        return GroupAiHandPlaceRules.HasWork(false, heals, heals && HurtInReach(unit, skills, bar, basic, from, inMap));
    }

    // The same heals and the same share of life as the healer's own choice.
    private static bool HurtInReach(UnitEntity unit, SkillComponent skills, List<string> bar, string basic, Vector2Int from, IInMapDataSupplier inMap)
    {
        var reach = -1;
        foreach (var key in bar)
            if (key is LifebloomRules.SkillKey or GroupAiHealerSeedRules.SeedSkill && Ready(unit, skills, key) is { } data) reach = Math.Max(reach, data.Range);
        var touch = basic == GroupAiFillUpRules.TouchSkill ? GroupAiChase.SkillRange(unit, basic) : -1;
        if (reach < 0 && touch < 0) return false;
        foreach (var member in CoreGame.PlayerUnits(false))
        {
            if (member == null || member.IsDead || !string.IsNullOrEmpty(CoreGame.SummonerGuid(member.Cast<IEntity>())) || GroupAiSituation.ShareOf(member) >= GroupAiRules.HealShare) continue;
            var self = member.Guid.ToString() == unit.Guid.ToString();
            if ((self ? 0 : GroupAiSituation.Distance(from, inMap.GetLogicalPosition(member.Guid))) <= (self ? reach : Math.Max(reach, touch))) return true;
        }
        return false;
    }

    // A skill on the bar the member would cast by itself now, but for the global cooldown.
    internal static SkillTableData Ready(UnitEntity unit, SkillComponent skills, string key)
        => GroupAiRoles.Sheet(key) is { } data && !skills.HasCooldown(key) && skills.GetAutoSkillData(key) && CoreGame.Stat(unit, StatType.Energy) >= data.EnergyCost ? data : null;

    private static bool Fights(UnitEntity foe)
        => foe != null && !foe.IsDead && foe.Faction == FactionType.Enemy && !GroupAiExcluded.Has(foe.Guid.ToString()) && !GroupAiBandits.IsDowned(foe) && GroupAiFormation.InCombat(foe);

    private static bool AnyFight()
    {
        foreach (var member in CoreGame.PlayerUnits(false))
            if (member != null && !member.IsDead && GroupAiFormation.InCombat(member)) return true;
        return false;
    }

    private static void End(Guid guid, string reason)
    {
        if (places.Remove(guid, out var place)) Log(guid, place.Cell, "ends", reason);
    }

    private static void Log(Guid guid, (int X, int Y) cell, string step, string reason)
        => GroupAiPolicy.Log(GroupAiHandPlaceRules.Line(guid.ToString("D"), cell, step, reason, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
}
