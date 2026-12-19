using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationTempo
{
    private const string Template = "AFFECTER_Slow";

    private sealed class Member
    {
        internal int Stacks;
        internal float Speed = float.NaN;
        internal float PerStack = TacticalFormationTempoRules.FirstPerStack;
    }

    private static readonly Dictionary<Guid, Member> seen = new();
    private static string lastLine;
    private static bool pending;
    private static bool mayCarry = true;

    internal static void ResetLifecycle()
    {
        seen.Clear();
        lastLine = null;
        pending = false;
        mayCarry = true;
    }

    // Core's effect row: hidden, without duration and categories (no cleanse or immunity of the game takes it), one point of
    // MovementSpeed per stack.
    internal static void Register(AffecterSheet sheet)
    {
        if (sheet?._affecterTable == null) return;
        var (ok, row) = CoreAffecterRows.Add(sheet, TacticalFormationTempoRules.EffectKey, Template,
            "Formation tempo: the faster members walk at the slowest one's speed; Core sets the stacks.", null, false,
            TacticalFormationTempoRules.MaxStacks, false, Array.Empty<string>(), false, exposed: false);
        if (!ok)
        {
            DelversHost.Warning("CORE_TACTICAL_TEMPO_REGISTER_FAILED template=" + Template);
            return;
        }
        if (row == null) return;
        row.AdjustStatsPerStack[StatType.MovementSpeed] = -1f;
        row.AdjustStatsPerStackData = new Il2CppStringArray(new[] { "MovementSpeed_-1" });
        DelversHost.Info($"CORE_TACTICAL_TEMPO_REGISTERED key={TacticalFormationTempoRules.EffectKey} template={Template} absolute={row.IsAbsolute}");
    }

    internal static void BeginLook()
    {
        if (pending) Release();
        pending = true;
    }

    internal static void Look(List<UnitEntity> party, HashSet<Guid> members, bool fight, Func<UnitEntity, bool> lying)
    {
        pending = false;
        var on = CoreSaveStore.Current?.FormationTempo == true;
        var counted = new List<(UnitEntity Unit, Guid Guid, Member State, int Stacks, float Speed)>();
        var left = new List<string>();
        foreach (var unit in party)
        {
            var guid = CoreGame.GuidOf(unit);
            if (!members.Contains(guid))
            {
                if (StacksOf(unit) is var outside and > 0) Set(unit, outside, 0);
                seen.Remove(guid);
                continue;
            }
            var stacks = StacksOf(unit);
            var why = !on || fight ? null : unit.IsDead ? "dead" : !TacticalFormation.IsOn(guid) ? "off" : lying(unit) ? "lying" : null;
            var speed = on && !fight && why == null ? CoreGame.Stat(unit, StatType.MovementSpeed) : float.NaN;
            if (on && !fight && why == null && !(speed > 0f)) why = "still";
            if (!on || fight || why != null)
            {
                if (why != null) left.Add(guid.ToString("D").Substring(0, 8) + ":" + why);
                if (stacks > 0) Set(unit, stacks, 0);
                seen.Remove(guid);
                continue;
            }
            if (!seen.TryGetValue(guid, out var state)) seen[guid] = state = new Member();
            state.PerStack = TacticalFormationTempoRules.PerStack(state.Stacks, state.Speed, stacks, speed, state.PerStack);
            counted.Add((unit, guid, state, stacks, speed));
        }
        var owns = new List<float>();
        foreach (var entry in counted) owns.Add(TacticalFormationTempoRules.Own(entry.Speed, entry.Stacks, entry.State.PerStack));
        var cap = TacticalFormationTempoRules.Cap(on, fight, owns);
        var slowed = new List<string>();
        foreach (var entry in counted)
        {
            var target = cap is { } value ? TacticalFormationTempoRules.Stacks(entry.Stacks, entry.Speed, value, entry.State.PerStack) : 0;
            if (target != entry.Stacks) Set(entry.Unit, entry.Stacks, target);
            entry.State.Stacks = entry.Stacks;
            entry.State.Speed = entry.Speed;
            if (target > 0) slowed.Add(entry.Guid.ToString("D").Substring(0, 8) + ":" + target);
        }
        if (slowed.Count > 0) mayCarry = true;
        var line = TacticalFormationTempoRules.Line(on, on && fight, cap, counted.Count, string.Join(",", left), string.Join(",", slowed));
        if (line != lastLine) GroupAiPolicy.Log(line);
        lastLine = line;
    }

    internal static string Status()
    {
        var stacks = new List<string>();
        foreach (var unit in CoreGame.PlayerUnits(false))
            if (StacksOf(unit) is var count and > 0) stacks.Add(CoreGame.GuidOf(unit).ToString("D").Substring(0, 8) + ":" + count);
        return $"on={(CoreSaveStore.Current?.FormationTempo == true ? 1 : 0)} stacks={(stacks.Count == 0 ? "-" : string.Join(",", stacks))}";
    }

    private static void Release()
    {
        seen.Clear();
        if (!mayCarry) return;
        var maps = CoreGame.Flow?._inMapDatas;
        if (maps == null) return;
        foreach (var entry in maps)
            foreach (var unit in CoreGame.PlayerUnits(entry.Key, true))
                if (StacksOf(unit) is var count and > 0) Set(unit, count, 0, entry.Key);
        mayCarry = false;
        const string line = "CORE_TACTICAL_TEMPO released";
        if (lastLine != line) GroupAiPolicy.Log(line);
        lastLine = line;
    }

    private static int StacksOf(UnitEntity unit)
    {
        var affecters = CoreGame.Affecters(unit);
        return affecters != null && affecters.Has(TacticalFormationTempoRules.EffectKey) ? affecters.GetStack(TacticalFormationTempoRules.EffectKey) : 0;
    }

    private static void Set(UnitEntity unit, int from, int to, MapType? map = null)
    {
        var on = map ?? (CoreGame.TryMapOfPartyMember(unit, out var found) ? found : CoreGame.CurrentMap);
        try { CoreGame.Apply(on, new AffecterApplyData(unit.Cast<IEntity>(), TacticalFormationTempoRules.EffectKey, to - from, 0f, false, null).Cast<IApplyData>()); }
        catch (Exception ex) { TacticalFormationButton.ReportOnce("CORE_TACTICAL_TEMPO_FAILED: " + ex.Message); }
    }
}
