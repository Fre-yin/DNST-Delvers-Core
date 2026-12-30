using HarmonyLib;
#if BEPINEX
using MonsterPatrolHandler = global::Refactor.Runtime.MonsterPatrolHandler;
#else
using MonsterPatrolHandler = Il2CppRefactor.Runtime.MonsterPatrolHandler;
#endif

namespace DungeonSettlersDelvers.Core;

// A patrol of the game's starts in a room, and the game leaves out every patrol group hostile to a kind (SubFactionType) of that
// room's monster group; the dead count while their corpse is on the map. Core's bandits are of the kind NPC, which is hostile to
// every kind the patrols have: from a room with weak bandits none was left, GetPatrolData threw, and the patrol and the rest of
// the tick were lost. When all NPC entries come from Core's bandits, they are taken out of the list the game made for this one
// question (PatrolRoomRules.Kept). A room with an NPC of the game's keeps the game's list.
// SpawnNextPatrolGroup takes one room after the other from its queue: the queue as it was at the start and its size at the
// question tell the room. CORE_PATROL_BANDIT_ROOM per freed question.
internal static class PatrolBanditRooms
{
    private const int LogCap = 60;
    private static int lines;
    private static MonsterPatrolHandler handler;
    private static string[] rooms;

    internal static void Reset()
    {
        handler = null;
        rooms = null;
        lines = 0;
    }

    internal static void Begin(MonsterPatrolHandler patrols)
    {
        handler = null;
        rooms = null;
        var queue = patrols?._patrolSpawnQueue;
        var size = queue?._size ?? 0;
        if (size <= 0) return;
        var slots = queue._array;
        if (slots == null || slots.Length < size) return;
        var ids = new string[size];
        for (var i = 0; i < size; i++) ids[i] = slots[(queue._head + i) % slots.Length];
        handler = patrols;
        rooms = ids;
    }

    internal static void Free(int region, int phase, Il2CppSystem.Collections.Generic.List<SubFactionType> kinds)
    {
        if (handler == null || rooms == null || kinds == null || kinds._size <= 0) return;
        var room = PatrolRoomRules.RoomOf(rooms, handler._patrolSpawnQueue?._size ?? 0);
        if (room == null) return;
        var entries = kinds._items;
        var listed = new int[kinds._size];
        for (var i = 0; i < listed.Length; i++) listed[i] = (int)entries[i];
        if (Array.IndexOf(listed, CoreUnitRules.SubFactionNpc) < 0) return;
        var (bandits, dead) = BanditsOf(room);
        var kept = PatrolRoomRules.Kept(listed, CoreUnitRules.SubFactionNpc, bandits);
        if (kept == null) return;
        for (var i = 0; i < kept.Length; i++) entries[i] = (SubFactionType)kept[i];
        kinds._size = kept.Length;
        kinds._version++;
        if (lines++ < LogCap) DelversHost.Info(PatrolRoomRules.Line(region, phase, room, bandits, dead, kept));
    }

    private static (int All, int Dead) BanditsOf(string room)
    {
        var group = handler._rawDungeonData?.GetRoomData(room)?.GetMonsterGroup();
        var entities = handler._runtimeMapData?._entity;
        int all = 0, dead = 0;
        for (var i = 0; group != null && entities != null && i < group.Count; i++)
        {
            if (!entities.TryGetEntity(group[i], out var entity)) continue;
            var unit = entity?.TryCast<UnitEntity>();
            if (unit == null || !CoreUnitRules.IsCoreUnit(unit.Key) || (int)unit.SubFaction != CoreUnitRules.SubFactionNpc) continue;
            all++;
            if (unit.IsDead) dead++;
        }
        return (all, dead);
    }
}

[HarmonyPatch(typeof(MonsterPatrolHandler), nameof(MonsterPatrolHandler.SpawnNextPatrolGroup))]
internal static class PatrolBanditRoomsQueuePatch
{
    private static void Prefix(MonsterPatrolHandler __instance)
    {
        try { PatrolBanditRooms.Begin(__instance); }
        catch (Exception ex) { DelversHost.Warning("CORE_PATROL_BANDIT_ROOM_FAILED stage=queue (the choice stays the game's): " + ex.Message); }
    }
}

[HarmonyPatch(typeof(DataSheetManager), nameof(DataSheetManager.GetPatrolGroupData))]
internal static class PatrolBanditRoomsChoicePatch
{
    private static void Prefix(DungeonRegion region, int phase, Il2CppSystem.Collections.Generic.List<SubFactionType> subFactions)
    {
        try { PatrolBanditRooms.Free((int)region, phase, subFactions); }
        catch (Exception ex) { DelversHost.Warning("CORE_PATROL_BANDIT_ROOM_FAILED stage=choice (the choice stays the game's): " + ex.Message); }
    }
}
