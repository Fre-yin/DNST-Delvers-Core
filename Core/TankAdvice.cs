#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using AttackType = global::Refactor.Combat.AttackType;
using DamageType = global::Refactor.Combat.DamageType;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using AttackType = Il2CppRefactor.Combat.AttackType;
using DamageType = Il2CppRefactor.Combat.DamageType;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;

// When a tank uses what a mod advises: before everything else of its role, after its taunt for an attacked member, or as its own
// attack. Since API 1.23.0.
public enum DelversTankOrderRank
{
    First,
    Rescue,
    Attack
}

// A skill a mod wants the tank to use now. Since API 1.23.0.
public sealed class DelversTankOrder
{
    public string Skill { get; set; }
    // Null for a skill on the tank itself.
    public IEntity Target { get; set; }
    public DelversTankOrderRank Rank { get; set; } = DelversTankOrderRank.Attack;
    // A short word for the log.
    public string Reason { get; set; }
    // An order of the rank Attack that takes several enemies off other members at once. A member with the role tank and no taunt ready
    // then neither walks to one of them nor strikes one first. Since API 1.37.0.
    public bool TurnsSeveral { get; set; }
}

// Another member of the party as the tank sees it. Since API 1.23.0.
public sealed class DelversTankMember
{
    public IEntity Unit { get; internal set; }
    public string Id { get; internal set; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    // Health left, from 0 to 1.
    public float HealthShare { get; internal set; }
}

// An enemy as the tank sees it. Since API 1.23.0.
public sealed class DelversTankFoe
{
    public IEntity Unit { get; internal set; }
    public string Id { get; internal set; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    public int Distance { get; internal set; }
    // Whom it attacks; null for none.
    public string TargetId { get; internal set; }
    // Whether it takes part in the fight already.
    public bool Fights { get; internal set; }
    public bool IsHealer { get; internal set; }
    // Whether it fights from afar: not one that only flees, charges or throws now and then and else strikes the next cell.
    public bool IsRanged { get; internal set; }
    // Whether its basic attack is magic.
    public bool IsCaster { get; internal set; }
    // Whether it uses a skill other than its basic attack that can still be stopped.
    public bool IsCasting { get; internal set; }
    public float Health { get; internal set; }
    public float MaxHealth { get; internal set; }
    // The share of physical damage it takes, by its resistance and its bonus to damage taken; above 1 when it takes more. Since API 1.33.0.
    public float PhysicalDamageTaken { get; internal set; }
}

// What a tank decides on. Since API 1.23.0.
public sealed class DelversTankView
{
    private readonly GroupAiSituation situation;

    internal DelversTankView(GroupAiSituation situation) => this.situation = situation;

    public DelversTankMember Tank { get; internal set; }
    public float Strength { get; internal set; }
    public bool InFight { get; internal set; }
    // The unit has the role damage and is no tank: only an order of the rank Attack on FocusId counts. Since API 1.27.0.
    public bool IsDamageDealer { get; internal set; }
    // The enemy the role damage attacks now. For a tank with an order of the player the enemy it goes for, the only one its skills may be
    // aimed at then; null without an order. Since API 1.27.0.
    public string FocusId { get; internal set; }
    // The enemy the player ordered while the tank does not get to it and FocusId is the one it strikes meanwhile: a skill that reaches it
    // goes there first. Null otherwise. Since API 1.31.0.
    public string OrderedId { get; internal set; }
    // For a member with the role tank in the formation: an enemy on a member with the role damage or support that the tank gets to neither
    // on foot nor with a taunt, once it has turned every attacker it does get to. A skill that reaches it may fetch it. Null otherwise.
    // Since API 1.36.0.
    public string UnreachedId { get; internal set; }
    public IInMapDataSupplier Map => situation.InMap;
    // The others, the tank left out.
    public IReadOnlyList<DelversTankMember> Members { get; internal set; }
    public IReadOnlyList<DelversTankFoe> Foes { get; internal set; }

    // Whether the skill is in the tank's bar and could be used on the target now, its reach left out. The player's switch for automatic use counts
    // unless the mod has a switch of its own for the skill. Never a skill that was refused just now or, for a unit that keeps its place in the
    // formation, one that reaches no enemy from there. For a tank with an order of the player Core may refuse the skills on the tank itself.
    public bool CanUse(string skill, IEntity target = null, bool ownSwitch = false) => TankAdvice.CanUse(situation, skill, target, ownSwitch);

    // Whether the skill is in the tank's bar and its automatic use is on, also while it cannot be used now. Since API 1.30.0.
    public bool IsAutomatic(string skill) => situation.Find(skill) != null && situation.Decide._skillReader.IsSkillAutoUse(skill);
}

public static partial class DelversCoreRuntime
{
    internal static readonly SkillHitRegistry TankAdvisors = CoreRegistries.Track(new SkillHitRegistry());

    // Leaves the choice of these skills to the mod whenever Core decides for a tank: a member with the role tank in the tactical
    // formation, and with the group AI also one without a role whose kit is a shield's. Core itself then uses them for nobody. The
    // advisor returns null for none. Since API 1.23.0. Since API 1.27.0 it is also asked for a member with the role damage that has
    // one of these skills for an enemy in the next cell in its bar (IsDamageDealer).
    public static IDisposable RegisterTankSkills(string packId, IEnumerable<string> skills, Func<DelversTankView, DelversTankOrder> advisor)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return TankAdvisors.Register(packId, skills, advisor);
        }
    }

    internal static readonly PackHandlerRegistry BasicTaunts = CoreRegistries.Track(new PackHandlerRegistry());

    // Tells Core that the basic attack of a unit taunts whom it hits as long as the handler says so. A member with the role tank that has no
    // other taunt then strikes the attacker it stepped in next to. Dispose the lease to end it. Since API 1.36.0.
    public static IDisposable RegisterBasicTaunt(string packId, Func<IEntity, bool> taunts)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return BasicTaunts.Register(packId, taunts);
        }
    }

    internal static readonly SkillHitRegistry TauntSkills = CoreRegistries.Track(new SkillHitRegistry());

    // Names the skills of the mod that take an enemy on their user. Of several tanks in a fight the one with the most taunts in its bar goes first.
    // Since API 1.41.0.
    public static IDisposable RegisterTauntSkills(string packId, IEnumerable<string> skills)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return TauntSkills.Register(packId, skills, packId);
        }
    }

    // A skill of the mod landed and more on the same enemy are to follow: for so many seconds a member with the role damage stays on it, and
    // no add comes before a boss. An order of the player, a forced target, or an enemy that is dead or out of reach ends it at once;
    // while the player steers the member it is only remembered, unless the player ordered it at another enemy. Since API 1.28.0.
    public static void FinishOnTarget(IEntity unit, IEntity target, float seconds)
    {
        if (unit == null || target == null || unit.Faction != FactionType.Player || target.Faction == unit.Faction || float.IsNaN(seconds) || seconds <= 0f) return;
        var id = unit.Guid.ToString();
        var ordered = GroupAiChase.OrderedTarget(unit.TryCast<UnitEntity>())?.Guid.ToString();
        if (StrikeTargetRules.Begins(GroupAiStance.PlayerQuiet(id), ordered, target.Guid.ToString())) StrikeTarget.Finish(id, target, seconds);
    }

    // What was to follow is done: an add comes before the boss again. Since API 1.28.0.
    public static void LeaveTarget(IEntity unit)
    {
        if (unit != null) StrikeTarget.Finished(unit.Guid.ToString());
    }

    // A switch of a mod in Core's settings file, for its page in the Delvers menu. The name uses letters and digits. Since API 1.23.0.
    public static bool PackSwitch(string packId, string name, bool fallback = false) => CoreSettings.PackSwitch(packId, name, fallback);

    public static void SetPackSwitch(string packId, string name, bool on) => CoreSettings.SetPackSwitch(packId, name, on);
}

// The advice of mods for the tank, asked once in each decision, and for a member with the role damage.
internal static class TankAdvice
{
    // The tank's situation of the running decision without the group AI: the role step reads it, the step after the priority casts too.
    private static GroupAiSituation underTac;

    internal static void Reset() => underTac = null;

    // Whether a mod says that the unit's basic attack taunts whom it hits.
    internal static bool BasicTaunts(UnitEntity unit)
    {
        foreach (var entry in DelversCoreRuntime.BasicTaunts.All)
        {
            try { if (((Func<IEntity, bool>)entry.Handler)(unit.Cast<IEntity>())) return true; }
            catch (Exception ex)
            {
                if (entry.Failed) continue;
                entry.Failed = true;
                DelversHost.Error($"CORE_BASIC_TAUNT_FAILED pack={entry.Pack}: {ex}");
            }
        }
        return false;
    }

    // Whether a mod's skill takes an enemy on its user (DelversCoreRuntime.RegisterTauntSkills).
    internal static bool Taunts(string skill)
    {
        foreach (var entry in DelversCoreRuntime.TauntSkills.All) if (entry.Skills.Contains(skill)) return true;
        return false;
    }

    internal static bool Any => DelversCoreRuntime.TankAdvisors.All.Length > 0;

    internal static bool Owns(string skill)
    {
        foreach (var entry in DelversCoreRuntime.TankAdvisors.All) if (entry.Skills.Contains(skill)) return true;
        return false;
    }

    private static bool IsTank(GroupAiSituation s)
        => GroupAiRoles.PlayerOf(s.Guid) switch
        {
            TacticalRole.Tank => true,
            TacticalRole.Neutral => GroupAiSettings.Enabled && s.Role == GroupAiRole.Shield,
            _ => false
        };

    // The advised cast when it has this rank, else null.
    internal static GroupAiPolicy.Choice At(GroupAiSituation s, DelversTankOrderRank rank)
    {
        if (StrikeTarget.IsDamage(s)) return null;
        if (!s.AdviceAsked)
        {
            s.AdviceAsked = true;
            s.Advice = Any && IsTank(s) && s.Enemies.Count > 0 && !GroupAiStance.PlayerQuiet(s.Guid) ? Ask(s, GroupAiChase.Lead(s)?.Unit.Cast<IEntity>()) : null;
        }
        if (s.Advice == null || s.Advice.Rank != rank) return null;
        // Ordered at a building it takes no skill at anybody else.
        if (s.Advice.Target != null && GroupAiChase.OrderedBuilding(s.Owner) != null) return null;
        return new GroupAiPolicy.Choice { Skill = s.Advice.Skill, Target = s.Advice.Target, Rule = "tank-" + (s.Advice.Reason ?? "advice") };
    }

    // Whether the advised attack takes several enemies off other members at once (DelversTankOrder.TurnsSeveral).
    internal static bool TurnsSeveral(GroupAiSituation s) => At(s, DelversTankOrderRank.Attack) != null && s.Advice.TurnsSeveral;

    // The advised attack of a member with the role damage, on the enemy its role strikes now; it then stays on that enemy.
    internal static GroupAiPolicy.Choice ForDamage(GroupAiSituation s)
    {
        if (!Any || s.Enemies.Count == 0 || !StrikeTarget.IsDamage(s) || GroupAiStance.PlayerQuiet(s.Guid)) return null;
        var strike = s.Slots.Find(slot => Owns(slot.Key) && slot.Data is { AffectTarget: AffectTarget.SingleHostile } data && data.Range <= StrikeTargetRules.Reach);
        if (strike == null) StrikeTarget.Finished(s.Guid);
        // A second tank about to taunt an enemy off a member keeps its strikes back.
        if (GroupAiSecondTank.HoldsSkills(s.Owner)) return null;
        if (strike == null || CombatDataManager.Instance?.GetActiveSkillData(strike.Key) is not { } skill) return null;
        var focus = StrikeTarget.Choose(s, skill);
        var finishes = StrikeTarget.Finishes(s.Guid);
        var order = focus == null ? null : Ask(s, focus);
        if (order == null && finishes && !StrikeTarget.Finishes(s.Guid))
        {
            focus = StrikeTarget.Choose(s, skill);
            order = focus == null ? null : Ask(s, focus);
        }
        if (order == null || order.Rank != DelversTankOrderRank.Attack || order.Target?.Guid.ToString() != focus.Guid.ToString()) return null;
        StrikeTarget.Keep(s.Guid, focus);
        return new GroupAiPolicy.Choice { Skill = order.Skill, Target = focus, Rule = "damage-" + (order.Reason ?? "advice") };
    }

    // During the global cooldown a member that finishes strikes on an enemy asks the mod only whether more are to follow. When not, its
    // basic attacks go on to the enemy that comes next instead of waiting for the end of the cooldown.
    internal static void LookDuringCooldown(DecidePlayerCombatBehaviour decide)
    {
        var id = decide._owner.Guid.ToString();
        if (!Any || !StrikeTarget.Finishes(id) || GroupAiStance.PlayerQuiet(id)) return;
        var s = GroupAiSituation.Build(decide, withSlots: true);
        if (StrikeTarget.Kept(s) is { } target) Ask(s, target);
    }

    // The advice during the global cooldown: only this skill on this enemy counts, anything else waits for the end of it.
    internal static GroupAiPolicy.Choice Early(GroupAiSituation s, string skill, string target)
    {
        var choice = At(s, DelversTankOrderRank.First) ?? At(s, DelversTankOrderRank.Rescue) ?? At(s, DelversTankOrderRank.Attack) ?? ForDamage(s);
        if (choice == null || choice.Skill != skill || choice.Target?.Guid.ToString() != target) return null;
        return new GroupAiPolicy.Choice { Skill = skill, Target = choice.Target, Rule = choice.Rule + "-early" };
    }

    private static DelversTankOrder Ask(GroupAiSituation s, IEntity focus)
    {
        DelversTankView view = null;
        foreach (var entry in DelversCoreRuntime.TankAdvisors.All)
        {
            try
            {
                view ??= ViewOf(s, focus);
                var order = ((Func<DelversTankView, DelversTankOrder>)entry.Handler)(view);
                if (order != null && entry.Skills.Contains(order.Skill)) return order;
            }
            catch (Exception ex)
            {
                if (entry.Failed) continue;
                entry.Failed = true;
                DelversHost.Error($"CORE_TANK_ADVICE_FAILED pack={entry.Pack}: {ex}");
            }
        }
        return null;
    }

    private static DelversTankView ViewOf(GroupAiSituation s, IEntity focus)
    {
        var members = new List<DelversTankMember>();
        foreach (var ally in s.Allies) if (!ally.Unit.IsDead && string.IsNullOrEmpty(CoreGame.SummonerGuid(ally.Unit.Cast<IEntity>()))) members.Add(MemberOf(ally));
        var foes = new List<DelversTankFoe>();
        foreach (var enemy in s.Enemies) foes.Add(FoeOf(enemy));
        return new DelversTankView(s)
        {
            Tank = MemberOf(s.Self),
            Strength = CoreGame.Stat(s.Owner, StatType.Strength),
            InFight = s.State == CombatState.InCombat,
            IsDamageDealer = StrikeTarget.IsDamage(s),
            FocusId = focus?.Guid.ToString(),
            OrderedId = OrderedElsewhere(s, focus),
            UnreachedId = GroupAiCounterTank.UnreachedOf(s),
            Members = members,
            Foes = foes
        };
    }

    private static string OrderedElsewhere(GroupAiSituation s, IEntity focus)
    {
        if (focus == null || StrikeTarget.IsDamage(s)) return null;
        var ordered = GroupAiChase.Lead(s, int.MaxValue)?.Guid;
        return ordered == focus.Guid.ToString() ? null : ordered;
    }

    private static DelversTankMember MemberOf(GroupAiSituation.Figure figure)
        => new() { Unit = figure.Unit.Cast<IEntity>(), Id = figure.Guid, X = figure.Position.x, Y = figure.Position.y, HealthShare = figure.Share };

    private static DelversTankFoe FoeOf(GroupAiSituation.Figure figure)
    {
        var entity = figure.Unit.Cast<IEntity>();
        var info = CoreGame.Component<CombatInfoComponent>(entity);
        var role = GroupAiFocus.RoleOf(figure.Unit);
        var basic = GroupAiRoles.Sheet(CoreGame.Component<SkillComponent>(entity)?.GetBasicAttackSkill());
        return new DelversTankFoe
        {
            Unit = entity,
            Id = figure.Guid,
            X = figure.Position.x,
            Y = figure.Position.y,
            Distance = figure.Distance,
            TargetId = info?.GetCombatTarget()?.Guid.ToString(),
            Fights = info?.GetCombatState() == CombatState.InCombat,
            IsHealer = role == GroupAiRules.EnemyHeal,
            IsRanged = GroupAiRules.FightsFromAfar(role, basic != null && basic.HitType == AttackType.Melee),
            IsCaster = basic != null && basic.DamageType == DamageType.Magic,
            IsCasting = SkillBreak.CanBeStopped(figure.Unit),
            Health = CoreGame.Stat(figure.Unit, StatType.HealthHead) + CoreGame.Stat(figure.Unit, StatType.HealthBody),
            MaxHealth = CoreGame.Stat(figure.Unit, StatType.MaxHealthTotal),
            PhysicalDamageTaken = (float)BanditArmorRules.DamageTaken(CoreGame.Stat(figure.Unit, StatType.PhysicalResistance), CoreGame.Stat(figure.Unit, StatType.DamageTakenBonus))
        };
    }

    internal static bool CanUse(GroupAiSituation s, string skill, IEntity target, bool ownSwitch)
        => s.Find(skill) is { } slot && (target != null || GroupAiChase.HelpsInPlace(s)) && !GroupAiPriority.OutOfReach(s, slot) && !GroupAiChase.SlotRefused(s, slot)
           && GroupAiSituation.StateOf(s.Decide, s.Owner, new GroupAiSituation.Slot { Key = slot.Key, Data = slot.Data },
            target ?? s.CombatTarget, ownSwitch) == "free";

    // Core's own rules take none of these skills for anyone.
    internal static void MarkSlots(GroupAiSituation s)
    {
        if (!Any) return;
        foreach (var slot in s.Slots) if (slot.Free && Owns(slot.Key)) slot.State = "role";
    }

    internal static void NoteUnderTac(GroupAiSituation s) => underTac = s;

    // Without the group AI, after the priority casts: the advised attack, true when there is one. A tank's own pick of one of these skills
    // by the game gives way to the next skill in the bar that is ready, else to the basic attack.
    internal static bool UnderTac(DecidePlayerCombatBehaviour decide, ref ActiveSkill_Base result)
    {
        var s = underTac;
        underTac = null;
        if (s == null || !Any || s.Decide.Pointer != decide.Pointer) return false;
        var tank = IsTank(s);
        var attack = tank ? At(s, DelversTankOrderRank.Attack) : ForDamage(s);
        if (attack != null && CombatDataManager.Instance?.GetActiveSkillData(attack.Skill) is { } advised)
        {
            GroupAiPolicy.Record(s, attack);
            result = advised;
            return true;
        }
        if (tank && result != null && Owns(result.Key)) result = NextOf(s, result.Key) ?? result;
        return false;
    }

    private static ActiveSkill_Base NextOf(GroupAiSituation s, string skill)
    {
        var at = s.CombatTarget ?? s.ClosestEnemy?.Unit.Cast<IEntity>();
        var distance = at == null ? int.MaxValue : s.ReachTo(at);
        for (var i = s.Slots.FindIndex(slot => slot.Key == skill) + 1; i < s.Slots.Count; i++)
        {
            var slot = s.Slots[i];
            if (slot.Data == null || Owns(slot.Key) || (slot.Data.TargetType != TargetType.SelfTarget && !GroupAiRules.InRange(distance, slot.Data.Range))
                || GroupAiSituation.NativeStateOf(s.Decide, s.Owner, slot.Key) != "free") continue;
            if (CombatDataManager.Instance?.GetActiveSkillData(slot.Key) is { } next) return next;
        }
        return string.IsNullOrEmpty(s.BasicAttack) ? null : CombatDataManager.Instance?.GetActiveSkillData(s.BasicAttack);
    }
}
