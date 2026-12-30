namespace DungeonSettlersDelvers.Core;

// The handlers mods registered for one kind of report, without the game. The handler stays an object here, only the game side knows
// its type.
internal class PackHandlerRegistry : ICoreRegistry
{
    internal sealed class Entry
    {
        internal string Pack;
        // The skills the handler asked for; null for all.
        internal HashSet<string> Skills;
        internal object Handler;
        // Whether the handler failed before; it is reported once.
        internal bool Failed { get; set; }
    }

    private readonly object gate = new();
    private Entry[] entries = Array.Empty<Entry>();

    internal IDisposable Register(string packId, object handler) => Add(packId, handler, null);

    protected IDisposable Add(string packId, object handler, HashSet<string> skills)
    {
        PackIds.Require(packId, nameof(packId));
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        var entry = new Entry { Pack = packId, Skills = skills, Handler = handler };
        lock (gate)
        {
            var grown = new Entry[entries.Length + 1];
            entries.CopyTo(grown, 0);
            grown[^1] = entry;
            entries = grown;
        }
        return new Lease(this, entry);
    }

    // A list that never changes; a new one takes its place with each registration.
    internal Entry[] All => entries;

    // Hands the report to one handler. A handler that fails once is likely to fail every time, so only its first failure is told.
    internal static void Run<T>(Entry entry, T report, Action<Entry, Exception> failed)
    {
        try { ((Action<T>)entry.Handler)(report); }
        catch (Exception ex)
        {
            if (entry.Failed) return;
            entry.Failed = true;
            failed(entry, ex);
        }
    }

    private void Remove(Entry entry)
    {
        lock (gate) entries = Array.FindAll(entries, other => other != entry);
    }

    public void Clear()
    {
        lock (gate) entries = Array.Empty<Entry>();
    }

    private sealed class Lease : IDisposable
    {
        private readonly PackHandlerRegistry owner;
        private readonly Entry entry;
        internal Lease(PackHandlerRegistry owner, Entry entry) { this.owner = owner; this.entry = entry; }
        public void Dispose() => owner.Remove(entry);
    }
}
