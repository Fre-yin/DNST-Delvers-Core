#if BEPINEX
using AttackType = global::Refactor.Combat.AttackType;
#else
using AttackType = Il2CppRefactor.Combat.AttackType;
#endif
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// How far a member reaches with a skill: the range of the game's table as the game itself changes it (Close Aim shortens a ranged basic
// attack), then the bonus of Falcon Eyes. The group AI and the formation ask nowhere else, else they send a member to a cell it does not
// strike from, or hold it back where it would. Only a ranged basic attack and the skills of a bow can differ, so everything else and
// everybody who is no player unit takes the range of the table at once.
internal static class GroupAiSkillRange
{
    private static readonly Dictionary<string, bool> varies = new(StringComparer.Ordinal);
    // Asked many times within one tick, and the answer may change with the next one, as another weapon is put on.
    private static readonly Dictionary<(Guid Unit, string Skill), int> known = new();
    private static float knownAt = float.NaN;
    private static int knownFrame = -1;

    internal static void Reset()
    {
        varies.Clear();
        known.Clear();
    }

    internal static int Of(UnitEntity unit, string key)
    {
        var data = GroupAiRoles.Sheet(key);
        if (data == null) return 1;
        if (unit == null || unit.Faction != FactionType.Player || !Varies(key, data)) return data.Range;
        var now = GameClock.Now;
        var frame = Time.frameCount;
        if (now != knownAt || frame != knownFrame)
        {
            known.Clear();
            knownAt = now;
            knownFrame = frame;
        }
        var id = (CoreGame.GuidOf(unit), key);
        if (known.TryGetValue(id, out var range)) return range;
        var owner = unit.Cast<IEntity>();
        range = FalconEyes.Calculator.GetAdjustedRange(data, owner);
        // The arrow rain keeps the range of the table: its cells are chosen by the enemies there.
        if (key != GroupAiRules.RainSkill) range = FalconEyes.ExtendedRange(owner, data, range);
        return known[id] = range;
    }

    private static bool Varies(string key, SkillTableData data)
    {
        if (varies.TryGetValue(key, out var answer)) return answer;
        return varies[key] = (data.IsBasicAttackSkill && data.HitType == AttackType.Ranged)
            || BossEffectRules.FalconSkill(key, data.IsBasicAttackSkill, data.RequiredEquipment, (int)data.DamageType != 0, shot => GroupAiRoles.Sheet(shot)?.IsBasicAttackSkill == true);
    }
}
