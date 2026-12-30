#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DamageExecutionData = global::Refactor.Combat.DamageExecutionData;
using DamageExecutionLog = global::Refactor.Combat.DamageExecutionLog;
using IExecutionData = global::Refactor.Combat.IExecutionData;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DamageExecutionData = Il2CppRefactor.Combat.DamageExecutionData;
using DamageExecutionLog = Il2CppRefactor.Combat.DamageExecutionLog;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiPartyHits
{
    internal const float WindowSeconds = 2f;
    private static readonly Dictionary<string, List<(string Attacker, float At)>> hits = new(StringComparer.Ordinal);

    internal static void Reset() => hits.Clear();

    internal static void OnDamage(IExecutionData data)
    {
        if (data == null || (!GroupAiSettings.Enabled && !GroupAiFormation.Active)) return;
        var damage = data.TryCast<DamageExecutionData>();
        var target = damage?.Target?.TryCast<UnitEntity>();
        if (target != null && target.Faction == FactionType.Enemy) GroupAiRoleMoves.OnStrike(damage.User?.TryCast<UnitEntity>(), target);
        if (target == null || target.Faction != FactionType.Player) return;
        var attacker = damage.User?.TryCast<UnitEntity>();
        if (attacker != null && attacker.Faction == FactionType.Player && attacker.Guid != target.Guid) NoteOwnHit(damage, attacker, target);
        if (attacker == null || attacker.Faction != FactionType.Enemy) return;
        GroupAiFormation.OnAttacked(target);
        GroupAiKite.OnAttacked(attacker, target);
        GroupAiSleepers.OnAttacked(attacker);
        if (!GroupAiSettings.Enabled) return;
        if ((damage.GetLog()?.TryCast<DamageExecutionLog>()?.TotalDamage ?? 0f) <= 0f) return;
        var key = target.Guid.ToString();
        var now = GameClock.Now;
        if (!hits.TryGetValue(key, out var list)) hits[key] = list = new List<(string Attacker, float At)>();
        list.RemoveAll(hit => hit.At > now || now - hit.At > WindowSeconds);
        list.Add((attacker.Guid.ToString(), now));
    }

    // A skill of a party member that hurt another one: CORE_AI_OWN_HIT once per hit, with the health left.
    private static void NoteOwnHit(DamageExecutionData damage, UnitEntity attacker, UnitEntity target)
    {
        var skill = damage.BaseExecution?.Context?.Publisher?.TryCast<ActiveSkill_Base>();
        var dealt = damage.GetLog()?.TryCast<DamageExecutionLog>()?.TotalDamage ?? 0f;
        if (skill == null || dealt <= 0f) return;
        var at = CoreGame.Position(target);
        GroupAiPolicy.Log(FormattableString.Invariant(
            $"CORE_AI_OWN_HIT unit={attacker.Guid} skill={GroupAiRules.Short(skill.Key)} target={target.Guid} at={at.x},{at.y} damage={dealt:0.#} hp={GroupAiSituation.ShareOf(target):0.00} tick={CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0}"));
    }

    internal static bool HitWithin(string unit, string enemy)
    {
        if (unit == null || enemy == null || !hits.TryGetValue(unit, out var list)) return false;
        var now = GameClock.Now;
        foreach (var (attacker, at) in list)
            if (attacker == enemy && GroupAiRules.RecentHit(now, at, WindowSeconds)) return true;
        return false;
    }
}
