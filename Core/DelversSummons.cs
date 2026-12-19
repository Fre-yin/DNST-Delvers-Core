using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;

namespace DungeonSettlersDelvers.Core;

// The summoner of a summon. The game keeps the summoner's GUID on the summon itself, UnitEntity.Summoner and
// BuildingEntity.Summoner, as a Nullable<Guid>. Through the interop wrapper it arrives boxed the way IL2CPP boxes a nullable, so
// HasValue and Value read the wrong bytes. The backing field is read in place instead (SummonerRules). Public for the packs.
public static class DelversSummons
{
    private const string Field = "<Summoner>k__BackingField";
    private static int unitOffset = -1;
    private static int buildingOffset = -1;

    // The summoner's GUID in the format of unit.Guid.ToString(), "" when the entity was not summoned or the field is not
    // readable.
    public static string SummonerGuid(IEntity entity)
    {
        if (entity == null) return "";
        try
        {
            var unit = entity.TryCast<UnitEntity>();
            if (unit != null) return Read(unit, ref unitOffset, Il2CppClassPointerStore<UnitEntity>.NativeClassPtr, "unit");
            var building = entity.TryCast<BuildingEntity>();
            if (building != null) return Read(building, ref buildingOffset, Il2CppClassPointerStore<BuildingEntity>.NativeClassPtr, "building");
        }
        catch (Exception) {  }
        return "";
    }

    private static readonly SummonOwnerRules order = new();

    internal static string OwnerOf(IEntity summon) => SummonerGuid(summon);

    internal static UnitEntity OwnerUnitOf(IEntity summon)
        => Guid.TryParse(OwnerOf(summon), out var owner) ? CoreGame.FindUnitOnAnyMap(owner, out _) : null;

    internal static bool IsCoreOwned(IEntity summon)
    {
        var owner = OwnerUnitOf(summon);
        if (owner != null) return CoreUnitRules.IsCoreUnit(owner.Key);
        var id = OwnerOf(summon);
        return id.Length > 0 && CorpseKeep.IsDeadBandit(id);
    }

    internal static List<IEntity> SummonsOf(string owner) => SummonsIn(owner, CoreGame.InMap, true);

    internal static List<IEntity> SummonsOf(string owner, MapType map) => SummonsIn(owner, CoreGame.InMapOf(map), false);

    private static List<IEntity> SummonsIn(string owner, IInMapDataSupplier inMap, bool shown)
    {
        var result = new List<IEntity>();
        if (string.IsNullOrEmpty(owner) || inMap == null) return result;
        var found = new Dictionary<string, IEntity>(StringComparer.Ordinal);
        var alive = new HashSet<string>(StringComparer.Ordinal);
        var units = inMap.GetAliveUnitsOnMap();
        for (var i = 0; units != null && i < units.Count; i++)
        {
            var unit = units[i];
            if (unit == null || unit.IsDead) continue;
            Note(unit.Cast<IEntity>(), owner, found, alive);
        }
        var buildings = inMap.GetCombatableBuildingsOnMap();
        for (var i = 0; buildings != null && i < buildings.Count; i++)
        {
            var building = buildings[i];
            if (building == null || building.IsDead) continue;
            Note(building.Cast<IEntity>(), owner, found, alive);
        }
        if (shown) order.Keep(alive);
        foreach (var id in order.Sort(found.Keys)) result.Add(found[id]);
        return result;
    }

    private static void Note(IEntity entity, string owner, Dictionary<string, IEntity> found, HashSet<string> alive)
    {
        var summoner = OwnerOf(entity);
        if (summoner.Length == 0) return;
        var id = entity.Guid.ToString();
        alive.Add(id);
        order.Note(id);
        if (SummonOwnerRules.IsOwnedBy(summoner, owner)) found[id] = entity;
    }

    internal static void Forget() => order.Clear();

    private static string Read(Il2CppObjectBase entity, ref int offset, IntPtr type, string kind)
    {
        if (offset < 0)
        {
            var field = type == IntPtr.Zero ? IntPtr.Zero : IL2CPP.GetIl2CppField(type, Field);
            offset = field == IntPtr.Zero ? 0 : (int)IL2CPP.il2cpp_field_get_offset(field);
            DelversHost.Info(SummonerRules.FieldLine(kind, offset));
        }
        if (!SummonerRules.FieldUsable(offset) || entity.Pointer == IntPtr.Zero) return "";
        var address = entity.Pointer + offset;
        var bytes = new byte[16];
        Marshal.Copy(address + SummonerRules.ValueOffset, bytes, 0, 16);
        return SummonerRules.GuidText(Marshal.ReadByte(address) != 0, bytes);
    }
}
