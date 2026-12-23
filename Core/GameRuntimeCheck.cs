using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace DungeonSettlersDelvers.Core;

// The part of the check on an unknown game version that only the running game can answer: do the interop DLLs belong to it (left
// over from another version they point at the wrong methods), are the enum numbers its own, and may its methods be patched at all.
// It names no type of the game, so it also runs where one is gone.
internal static class GameRuntimeCheck
{
    private const int CodeBytes = 16;

    // The whole check of these DLLs: the files first, then the running game.
    internal static GameSelfCheck.Result Compare(IReadOnlyCollection<string> packs, Stream list)
    {
        if (list == null) throw new InvalidOperationException("The list of what the game must have is missing.");
        GameBaselineFile baseline;
        using (var reader = new StreamReader(list)) baseline = GameBaselineFile.Parse(reader.ReadToEnd());
        var interop = Path.GetDirectoryName(System.Reflection.Assembly.Load("Assembly-CSharp").Location);
        var loader = Path.GetDirectoryName(typeof(IL2CPP).Assembly.Location);
        var result = GameSelfCheck.Run(packs, interop, loader, baseline);
        if (result.Problems.Count > 0) return result;
        var config = Path.Combine(Path.GetDirectoryName(loader)!, "config", "BepInEx.cfg");
        var sections = packs.Select(pack => Path.GetFileNameWithoutExtension(pack)).Where(baseline.Sections.ContainsKey).Select(name => baseline.Sections[name]);
        result.Problems.AddRange(Problems(sections, baseline.Unity, Application.unityVersion, File.Exists(config) ? File.ReadAllText(config) : null));
        return result;
    }

    private static IEnumerable<string> Problems(IEnumerable<GameBaselineFile.Section> sections, string unity, string runningUnity, string loaderConfig)
    {
        if (unity != runningUnity) yield return "Unity " + runningUnity + " instead of " + unity;
        if (GameVersionRules.KeepsOldInterop(loaderConfig)) yield return "UpdateInteropAssemblies is off in BepInEx.cfg, the interop files may be from another version";
        var targets = new Dictionary<IntPtr, string>();
        foreach (var section in sections)
        {
            foreach (var member in section.Members)
                if (member.Patched && Method(member, targets) is { } problem) yield return problem;
            foreach (var expected in section.Enums)
                foreach (var moved in GameBaselineFile.Moved(expected, Values(expected))) yield return "in the running game " + moved;
        }
    }

    // The name behind the pointer the interop type holds for this method, and the code it runs. null: nothing wrong.
    private static string Method(GameBaselineFile.Member member, Dictionary<IntPtr, string> targets)
    {
        var type = System.Reflection.Assembly.Load(member.Assembly).GetType(member.Type.Replace('/', '+'), true);
        var name = GameBaselineFile.Plain(member.Name);
        var shown = member.Type + "." + member.Name;
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        var pointer = type.GetField(member.Pointer, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        if (pointer?.GetValue(null) is not IntPtr method || method == IntPtr.Zero) return shown + " is not in the running game";
        var real = GameBaselineFile.Plain(Marshal.PtrToStringAnsi(IL2CPP.il2cpp_method_get_name(method)));
        if (real != name && !name.StartsWith(real + "_", StringComparison.Ordinal))
            return shown + " is " + real + " in the running game, the interop files are from another version";
        var code = Marshal.ReadIntPtr(method);
        var target = member.Type + "." + member.Pointer;
        if (code == IntPtr.Zero) return shown + " has no code";
        if (GameVersionRules.IsTiny(Bytes(code))) return shown + " is almost empty now and may share its code with other methods";
        if (targets.TryGetValue(code, out var other) && other != target) return shown + " shares its code with " + other;
        targets[code] = target;
        return null;
    }

    private static byte[] Bytes(IntPtr code)
    {
        var bytes = new byte[CodeBytes];
        Marshal.Copy(code, bytes, 0, bytes.Length);
        return bytes;
    }

    // The numbers of an enum as the game's own metadata has them.
    private static Dictionary<string, string> Values(GameBaselineFile.EnumValues expected)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var parts = expected.Type.Split('/');
        var cut = parts[0].LastIndexOf('.');
        var type = IL2CPP.GetIl2CppClass(expected.Assembly + ".dll", cut < 0 ? "" : parts[0].Substring(0, cut), parts[0].Substring(cut + 1));
        for (var i = 1; i < parts.Length && type != IntPtr.Zero; i++) type = IL2CPP.GetIl2CppNestedType(type, parts[i]);
        if (type == IntPtr.Zero) return values;
        var kind = IL2CPP.il2cpp_type_get_type(IL2CPP.il2cpp_class_enum_basetype(type));
        var iterator = IntPtr.Zero;
        for (var field = IL2CPP.il2cpp_class_get_fields(type, ref iterator); field != IntPtr.Zero; field = IL2CPP.il2cpp_class_get_fields(type, ref iterator))
        {
            var name = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_field_get_name(field));
            if (name == "value__") continue;
            values[name] = Number(field, (int)kind);
        }
        return values;
    }

    private static unsafe string Number(IntPtr field, int kind)
    {
        long number = 0;
        IL2CPP.il2cpp_field_static_get_value(field, &number);
        number = kind switch { 4 => (sbyte)number, 5 => (byte)number, 6 => (short)number, 7 => (ushort)number, 8 => (int)number, 9 => (uint)number, _ => number };
        return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
