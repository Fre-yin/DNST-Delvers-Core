#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = global::Refactor.Task.DecidePlayerCombatBehaviour;
using TargetType = global::Refactor.Combat.TargetType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DecidePlayerCombatBehaviour = Il2CppRefactor.Task.DecidePlayerCombatBehaviour;
using TargetType = Il2CppRefactor.Combat.TargetType;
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

    // healer: the healer's situation with the full group AI, whose seed then goes beside a member in an emergency
    // (GroupAiPolicy.SeedFromPlace); null also when that seed went out as an order (GroupAiPolicy.SeedOrdered).
    internal static ActiveSkill_Base Pick(DecidePlayerCombatBehaviour decide, UnitEntity owner, bool emergency = false, GroupAiSituation healer = null)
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
            // Lifebloom where the game chooses the target: Core plans it, a member in reach counts and no enemy.
            var bloom = key == LifebloomRules.SkillKey && GroupAiPolicy.GameChooses(owner);
            var result = !learned.Contains(key) ? "notlearned"
                : !TacticalFormation.CastTakesPart(owner, key) ? "autooff"
                : (GroupAiFormation.Holds(owner) && !bloom && !InReach(owner, key)) || GroupAiChase.SkillRefused(unit, key) ? "noreach"
                : GroupAiSituation.NativeStateOf(decide, owner, key);
            if (healer != null && key == GroupAiHealerSeedRules.SeedSkill && GroupAiSeedCellRules.Castable(result))
            {
                var seed = GroupAiPolicy.SeedFromPlace(healer);
                if (seed == GroupAiSeedCellRules.PlaceSeed.Foe) result = "free";
                else if (seed != GroupAiSeedCellRules.PlaceSeed.AsLaid) result = seed == GroupAiSeedCellRules.PlaceSeed.Cell ? "cell" : "nocell";
            }
            // No enemy in reach the seed could go to without closing a narrow place (GroupAiPolicy.SeedHasFoe).
            if (result == "free" && key == GroupAiHealerSeedRules.SeedSkill && !GroupAiPolicy.SeedHasFoe(GroupAiPolicy.SituationFor(decide))) result = "narrow";
            if (bloom && result == "free" && !GroupAiPolicy.PlanBloom(decide, place: true)) result = "nobody";
            if (result == "free" && GroupAiBuildings.NoRoom(decide, CombatDataManager.Instance?.GetActiveSkillData(key))) result = "building";
            var ready = result == "free";
            Note(unit, place, key, ready ? "cast" : result, emergency);
            if (result == "cell") return null;
            if (!ready) continue;
            var skill = CombatDataManager.Instance?.GetActiveSkillData(key);
            if (skill != null) return skill;
        }
        return null;
    }

    // During the global cooldown: whether a skill of the player's places before this one is ready and so comes first after it.
    internal static bool WaitsForPlace(DecidePlayerCombatBehaviour decide, UnitEntity owner, string early)
    {
        if (!Applies || !TacticalFormation.AllPriorityCasts().TryGetValue(CoreGame.GuidOf(owner), out var places)) return false;
        var learned = TacticalFormation.ActiveSkills(owner);
        foreach (var place in GroupAiPriorityRules.Order(places, emergency: false))
        {
            var key = places[place];
            if (key == early) return false;
            if (!learned.Contains(key) || !TacticalFormation.CastTakesPart(owner, key)
                || (GroupAiFormation.Holds(owner) && !InReach(owner, key)) || GroupAiChase.SkillRefused(owner.Guid.ToString(), key)) continue;
            if (GroupAiSituation.NativeStateOf(decide, owner, key, afterGlobal: true) == "free") return true;
        }
        return false;
    }

    internal static void MarkOutOfReach(GroupAiSituation s)
    {
        if (s?.Owner == null || !GroupAiFormation.Holds(s.Owner)) return;
        foreach (var slot in s.Slots)
        {
            if (!slot.Free || !OnEnemies(slot)) continue;
            var key = s.Guid + "|" + slot.Key;
            if (!OutOfReach(s, slot))
            {
                noreachLogged.Remove(key);
                continue;
            }
            slot.State = "noreach";
            if (noreachLogged.Add(key)) GroupAiPolicy.Log($"CORE_AI_FORMATION_NOREACH unit={s.Guid} skill={slot.Key}");
        }
    }

    // The same question for a skill a mod advises, which is asked before the slots are marked.
    internal static bool OutOfReach(GroupAiSituation s, GroupAiSituation.Slot slot)
        => GroupAiPriorityRules.OutOfReach(GroupAiFormation.Holds(s.Owner), OnEnemies(slot), InReach(s.Owner, slot.Key));

    private static bool OnEnemies(GroupAiSituation.Slot slot) => slot.Data != null && GroupAiPriorityRules.AimsAtEnemies((int)slot.Data.AffectTarget);

    private static bool InReach(UnitEntity owner, string key)
    {
        var data = DataSheetManager.Instance?.GetSkillData(key);
        return data?.TargetType == TargetType.SelfTarget || GroupAiFormation.FoeInReach(owner, GroupAiChase.SkillRange(owner, key));
    }

    private static void Note(string unit, int place, string skill, string result, bool emergency)
    {
        var key = unit + "|" + place.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (lastLogged.TryGetValue(key, out var last) && last == result) return;
        lastLogged[key] = result;
        GroupAiPolicy.Log(GroupAiPriorityRules.Line(unit, place, skill, result, emergency));
    }
}
