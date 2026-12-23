namespace DungeonSettlersDelvers.Core;

// The parts of the check on an unknown game version that need neither the game nor its files (GameRuntimeCheck).
internal static class GameVersionRules
{
    // BepInEx makes new interop DLLs for a new game version unless this switch is off.
    internal static bool KeepsOldInterop(string config)
        => (config ?? "").Split('\n').Select(line => line.Replace(" ", "").Trim())
            .Any(line => line.Equals("UpdateInteropAssemblies=false", StringComparison.OrdinalIgnoreCase));

    // A return within the first few bytes, followed by the filling between methods; or the empty method as the compiler writes it.
    internal static bool IsTiny(byte[] code)
    {
        const byte ret = 0xC3, retWithSize = 0xC2, filling = 0xCC;
        if (code[0] == ret || code[0] == retWithSize) return true;
        for (var i = 1; i < code.Length - 1; i++)
            if (code[i] == ret && code[i + 1] == filling) return true;
        return false;
    }
}
