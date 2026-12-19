using System.Security.Cryptography;
using System.Text;

namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationSummons
{
    internal readonly struct Place
    {
        internal Place(Guid summoner, string kind, int number, int x, int y)
        {
            Summoner = summoner;
            Kind = kind ?? "";
            Number = Math.Max(1, number);
            X = Math.Clamp(x, -TacticalFormationRules.MaxOffset, TacticalFormationRules.MaxOffset);
            Y = Math.Clamp(y, -TacticalFormationRules.MaxOffset, TacticalFormationRules.MaxOffset);
        }

        internal Guid Summoner { get; }
        internal string Kind { get; }
        internal int Number { get; }
        internal int X { get; }
        internal int Y { get; }
        internal Guid Id => IdOf(Summoner, Kind, Number);
    }

    internal static Guid IdOf(Guid summoner, string kind, int number)
    {
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(Encoding.UTF8.GetBytes("summon|" + summoner.ToString("D") + "|" + kind + "|" + number));
        return new Guid(hash);
    }

    internal static List<Guid> GoWith(IEnumerable<Place> places, Guid removed, bool membersLeft)
    {
        var result = new List<Guid>();
        foreach (var place in places)
            if (!membersLeft || place.Summoner == removed) result.Add(place.Id);
        return result;
    }

    internal static int NextNumber(IEnumerable<Place> places, Guid summoner, string kind)
    {
        var used = new HashSet<int>();
        foreach (var place in places ?? Array.Empty<Place>())
            if (place.Summoner == summoner && place.Kind == kind) used.Add(place.Number);
        var next = 1;
        while (used.Contains(next)) next++;
        return next;
    }

    internal static Dictionary<Guid, int> Number(IReadOnlyDictionary<Guid, int> known, IReadOnlyList<Guid> live)
    {
        var result = new Dictionary<Guid, int>();
        var used = new HashSet<int>();
        foreach (var unit in live)
            if (known != null && known.TryGetValue(unit, out var number) && used.Add(number)) result[unit] = number;
        foreach (var unit in live)
        {
            if (result.ContainsKey(unit)) continue;
            var next = 1;
            while (used.Contains(next)) next++;
            used.Add(next);
            result[unit] = next;
        }
        return result;
    }
}
