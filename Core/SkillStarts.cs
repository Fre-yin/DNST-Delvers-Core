using HarmonyLib;
#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using Execution = global::Refactor.Combat.Execution;
using ExecutionSystem = global::Refactor.Tick.ExecutionSystem;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using Execution = Il2CppRefactor.Combat.Execution;
using ExecutionSystem = Il2CppRefactor.Tick.ExecutionSystem;
#endif

namespace DungeonSettlersDelvers.Core;

// A unit that begins a skill or a basic attack, before its first strike lands.
public sealed class DelversSkillStart
{
    internal DelversSkillStart(string skill, bool basicAttack, IEntity user, IEntity target, IInMapDataSupplier map, bool byPlayer)
    {
        ByPlayer = byPlayer;
        Skill = skill;
        BasicAttack = basicAttack;
        User = user;
        Target = target;
        Map = map;
    }

    public string Skill { get; }
    // The player had the unit use it, by a click or a key; false for automatic use and for the group AI. Since API 1.32.0.
    public bool ByPlayer { get; }
    public bool BasicAttack { get; }
    public IEntity User { get; }
    // The unit it is aimed at; null when it is aimed at a cell.
    public IEntity Target { get; }
    public IInMapDataSupplier Map { get; }
}

public static partial class DelversCoreRuntime
{
    internal static readonly PackHandlerRegistry SkillStarts = CoreRegistries.Track(new PackHandlerRegistry());

    // Reports every skill and basic attack a unit begins, on either side. The strike itself follows after the skill's start delay, so
    // what the handler gives the target is there in time. Dispose the lease to end it. Since API 1.20.0.
    public static IDisposable RegisterSkillStarts(string packId, Action<DelversSkillStart> handler)
    {
        lock (Gate)
        {
            if (!initialized) throw new InvalidOperationException("Dungeon Settlers Delvers Core is not initialized.");
            return SkillStarts.Register(packId, handler);
        }
    }

    // Whether something a unit has ready may take it to this enemy without a word of the player: not while the player steers it, up to
    // three seconds after the end of the walk or skill, and not while the player's order on another enemy stands. Since API 1.32.0.
    public static bool GoesByItself(IEntity unit, IEntity foe)
    {
        var member = unit?.TryCast<UnitEntity>();
        return member != null && foe != null && GroupAiPlayerHandRules.GoesByItself(GroupAiStance.PlayerSteers(member.Guid.ToString()),
            GroupAiChase.StandingTarget(member)?.Guid.ToString(), foe.Guid.ToString());
    }

    // Whether a skill that carries a member of the party along would set it down in an area skill of another member that is announced or
    // still runs. False for a member the group AI does not lead or the player steers. Since API 1.38.0.
    public static bool LandsInOwnArea(IEntity unit, int x, int y)
    {
        var member = unit?.TryCast<UnitEntity>();
        if (member == null || !GroupAiZones.Any) return false;
        var id = member.Guid.ToString();
        return GroupAiZoneRules.WaitsToAttack(GroupAiSettings.Enabled, member.Faction == FactionType.Player, GroupAiExcluded.Has(id), GroupAiPlayerHand.Steers(member), false)
            && GroupAiZones.InOwnZone(id, x, y);
    }
}

[HarmonyPatch(typeof(ExecutionSystem), nameof(ExecutionSystem.Publish))]
internal static class SkillStartPatch
{
    private static bool failed;

    private static void Postfix(ExecutionSystem __instance, Execution execution)
    {
        var entries = DelversCoreRuntime.SkillStarts.All;
        if (execution == null) return;
        try
        {
            if (!execution.IsActiveBehaviour) return;
            var context = execution.Context;
            var skill = context?.Publisher?.TryCast<ActiveSkill_Base>();
            if (skill == null || context.User == null) return;
            SkillProtection.OnStart(skill, context.User);
            if (entries.Length == 0) return;
            var start = new DelversSkillStart(skill.Key, skill.IsBasicAttackSkill, context.User, context.TargetEntity, __instance._inMapData,
                GroupAiPlayerAction.Orders(context.User.Guid.ToString(), skill.Key));
            foreach (var entry in entries) PackHandlerRegistry.Run(entry, start, HandlerFailed);
        }
        catch (Exception ex)
        {
            if (failed) return;
            failed = true;
            DelversHost.Error("CORE_SKILL_START_FAILED: " + ex);
        }
    }

    private static void HandlerFailed(PackHandlerRegistry.Entry entry, Exception ex)
        => DelversHost.Error($"CORE_SKILL_START_HANDLER_FAILED pack={entry.Pack}: {ex}");
}
