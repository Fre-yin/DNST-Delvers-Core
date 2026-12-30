#if BEPINEX
using DamageProperty = global::Refactor.Combat.DamageProperty;
using Execution = global::Refactor.Combat.Execution;
using IExecutionData = global::Refactor.Combat.IExecutionData;
#else
using DamageProperty = Il2CppRefactor.Combat.DamageProperty;
using Execution = Il2CppRefactor.Combat.Execution;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
#endif

namespace DungeonSettlersDelvers.Core;

// A character of the player that has a skill, for what the skill does all the time. Since API 1.21.0.
public sealed class DelversSkillUpkeep
{
    internal DelversSkillUpkeep(string skill, IEntity unit, float seconds, float health, float maxHealth)
    {
        Skill = skill;
        Unit = unit;
        Seconds = seconds;
        Health = health;
        MaxHealth = maxHealth;
    }

    public string Skill { get; }
    public IEntity Unit { get; }
    // The seconds of the game's clock since the last report: more than one at a higher speed.
    public float Seconds { get; }
    // Head and body together.
    public float Health { get; }
    public float MaxHealth { get; }
}

public static partial class DelversCoreRuntime
{
    internal static readonly SkillHitRegistry SkillUpkeeps = CoreRegistries.Track(new SkillHitRegistry());

    // Reports about once a second of real time every living character of the player, on any map, that has one of the skills; never
    // while the game stands still. Dispose the lease to end it. Since API 1.21.0.
    public static IDisposable RegisterSkillUpkeep(string packId, IEnumerable<string> skills, Action<DelversSkillUpkeep> handler)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return SkillUpkeeps.Register(packId, skills, handler);
        }
    }

    // A step that heals the unit by an amount, with everything the game and Core do to a heal. Since API 1.21.0.
    public static IExecutionData HealStep(IEntity unit, float amount)
        => Execution.Heal(unit, DataValue.FixedValue(amount), DamageProperty.None);
}

internal static class SkillUpkeepClock
{
    private static float last = -1f;

    internal static void ResetLifecycle() => last = -1f;

    // Once a real second from Core's clock.
    internal static void Tick()
    {
        var entries = DelversCoreRuntime.SkillUpkeeps.All;
        var now = GameClock.Now;
        var seconds = last < 0f || now < last ? 0f : now - last;
        last = now;
        if (entries.Length == 0 || !(seconds > 0f)) return;
        foreach (var map in new[] { MapType.Base, MapType.Dungeon })
            foreach (var unit in CoreGame.PlayerUnits(map, false))
                Report(entries, unit, seconds);
    }

    private static void Report(PackHandlerRegistry.Entry[] entries, UnitEntity unit, float seconds)
    {
        var skills = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>());
        if (skills == null) return;
        foreach (var entry in entries)
            foreach (var skill in entry.Skills)
            {
                if (!skills.HasSkill(skill)) continue;
                var health = CoreGame.Stat(unit, StatType.HealthHead) + CoreGame.Stat(unit, StatType.HealthBody);
                PackHandlerRegistry.Run(entry, new DelversSkillUpkeep(skill, unit.Cast<IEntity>(), seconds, health, CoreGame.Stat(unit, StatType.MaxHealthTotal)), Failed);
            }
    }

    private static void Failed(PackHandlerRegistry.Entry entry, Exception ex) => DelversHost.Error($"CORE_SKILL_UPKEEP_FAILED pack={entry.Pack}: {ex}");
}
