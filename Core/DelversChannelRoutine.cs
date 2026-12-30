using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
#if BEPINEX
using ExecutionDataRoutine = Il2CppSystem.Collections.Generic.IEnumerator<global::Refactor.Combat.IExecutionData>;
using IExecutionData = global::Refactor.Combat.IExecutionData;
#else
using ExecutionDataRoutine = Il2CppSystem.Collections.Generic.IEnumerator<Il2CppRefactor.Combat.IExecutionData>;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
#endif

namespace DungeonSettlersDelvers.Core;

// A skill's execution steps for the game, backed by a managed sequence: the game pulls the next step only when it reaches it, so
// each step finds the state of its own moment. Registered with the game at the first use, never at mod start. Since API 1.18.0.
public sealed class DelversChannelRoutine : Il2CppSystem.Object
{
    private static bool registrationTried;
    private static bool registered;

    private IEnumerator<IExecutionData> source;
    private IExecutionData current;

    public DelversChannelRoutine(IntPtr pointer) : base(pointer) { }

    public DelversChannelRoutine() : base(ClassInjector.DerivedConstructorPointer<DelversChannelRoutine>())
        => ClassInjector.DerivedConstructorBody(this);

    // False when the class cannot be registered or created; the caller then builds all steps at once.
    [HideFromIl2Cpp]
    public static bool TryCreate(IEnumerable<IExecutionData> sequence, out ExecutionDataRoutine routine)
    {
        routine = null;
        if (!registrationTried)
        {
            registrationTried = true;
            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<DelversChannelRoutine>(new RegisterTypeOptions
                {
                    Interfaces = new[] { typeof(ExecutionDataRoutine), typeof(Il2CppSystem.Collections.IEnumerator), typeof(Il2CppSystem.IDisposable) }
                });
                registered = true;
                DelversHost.Info("DELVERS_CHANNEL_ROUTINE_REGISTERED lazy=true");
            }
            catch (Exception ex)
            {
                DelversHost.Warning("DELVERS_CHANNEL_ROUTINE_REGISTER_FAILED, ticks use the targets at cast time: " + ex.Message);
            }
        }
        if (!registered) return false;
        try
        {
            var instance = new DelversChannelRoutine { source = sequence.GetEnumerator() };
            routine = instance.Cast<ExecutionDataRoutine>();
            return true;
        }
        catch (Exception ex)
        {
            registered = false;
            DelversHost.Warning("DELVERS_CHANNEL_ROUTINE_CREATE_FAILED, ticks use the targets at cast time: " + ex.Message);
            return false;
        }
    }

    public bool MoveNext()
    {
        try
        {
            if (source != null && source.MoveNext())
            {
                current = source.Current;
                return true;
            }
        }
        catch (Exception ex)
        {
            DelversHost.Error("DELVERS_CHANNEL_TICK_FAILED: " + ex);
        }
        current = null;
        source = null;
        return false;
    }

    public IExecutionData Current => current;

    public void Reset() { }

    // A use that is broken off ends here, so what the sequence cleans up in a finally or using runs too.
    public void Dispose()
    {
        var ended = source;
        source = null;
        current = null;
        try { ended?.Dispose(); }
        catch (Exception ex) { DelversHost.Error("DELVERS_CHANNEL_DISPOSE_FAILED: " + ex); }
    }
}
