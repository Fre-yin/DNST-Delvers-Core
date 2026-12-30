#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using TaskBase = global::Refactor.Task.Task_Base;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using TaskBase = Il2CppRefactor.Task.Task_Base;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiBandageUse
{
    private const int PendingCap = 64;
    private static readonly OwnTasks own = new();
    private static readonly Dictionary<string, float> lastUse = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (UnitEntity Unit, string Item, float Since)> pending = new(StringComparer.Ordinal);
    // What the last bandage Core ordered for a unit is for, true: the heal alone. Kept past the time it counts as lost, as it may still be
    // put on then, and gone once the player uses a bandage with the unit.
    private static readonly Dictionary<string, bool> forHealOf = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> SkillOf = new(StringComparer.Ordinal)
    {
        [GroupAiBandageRules.AidKit] = GroupAiBandageRules.AidKitSkillKey,
        [GroupAiBandageRules.Salve] = Bandages.SalveSkillKey,
        [GroupAiBandageRules.Herbal] = Bandages.HerbalSkillKey,
        [GroupAiBandageRules.Heavy] = Bandages.HeavySkillKey,
        [GroupAiBandageRules.Light] = Bandages.LightSkillKey,
    };

    internal static void Reset()
    {
        own.Clear();
        lastUse.Clear();
        lastLogged.Clear();
        pending.Clear();
        forHealOf.Clear();
        gateLogged.Clear();
    }

    internal static void OnUsed(string unit)
    {
        if (pending.Count > 0 && unit != null) pending.Remove(unit);
    }

    // An order of Core's own for the unit went out and was neither used, lost nor displaced by the player yet.
    internal static bool Awaits(string unit) => unit != null && pending.ContainsKey(unit);

    // Whose bandage the unit puts on itself: null the player's, else Core's own, true for the heal alone (GroupAiFillUp).
    internal static bool? OrderOf(string unit) => unit != null && forHealOf.TryGetValue(unit, out var forHeal) ? forHeal : null;

    internal static void OnPlayerUse(string unit) => forHealOf.Remove(unit);

    internal static void OnGameTick()
    {
        if (pending.Count == 0) return;
        var now = GameClock.Now;
        List<string> lost = null;
        foreach (var pair in pending)
            if (GameClockRules.Elapsed(now, pair.Value.Since, GroupAiBandageRules.LostSecondsFor(pair.Value.Item))) (lost ??= new List<string>()).Add(pair.Key);
        if (lost == null) return;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        foreach (var guid in lost)
        {
            var entry = pending[guid];
            pending.Remove(guid);
            var unit = entry.Unit;
            var dead = unit == null || unit.IsDead;
            var reason = GroupAiBandageRules.LostReason(dead, !dead && GroupAiSituation.HasAffecter(unit, "AFFECTER_Deadly"),
                !dead && GroupAiSituation.HasAffecter(unit, "AFFECTER_Stun"));
            var behaviour = dead ? null : CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatBehaviour()?.GetIl2CppType().Name;
            GroupAiPolicy.Log(GroupAiBandageRules.LostLine(guid, entry.Item, now - entry.Since, reason, behaviour, tick));
        }
    }

    // The unit puts a bandage on or is about to: its task is one, or an order of Core's went out and was neither used nor lost yet.
    internal static bool Puts(UnitEntity unit, TaskBase task)
    {
        if (pending.ContainsKey(unit.Guid.ToString())) return true;
        return IsBandage(task?.TryCast<ActCombatBehaviourTask>()?.Skill?.Key);
    }

    // The task puts a bandage or an aid kit on the unit itself: there is nowhere to walk to.
    internal static bool DressesItself(UnitEntity unit, ActCombatBehaviourTask task)
        => task?.TargetEntity != null && task.TargetEntity.Guid == unit.Guid && IsBandage(task.Skill?.Key);

    private static bool IsBandage(string skill)
        => skill != null && (skill == GroupAiBandageRules.AidKitSkillKey || Bandages.IsOurSkill(skill));

    // Whether a task passing the game's DirectOrder is Core's own; it is taken out (OwnTasks).
    internal static bool TakeOwnTask(IntPtr task, out bool displaced) => own.Take(task, GameClock.Now, out displaced);

    // The player ordered the unit (OwnTasks.Displace): a bandage that waited behind the order was not used, so none is waited for.
    internal static void Displace(string unit)
    {
        if (!own.Displace(unit)) return;
        pending.Remove(unit);
        lastUse.Remove(unit);
    }

    private static readonly Dictionary<string, string> gateLogged = new(StringComparer.Ordinal);

    internal static void NoteGate(UnitEntity unit, string reason)
    {
        if (unit == null) return;
        var guid = CoreGame.GuidOf(unit);
        var stage = Wounds.Stage(guid);
        if (stage < WoundRules.Stage.Heavy) return;
        var key = guid.ToString("D");
        if (gateLogged.TryGetValue(key, out var last) && last == reason) return;
        if (gateLogged.Count >= 64) gateLogged.Clear();
        gateLogged[key] = reason;
        GroupAiPolicy.Log(GroupAiRules.BandageGateLine(key, reason, stage));
    }

    internal static bool TryUse(GroupAiSituation s)
    {
        if (s?.Owner == null) return false;
        if (s.State != CombatState.InCombat || GroupAiStance.PlayerQuiet(s.Guid))
        {
            NoteGate(s.Owner, s.State != CombatState.InCombat ? "notcombat:" + s.State : "quiet");
            return false;
        }
        if (!GroupAiAreaRules.BandageAllowed(GroupAiZones.InEnemyArea(s.Owner, s.InMap)))
        {
            NoteGate(s.Owner, "zone");
            return false;
        }
        var unit = s.Owner;
        var entity = unit.Cast<IEntity>();
        if (CoolingDown(s.Guid))
        {
            NoteGate(unit, "cooldown");
            return false;
        }
        var guid = CoreGame.GuidOf(unit);
        var stage = Wounds.Stage(guid);
        var severe = WoundRules.SevereName(stage);
        var severeWound = severe != null;
        var fatal = stage == WoundRules.Stage.Fatal;
        var bleeding = GroupAiSituation.HasAffecter(unit, Wounds.BleedingKey);
        var pool = Pool(unit);
        var trigger = GroupAiBandageRules.Trigger(severe, bleeding || stage != WoundRules.Stage.None, HealAvailable(s, guid) || SecondTankHeals(s, guid, bleeding), pool, s.Role == GroupAiRole.Heal);
        if (trigger == null) return false;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        var stageText = WoundRules.Describe(stage);
        var nearest = s.ClosestEnemy;
        var nearestDistance = nearest?.Distance ?? int.MaxValue;
        var taunted = nearest != null && Neutral(nearest.Unit);
        var info = CoreGame.Component<CombatInfoComponent>(entity);
        if (info?.GetForceAttackTarget() != null || GroupAiMoveWatch.IsHeld(unit))
        {
            Note(s.Guid, "wait:held|-", GroupAiBandageRules.Line(s.Guid, null, trigger, pool, stageText, bleeding, nearestDistance, taunted, "wait:held", null, null,
                CoreSettings.GroupAiBandagesFromBag, new GroupAiBandageRules.BagCounts(-1, -1, -1, -1, -1), tick, false));
            return false;
        }
        var bag = Bag(entity);
        var counts = Counts(bag);
        var fromBag = CoreSettings.GroupAiBandagesFromBag;
        var slotKinds = GroupAiBandageSlots.Kinds(s);
        var slots = GroupAiBandageRules.Slots(slotKinds);
        var item = GroupAiBandageRules.Pick(GroupAiBandageRules.Want(severeWound, pool, fatal),
            kind => GroupAiBandageRules.Ready(kind, slotKinds, bag.TryGetValue(kind, out var found) ? found.Count : 0, fromBag),
            stage != WoundRules.Stage.None);
        if (item == null)
        {
            var none = GroupAiBandageRules.NoneReason(counts.Bandages + (fatal ? counts.Kits : 0), fromBag);
            Note(s.Guid, none + "|-", GroupAiBandageRules.Line(s.Guid, null, trigger, pool, stageText, bleeding, nearestDistance, taunted, none, null, slots, fromBag, counts, tick, fatal));
            return false;
        }
        var from = GroupAiBandageRules.From(item, slotKinds);
        var safety = GroupAiBandageRules.Safety(nearestDistance, taunted, pool);
        if (safety != "use")
        {
            Note(s.Guid, safety + "|" + item, GroupAiBandageRules.Line(s.Guid, item, trigger, pool, stageText, bleeding, nearestDistance, taunted, safety, from, slots, fromBag, counts, tick, fatal));
            return false;
        }
        var failed = Dress(unit, s.InMap, s.Guid, item, bag.TryGetValue(item, out var picked) ? picked.First : null);
        if (failed != null)
        {
            Note(s.Guid, failed + "|" + item, GroupAiBandageRules.Line(s.Guid, item, trigger, pool, stageText, bleeding, nearestDistance, taunted, failed, from, slots, fromBag, counts, tick, fatal));
            return false;
        }
        GroupAiPolicy.Log(GroupAiBandageRules.Line(s.Guid, item, trigger, pool, stageText, bleeding, nearestDistance, taunted, "use", from, slots, fromBag, counts, tick, fatal));
        return true;
    }

    internal static bool CoolingDown(string guid)
        => lastUse.TryGetValue(guid, out var last) && !GameClockRules.Elapsed(GameClock.Now, last, GroupAiBandageRules.CooldownSeconds);

    internal static string Dress(UnitEntity unit, IInMapDataSupplier inMap, string guid, string kind, ItemHolder holder, bool forHeal = false)
    {
        var failed = Order(unit, inMap, holder, SkillOf[kind]);
        if (failed != null) return failed;
        var now = GameClock.Now;
        lastUse[guid] = now;
        if (pending.Count >= PendingCap) pending.Clear();
        pending[guid] = (unit, kind, now);
        forHealOf[guid] = forHeal;
        lastLogged.Remove(guid);
        return null;
    }

    internal static float Pool(UnitEntity unit)
    {
        var head = Share(CoreGame.Stat(unit, StatType.HealthHead), CoreGame.Stat(unit, StatType.MaxHealthHead));
        var body = Share(CoreGame.Stat(unit, StatType.HealthBody), CoreGame.Stat(unit, StatType.MaxHealthBody));
        return Math.Min(head, body);
    }

    private static float Share(float value, float max) => max > 0f ? Math.Max(0f, value) / max : 1f;

    private static bool HealAvailable(GroupAiSituation s, Guid guid)
    {
        if (s.Role == GroupAiRole.Heal)
            return Lifebloom.ChargesOf(guid) > 0 || (s.Find("SKILL_StrangeSeed")?.Free ?? false);
        foreach (var ally in s.Allies)
        {
            if (GroupAiRoles.Known(ally.Guid) != GroupAiRole.Heal || ally.Unit == null || ally.Unit.IsDead) continue;
            if (Lifebloom.ChargesOf(CoreGame.GuidOf(ally.Unit)) > 0) return true;
            return Lifebloom.BuffOn(guid, out var stacks, out _) && stacks >= 2;
        }
        return false;
    }

    // The same for a second tank with heals (GroupAiBandageRules.SecondTankHeals), itself included.
    private static bool SecondTankHeals(GroupAiSituation s, Guid guid, bool bleeding)
    {
        if (bleeding) return false;
        var stacks = Lifebloom.BuffOn(guid, out var on, out _) ? on : 0;
        bool Heals(UnitEntity tank, int distance, Func<bool> allowed)
            => GroupAiSecondTank.Heals(tank.Guid.ToString()) && GroupAiMainTank.BarOf(tank).Contains(LifebloomRules.SkillKey) && GroupAiRoles.Sheet(LifebloomRules.SkillKey) is { } data
                && GroupAiBandageRules.SecondTankHeals(bleeding, allowed(), GroupAiRules.InRangeExact(distance, data.Range), Lifebloom.ChargesOf(CoreGame.GuidOf(tank)), stacks);
        if (Heals(s.Owner, 0, () => true)) return true;
        foreach (var ally in s.Allies)
            if (ally.Unit != null && !ally.Unit.IsDead && !TacticalFormation.IsDown(ally.Unit) && Heals(ally.Unit, ally.Distance, () => GroupAiPolicy.SecondHealAllows(s.Self))) return true;
        return false;
    }

    private static bool Neutral(UnitEntity foe)
        => foe != null && (CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>())?.GetForceAttackTarget() != null || GroupAiMoveWatch.IsHeld(foe));

    internal static Dictionary<string, (ItemHolder First, int Count)> Bag(IEntity entity)
    {
        var found = new Dictionary<string, (ItemHolder First, int Count)>(StringComparer.Ordinal);
        var bag = CoreGame.Component<InventoryComponent>(entity);
        for (var i = 0; bag != null && i < bag.GetCapacity(); i++)
        {
            var holder = bag.GetItemInfo(i);
            if (holder == null || holder.IsEmpty()) continue;
            var kind = GroupAiBandageRules.KindOf(holder.Key);
            if (kind == null) continue;
            found[kind] = found.TryGetValue(kind, out var known)
                ? (known.First, known.Count + Math.Max(1, holder.Amount))
                : (holder, Math.Max(1, holder.Amount));
        }
        return found;
    }

    private static GroupAiBandageRules.BagCounts Counts(Dictionary<string, (ItemHolder First, int Count)> bag)
    {
        int Of(string kind) => bag.TryGetValue(kind, out var found) ? found.Count : 0;
        return new GroupAiBandageRules.BagCounts(Of(GroupAiBandageRules.Salve), Of(GroupAiBandageRules.Herbal),
            Of(GroupAiBandageRules.Heavy), Of(GroupAiBandageRules.Light), Of(GroupAiBandageRules.AidKit));
    }

    private static string Order(UnitEntity unit, IInMapDataSupplier inMap, ItemHolder holder, string skillKey)
    {
        if (holder == null) return "failed:holder";
        if (!CoreGame.TryMapOfUnit(unit, out var map)) return "failed:map";
        var handler = CoreGame.TickHandler(map);
        if (handler == null) return "failed:handler";
        var skill = CombatDataManager.Instance?.GetActiveSkillData(skillKey);
        if (skill == null) return "failed:skill";
        var item = ItemOf(inMap, map, holder);
        if (item == null) return "failed:item";
        Enqueue(handler, unit.Cast<IEntity>(), skill, item, true);
        return null;
    }

    internal static string OrderOnSelf(UnitEntity unit, ItemEntity item, string skillKey)
    {
        if (unit == null || item == null) return "failed:item";
        if (!CoreGame.TryMapOfUnit(unit, out var map)) return "failed:map";
        var handler = CoreGame.TickHandler(map);
        if (handler == null) return "failed:handler";
        var skill = CombatDataManager.Instance?.GetActiveSkillData(skillKey);
        if (skill == null) return "failed:skill";
        Enqueue(handler, unit.Cast<IEntity>(), skill, item, false);
        return null;
    }

    private static void Enqueue(TickFlowHandler handler, IEntity entity, ActiveSkill_Base skill, ItemEntity item, bool ownTask)
    {
        var task = new ActCombatBehaviourTask(skill, EntityTargetSelector.Self().Cast<ICombatTargetSelector>(), item, entity);
        BandageOtherWatch.OnAim(entity.TryCast<UnitEntity>(), skill.Key, item.Key);
        if (ownTask) own.Add(task.Pointer, entity.Guid.ToString(), GameClock.Now);
        handler.EnqueueEvent(new DirectOrderRequested(entity, task.Cast<TaskBase>()).Cast<IEventData>());
        handler.EnqueueEvent(new ForceTickCombatBehaviour(entity).Cast<IEventData>());
    }

    // The bag item as the game finds it (PlayerControlEventHandler.OnEvent(UseItemRequested)): the map's entities first, then
    // the entity container behind the map data (InMapDataInterface._entityContainer). InMap.GetEntity alone finds no bag item.
    private static ItemEntity ItemOf(IInMapDataSupplier inMap, MapType map, ItemHolder holder)
    {
        var item = inMap?.GetEntity(holder.Guid)?.TryCast<ItemEntity>();
        if (item != null) return item;
        var container = inMap?.TryCast<InMapDataInterface>()?._entityContainer;
        return container?.GetEntityOnMap<ItemEntity>(map, holder.Guid);
    }

    private static void Note(string unit, string key, string line)
    {
        if (lastLogged.TryGetValue(unit, out var last) && last == key) return;
        lastLogged[unit] = key;
        GroupAiPolicy.Log(line);
    }
}
