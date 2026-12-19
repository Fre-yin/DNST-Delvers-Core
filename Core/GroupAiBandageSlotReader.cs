using System.Reflection;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiBandageSlotReader
{
    internal const string MethodName = "ExtraItemKeys";

    internal static bool IsHotbarAssembly(string name)
        => name != null && (name.StartsWith("DungeonSettlersHotbar", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("DungeonSettlers10Slots", StringComparison.OrdinalIgnoreCase));

    internal static MethodInfo Find(IEnumerable<Assembly> assemblies)
    {
        foreach (var assembly in assemblies ?? Enumerable.Empty<Assembly>())
        {
            string name;
            try { name = assembly.GetName().Name; }
            catch { continue; }
            if (!IsHotbarAssembly(name)) continue;
            var found = FindIn(assembly);
            if (found != null) return found;
        }
        return null;
    }

    internal static MethodInfo FindIn(Assembly assembly)
    {
        Type[] types;
        try { types = assembly.GetExportedTypes(); }
        catch { return null; }
        foreach (var parameter in new[] { typeof(string), typeof(Guid) })
            foreach (var type in types)
            {
                MethodInfo method;
                try { method = type.GetMethod(MethodName, BindingFlags.Public | BindingFlags.Static, null, new[] { parameter }, null); }
                catch { continue; }
                if (Fits(method)) return method;
            }
        return null;
    }

    internal static bool Fits(MethodInfo method)
    {
        if (method == null || method.Name != MethodName || method.ReturnType != typeof(string[])) return false;
        var parameters = method.GetParameters();
        return parameters.Length == 1 && (parameters[0].ParameterType == typeof(string) || parameters[0].ParameterType == typeof(Guid));
    }

    internal static string[] Read(MethodInfo method, string unitGuid)
    {
        var none = new string[2];
        if (method == null || string.IsNullOrEmpty(unitGuid)) return none;
        try
        {
            object argument = unitGuid;
            if (method.GetParameters()[0].ParameterType == typeof(Guid))
            {
                if (!Guid.TryParse(unitGuid, out var guid)) return none;
                argument = guid;
            }
            var keys = method.Invoke(null, new[] { argument }) as string[];
            for (var i = 0; keys != null && i < none.Length && i < keys.Length; i++)
                none[i] = string.IsNullOrEmpty(keys[i]) ? null : keys[i];
            return none;
        }
        catch { return none; }
    }
}
