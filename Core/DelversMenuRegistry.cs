namespace DungeonSettlersDelvers.Core;

internal sealed class DelversMenuRegistry : ICoreRegistry
{
    private readonly LeaseRegistry<string, Page> pages = new(DuplicateRegistration.Reject, keys: StringComparer.Ordinal);

    internal int Revision => pages.Revision;

    internal IDisposable Register(string packId, string title,
        Func<IEnumerable<IReadOnlyDictionary<string, object>>> rows)
    {
        PackIds.Require(packId, nameof(packId));
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A menu page needs a title.", nameof(title));
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        return pages.Register(packId, new Page(packId, title.Trim(), rows),
            _ => new InvalidOperationException("Pack " + packId + " already has a page in the Delvers menu."));
    }

    internal IReadOnlyList<Page> Snapshot() => pages.Snapshot();

    public void Clear() => pages.Clear();

    internal sealed class Page
    {
        internal readonly string PackId;
        internal readonly string Title;
        internal readonly Func<IEnumerable<IReadOnlyDictionary<string, object>>> Rows;

        internal Page(string packId, string title, Func<IEnumerable<IReadOnlyDictionary<string, object>>> rows)
        { PackId = packId; Title = title; Rows = rows; }
    }
}
