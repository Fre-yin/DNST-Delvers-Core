namespace DungeonSettlersDelvers.Core;

internal static class WeakBanditRules
{
    internal const string KeyPart = "ForestBanditWeak";
    internal const int Levels = 3;
    internal const float Factor = 0.4f;
    internal static readonly double[] ArmorBonusByLevel = { 20.0, 25.0, 30.0 };
    internal static readonly float[] HealthByLevel = { Factor, 0.3f, Factor };
    internal const double TauntFactor = 0.75;
    internal const double TauntBreakDrop = 0.35;

    internal sealed class Class
    {
        internal string Suffix;
        internal string Role;
        internal string Template;
        internal string Basic;
        internal string WeaponSkill;
        internal string[] TreeSkills;
        internal string[][] Variants = Array.Empty<string[]>();
        internal string[] Level3Skills = Array.Empty<string>();
        internal string[][] VariantLevel3Skills = Array.Empty<string[]>();
        internal bool OnlyVariantsRolled;
        internal string[] Passives;
        internal (string Part, string Item)[][] KitByLevel;
    }

    private const string Body = CoreUnitRules.Body;
    private const string Head = CoreUnitRules.Head;
    private const string Primary = CoreUnitRules.Primary;
    private const string Secondary = CoreUnitRules.Secondary;
    private const string Brawler = "UNIT_GoblinBrawler";
    private const string Worker = "UNIT_GoblinWorker";

    internal static readonly Class[] Classes =
    {
        new Class
        {
            Suffix = "Guard", Role = "guard", Template = Brawler, Basic = "SKILL_BasicClubAttack", WeaponSkill = "SKILL_StunCharge",
            TreeSkills = new[] { "SKILL_ShieldUp", "SKILL_IronClad" }, Passives = new[] { "SKILL_Fortified", "SKILL_GuardBarrier", "SKILL_Bastion" },
            Variants = new[] { new[] { WeakBanditKitKeys.Hammering, "SKILL_IronClad" } },
            Level3Skills = new[] { WeakBanditKitKeys.VileInsult, WeakBanditKitKeys.GuardiansTaunt },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ThickClothArmor"), (Head, "ITEM_WoodHelmet"), (Primary, "ITEM_WoodClub"), (Secondary, "ITEM_WoodShield") },
                new[] { (Body, "ITEM_WoodArmor"), (Head, "ITEM_WoodHelmet"), (Primary, "ITEM_BoneClub"), (Secondary, "ITEM_BoneShield") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_BoneClub"), (Secondary, "ITEM_BoneShield") }
            }
        },
        new Class
        {
            Suffix = "Blade", Role = "blade", Template = Brawler, Basic = "SKILL_BasicGreatswordAttack", WeaponSkill = "SKILL_WhirlwindSlash",
            TreeSkills = new[] { "SKILL_Slay", "SKILL_DestructiveSplit" }, Passives = new[] { "SKILL_ColdFury", "SKILL_InevitableBlow", "SKILL_Initiative" },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Head, "ITEM_ClothCoif"), (Primary, "ITEM_WoodGreatSword") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Head, "ITEM_ThickClothCoif"), (Primary, "ITEM_BoneGreatSword") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_BoneGreatSword") }
            }
        },
        new Class
        {
            Suffix = "Archer", Role = "archer", Template = Worker, Basic = "SKILL_BasicBowAttack", WeaponSkill = "SKILL_RapidFire",
            TreeSkills = new[] { "SKILL_SnipingShot", "SKILL_AnkleBreak" }, Passives = new[] { "SKILL_FastHand", "SKILL_SharpShooter", "SKILL_BulkShot" },
            Variants = new[] { new[] { WeakBanditKitKeys.ArrowRain, "SKILL_AnkleBreak" } },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Primary, "ITEM_WoodBow") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Primary, "ITEM_BoneBow") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_BoneBow") }
            }
        },
        new Class
        {
            Suffix = "Healer", Role = "healer", Template = Worker, Basic = "SKILL_BasicMagicMissile", WeaponSkill = GroupAiHealerSeedRules.SeedSkill,
            TreeSkills = new[] { GroupAiHealerSeedRules.SprayerSkill, "SKILL_SolarBloom" }, Passives = new[] { GroupAiHealerSeedRules.LifeBurstSkill, "SKILL_InnerGrove", "SKILL_EbbAndFlow" },
            Variants = new[] { new[] { GroupAiHealerSeedRules.SprayerSkill, WeakBanditKitKeys.GraspingVines }, new[] { WeakBanditKitKeys.HealingTouch, GroupAiHealerSeedRules.SprayerSkill } },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Primary, "ITEM_NatureWoodStaff") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Primary, "ITEM_NatureBoneStaff") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_NatureBoneStaff") }
            }
        },
        new Class
        {
            Suffix = "Spear", Role = "spear", Template = Brawler, Basic = WeakBanditKitKeys.SpearBasic, WeaponSkill = WeakBanditKitKeys.PiercingThrust,
            TreeSkills = new[] { WeakBanditKitKeys.OpeningStrike, WeakBanditKitKeys.TwinThrust }, Passives = new[] { "SKILL_Initiative", "SKILL_RecklessAssault", "SKILL_FastHand" },
            Variants = new[] { new[] { WeakBanditKitKeys.OpeningStrike, WeakBanditKitKeys.Anchor } },
            Level3Skills = new[] { WeakBanditKitKeys.SpearBash },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Head, "ITEM_ClothCoif"), (Primary, "ITEM_WoodSpear") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Head, "ITEM_ThickClothCoif"), (Primary, "ITEM_BoneSpear") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_BoneSpear") }
            }
        },
        new Class
        {
            Suffix = "WaterMage", Role = "watermage", Template = Worker, Basic = WeakBanditKitKeys.MagicBasic, WeaponSkill = WeakBanditKitKeys.SummonBubbling,
            TreeSkills = new[] { WeakBanditKitKeys.TidalMark, WeakBanditKitKeys.EmbracingWave, WeakBanditKitKeys.SummonBubbleToad }, Passives = new[] { "SKILL_ExtraBubble", "SKILL_EbbAndFlow", "SKILL_Ignition" },
            Variants = new[] { new[] { WeakBanditKitKeys.TidalMark, WeakBanditKitKeys.EmbracingWave }, new[] { GroupAiWaterRules.GlacierDrop, WeakBanditKitKeys.TidalMark } },
            VariantLevel3Skills = new[] { Array.Empty<string>(), new[] { WeakBanditKitKeys.SummonBubbleToad, GroupAiWaterRules.WaterDive } },
            OnlyVariantsRolled = true,
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Primary, "ITEM_WaterWoodStaff") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Primary, "ITEM_WaterBoneStaff") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_WaterBoneStaff") }
            }
        },
        new Class
        {
            Suffix = "Sword", Role = "sword", Template = Brawler, Basic = WeakBanditKitKeys.SwordBasic, WeaponSkill = WeakBanditKitKeys.SweepingCleave,
            TreeSkills = new[] { WeakBanditKitKeys.ChargeAttack, WeakBanditKitKeys.SwordCounter }, Passives = new[] { "SKILL_SwordmansResolve", "SKILL_Fortified", "SKILL_GuardBarrier" },
            Variants = new[] { new[] { WeakBanditKitKeys.ChargeAttack, WeakBanditKitKeys.VerticalSlash } },
            Level3Skills = new[] { WeakBanditKitKeys.PommelStrike },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Head, "ITEM_ClothCoif"), (Primary, "ITEM_WoodSword") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Head, "ITEM_ThickClothCoif"), (Primary, "ITEM_WoodSword"), (Secondary, "ITEM_WoodShield") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_BoneSword"), (Secondary, "ITEM_WoodShield") }
            }
        },
        new Class
        {
            Suffix = "FireMage", Role = "firemage", Template = Worker, Basic = WeakBanditKitKeys.MagicBasic, WeaponSkill = WeakBanditKitKeys.FireMissile,
            TreeSkills = new[] { WeakBanditKitKeys.Incinerate, WeakBanditKitKeys.BlazingEcho }, Passives = new[] { "SKILL_Ignition", "SKILL_LastCinder", "SKILL_SharpShooter" },
            Variants = new[] { new[] { WeakBanditKitKeys.Incinerate, WeakBanditKitKeys.FireCloak } },
            KitByLevel = new[]
            {
                new[] { (Body, "ITEM_ClothArmor"), (Primary, "ITEM_FireWoodStaff") },
                new[] { (Body, "ITEM_ThickClothArmor"), (Primary, "ITEM_FireBoneStaff") },
                new[] { (Body, "ITEM_BoneArmor"), (Head, "ITEM_BoneHelmet"), (Primary, "ITEM_FireBoneStaff") }
            }
        }
    };

    internal static string KeyOf(int level, Class c) => CoreUnitRules.Prefix + KeyPart + level + c.Suffix;

    internal const string CoinKey = "ITEM_ImperialCoin";
    internal const int CoinCount = 3;

    internal static bool DropsCoin(bool weak, int livingWeakOfGroup) => weak && livingWeakOfGroup == 0;

    // Bandits that fall in one blow all find no one left: the group's coins came from the first of them within this many seconds.
    internal const float CoinSeconds = 1f;

    internal static bool CoinsJustDropped(float now, float? droppedAt, int cellsApart)
        => droppedAt is float at && now >= at && now - at < CoinSeconds && GroupAiRules.IsGroupAlly(cellsApart);

    internal static string[] ActivesOf(Class c, int level)
    {
        var skills = new List<string> { c.Basic };
        if (!string.IsNullOrEmpty(c.WeaponSkill)) skills.Add(c.WeaponSkill);
        for (var i = 0; i < c.TreeSkills.Length && i < level; i++) skills.Add(c.TreeSkills[i]);
        if (level >= 3) skills.AddRange(c.Level3Skills);
        return skills.ToArray();
    }

    internal static string[] PassivesOf(Class c, int level)
    {
        var passives = new List<string>();
        for (var i = 0; c.Passives != null && i < c.Passives.Length && i < level; i++) passives.Add(c.Passives[i]);
        return passives.ToArray();
    }

    internal static string[] SkillsOf(Class c, int level)
        => ActivesOf(c, level).Concat(PassivesOf(c, level).Where(BanditPassiveRules.Registrable)).ToArray();

    internal static CoreUnitRules.Definition DefinitionOf(Class c, int level) => new()
    {
        Key = KeyOf(level, c),
        Role = c.Role,
        Template = c.Template,
        Skills = SkillsOf(c, level),
        Kit = c.KitByLevel[level - 1],
        Level = level,
        DamageFactor = Factor,
        HealthFactor = HealthByLevel[level - 1],
        MagicFactor = Factor,
        ArmorBonus = ArmorBonusByLevel[level - 1],
        TauntFactor = TauntFactor,
        TauntBreakDrop = TauntBreakDrop
    };

    internal static readonly CoreUnitRules.Definition[] Definitions = Build();

    private static CoreUnitRules.Definition[] Build()
    {
        var all = new List<CoreUnitRules.Definition>();
        for (var level = 1; level <= Levels; level++)
            foreach (var c in Classes)
            {
                all.Add(DefinitionOf(c, level));
                for (var i = 1; i <= c.Variants.Length; i++) all.Add(DefinitionOf(VariantOf(c, i), level));
            }
        return all.ToArray();
    }

    internal static Class VariantOf(Class c, int number)
    {
        if (number <= 0 || number > c.Variants.Length) return c;
        return new Class
        {
            Suffix = "Alt" + number + c.Suffix, Role = c.Role, Template = c.Template, Basic = c.Basic, WeaponSkill = c.WeaponSkill,
            TreeSkills = c.Variants[number - 1], Level3Skills = number <= c.VariantLevel3Skills.Length ? c.VariantLevel3Skills[number - 1] : c.Level3Skills,
            Passives = c.Passives, KitByLevel = c.KitByLevel
        };
    }

    internal static int VariantNumber(Class c, uint roll)
        => c.OnlyVariantsRolled && c.Variants.Length > 0 ? 1 + (int)(roll % (uint)c.Variants.Length) : (int)(roll % (uint)(c.Variants.Length + 1));

    internal static bool IsReservedMage(string key) => (key ?? "").EndsWith("Alt1WaterMage", StringComparison.Ordinal);

    internal static bool IsWeak(CoreUnitRules.Definition unit) => unit != null && unit.Level > 0;

    internal static CoreUnitRules.Definition Find(int level, string suffix)
    {
        var key = KeyPart + level + suffix;
        return Array.Find(Definitions, d => d.Level == level && d.Key.EndsWith(key, StringComparison.Ordinal));
    }

    internal static readonly UniqueCandidateTranslations Name = new(
        "Forest Bandit", "숲 도적", "Bandit des bois", "Waldbandit", "Лесной бандит",
        "森林强盗", "森林強盜", "森の盗賊", "Bandido del bosque", "Bandido da floresta");

    internal static readonly UniqueCandidateTranslations Description = new(
        "A forest bandit with typical gear in poor condition.",
        "낡은 상태의 흔한 장비를 갖춘 숲 도적입니다.",
        "Un bandit des bois à l'équipement ordinaire et en mauvais état.",
        "Ein Waldbandit mit typischer Ausrüstung in schlechtem Zustand.",
        "Лесной бандит с обычным снаряжением в плохом состоянии.",
        "装备普通且破旧的森林强盗。",
        "裝備普通且破舊的森林強盜。",
        "ありふれた装備を傷んだまま身につけた森の盗賊。",
        "Un bandido del bosque con equipo típico en mal estado.",
        "Um bandido da floresta com equipamento típico em mau estado.");

    internal static IEnumerable<(string Key, UniqueCandidateTranslations Text)> TextRows()
    {
        foreach (var d in Definitions)
        {
            yield return (CoreUnitRules.NameKey(d.Key), Name);
            yield return (CoreUnitRules.DescKey(d.Key), Description);
        }
    }
}
