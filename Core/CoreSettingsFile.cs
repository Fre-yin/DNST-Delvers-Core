using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DungeonSettlersDelvers.Core;

internal sealed class CoreSettingsFile
{
    private readonly object gate = new();
    private readonly string path;
    private JsonObject values;
    private bool brokenOnDisk;

    internal CoreSettingsFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A settings path is required.", nameof(path));
        this.path = Path.GetFullPath(path);
    }

    internal string FilePath => path;

    internal string LoadError { get; private set; }

    internal bool Get(string key, bool fallback)
    {
        lock (gate)
        {
            EnsureLoaded();
            JsonNode node;
            try { node = values[key]; }
            catch { return fallback; }
            if (node == null) return fallback;
            if (ParseBool(node) is bool result) return result;
            if (typeWarned.Add(key)) pendingTypeWarnings.Enqueue(TypeLine(key, node.ToJsonString(), fallback));
            return fallback;
        }
    }

    private readonly HashSet<string> typeWarned = new(StringComparer.Ordinal);
    private readonly Queue<string> pendingTypeWarnings = new();

    internal string TakeTypeWarning()
    {
        lock (gate) return pendingTypeWarnings.Count > 0 ? pendingTypeWarnings.Dequeue() : null;
    }

    internal static bool? ParseBool(JsonNode node)
    {
        if (node is not JsonValue value) return null;
        try
        {
            if (value.TryGetValue<bool>(out var flag)) return flag;
            if (value.TryGetValue<double>(out var number)) return number == 0 ? false : number == 1 ? true : null;
            if (value.TryGetValue<string>(out var text))
            {
                switch (text?.Trim().ToLowerInvariant())
                {
                    case "true": case "1": return true;
                    case "false": case "0": return false;
                }
            }
        }
        catch {  }
        return null;
    }

    internal static string TypeLine(string key, string value, bool fallback)
        => "CORE_SETTINGS_TYPE key=" + key + " value=" + (value ?? "-") + " fallback=" + (fallback ? 1 : 0);

    internal double? GetNumber(string key)
    {
        lock (gate)
        {
            EnsureLoaded();
            try { return values[key] is JsonValue value && value.TryGetValue<double>(out var result) && double.IsFinite(result) ? result : null; }
            catch { return null; }
        }
    }

    internal void Set(string key, bool value) => SetValue(key, value);

    internal void Set(string key, double value) => SetValue(key, value);

    private void SetValue(string key, JsonNode value)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A setting key is required.", nameof(key));
        lock (gate)
        {
            EnsureLoaded();
            values[key] = value;
            Write();
        }
    }

    private void EnsureLoaded()
    {
        if (values != null) return;
        values = new JsonObject();
        if (!File.Exists(path)) return;
        try
        {
            values = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject
                ?? throw new InvalidDataException("The settings file is not a JSON object.");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            values = new JsonObject();
            brokenOnDisk = true;
            LoadError = ex.GetType().Name + ": " + ex.Message;
        }
    }

    private void Write()
    {
        var directory = Path.GetDirectoryName(path);
        Directory.CreateDirectory(directory);
        if (brokenOnDisk && File.Exists(path))
        {
            File.Move(path, path + ".broken-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), true);
            brokenOnDisk = false;
        }
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, values.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(false));
            File.Move(temporary, path, true);
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch {  }
        }
    }
}
