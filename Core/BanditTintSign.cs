using HarmonyLib;
#if BEPINEX
using AffecterApplier = global::Refactor.Tick.DataApply.AffecterApplier;
using AffecterApplyData = global::Refactor.AffecterApplyData;
using SignSteps = global::Refactor.FX.AffecterApplyFX._HandleFX_d__1;
#else
using AffecterApplier = Il2CppRefactor.Tick.DataApply.AffecterApplier;
using AffecterApplyData = Il2CppRefactor.AffecterApplyData;
using SignSteps = Il2CppRefactor.FX.AffecterApplyFX._HandleFX_d__1;
#endif

namespace DungeonSettlersDelvers.Core;

// The signs of the states the bandits give, in orange (BanditTintSigns), on bandits and on others that are not on the player's side;
// those of the player's side keep the game's colours. The giver is read where the game's FX steps ask for the sign
// (AffecterApplyFX.HandleFX, its first step) from the state's apply data; the effect takes the colour when the game draws it
// (BanditTint.OnVfx).
internal static class BanditTintSign
{
    private static readonly BanditTintSigns signs = new();
    private static readonly HashSet<string> logged = new(StringComparer.Ordinal);

    internal static void Reset()
    {
        signs.Reset();
        logged.Clear();
    }

    internal static void OnAsked(AffecterApplyData data, string fx)
    {
        if (data?.Target == null) return;
        var bearer = data.Target.TryCast<UnitEntity>();
        if (!BanditTintSignRules.Takes(data.Key, OnPlayerSide(data.Target))) return;
        var bandit = BanditTintSkill.IsBandit(data.User) ? data.User.Guid.ToString() : null;
        signs.Ask(fx, bandit, data.Target.Guid.ToString(), data.Key, UnityEngine.Time.unscaledTime);
        // A bandit with a state nobody is named for keeps the game's sign: named once for each state.
        if (data.User == null && bearer != null && CoreUnitRules.IsCoreUnit(bearer.Key))
            Log("unknown", 0, fx, data.Key, null, null, data.Target.Guid.ToString(), bearer.Key, data.Key);
    }

    // The party, its summons, buildings and animals, and its allies.
    private static bool OnPlayerSide(IEntity bearer) => bearer.Faction is FactionType.Player or FactionType.Ally or FactionType.Livestock;

    internal static void OnGiven(AffecterApplyData data)
    {
        if (!signs.Any || data?.Target == null || BanditTintSkill.IsBandit(data.User)) return;
        var bearer = data.Target.Guid.ToString();
        var turned = signs.Given(bearer, data.Key, null);
        if (turned == null) return;
        foreach (var fx in turned)
        {
            BanditTint.GiveBack(fx);
            LogSign("mixed", 0, fx, signs.Of(fx));
        }
    }

    // The game drew an effect: its bandit when the sign is to be orange. handled: it is a state's sign, nothing else colours it.
    internal static string OnDrawn(string fx, int id, bool already, out bool handled)
    {
        var look = signs.Drawn(fx, already);
        handled = look != BanditTintSigns.Look.None;
        if (look is BanditTintSigns.Look.None or BanditTintSigns.Look.Game) return null;
        var sign = signs.Of(fx);
        if (look == BanditTintSigns.Look.Mixed)
        {
            BanditTint.GiveBack(fx);
            LogSign("mixed", id, fx, sign);
            return null;
        }
        LogSign("orange", id, fx, sign);
        return sign.Bandit;
    }

    internal static bool Stays(string fx, Func<int> count) => signs.Of(fx) != null && signs.Stays(fx, count());

    private static void LogSign(string result, int id, string fx, BanditTintSigns.Sign sign)
        => Log(result, id, fx, sign.State, sign.Bandit, KeyOf(sign.Bandit), sign.Bearer, KeyOf(sign.Bearer), sign.State + "|" + sign.Bandit + "|" + sign.Bearer);

    // One line per result and once.
    private static void Log(string result, int id, string fx, string state, string caster, string key, string bearer, string bearerKey, string once)
    {
        if (logged.Count >= BanditTintSignRules.LogCap || !logged.Add(result + "|" + once)) return;
        DelversHost.Info(BanditTintSignRules.Line(result, id, fx, state, caster, key, bearer, bearerKey));
    }

    private static string KeyOf(string id) => Guid.TryParse(id, out var guid) ? CoreGame.FindUnit(guid)?.Key : null;
}

// The first step asks for the sign and names its Guid; a state that ends, or one without a sign, leaves the Guid empty.
[HarmonyPatch(typeof(SignSteps), nameof(SignSteps.MoveNext))]
internal static class BanditTintSignPatch
{
    private static int failures;

    private static void Prefix(SignSteps __instance, out bool __state) => __state = __instance != null && __instance.__1__state == 0;

    private static void Postfix(SignSteps __instance, bool __state, bool __result)
    {
        if (!__state || !__result) return;
        try
        {
            var fx = __instance._guid_5__3;
            if (fx == Il2CppSystem.Guid.Empty) return;
            BanditTintSign.OnAsked(__instance.data?.TryCast<AffecterApplyData>(), fx.ToString());
        }
        catch (Exception ex) { if (++failures <= 3) DelversHost.Warning("CORE_SEED_TINT_FAILED sign: " + ex.Message); }
    }
}

// Every state that took hold or was lengthened passes here with its giver, also when the game draws nothing new.
[HarmonyPatch(typeof(AffecterApplier), "RecordSource")]
internal static class BanditTintSignGivenPatch
{
    private static int failures;

    private static void Postfix(AffecterApplyData data)
    {
        try { BanditTintSign.OnGiven(data); }
        catch (Exception ex) { if (++failures <= 3) DelversHost.Warning("CORE_SEED_TINT_FAILED sign-given: " + ex.Message); }
    }
}
