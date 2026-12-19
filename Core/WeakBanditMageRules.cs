namespace DungeonSettlersDelvers.Core;

internal static class WeakBanditMageRules
{
    internal const int HeldBubblings = 1;
    // The toad (level 3) eats the nearest bubbling (SkillTable SummonBubbleToad: CreatureKey UNIT_Bubbleling, 1) and one stands per
    // caster; so the mage summons it while it has a bubbling and no toad, then replaces the bubbling.
    internal const int HeldToads = 1;
    internal const int ToadEats = 1;

    internal static bool WantsToad(int toads, int bubblings) => toads < HeldToads && bubblings >= ToadEats;

    internal const float CriticalShare = 0.3f;

    internal static bool ToadFirst(bool wantsToad, float lowestShare) => wantsToad && !(lowestShare < CriticalShare);

    private static readonly (int Dx, int Dy)[] Around = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) };

    internal static bool WantsBubbling(int own) => own < HeldBubblings;

    internal static List<(int X, int Y)> BubblingCells((int X, int Y) self, (int X, int Y) foe, ISet<(int, int)> taken)
    {
        var cells = new List<(int X, int Y, int Distance, int Order)>();
        for (var i = 0; i < Around.Length; i++)
        {
            var cell = (self.X + Around[i].Dx, self.Y + Around[i].Dy);
            if (taken != null && taken.Contains(cell)) continue;
            cells.Add((cell.Item1, cell.Item2, Math.Max(Math.Abs(cell.Item1 - foe.X), Math.Abs(cell.Item2 - foe.Y)), i));
        }
        cells.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Order.CompareTo(b.Order));
        var result = new List<(int X, int Y)>();
        foreach (var c in cells) result.Add((c.X, c.Y));
        return result;
    }
}
