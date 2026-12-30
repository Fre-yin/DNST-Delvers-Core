#if BEPINEX
using BloomAttackRoutine = global::Refactor.Combat.AffecterRelated.AFFECTER_SolarBloom.Passive_SolarBloomAttack._AttackRoutine_d__8;
using BloomPassive = global::Refactor.Combat.AffecterRelated.AFFECTER_SolarBloom.Passive_SolarBloomAttack;
#else
using BloomAttackRoutine = Il2CppRefactor.Combat.AffecterRelated.AFFECTER_SolarBloom.Passive_SolarBloomAttack._AttackRoutine_d__8;
using BloomPassive = Il2CppRefactor.Combat.AffecterRelated.AFFECTER_SolarBloom.Passive_SolarBloomAttack;
#endif

namespace DungeonSettlersDelvers.Core;

// The healer's sun heart bloom (GroupAiSunHeartRules): one of her damage skills, with its own solar bloom as the target.
internal static partial class GroupAiPolicy
{
    private const string HealDamageRule = "heal-damage";
    private const int BloomLifeValue = 4;
    private const int BloomCap = 64;

    // The attack of each solar bloom seen, with its circle and the seconds it has stood.
    private static readonly Dictionary<string, BloomPassive> blooms = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Result, float At)> sunHeartLogged = new(StringComparer.Ordinal);

    // The solar bloom looks for a target once a second.
    internal static void NoteBloom(BloomAttackRoutine routine)
    {
        if (!GroupAiSettings.Enabled || routine.__1__state != 0) return;
        var passive = routine.__4__this;
        if (passive?.Owner == null) return;
        var key = passive.Owner.Guid.ToString();
        if (blooms.ContainsKey(key)) return;
        if (blooms.Count >= BloomCap) blooms.Clear();
        blooms[key] = passive;
    }

    private static void ResetSunHeart()
    {
        blooms.Clear();
        sunHeartLogged.Clear();
    }

    private sealed class BloomView
    {
        internal IEntity Bloom;
        internal string Why;
        internal int Foes;
        internal int Asleep;
        internal float Left;
        internal int Distance;
    }

    // Her solar bloom to grow now; null with the reason when none is.
    private static IEntity SunHeartTarget(GroupAiSituation s, GroupAiSituation.Slot slot, string leftOut, out string why)
    {
        BloomView best = null;
        var heals = s.AnyAllyBelow(GroupAiRules.HealShare);
        var buildings = s.InMap?.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var building = buildings[i];
            if (building == null || building.IsDead || building.Key != BanditTintRules.SolarBuilding || CoreGame.SummonerGuid(building.Cast<IEntity>()) != s.Guid) continue;
            var view = ViewOf(s, building.Cast<IEntity>(), slot, heals);
            if (best == null || ComesBefore(view, best)) best = view;
        }
        why = best == null ? "none" : leftOut ?? best.Why;
        NoteSunHeart(s, best, why ?? GroupAiSunHeartRules.Cast);
        return why == null ? best.Bloom : null;
    }

    private static bool ComesBefore(BloomView one, BloomView other)
        => (one.Why == null) == (other.Why == null) ? one.Foes > other.Foes : one.Why == null;

    private static BloomView ViewOf(GroupAiSituation s, IEntity bloom, GroupAiSituation.Slot slot, bool heals)
    {
        var view = new BloomView { Bloom = bloom, Distance = GroupAiSituation.Distance(s.Self.Position, s.PositionOf(bloom)) };
        var seen = Circle(bloom.Guid.ToString(), out var circle, out view.Left);
        if (seen)
        {
            Count(s, s.Enemies, circle, view);
            Count(s, s.Asleep, circle, view);
        }
        view.Why = GroupAiSunHeartRules.Refuses(heals, seen, InReach(s, view.Distance, slot.Range), view.Foes, view.Asleep, view.Left);
        return view;
    }

    // The solar bloom's own circle: the sun heart bloom takes the same one around the same cell, walls do not shut it off.
    private static bool Circle(string bloom, out HashSet<(int X, int Y)> circle, out float left)
    {
        circle = null;
        left = 0f;
        if (!blooms.TryGetValue(bloom, out var passive) || passive == null || passive.Pointer == IntPtr.Zero) return false;
        var area = passive._area;
        var values = passive.Values;
        if (area == null || area.Count == 0 || values == null || values.Length <= BloomLifeValue) return false;
        left = Math.Max(0f, values[BloomLifeValue] - passive._lifeTimeCounter);
        circle = new HashSet<(int X, int Y)>();
        for (var i = 0; i < area.Count; i++) circle.Add((area[i].x, area[i].y));
        return true;
    }

    // One that only just notices the group is neither in the fight nor asleep.
    private static void Count(GroupAiSituation s, List<GroupAiSituation.Figure> enemies, HashSet<(int X, int Y)> circle, BloomView view)
    {
        foreach (var enemy in enemies)
        {
            if (!GroupAiSunHeartRules.InCircle(circle, HeldBy(s, enemy))) continue;
            var state = CoreGame.Component<CombatInfoComponent>(enemy.Unit.Cast<IEntity>())?.GetCombatState();
            if (state == CombatState.InCombat) view.Foes++;
            else if (state == CombatState.Unawared) view.Asleep++;
        }
    }

    private static List<(int X, int Y)> HeldBy(GroupAiSituation s, GroupAiSituation.Figure enemy)
    {
        var cells = new List<(int X, int Y)> { (enemy.Position.x, enemy.Position.y) };
        var held = s.InMap.GetOccupyPositions(enemy.Unit.Guid);
        for (var i = 0; held != null && i < held.Count; i++) cells.Add((held[i].x, held[i].y));
        return cells;
    }

    private static void NoteSunHeart(GroupAiSituation s, BloomView view, string result)
    {
        var now = GameClock.Now;
        var known = sunHeartLogged.TryGetValue(s.Guid, out var last);
        if (!GroupAiSunHeartRules.LineDue(known ? last.Result : null, known ? GameClockRules.Since(now, last.At) : 0f, result, view != null)) return;
        sunHeartLogged[s.Guid] = (result, now);
        Log(GroupAiSunHeartRules.Line(s.Guid, view?.Bloom.Guid.ToString(), result, view?.Foes ?? 0, view?.Asleep ?? 0, view?.Left ?? 0f, view?.Distance ?? 0, Tick()));
    }
}
