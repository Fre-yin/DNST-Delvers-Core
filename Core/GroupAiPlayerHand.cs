#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using AffectTarget = global::Refactor.Combat.AffectTarget;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using IMoveTask = global::Refactor.Task.IMoveTask;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using IMoveTask = Il2CppRefactor.Task.IMoveTask;
#endif

namespace DungeonSettlersDelvers.Core;

// A member the player steers right now (GroupAiPlayerHandRules): the one place that asks it, before the group AI's choice of a skill
// and of a target, its dodge, its walks and its holds. The game's choice of an automatic skill stays (an area skill on
// comrades waits, GroupAiLedArea), or the player's priority place that is ready; an attack goes at the enemy the player ordered while it lives. The other members go on as always.
internal static class GroupAiPlayerHand
{
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Skill, string By)> chosen = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lastLogged.Clear();
        chosen.Clear();
    }

    internal static bool Steers(UnitEntity unit)
        => unit != null && unit.Faction == FactionType.Player && Steers(unit.Guid.ToString());

    private static bool Steers(string guid) => GroupAiStance.PlayerQuiet(guid) && !GroupAiExcluded.Has(guid);

    internal static bool MayWalk(UnitEntity unit, string reason)
        => GroupAiPlayerHandRules.MayWalk(Steers(unit), !string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>())), reason);

    // The cells a member the player steers comes through within the next second, by its order and by the enemy it attacks; none for one that
    // stands and strikes or cannot move.
    internal static List<(int X, int Y)> CellsSoon(UnitEntity unit, IInMapDataSupplier inMap)
    {
        var cells = new List<(int X, int Y)>();
        if (inMap == null || GroupAiMoveWatch.IsHeld(unit)) return cells;
        var at = inMap.GetLogicalPosition(unit.Guid);
        var steps = GroupAiPlayerHandRules.StepsSoon(GroupAiPlayerAction.Speed(unit));
        if (GroupAiPlayerAction.Brain(unit)?.GetTask()?.TryCast<IMoveTask>() is { } walk)
            cells.AddRange(GroupAiPlayerHandRules.Way((at.x, at.y), (walk.TargetPosition.x, walk.TargetPosition.y), walk.InteractionRange, steps));
        var fight = CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatBehaviour();
        if (fight?.TargetEntity is not { } foe || foe.Faction == unit.Faction || foe.TryCast<UnitEntity>()?.IsDead != false) return cells;
        var skill = fight.Publisher?.TryCast<ActiveSkill_Base>()?.Key;
        var to = GroupAiFormation.NearestCell(inMap, at, foe);
        cells.AddRange(GroupAiPlayerHandRules.Way((at.x, at.y), (to.x, to.y), GroupAiLeapRules.Leaps(skill) ? 0 : GroupAiChase.SkillRange(unit, skill), steps));
        return cells;
    }

    // True when the player steers the deciding member: nothing of the group AI looks at this decision any more.
    internal static bool TakesSkill(DecidePlayerCombatBehaviour decide, ref ActiveSkill_Base result)
    {
        var owner = decide?._owner;
        if (!Steers(owner)) return false;
        var guid = owner.Guid.ToString();
        GroupAiEmptyMove.Clear();
        GroupAiPolicy.Forget(guid);
        var by = "game";
        var foeNear = GroupAiNearestEnemy.Any(owner, decide._inMapData);
        if (GroupAiPlayerHandRules.PlacesTakePart(GroupAiSettings.Enabled, GroupAiGate.Open(decide), foeNear) && GroupAiPriority.Pick(decide, owner) is { } place)
        {
            result = place;
            by = "place";
        }
        else if (GroupAiPolicy.NativeLifebloomOffGcd(decide) is { } bloom)
        {
            result = bloom;
            by = "lifebloom";
        }
        else result = GroupAiLedArea.Choose(decide, GroupAiBuildings.Castable(decide, GroupAiPolicy.AutoBloom(decide, result)));
        chosen[guid] = (result?.Key, by);
        return true;
    }

    // The same for the target of that skill.
    internal static bool TakesTarget(DecidePlayerCombatBehaviour decide, ActiveSkill_Base skill, ref IEntity result)
    {
        var owner = decide?._owner;
        if (!Steers(owner)) return false;
        var guid = owner.Guid.ToString();
        if (GroupAiPolicy.NativeOffGcdTarget(guid, skill) is { } planned) result = planned;
        var onFoes = skill?.AffectTarget is AffectTarget.SingleHostile or AffectTarget.MultipleHostile && !GroupAiRoles.OnItself(skill.Key);
        var foe = onFoes && GroupAiChase.HasOrder(CoreGame.GuidOf(owner)) ? GroupAiChase.OrderedFoe(GroupAiPolicy.SituationFor(decide), GroupAiChase.SkillRange(owner, skill.Key)) : null;
        if (onFoes && GroupAiChase.OrderedBuilding(owner, GroupAiChase.SkillRange(owner, skill.Key)) is { } building) result = building;
        else if (GroupAiPlayerHandRules.AutoTarget(onFoes, foe?.Guid) != null)
        {
            result = foe.Unit.Cast<IEntity>();
            if (GroupAiSettings.Enabled) GroupAiFightStart.NoteTarget(owner, result);
        }
        Note(guid, skill?.Key, result?.Guid.ToString());
        return true;
    }

    // Once per change of a member's automatic skill or target.
    private static void Note(string guid, string skill, string target)
    {
        var by = chosen.TryGetValue(guid, out var choice) && choice.Skill == skill ? choice.By : "game";
        var key = skill + "|" + by + "|" + target;
        if (lastLogged.TryGetValue(guid, out var last) && last == key) return;
        lastLogged[guid] = key;
        GroupAiPolicy.Log(GroupAiPlayerHandRules.Line(guid, skill, by, target, CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0));
    }
}
