using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using ExecutionCheckResult = global::Refactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
using SkillExecutionContext = global::Refactor.Combat.ExecutionContext;
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using ExecutionCheckResult = Il2CppRefactor.Combat.ExecutionCheckResult;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
using SkillExecutionContext = Il2CppRefactor.Combat.ExecutionContext;
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
#endif
using Can = DungeonSettlersDelvers.Core.GroupAiFillUpRules.Can;

namespace DungeonSettlersDelvers.Core;

// After a fight the healers fill the party up (GroupAiFillUpRules), with the group AI and with the formation alone; with the group AI a
// member takes a bandage where no healer can. It begins only after a fight, like the aftercare, whose bandage on an open wound comes
// first, and ends once everybody is filled up. The player's orders, a new fight and the leader's walk go before it; a begun skill runs
// through. In a formation a healer walks within the grid only and the leader not at all.
internal static class GroupAiFillUp
{
    // What a healer was sent to do last, until that is over.
    private sealed class Act
    {
        internal UnitEntity Healer;
        internal string Target;
        internal string Skill;
        internal bool Walks;
        internal bool Seen;
        internal float At;
        internal float Energy;
        internal double Share;
    }

    private static readonly Dictionary<Guid, Act> acts = new();
    private static readonly HashSet<Guid> filling = new();
    // Healers off their place that stay beside the member: for their next cast, or while the game's own healing touch comes from there.
    private static readonly HashSet<Guid> waitsThere = new();
    private static readonly Dictionary<Guid, string> lastTarget = new();
    private static readonly Dictionary<string, float> lost = new(StringComparer.Ordinal);
    private static readonly Dictionary<Guid, (Vector2Int At, float Since)> stood = new();
    // When the game's own healing touch on a member was last seen, and the healer when it stood in reach of the member.
    private static readonly Dictionary<string, (float At, UnitEntity Healer)> gameHeals = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> logged = new(StringComparer.Ordinal);
    private static float nextLook;
    private static float foughtAt;
    private static bool due;
    private static bool begun;
    private static MapType map;
    private static int lines, casts, bandages;

    internal static void Reset()
    {
        Clear();
        nextLook = foughtAt = 0f;
        lines = 0;
        lost.Clear();
        stood.Clear();
        gameHeals.Clear();
    }

    private static void Clear()
    {
        acts.Clear();
        filling.Clear();
        waitsThere.Clear();
        lastTarget.Clear();
        logged.Clear();
        due = begun = false;
        casts = bandages = 0;
    }

    // The formation does not call this healer back to its place: a begun skill runs through, the rest ends when the leader walks.
    internal static bool Out(UnitEntity unit)
    {
        if (unit == null || (acts.Count == 0 && waitsThere.Count == 0)) return false;
        var guid = CoreGame.GuidOf(unit);
        if (acts.TryGetValue(guid, out var act) && !act.Walks) return true;
        return (act != null || waitsThere.Contains(guid)) && GroupAiFormation.Rests && !GroupAiFormation.Fights;
    }

    // The player ordered this healer: what it was sent to do here is over. The same heal on the same member is the player's then, and the
    // way to it stays free.
    internal static void Displace(Guid healer)
    {
        acts.Remove(healer);
        waitsThere.Remove(healer);
        lastTarget.Remove(healer);
    }

    internal static void OnGameTick()
    {
        var now = GameClock.Now;
        if (now < nextLook) return;
        nextLook = now + GroupAiFillUpRules.LookSeconds;
        if (!GroupAiSettings.Enabled && !GroupAiFormation.Active)
        {
            Clear();
            return;
        }
        if (map != CoreGame.CurrentMap)
        {
            Clear();
            map = CoreGame.CurrentMap;
        }
        var party = TacticalFormation.MapMembers();
        Watch(now);
        if (party.Exists(InCombat))
        {
            if (begun) End("fight");
            StopWalks("fight");
            Clear();
            foughtAt = now;
            due = true;
            return;
        }
        if (!due || !GroupAiAftercareRules.Quiet(now, foughtAt)) return;
        NoteStanding(party, now);
        waitsThere.Clear();
        NoteGameHeals(party, now);
        var hurt = Hurt(party, out var woundOpen);
        if (hurt.Count == 0)
        {
            if (woundOpen || acts.Count > 0) return;
            if (begun) End("full");
            Clear();
            return;
        }
        if (!begun) Log(GroupAiFillUpRules.StartLine(hurt.Count, Tick()));
        begun = true;
        if (GroupAiFormation.Active && !GroupAiFormation.Rests)
        {
            StopWalks("leader");
            Note(null, null, 0, "wait", null, "leader");
            return;
        }
        logged.Remove("-");
        var healers = Healers(party);
        foreach (var member in hurt) Fill(member.Unit, member.Share, healers, party, now);
    }

    private static void End(string why)
    {
        Log(GroupAiFillUpRules.EndLine(why, casts, bandages, Tick()));
        begun = false;
    }

    private static bool InCombat(UnitEntity unit)
        => CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() == CombatState.InCombat;

    // The members to fill up, the most hurt first.
    private static List<(UnitEntity Unit, double Share)> Hurt(List<UnitEntity> party, out bool woundOpen)
    {
        woundOpen = false;
        var hurt = new List<(UnitEntity Unit, double Share)>();
        foreach (var unit in party)
        {
            if (unit.IsDead || GroupAiExcluded.Has(unit.Guid.ToString())) continue;
            var guid = CoreGame.GuidOf(unit);
            woundOpen |= Wounds.IsOpen(guid);
            var (life, max) = Bandages.LifeOf(unit);
            var share = max > 0 ? life / max : 1;
            if (GroupAiFillUpRules.Fills(filling.Contains(guid), share))
            {
                filling.Add(guid);
                hurt.Add((unit, share));
            }
            else filling.Remove(guid);
        }
        hurt.Sort((a, b) => a.Share.CompareTo(b.Share));
        return hurt;
    }

    private static void Fill(UnitEntity target, double share, List<(UnitEntity Unit, List<string> Skills)> healers, List<UnitEntity> party, float now)
    {
        var guid = CoreGame.GuidOf(target);
        var key = target.Guid.ToString();
        if (Lies(target) is { } lies)
        {
            Note(null, key, share, "none", null, lies);
            return;
        }
        if (GroupAiAftercare.Dresses(target, guid))
        {
            Note(null, key, share, "wait", null, "wound");
            return;
        }
        foreach (var act in acts.Values)
            if (act.Target == key) return;
        if (gameHeals.TryGetValue(key, out var seen) && GroupAiFillUpRules.GameHeals(seen.At, now))
        {
            if (seen.Healer != null) StayBeside(seen.Healer);
            Note(null, key, share, "wait", GroupAiFillUpRules.TouchSkill, GroupAiFillUpRules.GameWhy);
            return;
        }
        var (life, max) = Bandages.LifeOf(target);
        if (GroupAiFillUpRules.Covered(life, max, Lifebloom.HealLeft(guid) + BandageHeal.HealLeft(guid)))
        {
            Note(null, key, share, "wait", null, "heals");
            return;
        }
        var at = CoreGame.InMap.GetLogicalPosition(target.Guid);
        var ranked = new List<(UnitEntity Unit, List<string> Skills, int Support, int Distance)>();
        foreach (var healer in healers)
            ranked.Add((healer.Unit, healer.Skills, GroupAiFormation.RoleOf(CoreGame.GuidOf(healer.Unit)) == TacticalRole.Support ? 0 : 1,
                GroupAiSituation.Distance(CoreGame.InMap.GetLogicalPosition(healer.Unit.Guid), at)));
        ranked.Sort((a, b) => (a.Support, a.Distance).CompareTo((b.Support, b.Distance)));
        (UnitEntity Healer, string Skill, string Why)? later = null;
        (UnitEntity Healer, string Why)? cannot = null;
        foreach (var healer in ranked)
        {
            var (can, skill, why, cell) = Ask(healer.Unit, healer.Skills, target, at, party, now);
            if (can >= Can.Walk && Send(healer.Unit, target, share, skill, can, cell, now))
            {
                Note(healer.Unit, key, share, can == Can.Cast ? "cast" : "walk", skill, why, always: true);
                return;
            }
            if (can == Can.No)
            {
                if (cannot == null || why == GroupAiFillUpRules.ReserveWhy) cannot = (healer.Unit, why);
                continue;
            }
            if ((skill != null || GroupAiFillUpRules.ArrivesOnly(why)) && lastTarget.TryGetValue(CoreGame.GuidOf(healer.Unit), out var last) && last == key) StayBeside(healer.Unit);
            later ??= (healer.Unit, skill, why ?? "order");
        }
        if (later is { } waits)
        {
            Note(waits.Healer, key, share, "wait", waits.Skill, waits.Why);
            return;
        }
        Bandage(target, guid, key, share, life, max, cannot?.Healer, cannot?.Why ?? "nohealer");
    }

    // The game sends a healer with the healing touch to hurt members by itself: whom it heals so gets no order of this. One held in its
    // place does not get there that way.
    private static void NoteGameHeals(List<UnitEntity> party, float now)
    {
        foreach (var unit in party)
        {
            if (unit.IsDead || acts.ContainsKey(CoreGame.GuidOf(unit)) || GroupAiPlayerAction.Brain(unit)?.GetTask()?.TryCast<ActCombatBehaviourTask>() is not { } task) continue;
            if (task.Skill?.Key != GroupAiFillUpRules.TouchSkill || GroupAiFormation.StepTarget(unit, task) is not { } member) continue;
            var near = GroupAiSituation.Distance(CoreGame.InMap.GetLogicalPosition(unit.Guid), CoreGame.InMap.GetLogicalPosition(member.Guid)) <= GroupAiChase.SkillRange(unit, GroupAiFillUpRules.TouchSkill);
            if (near || !GroupAiFormation.Holds(unit)) gameHeals[member.Guid.ToString()] = (now, near ? unit : null);
        }
    }

    // Off its place the healer is not called back while it heals from there; not when the player leads it.
    private static void StayBeside(UnitEntity healer)
    {
        if (!healer.IsDead && OffPlace(healer) && GroupAiGate.OpenFor(healer) && !GroupAiStance.PlayerQuiet(healer.Guid.ToString())) waitsThere.Add(CoreGame.GuidOf(healer));
    }

    private static bool OffPlace(UnitEntity unit)
    {
        var at = CoreGame.Position(unit);
        return GroupAiFormation.PlaceOf(CoreGame.GuidOf(unit)) is { } place && place != (at.x, at.y);
    }

    // The game's step toward a member that left the reach of a cast of this: it is cancelled, as every walk here is Core's own.
    internal static bool CancelsMove(UnitEntity owner, ActCombatBehaviourTask task)
    {
        if (acts.Count == 0 || task?.TargetEntity is not { } target || CoreGame.InMap is not { } inMap) return false;
        if (!acts.TryGetValue(CoreGame.GuidOf(owner), out var act) || act.Walks || task.Skill?.Key != act.Skill || target.Guid.ToString() != act.Target) return false;
        return !GroupAiRules.InRange(GroupAiSituation.Distance(inMap.GetLogicalPosition(owner.Guid), inMap.GetLogicalPosition(target.Guid)), GroupAiChase.SkillRange(owner, act.Skill));
    }

    // Lying or asleep: neither filled up nor a healer.
    private static string Lies(UnitEntity unit)
        => GroupAiFormation.Lying(unit) || Bandages.IsFallen(unit) ? "lies"
            : CoreGame.Affecters(unit)?.Has(Wounds.BedSleepKey) == true || Busy(unit) == "sleeps" ? "sleeps" : null;

    private static string Busy(UnitEntity unit) => GroupAiFillUpRules.BusyWith((int?)GroupAiPlayerAction.Brain(unit)?.GetTask()?.Type);

    // The members with a healing skill: the healing touch as their basic attack, the others on the bar and left on automatic by the player.
    private static List<(UnitEntity Unit, List<string> Skills)> Healers(List<UnitEntity> party)
    {
        var found = new List<(UnitEntity Unit, List<string> Skills)>();
        var viewer = CoreGame.Flow?._campaignData?.PlayerUnitDataContainer?.QuickSlotViewer;
        foreach (var unit in party)
        {
            if (unit.IsDead || GroupAiExcluded.Has(unit.Guid.ToString())) continue;
            var skills = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>());
            if (skills == null) continue;
            var slots = viewer?.GetAll(unit.Guid);
            var onBar = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; slots != null && i < slots.Length; i++)
                if (!string.IsNullOrEmpty(slots[i])) onBar.Add(slots[i]);
            var reader = new SkillReader(skills);
            var own = new List<string>();
            foreach (var key in GroupAiFillUpRules.Order)
                if (key == GroupAiFillUpRules.TouchSkill ? skills.GetBasicAttackSkill() == key : onBar.Contains(key) && reader.IsSkillAutoUse(key)) own.Add(key);
            if (own.Count > 0) found.Add((unit, own));
        }
        return found;
    }

    // What keeps the healer from it. Passes: it is over by itself, so the member waits for the healer.
    private static (string Why, bool Passes)? Held(UnitEntity healer)
    {
        var guid = CoreGame.GuidOf(healer);
        if (Lies(healer) is { } lies) return (lies, false);
        if (!GroupAiGate.OpenFor(healer)) return (GroupAiFillUpRules.HoldWhy, true);
        if (!GroupAiSettings.Enabled && !GroupAiFormation.Leads(guid)) return ("off", false);
        if (GroupAiStance.PlayerQuiet(healer.Guid.ToString())) return ("order", true);
        if (acts.ContainsKey(guid)) return ("busy", true);
        if (GroupAiFormation.Leads(guid) && GroupAiFormation.HeldBack(healer) is { } back) return (back, true);
        if (Busy(healer) is { } work) return (work, true);
        if (GroupAiBandageUse.Awaits(healer.Guid.ToString())) return ("bandage", true);
        if (GroupAiMoveWatch.IsHeld(healer)) return ("held", true);
        if (GroupAiFormation.CurrentMoveTarget(healer) != null) return (GroupAiFillUpRules.WalksWhy, true);
        return SkillUnderWay.Of(healer, out _, out _) != null ? (GroupAiFillUpRules.CastsWhy, true) : null;
    }

    private static (Can Can, string Skill, string Why, Vector2Int? Cell) Ask(UnitEntity healer, List<string> skills, UnitEntity target, Vector2Int at,
        List<UnitEntity> party, float now)
    {
        var held = Held(healer);
        if (held is { Passes: false } never) return (Can.No, null, never.Why, null);
        var answers = new List<(Can Can, string Why)>();
        var cells = new List<Vector2Int?>();
        foreach (var key in skills)
        {
            var (can, why, cell) = AskSkill(healer, key, target, at, party, now);
            answers.Add((can, why));
            cells.Add(cell);
        }
        var (best, index, reason) = GroupAiFillUpRules.Choose(answers);
        if (held is { } holds)
        {
            var (can, why) = GroupAiFillUpRules.WhileHeld(holds.Why, best, reason);
            return (can, null, why, null);
        }
        return (best, index < 0 ? null : skills[index], reason, index < 0 ? null : cells[index]);
    }

    private static (Can Can, string Why, Vector2Int? Cell) AskSkill(UnitEntity healer, string key, UnitEntity target, Vector2Int at, List<UnitEntity> party, float now)
    {
        var inMap = CoreGame.InMap;
        var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
        var data = GroupAiRoles.Sheet(key);
        if (skill == null || data == null) return (Can.No, "noskill", null);
        if (GroupAiFillUpRules.Refuses(healer.Guid == target.Guid, () => GroupAiPolicy.TakesCaster(inMap, healer, skill))) return (Can.No, GroupAiFillUpRules.CasterWhy, null);
        if (lost.TryGetValue(Pair(healer, target, key), out var since) && now >= since && now - since < GroupAiFillUpRules.LostSeconds) return (Can.No, "lost", null);
        if (!GroupAiRules.HasReserve(CoreGame.Stat(healer, StatType.Energy), CoreGame.Stat(healer, StatType.MaxEnergy), data.EnergyCost, GroupAiFillUpRules.Reserve))
            return (Can.No, GroupAiFillUpRules.ReserveWhy, null);
        var context = SkillExecutionContext.Convert(skill.Cast<IExecutionPublisher>(), healer.Cast<IEntity>(), target.Cast<IEntity>(), null);
        var check = skill.CheckForUseSkill(inMap, context, false);
        if (check == ExecutionCheckResult.Failed_CoolTimeNotMet || (key == LifebloomRules.SkillKey && Lifebloom.ChargesOf(CoreGame.GuidOf(healer)) <= 0))
            return (Can.Later, "cooldown", null);
        // The basic attack is no skill of the healer's list.
        if (check != ExecutionCheckResult.Successed && !(check == ExecutionCheckResult.Failed_NotHasSkill && key == GroupAiFillUpRules.TouchSkill))
            return (Can.No, check.ToString().Replace("Failed_", ""), null);
        return key == GroupAiHealerSeedRules.SeedSkill ? AskSeed(healer, data.Range, at, party, now) : AskReach(healer, data.Range, target, at);
    }

    private static (Can Can, string Why, Vector2Int? Cell) AskReach(UnitEntity healer, int range, UnitEntity target, Vector2Int at)
    {
        var inMap = CoreGame.InMap;
        var from = inMap.GetLogicalPosition(healer.Guid);
        if (healer.Guid == target.Guid) return (Can.Cast, null, null);
        var near = GroupAiRules.InRangeExact(GroupAiSituation.Distance(from, at), range);
        if (near && CombatUtility.IsInRange(healer.Cast<IEntity>(), target.Cast<IEntity>(), range, inMap)) return (Can.Cast, null, null);
        // In reach but behind a wall: next to the member.
        return WalkTo(healer, from, at, near ? 1 : range) is { } cell ? (Can.Walk, "reach", cell) : (Can.No, "reach", null);
    }

    private static (Can Can, string Why, Vector2Int? Cell) AskSeed(UnitEntity healer, int range, Vector2Int at, List<UnitEntity> party, float now)
    {
        var inMap = CoreGame.InMap;
        if (SeedOver(inMap, at)) return (Can.Later, "seed", null);
        if (!party.TrueForAll(unit => unit.IsDead || Busy(unit) != null || Stands(unit, now))) return (Can.Later, "walks", null);
        var s = GroupAiSituation.Idle(healer, inMap, party);
        if (GroupAiPolicy.IdleSeedCell(s, at, range, out var crossed) is { } cell) return (Can.Cast, null, new Vector2Int(cell.X, cell.Y));
        if (crossed) return (Can.Later, "walks", null);
        var from = s.Self.Position;
        if (GroupAiRules.InRangeExact(GroupAiSituation.Distance(from, at), range - 1)) return (Can.No, "nocell", null);
        return WalkTo(healer, from, at, range - 1) is { } to ? (Can.Walk, "reach", to) : (Can.No, "reach", null);
    }

    // A free cell the healer reaches the member from: in a formation within the grid, never for its leader; without one as far as a
    // healer walks to a hurt member in a fight.
    private static Vector2Int? WalkTo(UnitEntity healer, Vector2Int from, Vector2Int at, int range)
    {
        var guid = CoreGame.GuidOf(healer);
        var formed = GroupAiFormation.Leads(guid);
        if ((formed && GroupAiFormation.Leader == guid) || !GroupAiOrderReach.CanWalk(healer)) return null;
        var inMap = CoreGame.InMap;
        var taken = new HashSet<(int X, int Y)>();
        foreach (var unit in TacticalFormation.MapMembers())
            if (unit.Guid != healer.Guid && GroupAiFormation.PlaceOf(CoreGame.GuidOf(unit)) is { } place) taken.Add(place);
        var free = new Dictionary<(int X, int Y), bool>();
        bool Open(int x, int y)
        {
            if (free.TryGetValue((x, y), out var known)) return known;
            return free[(x, y)] = (!formed || GroupAiGuardRules.InGrid((x, y), GroupAiFormation.Center, 0)) && GroupAiGround.Passes(inMap, x, y);
        }
        var to = GroupAiFillUpRules.WalkCell((from.x, from.y), GroupAiRules.StanceInSteps, Open,
            (x, y) => !taken.Contains((x, y)) && GroupAiRules.InRangeExact(GroupAiRules.Distance(x, y, at.x, at.y), range) && GroupAiGround.Takes(inMap, x, y));
        return to is { } found ? new Vector2Int(found.X, found.Y) : null;
    }

    private static bool SeedOver(IInMapDataSupplier inMap, Vector2Int at)
    {
        var buildings = inMap.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var seed = buildings[i];
            if (seed == null || seed.IsDead || seed.Key != GroupAiHealerSeedRules.SeedBuilding || DelversSummons.OwnerUnitOf(seed.Cast<IEntity>())?.Faction != FactionType.Player) continue;
            var place = inMap.GetLogicalPosition(seed.Guid);
            if (GroupAiHealerSeed.AuraCells(seed.Guid.ToString(), place.x, place.y).Contains((at.x, at.y))) return true;
        }
        return false;
    }

    private static void NoteStanding(List<UnitEntity> party, float now)
    {
        foreach (var unit in party)
        {
            var guid = CoreGame.GuidOf(unit);
            var at = CoreGame.Position(unit);
            if (!stood.TryGetValue(guid, out var last) || last.At != at || now < last.Since) stood[guid] = (at, now);
        }
    }

    private static bool Stands(UnitEntity unit, float now)
        => stood.TryGetValue(CoreGame.GuidOf(unit), out var last) && now - last.Since >= GroupAiFillUpRules.StandSeconds;

    private static bool Send(UnitEntity healer, UnitEntity target, double share, string skill, Can can, Vector2Int? cell, float now)
    {
        var walks = can == Can.Walk;
        if (walks ? cell is not { } to || !GroupAiZones.OrderMove(healer, to, GroupAiFillUpRules.Walk)
            : cell is { } ground ? !GroupAiSummonCast.CastAt(GroupAiSituation.Idle(healer, CoreGame.InMap, Array.Empty<UnitEntity>()), skill, ground)
                : !GroupAiSummonCast.CastOn(healer, skill, target)) return false;
        var guid = CoreGame.GuidOf(healer);
        lastTarget[guid] = target.Guid.ToString();
        acts[guid] = new Act { Healer = healer, Target = target.Guid.ToString(), Skill = skill, Walks = walks, At = now, Energy = CoreGame.Stat(healer, StatType.Energy), Share = share };
        if (!walks) casts++;
        return true;
    }

    // What the healers were sent to do and is over. A skill that never began is left out for a while on that member.
    private static void Watch(float now)
    {
        foreach (var guid in new List<Guid>(acts.Keys))
        {
            var act = acts[guid];
            if (act.Healer.IsDead || now < act.At) acts.Remove(guid);
            else if (act.Walks)
            {
                if (GroupAiMoveWatch.Goal(act.Healer)?.Reason != GroupAiFillUpRules.Walk) acts.Remove(guid);
            }
            else if (SkillUnderWay.Of(act.Healer, out _, out _)?.Key == act.Skill) act.Seen = true;
            else if (act.Seen || now - act.At >= GroupAiFillUpRules.StartSeconds)
            {
                acts.Remove(guid);
                if (act.Seen || CoreGame.Stat(act.Healer, StatType.Energy) < act.Energy || GroupAiStance.OrderedSince(act.Healer.Guid.ToString(), act.At)) continue;
                lost[act.Healer.Guid + "|" + act.Target + "|" + act.Skill] = now;
                Note(act.Healer, act.Target, act.Share, "lost", act.Skill, null, always: true);
            }
        }
    }

    private static string Pair(UnitEntity healer, UnitEntity target, string skill) => healer.Guid + "|" + target.Guid + "|" + skill;

    // In a formation its next order takes the healer along; without one the walk ends where it stands.
    private static void StopWalks(string why)
    {
        foreach (var guid in new List<Guid>(acts.Keys))
        {
            var act = acts[guid];
            if (!act.Walks) continue;
            acts.Remove(guid);
            if (GroupAiMoveWatch.Goal(act.Healer)?.Reason != GroupAiFillUpRules.Walk) continue;
            GroupAiMoveWatch.End(act.Healer, why);
            if (!GroupAiFormation.Leads(guid)) GroupAiZones.OrderMove(act.Healer, CoreGame.Position(act.Healer), GroupAiFillUpRules.Walk);
        }
    }

    // No healer can: with the group AI the member puts a bandage on itself, for the heal alone.
    private static void Bandage(UnitEntity unit, Guid guid, string key, double share, double life, double max, UnitEntity healer, string why)
    {
        if (!GroupAiSettings.Enabled || share >= GroupAiFillUpRules.BeginsBelow)
        {
            Note(healer, key, share, "none", null, why);
            return;
        }
        var held = Wounds.IsOpen(guid) ? "wound" : BandageHeal.HealLeft(guid) > 0 ? "heals" : !GroupAiGate.OpenFor(unit) ? "gate"
            : GroupAiStance.PlayerQuiet(key) ? "order" : GroupAiBandageUse.CoolingDown(key) || GroupAiBandageUse.Awaits(key) ? "bandage" : Busy(unit)
            ?? (GroupAiFormation.CurrentMoveTarget(unit) != null ? "walks" : null);
        if (held != null)
        {
            Note(healer, key, share, "wait", null, why + "," + held);
            return;
        }
        var bag = GroupAiBandageUse.Bag(unit.Cast<IEntity>());
        var slotKinds = GroupAiBandageSlots.Kinds(unit, key);
        var kind = GroupAiFillUpRules.Bandage(life, max, wanted => GroupAiBandageRules.Ready(GroupAiFillUpRules.BandageName(wanted), slotKinds,
            bag.TryGetValue(GroupAiFillUpRules.BandageName(wanted), out var found) ? found.Count : 0, CoreSettings.GroupAiBandagesFromBag));
        if (kind is not { } pick)
        {
            Note(healer, key, share, "none", null, why + ",nobandage");
            return;
        }
        var item = GroupAiFillUpRules.BandageName(pick);
        var failed = GroupAiBandageUse.Dress(unit, CoreGame.InMap, key, item, bag[item].First, forHeal: true);
        if (failed == null) bandages++;
        Note(healer, key, share, failed == null ? "bandage" : "none", item, failed == null ? why : why + "," + failed, always: failed == null);
    }

    // One line for each decision; a wait or a refusal again only when it changes.
    private static void Note(UnitEntity healer, string target, double share, string result, string item, string why, bool always = false)
    {
        var state = result + "|" + healer?.Guid + "|" + item + "|" + why;
        if (!always && logged.TryGetValue(target ?? "-", out var last) && last == state) return;
        logged[target ?? "-"] = state;
        Log(GroupAiFillUpRules.Line(healer?.Guid.ToString(), target, share, result, item, healer == null ? 0f : CoreGame.Stat(healer, StatType.Energy),
            healer == null ? 0f : CoreGame.Stat(healer, StatType.MaxEnergy), why, Tick()));
    }

    private static void Log(string line)
    {
        if (lines++ < GroupAiFillUpRules.LogCap) GroupAiPolicy.Log(line);
    }

    private static long Tick() => CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
}
