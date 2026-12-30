using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class BanditLookSection
{
    internal static void Run()
    {
        HealthAndArmour();
        SeedColour();
        SummonedBuildings();
        StateSigns();
        SeedBodyBar();
        BossBar();
    }

    static void HealthAndArmour()
    {
        Check(BanditArmorRules.HealthFactor(null) == 2 && BanditArmorRules.HealthFactor(0) == 2 && BanditArmorRules.HealthFactor(1) == 1 && BanditArmorRules.HealthFactor(99) == 20
                && BanditArmorRules.ScaledHealth(3060, 1.5) == 4590 && BanditArmorRules.ScaledHealth(1800, 1) == 1800
                && BanditArmorRules.Key(null, null, "physical") == "bandits.armor.physical" && BanditArmorRules.Key(null, "guard", "magic") == "bandits.armor.guard.magic"
                && BanditArmorRules.Key("scouts", "archer", "physical") == "scouts.armor.archer.physical"
                && BanditArmorRules.Resistance(null, null) == 50 && BanditArmorRules.Resistance(null, 0) == 0 && BanditArmorRules.Resistance(null, 30) == 30 && BanditArmorRules.Resistance(80, 30) == 80
                && BanditArmorRules.Resistance(-5, null) == 0 && BanditArmorRules.Resistance(5000, null) == 1000
                && BanditArmorRules.RowResistance(15, null, null) == 65 && BanditArmorRules.RowResistance(0, null, null) == 50
                && BanditArmorRules.RowResistance(10, null, 0) == 10 && BanditArmorRules.RowResistance(10, null, 40) == 50
                && BanditArmorRules.RowResistance(10, 20, 40) == 30 && BanditArmorRules.RowResistance(990, 50, null) == 1000
                && BanditArmorRules.DamageTaken(0) == 1 && BanditArmorRules.DamageTaken(100) == 0.5 && Math.Abs(BanditArmorRules.DamageTaken(-30) - 100.0 / 70.0) < 1e-9 && Math.Abs(BanditArmorRules.DamageTaken(50) - 2.0 / 3.0) < 1e-9
                && Math.Abs(BanditArmorRules.DamageTaken(100, -20) - 0.4) < 1e-9 && Math.Abs(BanditArmorRules.DamageTaken(0, 30) - 1.3) < 1e-9
                && Math.Abs(BanditArmorRules.DamageTaken(-20, 0) - 1.25) < 1e-9 && Math.Abs(BanditArmorRules.DamageTaken(0, -150) - 0.01) < 1e-9
                && File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "TankAdvice.cs")).Contains("BanditArmorRules.DamageTaken(CoreGame.Stat(figure.Unit, StatType.PhysicalResistance), CoreGame.Stat(figure.Unit, StatType.DamageTakenBonus))", StringComparison.Ordinal),
            "bandit health and armour: stage B by default (factor 2, +50 resistance), settings override, role over party, damage x 100 / (100 + resistance)");
    }

    static void SeedColour()
    {
        var h = BanditTintRules.DefaultHue;
        var green = BanditTintRules.Pixel(64, 128, 96, 200, h, 0);
        var light = BanditTintRules.Pixel(192, 192, 160, 255, h, 0);
        var flower = BanditTintRules.Pixel(128, 0, 64, 255, h, 0);
        var darker = BanditTintRules.Pixel(128, 0, 64, 255, h, 1);
        BanditTintRules.ToHsv(darker.R / 255.0, darker.G / 255.0, darker.B / 255.0, out var darkerHue, out _, out _);
        Check(green == (128, 95, 64, 200) && light.R > light.G && light.G > light.B && light.A == 255
                && BanditTintRules.Pixel(255, 255, 255, 255, h, 0) == (255, 255, 255, 255) && BanditTintRules.Pixel(30, 160, 60, 0, h, 0) == (30, 160, 60, 0)
                && flower == (128, 0, 64, 255) && darker.R < 128 && (darkerHue > 330.0 || darkerHue < 30.0) && darkerHue != 330.0
                && BanditTintRules.Pixel(32, 32, 32, 255, h, 0) == (32, 32, 32, 255) && BanditTintRules.Pixel(100, 100, 100, 255, h, 1).R < 100
                && BanditTintRules.Hue(null) == h && BanditTintRules.Hue(-1) == null && BanditTintRules.Hue(400) == 40
                && BanditTintRules.Plant(null) == 0 && BanditTintRules.Plant(3) == 1
                && BanditTintRules.IsPlant("BUILDING_StrangeSeed") && BanditTintRules.IsPlant("BUILDING_MucusSprayer") && BanditTintRules.IsPlant("BUILDING_SolarBloom")
                && BanditTintRules.IsPlant("BUILDING_SunHeartBloom") && !BanditTintRules.IsPlant("BUILDING_WoodenWall")
                && BanditTintRules.IsBuildingVfx(GameVfxIds.StrangeSeedEvolving) && BanditTintRules.IsBuildingVfx(GameVfxIds.StrangeSeedArea) && BanditTintRules.IsBuildingVfx(GameVfxIds.MucusSprayerAttack) && !BanditTintRules.IsBuildingVfx(GameVfxIds.MucusSprayerHit)
                && BanditTintRules.HitRecent(0.2) && !BanditTintRules.HitRecent(1.5) && !BanditTintRules.HitRecent(-0.1)
                && BanditTintRules.Watches(GameVfxIds.StrangeSeedArea) && BanditTintRules.Watches(GameVfxIds.MucusSprayerAttack) && BanditTintRules.Watches(GameVfxIds.MucusSprayerHit) && !BanditTintRules.Watches(GameVfxIds.StrangeSeedEvolving)
                && BanditTintRules.OwnerKind(GameVfxIds.StrangeSeedArea, true, false) == "area" && BanditTintRules.OwnerKind(GameVfxIds.StrangeSeedArea, false, true) == null
                && BanditTintRules.OwnerKind(GameVfxIds.MucusSprayerAttack, true, false) == "spray" && BanditTintRules.OwnerKind(GameVfxIds.MucusSprayerAttack, false, false) == null
                && BanditTintRules.OwnerKind(GameVfxIds.MucusSprayerHit, false, true) == "hit" && BanditTintRules.OwnerKind(GameVfxIds.MucusSprayerHit, false, false) == null && BanditTintRules.OwnerKind(GameVfxIds.StrangeSeedEvolving, true, true) == null
                && BanditTintRules.BuildingPartKept("Sprite") && BanditTintRules.BuildingPartKept("Sprite/Area/Pivot/SkillRange_OutLine_StrangeSeed")
                && !BanditTintRules.BuildingPartKept("HUD/GroundLeftDown") && !BanditTintRules.BuildingPartKept("StrangeSeedArea(Clone)/Pivot/Outer")
                && !BanditTintRules.BuildingPartKept("Sprite/Selection") && !BanditTintRules.BuildingPartKept(null)
                && BanditTintRules.Line("spray", "S1", 1, 4, "F1") == "CORE_SEED_TINT at=spray owner=S1 renderers=1 tracked=4 fx=F1"
                && BanditTintRules.OwnerLine(122, "B", "BUILDING_StrangeSeed", false, "B", "BUILDING_StrangeSeed(Clone)", "area")
                    == "CORE_SEED_TINT_OWNER id=122 owner=B key=BUILDING_StrangeSeed byOwner=0 under=B parent=BUILDING_StrangeSeed(Clone) result=area"
                && BanditTintRules.OwnerLine(122, null, null, false, null, null, null) == "CORE_SEED_TINT_OWNER id=122 owner=- key=- byOwner=0 under=- parent=- result=none"
                && BanditTintRules.SourceLine(122, "F", "B", true) == "CORE_SEED_TINT_SOURCE id=122 fx=F building=B bandit=1"
                && BanditTintRules.SourceLine(128, "F", null, false) == "CORE_SEED_TINT_SOURCE id=128 fx=F building=- bandit=0",
            "bandit tint: green turns orange, white, grey and transparent stay; effects only by their owner, never by position; a building's HUD stays");
    }

    static void SummonedBuildings()
    {
        var blue = BanditTintRules.SkillPixel(90, 130, 190, 255, BanditTintRules.DefaultHue);
        Check(!BanditTintRules.IsPlant("BUILDING_Glacier") && !BanditTintRules.IsPlant("BUILDING_GlacierLeft") && !BanditTintRules.IsPlant(null)
                && blue.R > blue.G && blue.G > blue.B && BanditTintRules.SkillPixel(230, 230, 235, 255, BanditTintRules.DefaultHue) == (230, 230, 235, 255),
            "bandit buildings: the glacier is no plant, its blue turns orange and its light stays");
        (byte R, byte G, byte B, byte A) Ice(byte r, byte g, byte b, byte a = 255) => BanditTintRules.GlacierPixel(r, g, b, a, BanditTintRules.DefaultHue);
        double Strength((byte R, byte G, byte B, byte A) p) => 1.0 - p.B / (double)p.R;
        Check(new[] { "", "Up", "Down", "Left", "Right" }.All(part => BanditTintRules.IsGlacier("BUILDING_Glacier" + part))
                && !BanditTintRules.IsGlacier(BanditTintRules.SeedBuilding) && !BanditTintRules.IsGlacier(BanditTintRules.SprayerBuilding) && !BanditTintRules.IsGlacier("UNIT_BubbleToad")
                && !BanditTintRules.IsGlacier(null),
            "bandit glacier: its five parts take their own colours, no plant and no summoned unit does");
        Check(Ice(90, 130, 190).R == 190 && Strength(Ice(90, 130, 190)) > 1.5 * Strength(blue) && Ice(230, 230, 230) == (230, 216, 202, 255)
                && Ice(30, 30, 45) == (30, 30, 45, 255) && Ice(90, 130, 190, 0) == (90, 130, 190, 0) && Ice(0, 0, 255).B == 0,
            "bandit glacier: stronger colours and a warm white at the same brightness, the dark outline and the transparent stay");
        Check(BanditTintRules.Expected(10f, 10f) && BanditTintRules.Expected(11.5f, 10f) && !BanditTintRules.Expected(12.5f, 10f)
                && !BanditTintRules.Expected(5f, 10f) && !BanditTintRules.Expected(5f, float.NegativeInfinity),
            "bandit buildings: after a glacier's warning they are looked at every frame for two seconds, not before one and not after loading");
        var core = FindCoreSourceDirectory();
        string Body(string file, string method) => PatchPlanSection.MethodBody(File.ReadAllText(Path.Combine(core, file)), method) ?? "";
        var scan = Body("BanditTint.cs", "private static void ScanBuildings(");
        Check(scan.Contains("if (!DelversSummons.IsCoreOwned(entity)) continue;", StringComparison.Ordinal)
                && scan.Contains("if (building == null || building.IsDead) continue;", StringComparison.Ordinal)
                && scan.Contains("if (isPlant) BanditBar.OnTracked(", StringComparison.Ordinal)
                && scan.Contains("BanditTintRules.IsGlacier(building.Key) ? TintKind.Glacier : TintKind.Skill", StringComparison.Ordinal),
            "bandit buildings: the summoner decides, not the key, and only the plants get a health bar");
        Check(scan.Contains("if (alive.Contains(id) || ObjectOf(buildings[id]) != null) continue;", StringComparison.Ordinal)
                && Body("BanditTintSprites.cs", "internal static void LateFrame(").Contains("!IsBuildingPart(t)", StringComparison.Ordinal)
                && Body("BanditTintSprites.cs", "private static int Track(").Contains("kind != TintKind.Summon && !BanditTintRules.BuildingPartKept(", StringComparison.Ordinal),
            "bandit buildings: orange until their object is gone, without a frame in the game's colours, and never their signs");
    }

    static void StateSigns()
    {
        var signs = new BanditTintSigns();
        Check(signs.Drawn("x", false) == BanditTintSigns.Look.None && !signs.Stays("x", 2),
            "bandit signs: an effect no state asked for is no sign");
        signs.Ask("f", "B1", "U", "S", 1f);
        Check(signs.Drawn("f", false) == BanditTintSigns.Look.Orange && signs.Of("f").Bandit == "B1",
            "bandit signs: a state a bandit gave shows orange");
        signs.Ask("f", "B2", "U", "S", 2f);
        Check(signs.Drawn("f", true) == BanditTintSigns.Look.Orange && signs.Given("U", "S", "B2") == null
                && signs.Stays("f", 2) && !signs.Stays("f", 1) && signs.Of("f") == null,
            "bandit signs: two bandits keep it orange; it stays while the game counts more than one and is forgotten at its end");
        signs.Ask("g", null, "B1", "S", 1f);
        Check(signs.Drawn("g", false) == BanditTintSigns.Look.Game, "bandit signs: a state of ours on a bandit keeps the game's colours");
        signs.Ask("g", "B1", "B1", "S", 2f);
        Check(signs.Drawn("g", true) == BanditTintSigns.Look.Mixed, "bandit signs: a bandit's state under a sign of ours stays in the game's colours");

        signs.Reset();
        signs.Ask("f", "B1", "U", "S", 1f);
        signs.Drawn("f", false);
        Check(signs.Given("U", "T", null) == null && signs.Given("V", "S", null) == null
                && signs.Given("U", "S", null) is { Count: 1 } turned && turned[0] == "f" && signs.Given("U", "S", null) == null,
            "bandit signs: a state someone else lengthens loses the orange once, another state or bearer does not touch it");
        signs.Ask("f", "B1", "U", "S", 3f);
        Check(signs.Drawn("f", true) == BanditTintSigns.Look.Mixed, "bandit signs: a mixed sign stays in the game's colours until it ends");
        signs.Stays("f", 1);
        signs.Ask("f", "B1", "U", "S", 4f);
        Check(signs.Drawn("f", false) == BanditTintSigns.Look.Orange, "bandit signs: after its end a bandit's new sign is orange again");

        signs.Reset();
        signs.Ask("f", "B1", "U", "S", 1f);
        signs.Drawn("f", false);
        signs.Ask("f", "B1", "U", "T", 2f);
        Check(signs.Drawn("f", true) == BanditTintSigns.Look.Orange && signs.Given("U", "S", null) is { Count: 1 },
            "bandit signs: two states behind one sign both count");

        signs.Reset();
        signs.Ask("f", "B1", "U", "S", 1f);
        Check(signs.Drawn("f", true) == BanditTintSigns.Look.Mixed, "bandit signs: a sign that stood before anyone was known stays as it is");
        signs.Reset();
        signs.Ask("f", null, "U", "S", 1f);
        signs.Ask("f", "B1", "U", "S", 1f);
        Check(signs.Drawn("f", false) == BanditTintSigns.Look.Mixed, "bandit signs: both sides before the game draws it count both");
        signs.Reset();
        signs.Ask("f", null, "U", "S", 1f);
        signs.Ask("f", "B1", "U", "S", 1f + BanditTintSigns.AskedSeconds + 0.1f);
        Check(signs.Drawn("f", false) == BanditTintSigns.Look.Orange, "bandit signs: a request the game never drew is forgotten");

        Check(!BanditTintSignRules.Takes("AFFECTER_Awared", false) && !BanditTintSignRules.Takes("AFFECTER_Surprised", false)
                && !BanditTintSignRules.Takes(null, false) && BanditTintSignRules.Takes("AFFECTER_Slow", false) && BanditTintSignRules.Takes("AFFECTER_Bleeding", false),
            "bandit signs: noticing and surprise are left out");
        Check(!BanditTintSignRules.Takes("AFFECTER_Slow", true) && !BanditTintSignRules.Takes("AFFECTER_Bleeding", true),
            "bandit signs: every state on the player's side keeps the game's colours");
        Check(BanditTintSignRules.Line("orange", 25, "F", "S", "C", "K", "B", null)
                == "CORE_SEED_TINT_SIGN result=orange id=25 fx=F state=S caster=C key=K bearer=B bearerKey=-", "bandit signs: the line names picture, giver and bearer");
    }

    static void SeedBodyBar()
    {
        Check(BanditBarRules.ShowKey == "bandits.buildingbar" && BanditBarRules.ClipProperty == "_ClipUvRight"
                && BanditBarRules.Show(null) && BanditBarRules.Show(1) && !BanditBarRules.Show(0)
                && BanditBarRules.Clip(150, 150) == 0f && BanditBarRules.Clip(75, 150) == 0.5f && BanditBarRules.Clip(0, 200) == 1f
                && BanditBarRules.Clip(300, 200) == 0f && BanditBarRules.Clip(-5, 200) == 1f
                && BanditBarRules.Clip(float.NaN, 200) == null && BanditBarRules.Clip(50, 0) == null && BanditBarRules.Clip(50, float.NaN) == null
                && BanditBarRules.Line("made", "B1", 150, 150) == "CORE_BANDIT_BUILDING_BAR at=made building=B1 durability=150/150"
                && BanditBarRules.Line("source", "U", float.NaN, float.NaN, "a/b").EndsWith(" source=a/b", StringComparison.Ordinal),
            "bandit building bar: always on unless 0, fill 1 - durability / max like the game's unit bar, nothing on unreadable values");
    }

    static void BossBar()
    {
        Check(BanditBossBarRules.BarFill(50f, 200f, false) == 0.25f && BanditBossBarRules.BarFill(50f, 200f, true) == 0f
                && BanditBossBarRules.BarFill(-5f, 100f, false) == 0f && BanditBossBarRules.BarFill(300f, 200f, false) == 1f
                && BanditBossBarRules.BarFill(10f, 0f, false) == 0f && BanditBossBarRules.BarFill(float.NaN, 100f, false) == 0f
                && Math.Abs(BanditBossBarRules.HeadWidth(250f, 500f, 4) - BanditBossBarRules.SegmentWidth(4) / 2f) < 0.001f
                && Math.Abs(BanditBossBarRules.HeadWidth(500f, 500f, 2) - BanditBossBarRules.SegmentWidth(2)) < 0.001f,
        "boss bar: each segment fills head and body apart as the game's boss HUD (value / max), the head bar scaled to the segment");
        Check(Math.Abs(BanditBossBarRules.LabelWidth(4) * BanditBossBarRules.LabelScale - BanditBossBarRules.SegmentWidth(4)) < 0.001f
                && BanditBossBarRules.LabelScale > 0f && BanditBossBarRules.LabelScale < 1f
                && CoreUnitRules.NameKey("UNIT_DelversCoreForestBanditArcher") == "TEXTKEY_UNIT_DelversCoreForestBanditArcher_NAME",
        "boss bar: each segment's name label is a scaled copy of the title as wide as its segment, with the bandit's own name key");
        Check(BanditBossBarRules.HugeRing == "SelectionMarker_Huge" && BanditBossBarRules.NormalLowerY == -0.359375f,
        "boss bar: the bandits keep the normal ring and pivot height");
        Check(ShieldRules.HoneyColours.Length == 3 && BanditBossBarRules.ShieldAlpha > 0f && BanditBossBarRules.ShieldAlpha < 1f
                && Math.Abs(BanditBossBarRules.LabelCenterY(10f, 2f) - 11.3f) < 0.001f && BanditBossBarRules.LabelCenterY(10f, 2f) - 1f > 10f,
            "boss bar: the shield is a half transparent honeycomb band; each name stands fully above its bars with a small gap");
    }
}
