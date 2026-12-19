#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
using AffectTarget = global::Refactor.Combat.AffectTarget;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiPriority
{
    private static readonly Dictionary<string, string> lastLogged = new(StringComparer.Ordinal);
    private static readonly HashSet<string> noreachLogged = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        lastLogged.Clear();
        noreachLogged.Clear();
    }

    internal static bool Applies => CoreSettings.TacticalEnabled;

    internal static ActiveSkill_Base Pick(DecidePlayerCombatBehaviour decide, UnitEntity owner, bool emergency = false)
    {
        if (decide == null || owner == null || !Applies) return null;
        if (CoreGame.Component<EntityInfoComponent>(owner.Cast<IEntity>())?.IsBehaviourOption(BehaviourOption.AutoAttack) == false) return null;
        var guid = CoreGame.GuidOf(owner);
        if (!TacticalFormation.AllPriorityCasts().TryGetValue(guid, out var places)) return null;
        var unit = guid.ToString("D");
        List<string> learned = null;
        foreach (var place in GroupAiPriorityRules.Order(places, emergency))
        {
            var key = places[place];
            learned ??= TacticalFormation.ActiveSkills(owner);
            var result = !learned.Contains(key) ? "notlearned"
                : !TacticalFormation.CastTakesPart(owner, key) ? "autooff"
                : (GroupAiFormation.Holds(owner) && !InReach(owner, key)) || GroupAiChase.SkillRefused(unit, key) ? "noreach"
                : GroupAiSituation.NativeStateOf(decide, owner, key);
            var ready = result == "free";
            Note(unit, place, key, ready ? "cast" : result, emergency);
            if (!ready) continue;
            var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
            if (skill != null) return skill;
        }
        return null;
    }

    internal static void MarkOutOfReach(GroupAiSituation s)
    {
        if (s?.Owner == null || !GroupAiFormation.Holds(s.Owner)) return;
        foreach (var slot in s.Slots)
        {
            if (!slot.Free || slot.Data?.AffectTarget is not (AffectTarget.SingleHostile or AffectTarget.MultipleHostile)) continue;
            var key = s.Guid + "|" + slot.Key;
            if (InReach(s.Owner, slot.Key))
            {
                noreachLogged.Remove(key);
                continue;
            }
            slot.State = "noreach";
            if (noreachLogged.Add(key)) GroupAiPolicy.Log($"CORE_AI_FORMATION_NOREACH unit={s.Guid} skill={slot.Key}");
        }
    }

    private static bool InReach(UnitEntity owner, string key)
    {
        var data = DataSheetManager.Instance?.GetSkillData(key);
        return data?.TargetType == TargetType.SelfTarget || GroupAiFormation.FoeInReach(owner, data?.Range ?? 1);
    }

    private static void Note(string unit, int place, string skill, string result, bool emergency)
    {
        var key = unit + "|" + place.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (lastLogged.TryGetValue(key, out var last) && last == result) return;
        lastLogged[key] = result;
        GroupAiPolicy.Log(GroupAiPriorityRules.Line(unit, place, skill, result, emergency));
    }
}
