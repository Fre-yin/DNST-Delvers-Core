#if BEPINEX
using DamageProperty = global::Refactor.Combat.DamageProperty;
using Execution = global::Refactor.Combat.Execution;
using IExecutionPublisher = global::Refactor.Combat.IExecutionPublisher;
#else
using DamageProperty = Il2CppRefactor.Combat.DamageProperty;
using Execution = Il2CppRefactor.Combat.Execution;
using IExecutionPublisher = Il2CppRefactor.Combat.IExecutionPublisher;
#endif

namespace DungeonSettlersDelvers.Core;

// A heal of Core's as the game's heal execution: heal number, heal modifiers, wound rules and meters as for any heal of the game.
internal static class GameHeal
{
    // Throws when the map's execution system or the publisher is missing.
    internal static void Publish(MapType map, IExecutionPublisher source, UnitEntity target, UnitEntity caster, double amount)
    {
        var system = CoreGame.TickHandler(map)?._executionSystem;
        if (system == null || source == null) throw new InvalidOperationException("execution system or publisher missing");
        var builder = system.GetBuilder();
        builder.CreateExecution(source, caster?.Cast<IEntity>(), target.Cast<IEntity>(), null, null, -1);
        builder.Add(Execution.Heal(target.Cast<IEntity>(), DataValue.FixedValue((float)amount), (DamageProperty)0));
        system.Publish(builder.Build());
    }
}
