#if BEPINEX
using ActCombatBehaviourTask = global::Refactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
#else
using ActCombatBehaviourTask = Il2CppRefactor.Task.ActCombatBehaviourTask;
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
#endif

namespace DungeonSettlersDelvers.Core;

// The game carries an attack out as it was chosen, the walk to its target included. When the role goes for another enemy before the member
// has got there, the walk would lead it away from that one. It ends then, and the member's next choice turns to its own enemy (Retarget).
internal static partial class GroupAiRoleMoves
{
    // The enemy each member's walk was ended for last, and when. UnderWay: only the feet were stopped, the chosen attack stays and the game
    // walks on, so that walk ends once more at its next step.
    private static readonly Dictionary<Guid, (Guid Foe, float At, bool UnderWay)> endedWalks = new();

    // At the game's step toward the target of the chosen skill: whether it ends here.
    internal static bool EndsStrayWalk(UnitEntity owner)
    {
        if (roamFoe.Count == 0 || owner == null || !StraysFrom(owner, underWay: false, out var target, out var foe, out var resumed)) return false;
        NoteEnded(owner, target, foe, resumed ? "resumed" : "start");
        return true;
    }

    // The same for a walk under way, as soon as the role has chosen. A skill that has begun goes on.
    private static void EndWalkUnderWay(UnitEntity unit)
    {
        var brain = GroupAiPlayerAction.Brain(unit);
        if (brain?.GetTask()?.TryCast<ActCombatBehaviourTask>() == null || brain.HasActiveExecution() || !StraysFrom(unit, underWay: true, out var target, out var foe, out _)) return;
        NoteEnded(unit, target, foe, "under-way");
        brain.InterruptActions(false, false, true);
    }

    // Core ended the member's walk (GroupAiHoldRules): the next one waits for nothing.
    internal static void WalkEnded(Guid unit) => roamOrderAt.Remove(unit);

    private static bool StraysFrom(UnitEntity owner, bool underWay, out UnitEntity target, out Guid foe, out bool resumed)
    {
        resumed = false;
        target = null;
        var guid = CoreGame.GuidOf(owner);
        if (!roamFoe.TryGetValue(guid, out foe) || owner.Faction != FactionType.Player) return false;
        var info = CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>());
        var chosen = info?.GetCombatBehaviour();
        target = chosen?.TargetEntity?.TryCast<UnitEntity>();
        if (target == null || target.IsDead || chosen.Publisher?.TryCast<ActiveSkill_Base>() is not { } skill) return false;
        var to = target.Cast<IEntity>();
        var free = !GroupAiExcluded.Has(owner.Guid.ToString()) && GroupAiGate.OpenFor(owner) && info.GetForceAttackTarget() == null
            && !GroupAiPlayerHand.Steers(owner) && GroupAiPlayerAction.Brain(owner)?.HasInputTask() == false;
        var known = endedWalks.TryGetValue(guid, out var last) && last.Foe == foe;
        resumed = known && last.UnderWay && !underWay && !GameClockRules.Elapsed(GameClock.Now, last.At, GroupAiFormationRules.ReorderSeconds);
        return GroupAiGridTargetRules.EndsWalk(free, !OutOfSkill(owner, to, skill), () => !GroupAiSeedStay.Staying(owner) && Turned(owner, to, skill) != null,
            GameClock.Now, known ? last.At : null, resumed);
    }

    private static void NoteEnded(UnitEntity owner, UnitEntity target, Guid foe, string step)
    {
        var guid = CoreGame.GuidOf(owner);
        endedWalks[guid] = (foe, GameClock.Now, step == "under-way");
        GroupAiPolicy.Log(GroupAiGridTargetRules.EndedLine(guid.ToString("D"), foe.ToString("D"), target.Guid.ToString(), step, Tick()));
    }
}
