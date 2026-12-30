using HarmonyLib;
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

// One strike of a skill on one target, after the game reckoned it.
public sealed class DelversSkillHit
{
    internal DelversSkillHit(string skill, IEntity user, IEntity target, DelversHitResult result, float damage)
    {
        Skill = skill;
        User = user;
        Target = target;
        Result = result;
        Damage = damage;
    }

    public string Skill { get; }
    public IEntity User { get; }
    public IEntity Target { get; }
    public DelversHitResult Result { get; }
    public float Damage { get; }
}

public static partial class DelversCoreRuntime
{
    internal static readonly SkillHitRegistry SkillHits = CoreRegistries.Track(new SkillHitRegistry());

    // Reports every damage step of the named skills, the game's own or a mod's, once per target, a missed or blocked one too. The
    // handler runs right after the step and before the skill's next one is asked for. Bleeding, poison and burning are no strikes
    // and are not reported. Dispose the lease to end it. Since API 1.18.0.
    public static IDisposable RegisterSkillHits(string packId, IEnumerable<string> skills, Action<DelversSkillHit> handler)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return SkillHits.Register(packId, skills, handler);
        }
    }

    internal static readonly PackHandlerRegistry BasicAttackHits = CoreRegistries.Track(new PackHandlerRegistry());

    // The same report for every basic attack of any unit, whatever weapon it comes from. Since API 1.20.0.
    public static IDisposable RegisterBasicAttackHits(string packId, Action<DelversSkillHit> handler)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return BasicAttackHits.Register(packId, handler);
        }
    }
}

[HarmonyPatch(typeof(TickEvent), "CallOnAfterProcess")]
internal static class SkillHitPatch
{
    private static bool failed;

    private static void Postfix(IExecutionData data)
    {
        if (DelversCoreRuntime.SkillHits.All.Length == 0 && DelversCoreRuntime.BasicAttackHits.All.Length == 0) return;
        try { Report(data); }
        catch (Exception ex)
        {
            if (failed) return;
            failed = true;
            DelversHost.Error("CORE_SKILL_HIT_FAILED: " + ex);
        }
    }

    private static void Report(IExecutionData data)
    {
        var damage = data?.TryCast<DamageExecutionData>();
        var skill = damage?.BaseExecution?.Context?.Publisher?.TryCast<ActiveSkill_Base>();
        if (skill == null) return;
        var key = skill.Key;
        var handlers = new List<PackHandlerRegistry.Entry>();
        foreach (var entry in DelversCoreRuntime.SkillHits.All) if (entry.Skills.Contains(key)) handlers.Add(entry);
        if (DelversCoreRuntime.BasicAttackHits.All.Length > 0 && skill.IsBasicAttackSkill) handlers.AddRange(DelversCoreRuntime.BasicAttackHits.All);
        var hit = handlers.Count == 0 ? null : Read(key, damage);
        if (hit == null) return;
        foreach (var entry in handlers) PackHandlerRegistry.Run(entry, hit, HandlerFailed);
    }

    private static void HandlerFailed(PackHandlerRegistry.Entry entry, Exception ex)
        => DelversHost.Error($"CORE_SKILL_HIT_HANDLER_FAILED pack={entry.Pack}: {ex}");

    private static DelversSkillHit Read(string skill, DamageExecutionData damage)
    {
        var log = damage.GetLog()?.TryCast<DamageExecutionLog>();
        var result = log == null ? null : SkillHitRules.ResultOf((int)log.ResultType, (int)log.RecordReason);
        return result == null || damage.Target == null ? null : new DelversSkillHit(skill, damage.User, damage.Target, result.Value, log.TotalDamage);
    }
}
