using System.Globalization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
#if BEPINEX
using EntityAI = global::Refactor.Task.EntityAI;
using StatUtility = global::Refactor.Component.Status.StatUtility;
#else
using EntityAI = Il2CppRefactor.Task.EntityAI;
using StatUtility = Il2CppRefactor.Component.Status.StatUtility;
#endif

namespace DungeonSettlersDelvers.Core;

internal static class CoreUnits
{
    private const string PlayerRowKey = "UNIT_PlayerUnit";
    private static bool statsReported;
    private static Dictionary<string, List<UnitProfileTableData>> profiles;
    private static UnitProfileTableData spawningProfile;
    private static CoreUnitRules.Definition spawningUnit;
    private const int DespawnLogCap = 200;
    private static int despawnLines;
    private static string spawningGuid;
    private static bool spawningDead;
    private static readonly Dictionary<string, UnitObject> bodies = new(StringComparer.Ordinal);

    internal static bool Active { get; private set; }

    internal static void Register(UnitTable table)
    {
        var rows = table?.tableDatas;
        if (rows == null) return;
        var player = Find(rows, PlayerRowKey);
        foreach (var unit in CoreUnitRules.All)
        {
            if (Find(rows, unit.Key) != null)
            {
                Active = true;
                continue;
            }
            var template = Find(rows, unit.Template);
            if (template == null)
            {
                DelversHost.Warning("CORE_UNIT_TEMPLATE_MISSING key=" + unit.Key + " template=" + unit.Template);
                continue;
            }
        var healthFactor = BanditArmorRules.HealthFactor(CoreSettings.Number(BanditArmorRules.HealthFactorKey));
        var health = BanditArmorRules.ScaledHealth(CoreUnitRules.HealthOf(template.MaxHealthTotal, CoreSettings.Number(CoreUnitRules.HealthKey(unit))), healthFactor * unit.HealthFactor);
            rows.Add(Copy(template, player, unit, health));
            Active = true;
            DelversHost.Info($"CORE_UNIT_REGISTERED key={unit.Key} template={unit.Template} faction={CoreUnitRules.FactionEnemy}/{CoreUnitRules.SubFactionNpc} pattern={CoreUnitRules.Pattern} standIn={CoreUnitRules.StandIn} skills={CoreUnitRules.SkillsFor(unit, true).Length} health={health.ToString("0", CultureInfo.InvariantCulture)}{(health == template.MaxHealthTotal ? "/template" : "/setting")} healthFactor={healthFactor.ToString("0.##", CultureInfo.InvariantCulture)} phys={rows[rows.Count - 1].PhysicalResistance.ToString("0.#", CultureInfo.InvariantCulture)} magic={rows[rows.Count - 1].MagicResistance.ToString("0.#", CultureInfo.InvariantCulture)} matk={CoreUnitRules.MagicAttackOf(unit, template.MagicAttackPower, CoreSettings.Number(CoreUnitRules.HealerMagicKey)).ToString("0.#", CultureInfo.InvariantCulture)} patk={rows[rows.Count - 1].PhysicalAttackPower.ToString("0.##", CultureInfo.InvariantCulture)}/{template.PhysicalAttackPower.ToString("0.##", CultureInfo.InvariantCulture)}");
        }
        ReadTuning();
    }

    private static void ReadTuning()
    {
        Lifebloom.NpcPercent = LifebloomRules.NpcPercent(CoreSettings.Number(LifebloomRules.NpcPercentKey));
        Lifebloom.NpcStatFactor = LifebloomRules.NpcStatFactor(CoreSettings.Number(LifebloomRules.NpcStatFactorKey));
        var bleed = EnemyAbilityRules.BanditBleedOf(CoreSettings.Number(EnemyAbilityRules.BanditBleedChanceKey), CoreSettings.Number(EnemyAbilityRules.BanditBleedStacksKey));
        EnemyAbilityRules.UseBanditBleed(bleed);
        DelversHost.Info($"CORE_UNIT_TUNING lifebloom={Lifebloom.NpcPercent.ToString("0.##", CultureInfo.InvariantCulture)}% statfactor={Lifebloom.NpcStatFactor.ToString("0.##", CultureInfo.InvariantCulture)} bleed={(bleed.Chance * 100.0).ToString("0.#", CultureInfo.InvariantCulture)}%x{bleed.Stacks}");
    }

    private static UnitTableData Copy(UnitTableData t, UnitTableData player, CoreUnitRules.Definition unit, float health)
    {
        var row = new UnitTableData();
        row.Key = unit.Key;
        row.DevComment1 = "Delvers Core: " + unit.Key;
        row.Dev_Art = t.Dev_Art;
        row.Dev_CopseArt = t.Dev_CopseArt;
        row.Faction = (FactionType)CoreUnitRules.FactionEnemy; // trap-ok: table row before any spawn
        row.SubFaction = (SubFactionType)CoreUnitRules.SubFactionNpc; // trap-ok: table row before any spawn
        row.DefaultTraits = new Il2CppStringArray(CoreUnitRules.RowValues(CoreUnitRules.TraitsFor(unit)));
        row.DefaultSkills = new Il2CppStringArray(CoreUnitRules.RowValues(CoreUnitRules.SkillsFor(unit, true)));
        row.OnDeathItemsAndDrops = new Il2CppStringArray(CoreUnitRules.RowValues(CorpseRules.BanditDeathLoot));
        row.FirstKillItemsAndDrops = new Il2CppStringArray(CoreUnitRules.RowValues(CorpseRules.BanditDeathLoot));
        row.BehaviourType = (EntityAI)CoreUnitRules.BehaviourDefaultEnemy;
        row.CombatPattern = CoreUnitRules.Pattern;
        row.OnDeathExp = t.OnDeathExp;
        row.BloodType = t.BloodType;
        row.Size = new Il2CppStructArray<int>(new[] { t.Size[0], t.Size[1] });
        row.SpriteHeight = player?.SpriteHeight ?? t.SpriteHeight;
        row.BodyHealthRatio_Head = t.BodyHealthRatio_Head;
        row.BodyHealthRatio_Body = t.BodyHealthRatio_Body;
        row.MaxHealthTotal = health;
        row.PhysicalAttackPower = CoreUnitRules.PhysicalAttackOf(unit, t.PhysicalAttackPower);
        row.MagicAttackPower = HealerRowMagic(unit, t.MagicAttackPower) * unit.MagicFactor;
        row.AttackSpeed = t.AttackSpeed;
        row.CriticalChance = t.CriticalChance;
        row.PhysicalResistance = unit.ArmorBonus is double physical ? BanditArmorRules.RowResistance(t.PhysicalResistance, physical, null)
            : BanditArmorRules.RowResistance(t.PhysicalResistance,
                CoreSettings.Number(BanditArmorRules.Key(null, unit.Role, "physical")), CoreSettings.Number(BanditArmorRules.Key(null, null, "physical")));
        row.MagicResistance = unit.ArmorBonus is double magic ? BanditArmorRules.RowResistance(t.MagicResistance, magic, null)
            : BanditArmorRules.RowResistance(t.MagicResistance,
                CoreSettings.Number(BanditArmorRules.Key(null, unit.Role, "magic")), CoreSettings.Number(BanditArmorRules.Key(null, null, "magic")));
        row.MovementSpeed = t.MovementSpeed;
        row.VisionRange = t.VisionRange;
        return row;
    }

    internal static void ReportStats()
    {
        if (Active && !statsReported)
        {
            statsReported = true;
            foreach (var unit in CoreUnitRules.All)
                DelversHost.Info("CORE_UNIT_STATS key=" + unit.Key + " ok=" + (StatUtility.GetDefaultStats(unit.Key) != null ? "true" : "false"));
            var forms = Profiles();
            var parts = new List<string>();
            foreach (var pair in forms) parts.Add(pair.Key + "=" + pair.Value.Count);
            DelversHost.Info("CORE_UNIT_PROFILES forms=" + string.Join(",", parts));
            var loader = ResourceLoader.Instance;
            var prefabs = new List<string>();
            foreach (var pair in forms)
            {
                UnitObject prefab = null;
                try { prefab = loader?.LoadUnitObject(CoreUnitRules.PlayerPrefabPrefix + pair.Key); }
                catch (Exception) { }
                prefabs.Add(pair.Key + "=" + (prefab != null ? "ok" : "missing"));
            }
            DelversHost.Info("CORE_UNIT_PREFABS " + string.Join(",", prefabs));
        }
    }

    private static float HealerRowMagic(CoreUnitRules.Definition unit, float template)
    {
        var row = CoreUnitRules.MagicAttackOf(unit, template, CoreSettings.Number(CoreUnitRules.HealerMagicKey));
        if (unit?.Role != "healer") return row;
        var normal = CoreUnitRules.NormalMagicPerModifier;
        DelversHost.Info(GroupAiHealerSeedRules.MagicSetLine(CoreUnitRules.EffectiveOf(row, normal), normal, row));
        return row;
    }

    internal static void BeginSpawn(UnitEntity entity)
    {
        spawningProfile = null;
        spawningUnit = null;
        spawningGuid = null;
        spawningDead = entity != null && entity.IsDead;
        if (entity != null && CoreUnitRules.TryGet(entity.Key, out var definition))
        {
            var forms = Profiles();
            var guid = CoreGame.GuidOf(entity);
            var form = CoreUnitRules.PickForm(guid, CoreUnitRules.HumanFormsFor(definition), CoreUnitRules.OtherFormsFor(definition),
                f => forms.TryGetValue(f, out var list) ? list.Count : 0);
            var pool = form != null ? forms[form] : null;
            var index = pool == null ? -1 : CoreUnitRules.ProfileIndexIn(guid, pool.Count);
            if (index >= 0)
            {
                spawningProfile = pool[index];
                spawningUnit = definition;
                spawningGuid = entity.Guid.ToString();
                CorpseKeep.NoteLoadedCorpse(entity);
            }
        }
    }

    internal static void EndSpawn() => BeginSpawn(null);

    internal static string PrefabFor(string key)
        => spawningUnit != null && key == spawningUnit.Key
            ? CoreUnitRules.PlayerPrefabPrefix + CoreUnitRules.VisualTypeOf(spawningProfile.Key)
            : null;

    internal static string Fallback(string key)
    {
        if (spawningUnit == null || key != spawningUnit.Key) return null;
        var form = CoreUnitRules.HumanFormsFor(spawningUnit)[0];
        var forms = Profiles();
        if (!forms.TryGetValue(form, out var pool) || pool.Count == 0) return null;
        var missing = spawningProfile?.Key;
        spawningProfile = pool[CoreUnitRules.ProfileIndexIn(Guid.TryParse(spawningGuid, out var guid) ? guid : Guid.Empty, pool.Count)];
        DelversHost.Warning("CORE_UNIT_PREFAB_FALLBACK key=" + key + " missing=" + (missing ?? "-") + " profile=" + spawningProfile.Key);
        return CoreUnitRules.PlayerPrefabPrefix + form;
    }

    internal static void Dress(UnitObject unitObject)
    {
        if (spawningUnit == null || unitObject == null) return;
        var visual = unitObject.GetComponentInChildren<UnitVisual>(true);
        if (visual == null)
        {
            DelversHost.Warning("CORE_UNIT_VISUAL_MISSING key=" + spawningUnit.Key);
            return;
        }
        visual.SetProfileData(new UnitProfileData(spawningProfile));
        var undressed = spawningGuid != null && Guid.TryParse(spawningGuid, out var guid) && CorpseKeep.IsUndressed(guid);
        var partGone = spawningDead && BossItems.PartGone(spawningUnit);
        var equipment = new BodyPartsStringDictionary();
        foreach (var (part, item) in CoreUnitRules.EquipInfo(spawningUnit, undressed, partGone))
            equipment.Add(Enum.Parse<BodyPartsType>(part), item);
        visual.RefreshAllEquipment(equipment);
        visual.PaintAll();
        if (spawningGuid != null) bodies[spawningGuid] = unitObject;
        DelversHost.Info($"CORE_UNIT_DRESSED key={spawningUnit.Key} profile={spawningProfile.Key} form={CoreUnitRules.VisualTypeOf(spawningProfile.Key)} kit={spawningUnit.Kit.Length} undressed={(undressed ? 1 : 0)}");
    }

    internal static bool DrawNaked(string guid, CoreUnitRules.Definition definition) => DrawCorpse(guid, definition, true, false);

    internal static bool DrawCorpse(string guid, CoreUnitRules.Definition definition, bool undressed, bool partGone)
    {
        if (guid == null || definition == null || !bodies.TryGetValue(guid, out var body) || body == null) return false;
        var visual = body.GetComponentInChildren<UnitVisual>(true);
        if (visual == null) return false;
        var equipment = new BodyPartsStringDictionary();
        foreach (var (part, item) in CoreUnitRules.EquipInfo(definition, undressed, partGone))
            equipment.Add(Enum.Parse<BodyPartsType>(part), item);
        visual.RefreshAllEquipment(equipment);
        visual.PaintAll();
        return true;
    }

    internal static void ForgetBody(string guid)
    {
        if (guid != null) bodies.Remove(guid);
    }

    internal static void ClearBodies() => bodies.Clear();

    // The kit as items on the bandit's cell, through the game's own spawn request.
    internal static void DropKit(MapType map, UnitEntity unit)
    {
        if (unit == null || !CoreUnitRules.TryGet(unit.Key, out var definition)) return;
        var inMap = CoreGame.InMapOf(map);
        if (inMap == null) return;
        var at = inMap.GetLogicalPosition(unit.Guid);
        var items = CoreUnitRules.DropItems(definition, BossItems.PartGone(definition));
        foreach (var item in items)
        {
            KitDrops.NoteDrop(item, at);
            CoreGame.Enqueue(new SpawnItemRequested(map, item, at).Cast<IEventData>());
        }
        DelversHost.Info($"CORE_UNIT_DROPPED key={unit.Key} items={string.Join(",", items)} at={at.x},{at.y}");
    }

    internal static void ReportDespawn(MapType map, UnitEntity unit)
    {
        if (unit != null && CoreUnitRules.IsCoreUnit(unit.Key) && despawnLines++ < DespawnLogCap)
            DelversHost.Info($"CORE_UNIT_DESPAWNED key={unit.Key} unit={CoreGame.GuidOf(unit):D} dead={unit.IsDead} map={map}");
    }

    // The game's visual profiles of every form the bandits may take (CoreUnitRules.HumanForms, OtherForms), each form in a
    // fixed order, read once. Profiles are numbered from 0 or 1 per form, gaps end a form after a few misses.
    private static Dictionary<string, List<UnitProfileTableData>> Profiles()
    {
        if (profiles != null) return profiles;
        var sheets = DataSheetManager.Instance;
        var byForm = new Dictionary<string, List<UnitProfileTableData>>(StringComparer.Ordinal);
        if (sheets != null)
        {
            foreach (var form in CoreUnitRules.HumanForms) byForm[form] = Read(sheets, form);
            foreach (var form in CoreUnitRules.OtherForms) byForm[form] = Read(sheets, form);
        }
        profiles = byForm;
        return profiles;
    }

    private static List<UnitProfileTableData> Read(DataSheetManager sheets, string form)
    {
        var sorted = new SortedDictionary<string, UnitProfileTableData>(StringComparer.Ordinal);
        var misses = 0;
        for (var i = 0; i < 100 && misses < 5; i++)
        {
            var profile = sheets.GetUnitProfileData(CoreUnitRules.ProfilePrefix(form) + i);
            if (profile == null) { misses++; continue; }
            misses = 0;
            if (CoreUnitRules.IsRotationProfile(profile.Key)) sorted[profile.Key] = profile;
        }
        return new List<UnitProfileTableData>(sorted.Values);
    }

    private static UnitTableData Find(Il2CppSystem.Collections.Generic.List<UnitTableData> rows, string key)
    {
        for (var i = 0; i < rows.Count; i++)
            if (rows[i] != null && rows[i].Key == key) return rows[i];
        return null;
    }
}
