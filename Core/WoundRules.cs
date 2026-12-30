namespace DungeonSettlersDelvers.Core;

internal static partial class WoundRules
{
    internal enum Stage { None = 0, Light = 1, Deep = 2, Heavy = 3, Fatal = 4 }

    internal const double BufferPerStack = 10.0;
    internal const double DeepShare = 0.10;
    internal const double HeavyShare = 0.25;

    // When the unit's health cannot be read (a load before the first tick): about a party member's.
    internal const double DefaultMaxLife = 700.0;

    internal static double MaxLifeOr(double maxLife) => maxLife > 0 && !double.IsInfinity(maxLife) ? maxLife : DefaultMaxLife;

    internal static double DeepFrom(double maxLife) => DeepShare * MaxLifeOr(maxLife);
    internal static double HeavyFrom(double maxLife) => HeavyShare * MaxLifeOr(maxLife);

    internal const double TicksPerSecond = 60.0;

    internal static int Stacks(double buffer)
        => buffer <= 0 ? 0 : (int)Math.Ceiling(buffer / BufferPerStack - 1e-9);

    internal static Stage StageOf(double buffer, double maxLife)
    {
        if (!(buffer > 0)) return Stage.None;
        if (buffer >= HeavyFrom(maxLife) - 1e-9) return Stage.Heavy;
        return buffer >= DeepFrom(maxLife) - 1e-9 ? Stage.Deep : Stage.Light;
    }

    internal static Stage StageOf(double buffer, double maxLife, bool fatal)
        => !(buffer > 0) ? Stage.None : fatal ? Stage.Fatal : StageOf(buffer, maxLife);

    internal const string FromHeavyOnlyKey = "wounds.fatal.fromheavyonly";
    internal const double FatalHealFactor = 0.5;

    internal static bool BecomesFatal(double buffer, double maxLife, double life, bool fromHeavyOnly)
    {
        if (!(buffer > 0) || double.IsNaN(life)) return false;
        if (fromHeavyOnly && StageOf(buffer, maxLife) < Stage.Heavy) return false;
        return buffer >= Math.Max(0, life);
    }

    internal static bool LeavesFatal(double buffer, double life) => !double.IsNaN(life) && buffer < Math.Max(0, life);

    internal static double FatalRecovery(bool fatal, double headBefore, bool sourced, double amount)
        => fatal && !sourced && !double.IsNaN(headBefore) && headBefore <= 0 && amount > 0 ? amount : 0;

    internal static int EffectStacks(Stage stage, int stacks) => stage == Stage.Fatal ? 1 : Math.Max(0, stacks);

    // The buffer after taking the game's bleeding stacks in.
    internal static double TakeOver(double buffer, int bleedingStacks) => Hit(buffer, bleedingStacks);

    // The stacks a hit added to the game's bleeding, read from the count before and after the game's own apply. At the game's
    // cap the count no longer rises; then the hit's own stacks count as they came.
    internal static int BleedingAdded(int before, int after, int hitStacks)
    {
        var added = after - before;
        return added <= 0 && after > 0 && after == before ? hitStacks : added;
    }

    // A unit lies when it has AFFECTER_Deadly or is unconscious (the game's category, GroupAiBandits.IsDowned).
    internal static bool IsLying(bool deadly, bool downed) => deadly || downed;

    internal static double Hit(double buffer, int stacks) => Math.Max(0, buffer) + Math.Max(0, stacks) * BufferPerStack;

    internal static double SecondsPerPoint(Stage stage, bool inBed)
    {
        var seconds = stage switch
        {
            Stage.Light => 3.0,
            Stage.Deep => 1.0,
            Stage.Heavy => 0.5,
            Stage.Fatal => 0.5,
            _ => double.PositiveInfinity
        };
        return inBed ? seconds * 2 : seconds;
    }

    internal static bool DrainsHead(double body) => !(body > 0);

    internal static float FillTo(float barMin, float barWidth, float bandMin, float bandWidth, float to)
        => bandWidth > 0f ? Math.Clamp((barMin + to * barWidth - bandMin) / bandWidth, 0f, 1f) : 0f;

    internal static (float From, float To)? BandShare(bool head, Stage stage, double buffer, double body, double headHealth, float fill)
    {
        if (stage == Stage.None || !(buffer > 0) || !(fill > 0)) return null;
        var health = head ? headHealth : body;
        var drain = head ? buffer - Math.Max(0, body) : buffer;
        if (!(health > 0) || !(drain > 0)) return null;
        return (fill * (float)Math.Clamp((health - drain) / health, 0, 1), fill);
    }

    internal static bool BlocksHeadRegeneration(Stage stage, double body, double head, bool portal)
        => stage != Stage.None && DrainsHead(body) && head > 0 && !portal;

    // The game tick that lies the given game seconds after tick (TicksPerSecond).
    internal static long TickAfter(long tick, double seconds) => tick + (long)Math.Round(Math.Max(0, seconds) * TicksPerSecond);

    internal const int TrailMinCells = 2;
    internal const float TrailStainSeconds = 60f;
    internal const int TrailMaxStains = 6;

    internal static int Cells(int dx, int dy) => Math.Max(Math.Abs(dx), Math.Abs(dy));

    internal const int SpotMinCells = 1;
    internal const float SpotSeconds = 6f;
    internal const int SpotMaxPerUnit = 3;

    // The game numbers its own blood effects by unit and effect id (GuidInt(unit, id), ids 0 to GameVfxIdMax), and a Guid that
    // is still alive only stacks on that effect (VFXView.CreateVFX). Core's effects count from FxGuidBase on, so none of them
    // shares a Guid with one of the game's: one that did would keep the game's effect alive.
    internal const int FxGuidBase = 1_000_000;
    internal const int GameVfxIdMax = GameVfxIds.Highest;
    internal static int FxIndex(int counter) => FxGuidBase + counter;

    internal const int BleedingVfx = GameVfxIds.Bleeding;
    internal const int BleedingAlwaysVfx = GameVfxIds.BleedingAlways;
    internal static bool HidesGameBleed(int vfxId, bool woundsOn, bool partyMember, bool bodyBlood)
        => woundsOn && partyMember && bodyBlood && (vfxId == BleedingVfx || vfxId == BleedingAlwaysVfx);

    internal static string BloodSpot(Stage stage, bool hasLastSpot, int cellsSinceLastSpot, double stillSeconds = double.PositiveInfinity,
        double needStill = 0, double sinceLastSpot = 0)
        => stage < Stage.Deep || stillSeconds < needStill
            || (hasLastSpot && cellsSinceLastSpot < SpotMinCells && sinceLastSpot < PoolRenewSeconds) ? null : "pool";

    internal const double PoolRenewSeconds = SpotSeconds - 1.5;

    internal static bool LyingMarksAllowed(double stillSeconds, double needStill) => stillSeconds >= needStill;

    internal const string PoolStillKey = "wounds.fx.poolstillseconds";
    internal const double PoolStillDefault = 2.0;

    internal static double PoolStill(double? setting)
        => setting is { } value && !double.IsNaN(value) ? Math.Clamp(value, 0.0, 30.0) : PoolStillDefault;

    internal static double StillSeconds(bool known, int cellsMoved, double before, double seconds)
        => known && cellsMoved == 0 ? before + Math.Max(0, seconds) : 0;

    internal static int GroundStain(int counter) => GroundStainFirst + (counter & 1);
    internal const int GroundStainFirst = 45;

    internal static int BodyMarkPicture(int counter) => 44 + counter % 3;

    internal static string GroundLine(string unit, string kind, int vfx, int index, int of, long tick)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture, "CORE_WOUND_FX_GROUND unit={0} kind={1} vfx={2} n={3}/{4} tick={5}",
            unit, kind, vfx, index, of, tick);

    internal static string FxSkipLine(string unit, string reason) => "CORE_WOUND_FX_SKIP unit=" + unit + " reason=" + reason;

    internal static bool EndsAtDeath(double buffer, int bleeding, int effectStacks) => buffer > 0 || bleeding > 0 || effectStacks > 0;

    internal static string DeathLine(string unit, string source, bool party, double buffer, int bleeding, int effectStacks)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "CORE_WOUND_DEATH unit={0} source={1} party={2} buffer={3:0.0}->0 bleeding={4}->0 effect={5}->0",
            unit, source, party ? 1 : 0, buffer, bleeding, effectStacks);

    internal static int BodyMarks(Stage stage) => stage switch
    {
        Stage.Light => 1,
        Stage.Deep => 2,
        Stage.Heavy => 3,
        Stage.Fatal => 3,
        _ => 0
    };

    internal static bool LeavesTrail(Stage stage, bool hasLastStain, int cellsSinceLastStain)
        => stage >= Stage.Heavy && (!hasLastStain || cellsSinceLastStain >= TrailMinCells);

    internal static int Drain(Stage stage, bool inBed, double seconds, ref double carry)
    {
        var per = SecondsPerPoint(stage, inBed);
        if (double.IsInfinity(per) || !(seconds > 0))
        {
            if (stage == Stage.None) carry = 0;
            return 0;
        }
        carry += seconds / per;
        var points = (int)Math.Floor(carry);
        carry -= points;
        return points;
    }

    internal const double FatalHealFloor = 0.25;

    internal static double FatalFactor(double buffer, double maxLife)
    {
        var max = MaxLifeOr(maxLife);
        return !(buffer > max) ? FatalHealFactor : Math.Max(FatalHealFloor, FatalHealFactor * max / buffer);
    }

    internal static double HealFactor(Stage stage, double buffer, double maxLife)
        => stage == Stage.Fatal ? FatalFactor(buffer, maxLife) : HealFactor(stage);

    internal static double HealFactor(Stage stage) => stage switch
    {
        Stage.Light => 0.90,
        Stage.Deep => 0.80,
        Stage.Heavy => 0.70,
        Stage.Fatal => FatalHealFactor,
        _ => 1.0
    };

    internal enum HealKind { Sourced, Regeneration, Portal }

    // Below this, a capped heal leaves no overheal (float rounding of the game's split).
    internal const double OverhealEpsilon = 0.01;

    internal static HealKind KindOf(bool from, bool execution, bool portal)
        => from || execution ? HealKind.Sourced : portal ? HealKind.Portal : HealKind.Regeneration;

    internal static string HealLine(string unit, string stat, string source, HealKind kind, Stage stage, double amountIn, double amountOut,
        double room, double buffer, long tick, double factor = double.NaN)
        => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "CORE_WOUND_HEAL unit={0} stat={1} src={2} kind={3} tier={4} in={5:0.0} out={6:0.0} room={7:0.0} buffer={8:0.0} tick={9}",
            unit, stat, source, kind == HealKind.Sourced ? "sourced" : kind == HealKind.Portal ? "portal" : "regen",
            stage.ToString().ToLowerInvariant(), amountIn, amountOut, Room(room), buffer, tick)
            + (double.IsNaN(factor) ? "" : " factor=" + factor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));

    internal static double Room(double room) => double.IsNaN(room) || room < 0 ? 0 : room;

    internal static (double Heal, double Buffer) Heal(Stage stage, HealKind kind, double amount, double current, double max, double factor)
    {
        if (stage == Stage.None || !(amount > 0)) return (Math.Max(0, amount), 0);
        switch (kind)
        {
            case HealKind.Regeneration:
                return (0, 0);
            case HealKind.Portal:
                return (amount, amount);
            default:
                var heal = amount * factor;
                var room = Math.Max(0, max - Math.Max(0, current));
                return (heal, Math.Max(0, heal - room));
        }
    }

    internal enum Roll { None, Extra, Jump }

    internal const double ExtraChance = 0.12;
    internal const double JumpChance = 0.03;
    internal const double EliteChanceFactor = 2.0;
    internal const int ExtraStacks = 3;
    internal const double JumpCooldownSeconds = 30.0;

    internal const double TraitBleedChance = 0.30;
    internal const int TraitBleedStacks = 2;

    internal static Roll RollOf(double value, bool elite, WoundFloorRules.Chances chances)
    {
        var factor = elite ? EliteChanceFactor : 1.0;
        var jump = chances.Jump * factor;
        if (value < jump) return Roll.Jump;
        return value < jump + chances.Extra * factor ? Roll.Extra : Roll.None;
    }

    internal static Roll Limit(Roll roll, double secondsSinceJump)
        => roll == Roll.Jump && secondsSinceJump < JumpCooldownSeconds ? Roll.Extra : roll;

    internal static double AfterRoll(double buffer, Roll roll, double maxLife)
    {
        switch (roll)
        {
            case Roll.Extra:
                return Hit(buffer, ExtraStacks);
            case Roll.Jump:
                var stage = StageOf(buffer, maxLife);
                if (stage >= Stage.Heavy) return Hit(buffer, ExtraStacks);
                var first = stage == Stage.Deep ? HeavyFrom(maxLife) : DeepFrom(maxLife);
                return Math.Max(Math.Max(0, buffer), first);
            default:
                return Math.Max(0, buffer);
        }
    }

    internal static string Describe(Roll roll) => roll switch
    {
        Roll.Extra => "extra",
        Roll.Jump => "jump",
        _ => "none"
    };

    internal static string Describe(Stage stage) => stage switch
    {
        Stage.Light => "light",
        Stage.Deep => "deep",
        Stage.Heavy => "heavy",
        Stage.Fatal => "lethal",
        _ => "none"
    };
}
