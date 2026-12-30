using UnityEngine;
#if BEPINEX
using CombatState = global::Refactor.CombatState;
using InMapDataInterface = global::Refactor.InMapDataInterface;
#else
using CombatState = Il2CppRefactor.CombatState;
using InMapDataInterface = Il2CppRefactor.InMapDataInterface;
#endif

namespace DungeonSettlersDelvers.Core;

// The enemies that have not noticed the group, or only just, and are targets all the same, because no enemy that is awake counts for it
// (GroupAiSleepersRules). One look at the map per tick of the game.
internal static class GroupAiSleepers
{
    private static readonly HashSet<string> targets = new(StringComparer.Ordinal);
    // When an enemy last struck a member, hit or not.
    private static readonly Dictionary<string, float> strikes = new(StringComparer.Ordinal);
    // When an enemy was last seen fighting here.
    private static readonly Dictionary<string, float> fought = new(StringComparer.Ordinal);
    private static long lookedAt = -1;
    private static bool logged;
    private static int surprisedLogged;
    private static int lines;

    internal static void Reset()
    {
        targets.Clear();
        strikes.Clear();
        fought.Clear();
        lookedAt = -1;
        logged = false;
        lines = 0;
    }

    internal static void OnAttacked(UnitEntity attacker) => strikes[attacker.Guid.ToString()] = GameClock.Now;

    internal static bool IsTarget(UnitEntity foe)
    {
        if (foe == null || !GroupAiFormation.Active) return false;
        var tick = CoreGame.Flow?._campaignData?.TimeData?.Tick ?? 0;
        if (tick != lookedAt)
        {
            lookedAt = tick;
            Look(tick);
        }
        return targets.Contains(foe.Guid.ToString());
    }

    private static void Look(long tick)
    {
        targets.Clear();
        if (CoreGame.InMap is not { } inMap || inMap.TryCast<InMapDataInterface>() is not { } view) return;
        var members = new List<Vector2Int>();
        var inGrid = new List<Vector2Int>();
        foreach (var member in TacticalFormation.MapMembers())
        {
            if (member.IsDead) continue;
            var at = inMap.GetLogicalPosition(member.Guid);
            members.Add(at);
            if (GroupAiGuardRules.InGrid((at.x, at.y), GroupAiFormation.Center, 0)) inGrid.Add(at);
        }
        var now = GameClock.Now;
        var asleep = new List<(UnitEntity Foe, bool Surprised)>();
        foreach (var foe in CoreGame.MapUnits())
        {
            if (foe.IsDead || foe.Faction != FactionType.Enemy || GroupAiExcluded.Has(foe.Guid.ToString()) || GroupAiBandits.IsDowned(foe)) continue;
            if (CoreGame.Component<CombatInfoComponent>(foe.Cast<IEntity>())?.GetCombatState() is not { } state) continue;
            var guid = foe.Guid.ToString();
            var inCombat = state == CombatState.InCombat;
            if (inCombat) fought[guid] = now;
            var fights = GroupAiSleepersRules.Fights(inCombat, state == CombatState.Awaring, now, fought.TryGetValue(guid, out var last) ? last : float.NegativeInfinity);
            if (state != CombatState.Unawared)
            {
                var away = Nearest(inMap, members, foe, out var visible, view);
                if (GroupAiSleepersRules.CountsAwake(fights, away, visible, now, strikes.TryGetValue(guid, out var at) ? at : float.NegativeInfinity))
                {
                    if (logged) Log(GroupAiSleepersRules.AwakeLine(guid, away, inCombat, fights && GroupAiFightStartRules.InSight(away, visible), tick));
                    logged = false;
                    return;
                }
            }
            if (!fights) asleep.Add((foe, state == CombatState.Awaring));
        }
        string first = null;
        var nearest = 0;
        var surprised = 0;
        foreach (var (foe, isSurprised) in asleep)
        {
            var distance = Nearest(inMap, inGrid, foe, out var seen, view);
            if (!GroupAiSleepersRules.IsTarget(false, distance, seen)) continue;
            targets.Add(foe.Guid.ToString());
            if (isSurprised) surprised++;
            if (first != null && distance >= nearest) continue;
            first = foe.Guid.ToString();
            nearest = distance;
        }
        if (first == null) logged = false;
        else if (!logged || surprised != surprisedLogged)
        {
            Log(GroupAiSleepersRules.Line(first, nearest, targets.Count, surprised, logged, tick));
            logged = true;
            surprisedLogged = surprised;
        }
    }

    private static void Log(string line)
    {
        if (lines++ < GroupAiSleepersRules.LogCap) GroupAiPolicy.Log(line);
    }

    // The cells to the nearest of these places. seen is asked only within reach, it is the dearer look.
    private static int Nearest(IInMapDataSupplier inMap, List<Vector2Int> places, UnitEntity foe, out bool seen, InMapDataInterface view)
    {
        var nearest = int.MaxValue;
        foreach (var from in places) nearest = Math.Min(nearest, GroupAiSituation.Distance(from, GroupAiFormation.NearestCell(inMap, from, foe.Cast<IEntity>())));
        seen = GroupAiFightStartRules.InSight(nearest, true) && view.IsEntityInPlayerVision(foe.Guid);
        return nearest;
    }
}
