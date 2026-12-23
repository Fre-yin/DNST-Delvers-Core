using System.Collections;
using DungeonSettlersDelvers.Core;

internal static class TestKit
{
    static int checks;
    static int failures;

    internal static void Check(bool condition, string name)
    {
        checks++;
        if (condition)
        {
            Console.WriteLine("PASS: " + name);
            return;
        }
        failures++;
        Console.WriteLine("FAIL: " + name);
    }

    internal static void RunSection(string name, Action run)
    {
        try { run(); }
        catch (Exception error)
        {
            Check(false, "section " + name + " ends without an exception (" + error.GetType().Name + ": " + error.Message + ")");
        }
    }

    internal static int Summarize()
    {
        if (failures == 0)
        {
            Console.WriteLine($"PASS: {checks} deterministic checks");
            return 0;
        }
        Console.WriteLine($"FAIL: {failures} of {checks} deterministic checks failed");
        return 1;
    }

    internal static UniqueCandidateIdentity OrdinaryLowellLikeCandidate() => new(
        UniqueCandidateRules.Lowell.ProfileKey, UniqueCandidateRules.Lowell.NameTextKey, "AFFECTER_BasicWarrior");

    internal static string FindCoreSourceDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "Core");
            if (File.Exists(Path.Combine(candidate, "DungeonSettlersDelvers.Core.csproj"))) return candidate;
        }
        return null;
    }
}

sealed class TestDelversHost : IDelversHostServices
{
    internal TestDelversHost(string packageDirectory) => PackageDirectory = packageDirectory;

    public string PackageDirectory { get; }
    internal List<string> InfoMessages { get; } = new();
    internal List<string> AllMessages { get; } = new();
    internal bool FailInfo;
    public void Info(string message) { if (FailInfo) throw new InvalidOperationException("test"); InfoMessages.Add(message); AllMessages.Add(message); }
    public void Warning(string message) => AllMessages.Add(message);
    public void Error(string message) => AllMessages.Add(message);
    public object StartCoroutine(IEnumerator routine) => throw new NotSupportedException();
    public void StopCoroutine(object handle) { }
}

sealed class TestEntity : IEntity
{
}

public static class TestHotbarSlots
{
    public static string[] ExtraItemKeys(string unit)
    {
        if (unit == "throw") throw new InvalidOperationException("test");
        return unit == "u1" ? new[] { BandageText.SalveItemKey, "" } : new string[0];
    }

    public static string[] ExtraItemKeys(Guid unit) => new[] { "", BandageText.HerbalItemKey };

    public static int ExtraItemCount(string unit) => 0;
}
