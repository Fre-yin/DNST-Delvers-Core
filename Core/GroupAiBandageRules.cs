using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class GroupAiBandageRules
{
    internal const float PoolLimit = 0.5f;
    internal const float HealerPoolLimit = 0.6f;
    internal const float EmergencyPool = 0.25f;
    internal const float CooldownSeconds = 10f;
    internal const string FromBagKey = "groupai.bandagesfrombag";
    internal const string Salve = "salve";
    internal const string Herbal = "herbal";
    internal const string Heavy = "heavy";
    internal const string Light = "light";
    internal const string AidKit = "aidkit";
    internal const string AidKitItemKey = "ITEM_AidKit";
    internal const string AidKitSkillKey = "SKILL_AidKit";

    internal static readonly string[] SlotNames = { "q", "extra1", "extra2" };

    internal static string Trigger(string severe, bool bleedingOrWound, bool healAvailable, float pool, bool healer)
    {
        if (severe != null) return severe;
        if (!bleedingOrWound || healAvailable) return null;
        return pool < (healer ? HealerPoolLimit : PoolLimit) ? "cd" : null;
    }

    // Whether a second tank with heals spares a member the bandage: never one that bleeds, else one it may heal and reaches from where it
    // stands, with a charge of Lifebloom left or the member well covered by it.
    internal static bool SecondTankHeals(bool bleeding, bool allowed, bool reaches, int charges, int stacks)
        => !bleeding && allowed && reaches && (charges > 0 || stacks >= 2);

    internal static string Want(bool severe, float pool) => severe || pool < PoolLimit ? Salve : Herbal;

    internal static string Want(bool severe, float pool, bool fatal) => fatal ? AidKit : Want(severe, pool);

    internal static bool Ready(string kind, string[] slotKinds, int inBag, bool fromBag)
        => inBag > 0 && (fromBag || Array.IndexOf(slotKinds ?? Array.Empty<string>(), kind) >= 0);

    private static readonly string[] AidKitOrder = { AidKit, Salve, Herbal };
    private static readonly string[] SalveOrder = { Salve, Herbal };
    private static readonly string[] HerbalOrder = { Herbal, Salve };
    private static readonly string[] WoundOrder = { Heavy, Light };

    internal static string Pick(string want, Func<string, bool> ready, bool woundOpen)
    {
        foreach (var kind in want == AidKit ? AidKitOrder : want == Salve ? SalveOrder : HerbalOrder)
            if (ready(kind)) return kind;
        if (!woundOpen) return null;
        foreach (var kind in WoundOrder)
            if (ready(kind)) return kind;
        return null;
    }

    internal static string From(string kind, string[] slotKinds)
    {
        for (var i = 0; slotKinds != null && i < slotKinds.Length && i < SlotNames.Length; i++)
            if (slotKinds[i] == kind) return SlotNames[i];
        return "bag";
    }

    internal static string NoneReason(int inBag, bool fromBag) => !fromBag && inBag > 0 ? "none:noslot" : "none";

    // The kind behind an item key: one of Core's bandages or the game's aid kit, else null.
    internal static string KindOf(string key)
    {
        if (key == AidKitItemKey) return AidKit;
        return BandageRules.KindOf(key) switch
        {
            BandageRules.Kind.Salve => Salve,
            BandageRules.Kind.Herbal => Herbal,
            BandageRules.Kind.Heavy => Heavy,
            BandageRules.Kind.Light => Light,
            _ => null
        };
    }

    // A light wound without running bleeding loses a whole point every three seconds and closes with the last one, about when a bandage would
    // be on: the care after a fight leaves it. Every other wound is dressed as before, a lethal one always. Not asked in a fight, where the
    // bandage's own heal counts too, and not for the player's bandages.
    internal const double LastPoint = 1.0;
    internal const string Closing = "none:closing";

    internal static bool ClosesByItself(WoundRules.Stage stage, double buffer, bool bleeding)
        => stage == WoundRules.Stage.Light && !bleeding && buffer > 0 && buffer <= LastPoint;

    internal readonly record struct BagCounts(int Salves, int Herbals, int Heavies, int Lights, int Kits)
    {
        internal int Bandages => Salves + Herbals + Heavies + Lights;
    }

    internal static string Slots(string[] slotKinds)
    {
        var parts = new string[SlotNames.Length];
        for (var i = 0; i < SlotNames.Length; i++)
            parts[i] = (i == 0 ? "q" : "e" + i) + ":" + (slotKinds != null && i < slotKinds.Length && slotKinds[i] != null ? slotKinds[i] : "-");
        return string.Join(",", parts);
    }

    internal static string Safety(int nearest, bool nearestNeutral, float pool)
    {
        if (nearest > 1 || nearestNeutral || pool < EmergencyPool) return "use";
        return "wait:nearest";
    }

    internal static string Line(string unit, string item, string trigger, float pool, string stage, bool bleeding, int nearest, bool taunted,
        string result, string from, string slots, bool fromBag, BagCounts bag, long tick, bool fatal)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDAGE unit={0} item={1} trigger={2} pool={3:0.00} stage={4} bleeding={5} nearest={6} taunted={7} result={8} from={9} slots={10} bagopt={11} salves={12} herbals={13} heavies={14} lights={15} tick={16}",
            unit, item ?? "-", trigger ?? "-", pool, stage ?? "-", bleeding ? 1 : 0, nearest == int.MaxValue ? -1 : nearest, taunted ? 1 : 0, result,
            from ?? "-", slots ?? "-", fromBag ? 1 : 0, bag.Salves, bag.Herbals, bag.Heavies, bag.Lights, tick)
            + (fatal ? " kits=" + bag.Kits.ToString(CultureInfo.InvariantCulture) : "");

    internal const float LostSeconds = 4f;

    internal const float AidKitLostSeconds = 10f;

    internal static float LostSecondsFor(string item) => item == AidKit ? AidKitLostSeconds : LostSeconds;

    internal static string LostReason(bool dead, bool down, bool stunned) => dead ? "dead" : down ? "down" : stunned ? "stun" : "unknown";

    internal static string LostLine(string unit, string item, float waited, string reason, string behaviour, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDAGE_LOST unit={0} item={1} waited={2:0.0} reason={3} behaviour={4} tick={5}",
            unit, item ?? "-", waited, reason, behaviour ?? "-", tick);
}
