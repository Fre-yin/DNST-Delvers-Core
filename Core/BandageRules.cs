namespace DungeonSettlersDelvers.Core;

internal static class BandageRules
{
    internal enum Kind { Light, Heavy, Herbal, Salve, Kit }

    internal const string AidKitItemKey = "ITEM_AidKit";
    internal const string OintmentItemKey = "ITEM_Ointment";
    internal const string WildHerbItemKey = "ITEM_WildHerb";
    internal const string OintmentSkillKey = "SKILL_Ointment";
    internal const string WildHerbSkillKey = "SKILL_WildHerb";
    // The game's skill of its aid kit: Core orders it on the unit itself, the game uses it to rescue a fallen comrade.
    internal const string AidKitSkillKey = "SKILL_AidKit";

    internal static Kind? KindOf(string itemKey)
    {
        if (itemKey == BandageText.LightItemKey) return Kind.Light;
        if (itemKey == BandageText.HeavyItemKey) return Kind.Heavy;
        if (itemKey == BandageText.HerbalItemKey) return Kind.Herbal;
        if (itemKey == BandageText.SalveItemKey) return Kind.Salve;
        return null;
    }

    internal static Kind? KindOnOther(string itemKey) => KindOf(itemKey) ?? itemKey switch
    {
        WildHerbItemKey => Kind.Light,
        AidKitItemKey => Kind.Kit,
        _ => null
    };

    // The two bandages of first aid and the aid kit also take a share of the game's bleeding.
    internal static bool CutsBleeding(Kind kind) => kind == Kind.Herbal || kind == Kind.Salve || kind == Kind.Kit;

    // The share of the game's bleeding stacks a bandage of first aid takes, all for the aid kit; 0 for the others.
    internal static double BleedingCutShare(Kind kind)
        => kind == Kind.Kit ? 1.0 : kind == Kind.Salve ? WoundRules.SalveBleedingCut : kind == Kind.Herbal ? WoundRules.HerbalBleedingCut : 0;

    // Whether the bandage counts as used for its heal alone at any missing health (DidNothing): only the salve. The others heal too
    // (BandageHealRules), and are used up for it when the player puts them on (healsAlone).
    internal static bool UsedForItsHeal(Kind kind) => kind == Kind.Salve;

    internal static double ShareOf(Kind kind)
        => kind == Kind.Light ? WoundRules.LightBandageShare : kind == Kind.Heavy ? WoundRules.HeavyBandageShare : WoundRules.ClosesWound;

    // Why a bandage may not be put on for its heal alone; null: it may, at any health, as it also heals what is lost while it runs. Only
    // Core's four bandages heal, a fallen unit is not healed, and a bandage a stronger running heal would keep out does nothing.
    internal const string RefusalNoHeal = "nowound";
    internal const string RefusalFallen = "fallen";
    internal const string RefusalStrongerHeal = "stronger-heal";

    internal static string HealRefusal(bool heals, bool fallen, bool healTakesOver)
    {
        if (!heals) return RefusalNoHeal;
        if (fallen) return RefusalFallen;
        return healTakesOver ? null : RefusalStrongerHeal;
    }

    // Checked before the unit takes the bandage in hand: with an open wound, for the two of first aid with the game's bleeding alone,
    // or for its heal alone (HealRefusal).
    internal static bool AllowsUse(bool woundOpen, Kind kind, int bleedingStacks, bool healsAlone = false)
        => woundOpen || healsAlone || (CutsBleeding(kind) && bleedingStacks > 0);

    // The game asks before the target is known: put on another unit the helper's own wounds do not count, the target is checked
    // when it is chosen (TakesOnOther).
    internal static bool PassesGate(bool onOther, bool userWoundOpen, Kind kind, int userBleedingStacks, bool healsAlone = false)
        => onOther || AllowsUse(userWoundOpen, kind, userBleedingStacks, healsAlone);

    internal static bool TakesOnOther(Kind? kind, bool woundOpen, int bleedingStacks, bool fallen = false, bool healsAlone = false)
        => kind == Kind.Kit && fallen ? false
            : kind is Kind known ? AllowsUse(woundOpen, known, bleedingStacks, healsAlone) : woundOpen || bleedingStacks > 0;

    // On a heavy wound the herbal bandage takes half of the blood loss.
    internal static double BufferAfter(WoundRules.Stage stageBefore, Kind kind, double buffer, double maxLife, bool fatalCloses)
        => TakesFatalShare(stageBefore, kind)
            ? WoundRules.FatalBandage(buffer, kind == Kind.Salve, maxLife, fatalCloses)
            : stageBefore == WoundRules.Stage.Heavy && kind == Kind.Herbal
                ? Math.Max(0, buffer) * (1 - WoundRules.HerbalHeavyCut)
                : WoundRules.Bandage(buffer, ShareOf(kind), maxLife);

    internal static bool TakesFatalShare(WoundRules.Stage stageBefore, Kind kind)
        => stageBefore == WoundRules.Stage.Fatal && (kind == Kind.Herbal || kind == Kind.Salve);

    internal const string RefusalNoItem = "native:noitem";
    internal const string RefusalNoRule = "native:norule";
    internal const string RefusalNotParty = "native:notparty";
    internal const string RefusalNoAffecters = "native:noaffecters";
    internal const string RefusalDown = "native:down";
    internal const string RefusalNoWound = "native:nowound";

    internal readonly struct AidKitFacts
    {
        internal AidKitFacts(bool hasItem, bool woundsRule, bool woundOpen, bool livingPartyMember, bool hasAffecters, bool down, int bleedingStacks)
        {
            HasItem = hasItem;
            WoundsRule = woundsRule;
            WoundOpen = woundOpen;
            LivingPartyMember = livingPartyMember;
            HasAffecters = hasAffecters;
            Down = down;
            BleedingStacks = bleedingStacks;
        }

        internal bool HasItem { get; }
        internal bool WoundsRule { get; }
        internal bool WoundOpen { get; }
        internal bool LivingPartyMember { get; }
        internal bool HasAffecters { get; }
        internal bool Down { get; }
        internal int BleedingStacks { get; }
    }

    // The kit also stops a bleeding completely before the unit is down. Null: Core takes the Q over and orders the kit on the
    // unit, whatever the stage (a lethal wound included); else the reason the game's own handler runs. A fallen unit is the
    // game's own case ("down").
    internal static string AidKitRefusal(AidKitFacts facts)
    {
        if (!facts.HasItem) return RefusalNoItem;
        if (!facts.WoundsRule && !facts.WoundOpen) return RefusalNoRule;
        if (!facts.LivingPartyMember) return RefusalNotParty;
        if (!facts.HasAffecters) return RefusalNoAffecters;
        if (facts.Down) return RefusalDown;
        if (!facts.WoundOpen && facts.BleedingStacks <= 0) return RefusalNoWound;
        return null;
    }

    // A kit put on a comrade (BandageOtherWatch): only the game using up this very kit for Core's skill opens an entry, one per use;
    // Core's dressing of that use closes it (Dressed, the helper's newest entry, as the dressing follows its own use at once). An
    // entry still open RefundAfterSeconds of game time later is due: the kit comes back. A kit that left the bag any other way
    // (dropped, given, traded, sold) opens nothing and closes nothing, so no kit is doubled and none is lost. A load or a new
    // campaign clears the ledger, as its times belong to the old clock.
    internal const double RefundAfterSeconds = 5.0;

    internal static bool ClosesKitEntry(bool onOther, Kind kind) => onOther && kind == Kind.Kit;

    // A kit Core's skill took into the helper's hand that was never used up (the use broke off, say the target walked away): the
    // game leaves it in the hand. Once the helper no longer uses an item, HandBackAfterSeconds after the aim, the kit goes back
    // (BandageOtherWatch, CORE_BANDAGE_BACK). A kit used up belongs to the ledger alone, so no kit comes back twice; a use still
    // running after HandWatchSeconds is let go.
    internal const double HandBackAfterSeconds = 2.0;
    internal const double HandWatchSeconds = 60.0;

    internal enum HandStep { Wait, Back, Done }

    // The skill is the one the item was aimed with: any other one of the helper is no use of it.
    internal static bool StillUsing(string taskSkill, string taskName, string aimedSkill)
        => (taskSkill != null && taskSkill == aimedSkill) || (taskName != null && taskName.Contains("UseItem", StringComparison.Ordinal));
    internal const string AidKitOtherSkillKey = "SKILL_DelversCoreAidKitOther";

    internal static HandStep HandBack(bool usedUp, bool stillUsing, bool carriesKit, double sinceAim)
    {
        if (usedUp) return HandStep.Done;
        if (sinceAim < HandBackAfterSeconds) return HandStep.Wait;
        if (stillUsing) return sinceAim >= HandWatchSeconds ? HandStep.Done : HandStep.Wait;
        return carriesKit ? HandStep.Back : HandStep.Done;
    }

    // A bandage put on that did nothing: the wound had closed, it takes none of the bleeding that is left, and it does not count for its
    // heal either (healsAlone, or the salve at any missing health). One that did a part is used up. Without a kind it is the game's ointment, whose heal also works against the bleeding.
    // Rescues: the game's own aid kit on a unit near death, which it brings back.
    internal static bool DidNothing(Kind? kind, bool woundOpen, int bleedingStacks, bool healthMissing, bool rescues = false, bool healsAlone = false)
        => !rescues && !healsAlone && !woundOpen && !(bleedingStacks > 0 && (kind == null || CutsBleeding(kind.Value))) && !(healthMissing && (kind == null || UsedForItsHeal(kind.Value)));

    // What becomes of a bandage that did nothing. The game takes a used item from the hand on its own time, so the bandage comes back only
    // once the hand is empty: until then there would be two of it. One still in the hand after UnusedWaitSeconds was never taken and goes
    // back from there. A helper that died with it in the hand has dropped it already.
    internal enum UnusedStep { Wait, Give, FromHand, Dropped }

    internal const double UnusedWaitSeconds = 1.0;

    internal static UnusedStep UnusedNext(bool dead, bool inHand, bool inHandWhenUsed, double since)
        => dead ? inHandWhenUsed ? UnusedStep.Dropped : UnusedStep.Give
            : !inHand ? UnusedStep.Give
            : since < UnusedWaitSeconds ? UnusedStep.Wait : UnusedStep.FromHand;

    // Whether a use the game asks about is watched for breaking off. Its aid kit asks only for a rescue, and a rescue that breaks off puts
    // the kit back into the bag by itself.
    internal static bool WatchedFromBag(string skillKey) => skillKey != AidKitSkillKey;

    internal sealed class KitLedger<T>
    {
        internal readonly struct Entry
        {
            internal Entry(Guid helper, T where, double goneAt)
            {
                Helper = helper;
                Where = where;
                GoneAt = goneAt;
            }

            internal Guid Helper { get; }
            internal T Where { get; }
            internal double GoneAt { get; }
        }

        private readonly List<Entry> open = new();

        internal int Count => open.Count;

        internal void UsedUp(Guid helper, T where, double at) => open.Add(new Entry(helper, where, at));

        internal bool Dressed(Guid helper)
        {
            for (var i = open.Count - 1; i >= 0; i--)
            {
                if (open[i].Helper != helper) continue;
                open.RemoveAt(i);
                return true;
            }
            return false;
        }

        internal List<Entry> Due(double now)
        {
            var due = open.FindAll(entry => now - entry.GoneAt >= RefundAfterSeconds);
            open.RemoveAll(entry => now - entry.GoneAt >= RefundAfterSeconds);
            return due;
        }

        internal void Clear() => open.Clear();
    }
}
