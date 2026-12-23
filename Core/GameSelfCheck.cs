using Mono.Cecil;

namespace DungeonSettlersDelvers.Core;

// On a patch that does the work of a method of the game instead of it and handles data of the game there: what the game adds to that
// method or to these types would be lost without a word, so it counts as a difference (R and D in GameBaselineFile).
[AttributeUsage(AttributeTargets.Class)]
internal sealed class ReplacesGameDataAttribute : Attribute
{
    internal ReplacesGameDataAttribute(params Type[] copied) => Copied = copied;

    internal Type[] Copied { get; }
}

// The check on a game version the mod does not know: does everything our packs use in the game still exist, unchanged? It reads
// files only (the packs' DLLs and the loader's interop DLLs of the running game) and loads nothing into the game; what only the
// game itself can tell is GameRuntimeCheck.
// Not covered, and then a feature may do nothing or act wrongly although Core loads:
// - what a method does inside; a change shows at most as another number of references (Result.Inside),
// - the step numbers of the game's routines as such: another step that refers to nothing new shifts them unseen,
// - the game's tables, texts and view paths, and names of its types and fields that a pack puts together or compares as plain text
//   (GroupAiFormationIdleAction, GroupAiFormation, BandageOnOther, DelversMenuWindow, DelversSummons),
// - the save format; CoreSaveVersionCheck counts there.
internal static class GameSelfCheck
{
    // What may be missing in the interop folder: .NET, the loader and other packs. Any other missing assembly belongs to the game.
    private static readonly string[] OutsideTheGame =
    {
        "System", "mscorlib", "netstandard", "Microsoft.", "0Harmony", "Il2CppInterop.", "BepInEx", "MelonLoader", "Mono.Cecil",
        "MonoMod.", "SemanticVersioning", "DungeonSettlers"
    };

    internal sealed class Result
    {
        // Every difference in our own packs; one is enough to stay off.
        internal readonly List<string> Problems = new();
        // Differences in packs of others: a warning only.
        internal readonly List<string> Foreign = new();
        // Patched methods with the same signature that refer to more or less than before: no reason to stay off, but good to know.
        internal readonly List<string> Inside = new();
        // Packs of others: only their references into the game were looked at, not what they patch.
        internal readonly List<string> Unlisted = new();
        internal int Checked;
    }

    internal static Result Run(IEnumerable<string> packs, string interop, string loader, GameBaselineFile baseline)
    {
        var result = new Result();
        using var game = new Game(interop, loader);
        foreach (var path in packs)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var section = baseline.SectionFor(name);
            var list = section == null ? result.Foreign : result.Problems;
            if (section == null) result.Unlisted.Add(name);
            void Report(string problem)
            {
                problem = name + ": " + problem;
                if (!list.Contains(problem)) list.Add(problem);
            }
            try
            {
                using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = game.Resolver });
                result.Checked += References(module, game, Report);
                if (section == null || !baseline.Sections.ContainsKey(name)) continue;
                result.Checked += section.Count;
                Expected(section, game, Report, inside => result.Inside.Add(inside));
                var known = section.Members.Where(member => member.Patched).Select(Key).ToHashSet();
                foreach (var target in Targets(module, game, Report))
                    if (!known.Contains(Key(target))) Report("patches " + target.Type + "." + target.Name + ", which the list does not hold");
            }
            catch (Exception ex) { Report("cannot be read, " + ex.GetType().Name + ": " + ex.Message); }
        }
        return result;
    }

    private static string Key(GameBaselineFile.Member member) => member.Type + "|" + member.Name + "|" + member.Signature;

    // Does the DLL build on Core? Only such a pack counts. One that cannot be read is named and left out.
    internal static bool UsesCore(string path, string core, Action<string> unreadable)
    {
        try
        {
            using var module = ModuleDefinition.ReadModule(path);
            return module.AssemblyReferences.Any(reference => reference.Name == core);
        }
        catch (Exception ex)
        {
            unreadable(Path.GetFileName(path) + ": " + ex.GetType().Name);
            return false;
        }
    }

    private static int References(ModuleDefinition module, Game game, Action<string> report)
    {
        var count = 0;
        foreach (var reference in module.AssemblyReferences)
            if (!game.Has(reference.Name) && !OutsideTheGame.Any(prefix => reference.Name.StartsWith(prefix, StringComparison.Ordinal)))
                report("assembly " + reference.Name + " is gone");
        foreach (var type in module.GetTypeReferences())
        {
            if (!game.Owns(type)) continue;
            count++;
            if (!Resolves(type.Resolve)) report(type.FullName + " is gone");
        }
        foreach (var member in module.GetMemberReferences())
        {
            if (member.DeclaringType is ArrayType || !game.Owns(member.DeclaringType)) continue;
            count++;
            if (member is MethodReference method ? !Resolves(method.Resolve) : member is FieldReference field && !Resolves(field.Resolve))
                report(member.FullName + " is gone or changed");
        }
        return count;
    }

    private static bool Resolves(Func<object> resolve)
    {
        try { return resolve() != null; }
        catch (AssemblyResolutionException) { return false; }
    }

    private static void Expected(GameBaselineFile.Section section, Game game, Action<string> report, Action<string> inside)
    {
        foreach (var member in section.Members)
        {
            var type = game.Type(member.Assembly, member.Type);
            var problem = type == null ? member.Type + " is gone"
                : GameBaselineFile.Changed(member, section.Members.Count(other => other.Type == member.Type && other.Name == member.Name),
                    Signatures(type, member.Name));
            if (problem != null) report(problem);
            else if (member.Patched)
            {
                var method = type.Methods.First(candidate => candidate.Name == member.Name && Signature(candidate) is var signature
                    && GameBaselineFile.ChecksumOf(signature) == member.Signature.TrimEnd('!'));
                member.Pointer = Pointer(method);
                if (member.Pointer == null) report(member.Type + "." + member.Name + " has no pointer in the interop files");
                if (Calls(method) != member.Calls)
                    (member.Replaced ? report : inside)(member.Type + "." + member.Name + (member.Replaced ? " works in another way, our patch replaces it" : ""));
            }
        }
        foreach (var routine in section.Routines)
        {
            var type = game.Type(routine.Assembly, routine.Type);
            if (type == null) report(routine.Type + " is gone");
            else if (GameBaselineFile.ChecksumOf(Fields(type)) != routine.Fields) report(routine.Type + " has other fields");
            else if (Steps(type) != routine.Calls) report(routine.Type + " has other steps: refers to " + Steps(type) + ", expected " + routine.Calls);
        }
        foreach (var (assembly, name) in section.Types)
            if (game.Type(assembly, name) == null) report(name + " is gone");
        foreach (var expected in section.Enums)
        {
            var type = game.Type(expected.Assembly, expected.Type);
            if (type == null) report(expected.Type + " is gone");
            else foreach (var problem in GameBaselineFile.Moved(expected, Values(type))) report(problem);
        }
    }

    // The field of the interop type that holds the running game's method, as the generated method itself reads it.
    internal static string Pointer(MethodDefinition method)
        => method.Body?.Instructions.Select(instruction => (instruction.Operand as FieldReference)?.Name)
            .FirstOrDefault(name => (name ?? "").StartsWith("NativeMethodInfoPtr_", StringComparison.Ordinal));

    // The methods a pack patches through [HarmonyPatch] on its classes; the attributes together name type, method, argument types and
    // kind. Classes of a probe group are left out: they patch only when switched on, and a failing one stops nothing.
    internal static List<GameBaselineFile.Member> Targets(ModuleDefinition module, Game game, Action<string> report)
    {
        var targets = new List<GameBaselineFile.Member>();
        foreach (var type in module.GetTypes())
        {
            if (type.Methods.Any(method => method.CustomAttributes.Any(IsPatch))) report(type.FullName + " patches through a method's attribute");
            var attributes = type.CustomAttributes.Where(IsPatch).ToList();
            if (attributes.Count == 0 || type.CustomAttributes.Any(attribute => attribute.AttributeType.Name == "ProbeGroupAttribute")) continue;
            try
            {
                if (Target(attributes, game) is not { } target) continue;
                target.Replaced = Copied(type) != null;
                targets.Add(target);
            }
            catch (Exception ex) { report(type.FullName + ": " + ex.Message); }
        }
        return targets;
    }

    // The types a replacing patch copies; null for any other class.
    internal static List<TypeReference> Copied(TypeDefinition type)
    {
        var mark = type.CustomAttributes.FirstOrDefault(attribute => attribute.AttributeType.Name == nameof(ReplacesGameDataAttribute));
        if (mark == null) return null;
        var types = new List<TypeReference>();
        foreach (var item in (CustomAttributeArgument[])mark.ConstructorArguments[0].Value) types.Add((TypeReference)item.Value);
        return types;
    }

    private static bool IsPatch(CustomAttribute attribute) => attribute.AttributeType.Name == "HarmonyPatch";

    // null: the class names its target in code (TargetMethod), or the target is not the game's.
    private static GameBaselineFile.Member Target(List<CustomAttribute> attributes, Game game)
    {
        TypeReference owner = null;
        string name = null;
        string[] arguments = null;
        var kind = 0;
        foreach (var attribute in attributes)
        foreach (var argument in attribute.ConstructorArguments)
        {
            if (argument.Value is TypeReference type) owner = type;
            else if (argument.Value is string text) name = text;
            else if (argument.Value is CustomAttributeArgument[] list && argument.Type.FullName == "System.Type[]")
                arguments = list.Select(item => ((TypeReference)item.Value).FullName).ToArray();
            else if (argument.Type.Name == "MethodType") kind = (int)argument.Value;
            else throw new InvalidOperationException("unknown form of HarmonyPatch");
        }
        if (owner == null) return null;
        name = kind switch { 0 => name, 1 => "get_" + name, 2 => "set_" + name, 3 => ".ctor", _ => throw new InvalidOperationException("unknown kind of HarmonyPatch") };
        var declaring = owner.Resolve() ?? throw new InvalidOperationException(owner.FullName + " is gone");
        if (!game.Has(declaring.Module.Assembly.Name.Name)) return null;
        var hits = declaring.Methods.Where(method => method.Name == name
            && (arguments == null || method.Parameters.Select(parameter => parameter.ParameterType.FullName).SequenceEqual(arguments))).ToList();
        if (hits.Count != 1) throw new InvalidOperationException(hits.Count + " methods for " + owner.FullName + "." + name);
        return new GameBaselineFile.Member
        {
            Assembly = declaring.Module.Assembly.Name.Name, Type = declaring.FullName, Name = name, Patched = true, Calls = Calls(hits[0]),
            Signature = GameBaselineFile.Short(Signature(hits[0]) + (declaring.Methods.Count(method => method.Name == name) == 1 ? "!" : "")),
            Pointer = Pointer(hits[0])
        };
    }

    private static string Signature(MethodDefinition method)
        => (method.IsStatic ? "static " : "") + method.ReturnType.FullName + "("
            + string.Join(", ", method.Parameters.Select(parameter => parameter.ParameterType.FullName + " " + parameter.Name)) + ")";

    // Every member of that name, the way the baseline writes it: result(type parameter, ...); a nested type is just "type".
    // A single method of its name ends with "!".
    internal static List<string> Signatures(TypeDefinition type, string name)
    {
        var found = type.Methods.Where(method => method.Name == name).Select(Signature).ToList();
        if (found.Count == 1) found[0] += "!";
        foreach (var property in type.Properties)
            if (property.Name == name) found.Add("property " + property.PropertyType.FullName);
        foreach (var nested in type.NestedTypes)
            if (nested.Name == name) found.Add("type");
        return found;
    }

    // How much a method of the game refers to (calls and data): the interop generator notes that range on every method. It stays the
    // same while the method does and is the only trace of its inside. -1 without the note.
    internal static int Calls(MethodDefinition method)
    {
        var note = method?.CustomAttributes.FirstOrDefault(attribute => attribute.AttributeType.Name == "CachedScanResultsAttribute");
        if (note == null) return -1;
        int Of(string name) => note.Fields.Concat(note.Properties).Where(field => field.Name == name).Select(field => Convert.ToInt32(field.Argument.Value)).FirstOrDefault();
        return Of("XrefRangeEnd") - Of("XrefRangeStart");
    }

    internal static int Steps(TypeDefinition routine) => Calls(routine.Methods.FirstOrDefault(method => method.Name == "MoveNext"));

    internal static string Fields(TypeDefinition routine)
        => string.Join(";", routine.Properties.Select(property => property.Name + " " + property.PropertyType.FullName).OrderBy(text => text, StringComparer.Ordinal));

    internal static Dictionary<string, string> Values(TypeDefinition type)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in type.Fields)
            if (field.HasConstant) values[field.Name] = Convert.ToString(field.Constant, System.Globalization.CultureInfo.InvariantCulture);
        return values;
    }

    // The running game's interop DLLs, each opened once.
    internal sealed class Game : IDisposable
    {
        private readonly string interop;
        private readonly Dictionary<string, bool> present = new(StringComparer.Ordinal);
        internal readonly DefaultAssemblyResolver Resolver = new();

        internal Game(string interop, string loader)
        {
            this.interop = interop;
            foreach (var folder in Resolver.GetSearchDirectories()) Resolver.RemoveSearchDirectory(folder);
            Resolver.AddSearchDirectory(interop);
            Resolver.AddSearchDirectory(loader);
            Resolver.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location));
        }

        internal bool Has(string assembly)
        {
            if (!present.TryGetValue(assembly, out var there)) present[assembly] = there = File.Exists(Path.Combine(interop, assembly + ".dll"));
            return there;
        }

        internal bool Owns(TypeReference type) => type?.GetElementType().Scope is AssemblyNameReference scope && Has(scope.Name);

        internal ModuleDefinition Module(string assembly) => Resolver.Resolve(new AssemblyNameReference(assembly, null)).MainModule;

        internal TypeDefinition Type(string assembly, string name) => Has(assembly) ? Module(assembly).GetType(name) : null;

        public void Dispose() => Resolver.Dispose();
    }
}
