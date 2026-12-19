using HarmonyLib;
#if BEPINEX
using AffecterExecutionData = global::Refactor.Combat.AffecterExecutionData;
using DamageExecutionData = global::Refactor.Combat.DamageExecutionData;
using DamageExecutionLog = global::Refactor.Combat.DamageExecutionLog;
using IExecutionData = global::Refactor.Combat.IExecutionData;
using RuntimeMapData = global::Refactor.Runtime.RuntimeMapData;
#else
using AffecterExecutionData = Il2CppRefactor.Combat.AffecterExecutionData;
using DamageExecutionData = Il2CppRefactor.Combat.DamageExecutionData;
using DamageExecutionLog = Il2CppRefactor.Combat.DamageExecutionLog;
using IExecutionData = Il2CppRefactor.Combat.IExecutionData;
using RuntimeMapData = Il2CppRefactor.Runtime.RuntimeMapData;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class SummonProbe
{
    private static readonly Dictionary<string, (int Party, int Core)> hits = new(StringComparer.Ordinal);
    internal static bool On;

    internal static void Reset()
    {
        On = false;
        effectLines.Clear();
        hits.Clear();
    }

    private static readonly Dictionary<string, int> effectLines = new(StringComparer.Ordinal);

    internal static void OnDamage(IExecutionData data)
    {
        var affecter = data?.TryCast<AffecterExecutionData>();
        if (affecter != null)
        {
            OnAffecter(affecter);
            return;
        }
        var damage = data?.TryCast<DamageExecutionData>();
        var user = damage?.User;
        if (user == null || DelversSummons.OwnerOf(user).Length == 0) return;
        var amount = damage.GetLog()?.TryCast<DamageExecutionLog>()?.TotalDamage ?? 0f;
        if (amount <= 0f) return;
        var target = damage.Target?.TryCast<UnitEntity>();
        if (target == null) return;
        Effect(user, target.Cast<IEntity>(), "damage", amount);
        var id = user.Guid.ToString();
        hits.TryGetValue(id, out var count);
        if (target.Faction == FactionType.Player) count.Party++;
        else if (CoreUnitRules.IsCoreUnit(target.Key)) count.Core++;
        hits[id] = count;
    }

    private static void OnAffecter(AffecterExecutionData affecter)
    {
        var user = affecter.User;
        var target = affecter.Target;
        if (user == null || target == null || DelversSummons.OwnerOf(user).Length == 0) return;
        Effect(user, target, "affecter:" + (affecter.Key ?? "-"), 0f);
    }

    private static void Effect(IEntity user, IEntity target, string kind, float amount)
    {
        var id = user.Guid.ToString();
        if (id == target.Guid.ToString()) return;
        effectLines.TryGetValue(id, out var written);
        if (written >= SummonSideRules.EffectCap || (written == 0 && effectLines.Count >= SummonSideRules.EffectSummons)) return;
        effectLines[id] = written + 1;
        var owner = DelversSummons.OwnerUnitOf(user);
        var ownerKind = owner == null ? "none" : CoreUnitRules.IsCoreUnit(owner.Key) ? "core" : "party";
        DelversHost.Info(SummonSideRules.EffectLine(id, ownerKind, target.Guid.ToString(), SideOf(target), kind, amount));
    }

    private static string SideOf(IEntity target)
    {
        var unit = target.TryCast<UnitEntity>();
        if (unit == null) return "other";
        if (unit.Faction == FactionType.Player) return "party";
        if (CoreUnitRules.IsCoreUnit(unit.Key)) return "bandit";
        if (DelversSummons.OwnerOf(target).Length == 0) return "other";
        var owner = DelversSummons.OwnerUnitOf(target);
        return owner == null ? "other" : CoreUnitRules.IsCoreUnit(owner.Key) ? "bandit-summon" : owner.Faction == FactionType.Player ? "party-summon" : "other";
    }

    internal static string Status(string ownerGuid)
    {
        On = true;
        var inMap = CoreGame.InMap;
        UnitEntity owner = null;
        UnitEntity party = null;
        foreach (var unit in CoreGame.MapUnits())
        {
            if (SummonOwnerRules.IsOwnedBy(unit.Guid.ToString(), ownerGuid)) owner = unit;
            if (party == null && unit.Faction == FactionType.Player && !unit.IsDead) party = unit;
        }
        var entries = new List<string>();
        foreach (var summon in DelversSummons.SummonsOf(ownerGuid))
        {
            var unit = summon.TryCast<UnitEntity>();
            if (unit == null) continue;
            var cells = -1;
            if (owner != null && inMap != null)
            {
                var a = inMap.GetLogicalPosition(unit.Guid);
                var b = inMap.GetLogicalPosition(owner.Guid);
                cells = Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));
            }
            hits.TryGetValue(unit.Guid.ToString(), out var count);
            entries.Add(SummonSideRules.Entry(unit.Guid.ToString(), unit.Key, (int)unit.Faction, (int)unit.SubFaction, unit.IsDead, cells,
                party == null ? null : FactionRelationInfo.GetRelation(summon, party.Cast<IEntity>()).ToString(),
                party != null && EntityExtensions.IsHostile(summon, party.Cast<IEntity>()), // trap-ok: probe line only, the game's own answer
                owner == null ? null : FactionRelationInfo.GetRelation(summon, owner.Cast<IEntity>()).ToString(), count.Party, count.Core,
                Registered(inMap, unit, party, owner)));
        }
        return "summons=" + entries.Count + (entries.Count == 0 ? "" : " " + string.Join("|", entries));
    }

    internal static string Targets(string ownerGuid)
    {
        var owner = Guid.TryParse(ownerGuid, out var guid) ? CoreGame.FindUnit(guid) : null;
        var info = owner == null ? null : CoreGame.Component<CombatInfoComponent>(owner.Cast<IEntity>());
        var own = info?.GetForceAttackTarget() ?? info?.GetCombatTarget();
        var parts = new List<string>();
        foreach (var summon in DelversSummons.SummonsOf(ownerGuid))
            parts.Add(summon.Guid.ToString() + "=" + (CoreGame.Component<CombatInfoComponent>(summon)?.GetCombatTarget()?.Guid.ToString() ?? "-")
                      + "@" + SummonFollowTarget.Seen(summon.Guid.ToString()));
        return "owner=" + (own?.Guid.ToString() ?? "-") + " " + string.Join(",", parts);
    }

    private static string Registered(IInMapDataSupplier inMap, UnitEntity unit, UnitEntity party, UnitEntity owner)
    {
        try
        {
            var combat = inMap?.TryCast<InMapDataInterface>()?._runtimeData?.TryCast<RuntimeMapData>()?._combat;
            if (combat == null) return null;
            var toParty = party == null ? -1 : combat.IsHostileTo(unit.Guid, party.Guid) ? 1 : 0;
            var toOwner = owner == null || owner.IsDead ? -1 : combat.IsHostileTo(unit.Guid, owner.Guid) ? 1 : 0;
            return SummonSideRules.Pair(toParty, toOwner);
        }
        catch (Exception) { return null;  }
    }
}

[ProbeGroup(CoreProbeRules.Effects)]
[HarmonyPatch(typeof(TickEvent), "CallOnAfterProcess")]
internal static class SummonProbeDamagePatch
{
    private static void Postfix(IExecutionData data)
    {
        if (!SummonProbe.On) return;
        try { SummonProbe.OnDamage(data); }
        catch (Exception ex) { ApocalypseHooks.Report("summon-probe-damage", ex); }
    }
}
