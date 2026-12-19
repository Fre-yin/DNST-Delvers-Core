using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class ShiftTwinRules
{
    internal const int NoModifier = 0;
    internal const int LeftShift = 304;
    internal const int RightShift = 303;
    internal static readonly int[] ShiftKeys = { LeftShift, RightShift };
    internal static readonly int[] HotbarExtraItemSlots = { 12101, 12102 };
    internal const int LogCap = 20;

    internal readonly struct Entry
    {
        internal Entry(int key, bool down, int modifier, int[] types)
        {
            Key = key;
            Down = down;
            Modifier = modifier;
            Types = types ?? Array.Empty<int>();
        }

        internal int Key { get; }
        internal bool Down { get; }
        internal int Modifier { get; }
        internal int[] Types { get; }
    }

    internal static List<Entry> Plan(IReadOnlyList<Entry> index, ICollection<int> itemSlots)
    {
        var twins = new List<Entry>();
        if (index == null || itemSlots == null || itemSlots.Count == 0) return twins;
        var bound = new HashSet<(int, bool, int)>();
        foreach (var entry in index) bound.Add((entry.Key, entry.Down, entry.Modifier));
        foreach (var entry in index)
        {
            if (entry.Modifier != NoModifier || Array.IndexOf(ShiftKeys, entry.Key) >= 0) continue;
            var slots = new List<int>();
            foreach (var type in entry.Types)
                if (itemSlots.Contains(type) && !slots.Contains(type)) slots.Add(type);
            if (slots.Count == 0) continue;
            foreach (var shift in ShiftKeys)
            {
                if (!bound.Add((entry.Key, entry.Down, shift))) continue;
                twins.Add(new Entry(entry.Key, entry.Down, shift, slots.ToArray()));
            }
        }
        return twins;
    }

    internal static string Line(IReadOnlyList<Entry> twins)
    {
        var keys = new List<string>();
        foreach (var twin in twins)
        {
            var key = twin.Key.ToString(CultureInfo.InvariantCulture);
            if (!keys.Contains(key)) keys.Add(key);
        }
        return string.Format(CultureInfo.InvariantCulture, "CORE_SHIFT_TWIN added={0} keys={1}", twins.Count, keys.Count == 0 ? "-" : string.Join("+", keys));
    }
}
