namespace DungeonSettlersDelvers.Core;

// Whether a skill on an ally can go to its caster (GroupAiPolicy.TakesCaster), pure for the tests. The game's check of the use,
// ActiveSkill_Base.CheckForUseSkill, leaves the conditions for the target and the range out (ExecutionConditionType 1 and 5): it lets
// every target pass. Only the target condition itself, asked when the skill begins, refuses the caster.
internal static class GroupAiAllySkillRules
{
    internal const string Taken = "taken";
    internal const string Refused = "refused";
    internal const string Unasked = "unasked";

    // conditions: the types of the skill's conditions, in their order; check: the answer of one of them, by its place in the list.
    internal static string Caster(IReadOnlyList<int> conditions, int targetCondition, int refusal, Func<int, int> check)
    {
        for (var i = 0; i < conditions.Count; i++)
            if (conditions[i] == targetCondition) return check(i) == refusal ? Refused : Taken;
        return Unasked;
    }

    // A skill that gives life, chosen for its caster who misses none, stays on the other unit the game wanted it for. Shields and
    // buffs are no such skill: full life says nothing about them.
    internal static bool StaysWithGame(string skill, bool onCaster, float casterShare, bool gameHasOther)
        => onCaster && gameHasOther && casterShare >= 1f && GroupAiRules.HealSkills.Contains(skill);

    // Whether the summon belongs to somebody else: no skill on an ally goes to one, the game's own target included.
    internal static bool OfAnother(string summoner, string caster)
        => !string.IsNullOrEmpty(summoner) && !string.Equals(summoner, caster, StringComparison.OrdinalIgnoreCase);

    internal static string Line(string skill, string caster) => "CORE_AI_ALLY_SKILL skill=" + skill + " caster=" + caster;
}
