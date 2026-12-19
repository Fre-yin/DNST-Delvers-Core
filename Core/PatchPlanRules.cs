namespace DungeonSettlersDelvers.Core;

// Patching the patch classes as a plan, rules without the game: every class is tried in the given order and a failure never
// stops the others. Each failure is handed to the caller as it happens (the log line), and the failures end up in one message
// that names every broken class and its target. What a failure means is the caller's decision: DelversCoreRuntime turns any
// failure into "Core is not ready" and takes everything back.
internal static class PatchPlanRules
{
    internal sealed class Failure
    {
        internal Failure(Type patchClass, string target, Exception error)
        {
            PatchClass = patchClass;
            Target = target;
            Error = error;
        }

        internal Type PatchClass { get; }
        internal string Target { get; }
        internal Exception Error { get; }
    }

    internal static List<Failure> Apply(IEnumerable<Type> patchClasses, Action<Type> patch,
        Func<Type, string> describeTarget, Action<Failure> failed)
    {
        var failures = new List<Failure>();
        foreach (var patchClass in patchClasses)
        {
            try { patch(patchClass); }
            catch (Exception error)
            {
                var failure = new Failure(patchClass, describeTarget(patchClass), error);
                failures.Add(failure);
                failed(failure);
            }
        }
        return failures;
    }

    internal static string Message(IReadOnlyList<Failure> failures)
    {
        if (failures.Count == 0) return null;
        var entries = new List<string>();
        foreach (var failure in failures) entries.Add(failure.PatchClass.Name + " -> " + failure.Target);
        return failures.Count + " Harmony patch class(es) failed: " + string.Join("; ", entries);
    }
}
