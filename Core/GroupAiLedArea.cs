using UnityEngine;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using CombatUtility = global::Refactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using ValidTargetCondition = global::Refactor.Combat.ValidTargetCondition;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using CombatUtility = Il2CppRefactor.Combat.CombatUtility;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using ValidTargetCondition = Il2CppRefactor.Combat.ValidTargetCondition;
#endif

namespace DungeonSettlersDelvers.Core;

// The automatic area skill of a member the player leads, by an order or by "wait for orders", while the group AI is on. The game chooses
// for it, and a skill that can hit the own side waits as it does for the others: the comrades step out for up to two seconds, then the
// next free skill comes and this one rests. Nothing else of the member is touched. A skill the player clicks never passes here: the game
// carries it out as an order and asks for no choice.
internal static class GroupAiLedArea
{
    private static readonly Dictionary<string, float> lay = new(StringComparer.Ordinal);
    private const int LookEveryTicks = 10;
    private static int ticks;

    internal static void Reset() => lay.Clear();

    internal static bool Leads(UnitEntity unit)
        => unit != null && unit.Faction == FactionType.Player && GroupAiPlayerHandRules.Leads(GroupAiPlayerHand.Steers(unit), GroupAiGate.OpenFor(unit));

    // The game's choice, or what comes instead of an area skill that has to wait.
    internal static ActiveSkill_Base Choose(DecidePlayerCombatBehaviour decide, ActiveSkill_Base choice)
    {
        if (!GroupAiSettings.Enabled || !HitsOwn(choice)) return choice;
        var owner = decide._owner;
        var guid = owner.Guid.ToString();
        var slots = decide._quickSlotViewer?.GetAll(owner.Guid);
        var first = 0;
        while (slots != null && first < slots.Length && slots[first] != choice.Key) first++;
        if (slots == null || first == slots.Length) return choice;
        GroupAiSituation s = null;
        for (var i = first; i < slots.Length; i++)
        {
            var skill = i == first ? choice : Free(decide, slots[i]);
            if (skill == null) continue;
            if (!HitsOwn(skill)) return skill;
            if (GroupAiPolicy.RestsAfterBlock(guid, skill.Key)) continue;
            s ??= GroupAiSituation.Build(decide, withSlots: false);
            var phase = GroupAiPolicy.CheckLed(s, skill, out var goesOn);
            if (phase == GroupAiRules.AreaPhase.Cast) return skill;
            var waits = phase == GroupAiRules.AreaPhase.Wait;
            if (!waits || !goesOn) Note(owner, skill.Key, waits ? "wait" : "blocked", s.InWay.ConvertAll(ally => ally.Unit));
            // While it waits the member strikes, as the others do.
            if (waits) break;
        }
        return CombatDataManager.Instance?.GetActiveSkillData(decide._skillReader.GetBasicAttackSkill()) ?? choice;
    }

    private static bool HitsOwn(ActiveSkill_Base skill)
        => skill != null && !skill.IsBasicAttackSkill && GroupAiRoles.Sheet(skill.Key) is { } data && GroupAiRules.CanHitAllies((int)data.AffectTarget);

    // The next skill on the bar after this one that the game itself would take now, null for none.
    internal static ActiveSkill_Base NextFree(DecidePlayerCombatBehaviour decide, IReadOnlyList<string> slots, string after)
    {
        var passed = false;
        foreach (var key in slots)
        {
            if (passed && key != after && Free(decide, key) is { } skill) return skill;
            passed |= key == after;
        }
        return null;
    }

    // The skill of a slot when the game itself would take it now, by the same questions in the same order; null when it would not.
    private static ActiveSkill_Base Free(DecidePlayerCombatBehaviour decide, string key)
    {
        if (string.IsNullOrEmpty(key) || GroupAiSituation.NativeStateOf(decide, decide._owner, key) != "free") return null;
        var data = GroupAiRoles.Sheet(key);
        var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
        if (data == null || skill == null || decide.IsEnergyCondition(data) || GroupAiBuildings.NoRoom(decide, skill)) return null;
        // Lifebloom only for somebody hurt enough.
        if (key == LifebloomRules.SkillKey && GroupAiPolicy.GameChooses(decide._owner)) return GroupAiPolicy.PlanBloom(decide, place: false) ? skill : null;
        if (data.AffectTarget == AffectTarget.Self) return skill;
        var owner = decide._owner.Cast<IEntity>();
        if (data.AffectTarget >= AffectTarget.SingleAlly && ValidTargetCondition.GetRequiredTargetEntityKey(key) != null)
            return decide.GetSpecificTarget(skill) != null ? skill : null;
        var nearest = data.AffectTarget < AffectTarget.SingleAlly ? CombatUtility.GetClosestSingleEnemy(owner, decide._inMapData) : CombatUtility.GetClosestSingleAlly(owner, decide._inMapData);
        return nearest != null && decide.IsInRange(owner, nearest, skill.GetRange(owner)) ? skill : null;
    }

    // One line at the beginning of a hold and one when the skill is left out: who is in the area and why each does not simply step out of it.
    internal static void Note(UnitEntity owner, string skill, string result, List<UnitEntity> inside)
    {
        var who = string.Join(",", inside.ConvertAll(unit => unit.Guid.ToString() + ":" + WhyInside(unit)));
        GroupAiPolicy.Log(GroupAiPlayerHandRules.HoldLine(owner.Guid.ToString(), skill, result, who, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }

    private static string WhyInside(UnitEntity unit)
    {
        var guid = unit.Guid.ToString();
        return GroupAiPlayerHandRules.WhyInside(GroupAiBandits.IsDowned(unit), lay.TryGetValue(guid, out var at) && !GameClock.Elapsed(at, GroupAiPlayerHandRules.GetsUpSeconds),
            GroupAiMoveWatch.IsStunned(unit), GroupAiMoveWatch.IsHeld(unit), SkillUnderWay.RunsThrough(unit, out _) != null, Leads(unit));
    }

    // A few times a second with the group AI on: who lies.
    internal static void OnGameTick()
    {
        if (!GroupAiSettings.Enabled || ++ticks % LookEveryTicks != 0) return;
        foreach (var unit in CoreGame.PlayerUnits(false))
            if (GroupAiBandits.IsDowned(unit)) lay[unit.Guid.ToString()] = GameClock.Now;
    }
}
