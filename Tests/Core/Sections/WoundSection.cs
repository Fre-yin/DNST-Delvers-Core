using DungeonSettlersDelvers.Core;
using static TestKit;

internal static class WoundSection
{
    internal static void Run()
    {
        BleedingBuffer();
        LethalWound();
        LethalFactor();
        LethalRecovery();
        HitAndLying();
        WoundTexts();
        SignFollowsWound();
        NewWoundAfterRescue();
        SignWiring();
        FloorChances();
        FloorWiring();
    }

    private sealed class SignModel
    {
        internal readonly WoundSignQueue<int> Signs = new();
        internal readonly Guid Unit = Guid.NewGuid();
        internal readonly Dictionary<string, int> Shown = new();
        internal string Stage;
        internal int Stacks;
        internal int Map = 1;
        private readonly List<(int Map, string Key, int Change)> queue = new();

        internal void Wound(string stage, int stacks)
        {
            (Stage, Stacks) = (stage, stacks);
            Signs.Mark(Unit);
        }

        internal bool Look()
        {
            if (!Signs.MayLook(Unit, queue.All(change => change.Map != Map))) return false;
            var changed = false;
            foreach (var key in new[] { "light", "deep", "heavy", "fatal" })
            {
                var want = key == Stage ? Stacks : 0;
                var have = Shown.TryGetValue(key, out var stacks) ? stacks : 0;
                if (want == have) continue;
                queue.Add((Map, key, want - have));
                changed = true;
            }
            Signs.Looked(Unit, Map, changed);
            return true;
        }

        internal void Run(int map)
        {
            foreach (var (_, key, change) in queue.Where(change => change.Map == map))
            {
                var after = (Shown.TryGetValue(key, out var stacks) ? stacks : 0) + change;
                if (after < 1) Shown.Remove(key);
                else Shown[key] = after;
            }
            queue.RemoveAll(change => change.Map == map);
        }

        internal void Tick(int map)
        {
            Run(map);
            Signs.Ran(map);
            Look();
        }

        internal void Lose() => queue.Clear();
        internal string Bar => string.Join(",", Shown.Select(pair => pair.Key + pair.Value));
    }

    static void SignFollowsWound()
    {
        foreach (var stage in new[] { "light", "deep", "heavy", "fatal" })
        {
            var game = new SignModel();
            game.Wound(stage, 5);
            game.Tick(1);
            game.Tick(1);
            var before = game.Bar;
            game.Wound(stage, 7);
            game.Tick(1);
            game.Wound(null, 0);
            game.Tick(0);
            var early = game.Bar;
            game.Tick(1);
            game.Tick(0);
            game.Tick(1);
            Check(before == stage + "5" && early == stage + "5" && game.Bar == "" && !game.Signs.AnyMarked && !game.Signs.AnyWaiting,
                "wound sign: hit and closed in one tick leaves no sign, " + stage);
            game.Wound(stage, 3);
            game.Look();
            game.Wound(null, 0);
            game.Look();
            game.Tick(0);
            game.Tick(1);
            game.Tick(1);
            Check(game.Bar == "" && !game.Signs.AnyMarked, "wound sign: closed before the sign came up, " + stage);
        }
        var change = new SignModel();
        change.Wound("light", 6);
        change.Tick(1);
        change.Wound("deep", 9);
        change.Tick(0);
        change.Wound("heavy", 20);
        change.Tick(0);
        for (var i = 0; i < 3; i++) change.Tick(1);
        Check(change.Bar == "heavy20" && !change.Signs.AnyMarked, "wound sign: several stages in a row show only the last one with its count");

        var lost = new SignModel();
        lost.Wound("light", 4);
        lost.Tick(1);
        lost.Lose();
        lost.Map = 2;
        var again = lost.Signs.IsMarked(lost.Unit) && lost.Look();
        lost.Tick(2);
        Check(again && lost.Bar == "light4" && !lost.Signs.AnyMarked, "wound sign: a lost change is sent again");

        var pause = new SignModel();
        pause.Wound("light", 4);
        pause.Look();
        var blocked = !pause.Look();
        pause.Run(1);
        Check(blocked && pause.Look() && pause.Bar == "light4" && !pause.Signs.AnyMarked, "wound sign: looked at in a pause once the queue is empty");

        var left = new SignModel();
        left.Shown["light"] = 2;
        left.Signs.Mark(left.Unit);
        left.Tick(1);
        left.Tick(1);
        Check(left.Bar == "" && !left.Signs.AnyMarked, "wound sign: a sign without a wound goes with the first look");
    }

    static void FloorChances()
    {
        Check(WoundFloorRules.LevelOf(0, 0) == 1 && WoundFloorRules.LevelOf(0, 4) == 5 && WoundFloorRules.LevelOf(1, 0) == 6
                && WoundFloorRules.LevelOf(1, 2) == 8 && WoundFloorRules.LevelOf(1, 4) == 10 && WoundFloorRules.LevelOf(6, 0) == 11
                && WoundFloorRules.LevelOf(6, 1) == 12 && WoundFloorRules.LevelOf(6, 19) == 12,
            "wound floor: forest 1 to 5, burrow 6 to 10, abyss 11, from its second floor 12; the game counts its floors from 0");
        Check(new[] { (-1, -1), (-1, 0), (0, -1), (1, -1), (2, -1), (2, 0), (3, 0), (4, 0), (5, 0), (7, 0), (8, 0), (9, 0) }
                .All(at => WoundFloorRules.LevelOf(at.Item1, at.Item2) == WoundFloorRules.Outside),
            "wound floor: safe floors and every other region count as outside");

        var today = WoundFloorRules.Of(WoundFloorRules.Outside);
        var one = WoundFloorRules.Of(1);
        Check(one.Bleed == 0.30 && one.Extra == 0.12 && one.Jump == 0.03 && today.Bleed == one.Bleed && today.Extra == one.Extra && today.Jump == one.Jump,
            "wound floor: the first floor and everywhere outside keep 30, 12 and 3 percent exactly");
        Check(Near(5, 0.373, 0.167, 0.074) && Near(8, 0.427, 0.203, 0.106) && Near(10, 0.464, 0.226, 0.128)
                && Near(12, 0.500, 0.250, 0.150) && Near(30, 0.500, 0.250, 0.150),
            "wound floor: 5, 8 and 10 lie on the even steps, 12 has 50, 25 and 15 percent and nothing grows beyond");
        Check(Enumerable.Range(1, 11).All(n => Math.Abs(WoundFloorRules.Of(n + 1).Bleed - WoundFloorRules.Of(n).Bleed - 0.20 / 11) < 1e-9
                && Math.Abs(WoundFloorRules.Of(n + 1).Extra - WoundFloorRules.Of(n).Extra - 0.13 / 11) < 1e-9
                && Math.Abs(WoundFloorRules.Of(n + 1).Jump - WoundFloorRules.Of(n).Jump - 0.12 / 11) < 1e-9),
            "wound floor: every floor adds the same step");

        var last = WoundFloorRules.Of(12);
        Check(WoundRules.RollOf(0.2999, true, last) == WoundRules.Roll.Jump && WoundRules.RollOf(0.3001, true, last) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.7999, true, last) == WoundRules.Roll.Extra && WoundRules.RollOf(0.8001, true, last) == WoundRules.Roll.None
                && WoundRules.RollOf(0.1499, false, last) == WoundRules.Roll.Jump && WoundRules.RollOf(0.3999, false, last) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.4001, false, last) == WoundRules.Roll.None,
            "wound floor: on the last count an elite jumps at 30, cuts deep at 50 and does nothing at 20 percent, others 15, 25 and 60");
        Check(Enumerable.Range(0, 31).Select(WoundFloorRules.Of).All(chances => (chances.Jump + chances.Extra) * WoundRules.EliteChanceFactor < 1
                && WoundRules.RollOf(WoundFloorRules.ExtraRollValue(chances), false, chances) == WoundRules.Roll.Extra
                && WoundRules.RollOf(WoundFloorRules.ExtraRollValue(chances), true, chances) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.99, true, chances) == WoundRules.Roll.None && WoundRules.RollOf(0.0, false, chances) == WoundRules.Roll.Jump),
            "wound floor: on every count the elite sum stays below one and the test values for none, extra and jump hold");

        Check(EnemyAbilityRules.TryGet("UNIT_GreyRat", out var rat) && rat.ByFloor && EnemyAbilityRules.TryGet("UNIT_AbyssGreyRat", out var abyssRat) && abyssRat.ByFloor
                && EnemyAbilityRules.TryGet("UNIT_SporeInsect", out var spore) && !spore.ByFloor
                && EnemyAbilityRules.TryGet("UNIT_GoblinShaman", out var shaman) && !shaman.ByFloor && !EnemyAbilityRules.BanditBleedOf(null, null).ByFloor,
            "wound floor: the bleeding of the common enemies grows, that of the bandits, silence and sleep do not");
        Check(WoundFloorRules.Line(1, 2, 8, false) == "CORE_WOUND_FLOOR region=1 floor=2 level=8 bleed=0.427 cut=0.203 jump=0.106 source=game"
                && WoundFloorRules.Line(2, -1, 0, false).EndsWith("level=0 bleed=0.300 cut=0.120 jump=0.030 source=outside", StringComparison.Ordinal)
                && WoundFloorRules.Line(0, 0, 12, true).EndsWith("level=12 bleed=0.500 cut=0.250 jump=0.150 source=test", StringComparison.Ordinal),
            "wound floor: the log line names the floor, the count and the three chances");

        static bool Near(int level, double bleed, double extra, double jump)
        {
            var chances = WoundFloorRules.Of(level);
            return Math.Abs(chances.Bleed - bleed) < 0.0006 && Math.Abs(chances.Extra - extra) < 0.0006 && Math.Abs(chances.Jump - jump) < 0.0006;
        }
    }

    static void FloorWiring()
    {
        var core = Path.Combine(SourceTree.Current.Root, "Core");
        var floor = File.ReadAllText(Path.Combine(core, "WoundFloor.cs"));
        var wounds = File.ReadAllText(Path.Combine(core, "Wounds.cs"));
        Check(floor.Contains("map == MapType.Dungeon && TryRead(", StringComparison.Ordinal) && floor.Contains("forced ?? LevelOn(map)", StringComparison.Ordinal)
                && wounds.Contains("WoundFloor.ResetCampaign();", StringComparison.Ordinal) && wounds.Contains("WoundFloorRules.Of(level)", StringComparison.Ordinal)
                && File.ReadAllText(Path.Combine(core, "EnemyAbilities.cs")).Contains("WoundFloor.ChancesOn(map).Bleed", StringComparison.Ordinal),
            "wound floor: a fight in the settlement takes the first values, both rolls ask the floor, a load clears the test value");
    }

    static void NewWoundAfterRescue()
    {
        var unit = Guid.NewGuid();
        bool Look(WoundRescues watch, bool down)
        {
            watch.Begin();
            var clears = watch.Look(unit, down);
            watch.End();
            return clears;
        }
        var watch = new WoundRescues();
        Check(!Look(watch, false) && !Look(watch, true) && Look(watch, false) && !Look(watch, false),
            "rescue: the wound of a unit that left near death closes once");
        Look(watch, true);
        watch.Closed(unit);
        Check(!Look(watch, false) && !Look(watch, false), "rescue: a wound taken after an aid kit closed the old one stays open");
        Look(watch, true);
        watch.Closed(unit);
        Check(!Look(watch, true) && !Look(watch, false), "rescue: also when the rescue takes effect only after the next look");
        Look(watch, true);
        watch.Closed(unit);
        Look(watch, false);
        Look(watch, true);
        Check(Look(watch, false), "rescue: the next time down counts anew");
        Look(watch, true);
        watch.Closed(unit);
        for (var i = 0; i < WoundRescues.LooksKept; i++) Look(watch, true);
        Check(Look(watch, false), "rescue: one that stays near death long after the kit counts again");
        var wounds = File.ReadAllText(Path.Combine(FindCoreSourceDirectory(), "Wounds.cs"));
        Check((PatchPlanSection.MethodBody(wounds, "internal static void ClearAll(") ?? "").Contains("rescues.Closed(guid);", StringComparison.Ordinal),
            "rescue: whatever closes the whole wound is noted");
    }

    static void SignWiring()
    {
        var core = Path.Combine(SourceTree.Current.Root, "Core");
        var wounds = File.ReadAllText(Path.Combine(core, "Wounds.cs")).Replace("\r\n", "\n");
        var patches = File.ReadAllText(Path.Combine(core, "GroupAiBanditPatches.cs"));
        string Body(string head)
        {
            var from = wounds.IndexOf(head, StringComparison.Ordinal);
            var to = from < 0 ? -1 : wounds.IndexOf("\n    }", from, StringComparison.Ordinal);
            return to < 0 ? "" : wounds[from..to];
        }
        Check(wounds.Split("SyncEffect(").Length == 3 && Body("private static bool LookAtSign(").Contains("signs.Looked(guid, map, SyncEffect(map, unit, guid));", StringComparison.Ordinal),
            "wound sign: only the look behind the queue changes it");
        Check(patches.IndexOf("Wounds.OnQueueRan(__instance);", StringComparison.Ordinal) is > 0 and var ran
                && ran < patches.IndexOf("GroupAiBandits.OnGameTick();", StringComparison.Ordinal),
            "wound sign: the queue counts as run before anything else of the tick");
        Check(Body("internal static void OnLoaded()").Contains("MarkParty();", StringComparison.Ordinal)
                && Body("internal static void ClearAll(").Contains("signs.Mark(guid);\n        SyncNow(unit);", StringComparison.Ordinal),
            "wound sign: compared after a load and after every rescue");
        Check(Body("internal static void OnDeath(").Contains("signs.IsWaiting(guid)", StringComparison.Ordinal),
            "wound sign: one still on its way does not land on the corpse");
    }

    static void HitAndLying()
    {
        Check(WoundRules.BleedingAdded(0, 3, 3) == 3 && WoundRules.BleedingAdded(5, 7, 2) == 2 && WoundRules.BleedingAdded(98, 99, 3) == 1
                && WoundRules.BleedingAdded(99, 99, 3) == 3 && WoundRules.BleedingAdded(0, 0, 3) == 0 && WoundRules.BleedingAdded(6, 4, 2) == -2,
            "wound hit: the added stacks are the rise of the game's count, the hit's own stacks when the count sits at its cap");
        Check(WoundRules.IsLying(true, false) && WoundRules.IsLying(false, true) && WoundRules.IsLying(true, true) && !WoundRules.IsLying(false, false),
            "wound: a unit lies when it is deadly or unconscious");
    }

    static void BleedingBuffer()
    {
        {
            const double b = WoundRules.BufferPerStack;
            Check(b == 10 && WoundRules.Stacks(0) == 0 && WoundRules.Stacks(b / 2) == 1 && WoundRules.Stacks(b) == 1 && WoundRules.Stacks(b + 0.1) == 2
                    && WoundRules.StageOf(69, 695) == WoundRules.Stage.Light && WoundRules.StageOf(69.5, 695) == WoundRules.Stage.Deep
                    && WoundRules.StageOf(173, 695) == WoundRules.Stage.Deep && WoundRules.StageOf(173.75, 695) == WoundRules.Stage.Heavy
                    && WoundRules.StageOf(76, 769) == WoundRules.Stage.Light && WoundRules.StageOf(192.25, 769) == WoundRules.Stage.Heavy
                    && WoundRules.StageOf(0, 695) == WoundRules.Stage.None && WoundRules.StageOf(-3, 695) == WoundRules.Stage.None
                    && WoundRules.Hit(0, 5) == 50 && WoundRules.Hit(33, 3) == 63,
                "wound: every bleeding stack adds 10 HP, deep from 10 % and heavy from 25 % of the unit's whole health");
            Check(WoundRules.MaxLifeOr(0) == WoundRules.DefaultMaxLife && WoundRules.MaxLifeOr(double.NaN) == WoundRules.DefaultMaxLife
                    && WoundRules.MaxLifeOr(1000) == 1000 && WoundRules.StageOf(70, 0) == WoundRules.Stage.Deep && WoundRules.StageOf(69, 0) == WoundRules.Stage.Light,
                "wound: a unit Core has not seen yet counts with 700 health until the first tick");
            Check(WoundRules.StageOf(120, 695) == WoundRules.Stage.Deep && WoundRules.Stacks(120) == 12,
                "wound: an old buffer loads unchanged and only its stage is read anew");
        }
        {
            double c1 = 0, c2 = 0, c3 = 0, c4 = 0, c5 = 0;
            var light = WoundRules.Drain(WoundRules.Stage.Light, false, 60, ref c1);
            var deep = WoundRules.Drain(WoundRules.Stage.Deep, false, 60, ref c2);
            var lethal = WoundRules.Drain(WoundRules.Stage.Heavy, false, 60, ref c3);
            var bed = WoundRules.Drain(WoundRules.Stage.Deep, true, 60, ref c4);
            var first = WoundRules.Drain(WoundRules.Stage.Light, false, 2, ref c5);
            var second = WoundRules.Drain(WoundRules.Stage.Light, false, 2, ref c5);
            Check(light == 20 && deep == 60 && lethal == 120 && bed == 30 && first == 0 && second == 1 && Math.Abs(c5 - 1.0 / 3) < 1e-9,
                "wound: 20, 60 or 120 body health a minute of game time, half as fast in bed, the rest carries over");
        }
        Check(!WoundRules.DrainsHead(12.5) && WoundRules.DrainsHead(0) && WoundRules.DrainsHead(-1) && WoundRules.DrainsHead(double.NaN),
            "wound: the body bleeds first, an empty body bleeds on at the head (only the head brings near-death and death)");
        Check(WoundRules.BlocksHeadRegeneration(WoundRules.Stage.Heavy, 0, 107.2, false) && WoundRules.BlocksHeadRegeneration(WoundRules.Stage.Light, 0, 4, false)
                && !WoundRules.BlocksHeadRegeneration(WoundRules.Stage.Heavy, 0, 0, false)
                && !WoundRules.BlocksHeadRegeneration(WoundRules.Stage.Deep, 0, 50, true)
                && !WoundRules.BlocksHeadRegeneration(WoundRules.Stage.Deep, 12.5, 50, false)
                && !WoundRules.BlocksHeadRegeneration(WoundRules.Stage.None, 0, 50, false),
            "wound: with an empty body the head stops regenerating; the reset at head 0, the portal, a full body and a closed wound pass");
        var floorOne = WoundFloorRules.Of(WoundFloorRules.First);
        Check(WoundRules.RollOf(0.0, false, floorOne) == WoundRules.Roll.Jump && WoundRules.RollOf(0.0299, false, floorOne) == WoundRules.Roll.Jump
                && WoundRules.RollOf(0.03, false, floorOne) == WoundRules.Roll.Extra && WoundRules.RollOf(0.1499, false, floorOne) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.15, false, floorOne) == WoundRules.Roll.None && WoundRules.RollOf(0.999, false, floorOne) == WoundRules.Roll.None,
            "wound roll: 3 % jump, 12 % deep cut, 85 % nothing");
        Check(WoundRules.RollOf(0.0599, true, floorOne) == WoundRules.Roll.Jump && WoundRules.RollOf(0.06, true, floorOne) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.2999, true, floorOne) == WoundRules.Roll.Extra && WoundRules.RollOf(0.30, true, floorOne) == WoundRules.Roll.None
                && (WoundRules.JumpChance + WoundRules.ExtraChance) * WoundRules.EliteChanceFactor < 1,
            "wound roll: bosses and elites roll with twice the chances (6 % jump, 24 % deep cut)");
        Check(WoundRules.RollOf(WoundRules.JumpChance * WoundRules.EliteChanceFactor + 0.0001, false, floorOne) == WoundRules.Roll.Extra
                && WoundRules.RollOf(WoundRules.JumpChance * WoundRules.EliteChanceFactor + 0.0001, true, floorOne) == WoundRules.Roll.Extra
                && WoundRules.RollOf(0.99, true, floorOne) == WoundRules.Roll.None,
            "wound roll: the test values for extra and none hold for normal and elite attackers");
        Check(WoundRules.Limit(WoundRules.Roll.Jump, 10) == WoundRules.Roll.Extra && WoundRules.Limit(WoundRules.Roll.Jump, 30) == WoundRules.Roll.Jump
                && WoundRules.Limit(WoundRules.Roll.Jump, double.PositiveInfinity) == WoundRules.Roll.Jump
                && WoundRules.Limit(WoundRules.Roll.Extra, 0) == WoundRules.Roll.Extra,
            "wound roll: one jump per unit in 30 s, a jump inside that time counts as a deep cut");
        Check(Math.Abs(WoundRules.AfterRoll(30, WoundRules.Roll.Jump, 700) - 70) < 1e-9
                && Math.Abs(WoundRules.AfterRoll(100, WoundRules.Roll.Jump, 700) - 175) < 1e-9
                && WoundRules.StageOf(WoundRules.AfterRoll(100, WoundRules.Roll.Jump, 700), 700) == WoundRules.Stage.Heavy
                && WoundRules.AfterRoll(200, WoundRules.Roll.Jump, 700) == 230
                && WoundRules.AfterRoll(20, WoundRules.Roll.Extra, 700) == 50
                && WoundRules.AfterRoll(60, WoundRules.Roll.None, 700) == 60,
            "wound roll: a jump lifts light to the deep threshold (10 %) and deep to the heavy one (25 %), adds 3 stacks at heavy; a deep cut adds 3");
    }

    static void LethalWound()
    {
        Check(WoundRules.BecomesFatal(200, 700, 180, true) && !WoundRules.BecomesFatal(150, 700, 100, true)
                && WoundRules.BecomesFatal(150, 700, 100, false) && WoundRules.BecomesFatal(60, 700, 60, false)
                && !WoundRules.BecomesFatal(200, 700, 201, true) && !WoundRules.BecomesFatal(0, 700, 0, false)
                && !WoundRules.BecomesFatal(200, 700, double.NaN, true) && WoundRules.BecomesFatal(200, 700, -5, true),
            "lethal wound: the buffer covers the health left, by default only from the heavy threshold on");
        Check(WoundRules.StageOf(50, 700, true) == WoundRules.Stage.Fatal && WoundRules.StageOf(0, 700, true) == WoundRules.Stage.None
                && WoundRules.StageOf(50, 700, false) == WoundRules.Stage.Light && WoundRules.Describe(WoundRules.Stage.Fatal) == "lethal"
                && WoundRules.SecondsPerPoint(WoundRules.Stage.Fatal, false) == 0.5 && WoundRules.HealFactor(WoundRules.Stage.Fatal) == 0.5
                && WoundRules.SevereName(WoundRules.Stage.Fatal) == "lethal" && WoundRules.SevereName(WoundRules.Stage.Heavy) == "heavy"
                && WoundRules.SevereName(WoundRules.Stage.Deep) == null
                && WoundRules.LeavesTrail(WoundRules.Stage.Fatal, false, 0) && WoundRules.BodyMarks(WoundRules.Stage.Fatal) == 3
                && WoundRules.FromHeavyOnlyKey == "wounds.fatal.fromheavyonly",
            "lethal wound: stays lethal while open even at a small buffer, bleeds 2 a second, heals at half, leaves the trail");
        Check(WoundRules.EffectStacks(WoundRules.Stage.Fatal, 42) == 1 && WoundRules.EffectStacks(WoundRules.Stage.Heavy, 18) == 18
                && WoundRules.EffectStacks(WoundRules.Stage.Light, 3) == 3 && WoundRules.EffectStacks(WoundRules.Stage.Deep, -2) == 0,
            "lethal wound: its effect shows one stack, the other stages their stacks");
    }

    static void LethalFactor()
    {
        Check(WoundRules.FatalFactor(695, 695) == 0.5 && WoundRules.FatalFactor(300, 695) == 0.5
                && Math.Abs(WoundRules.FatalFactor(1042.5, 695) - 1.0 / 3.0) < 1e-9 && WoundRules.FatalFactor(1390, 695) == 0.25
                && WoundRules.FatalFactor(3000, 695) == 0.25
                && Math.Abs(WoundRules.HealFactor(WoundRules.Stage.Fatal, 1042.5, 695) - 1.0 / 3.0) < 1e-9
                && WoundRules.HealFactor(WoundRules.Stage.Heavy, 1042.5, 695) == 0.70
                && Math.Abs(WoundRules.Heal(WoundRules.Stage.Fatal, WoundRules.HealKind.Sourced, 90, 100, 695, 1.0 / 3.0).Heal - 30) < 1e-9
                && WoundRules.HealLine("u", "body", "exec", WoundRules.HealKind.Sourced, WoundRules.Stage.Fatal, 90, 30, 595, 0, 9, 1.0 / 3.0).EndsWith(" tick=9 factor=0.33")
                && !WoundRules.HealLine("u", "body", "none", WoundRules.HealKind.Regeneration, WoundRules.Stage.Fatal, 1, 0, 5, 0, 9).Contains("factor="),
            "lethal wound: heals at 50 % up to the whole health, then falling with the buffer to at least 25 %; factor= in the heal line");
        Check(WoundRules.TakeOver(300, 12) == 420 && WoundRules.TakeOver(300, 0) == 300
                && Math.Abs(WoundRules.FatalBandage(600, false, 700, false) - 390) < 1e-9 && Math.Abs(WoundRules.FatalBandage(600, true, 700, false) - 320) < 1e-9
                && WoundRules.FatalBandage(600, true, 700, true) == 0 && WoundRules.FatalBandage(-3, false, 700, false) == 0
                && WoundRules.FatalBandageClosesKey == "wounds.fatal.bandagecloses",
            "lethal wound: the game's stacks go in at 10 each; herbal takes 30 %, salve 40 % of the whole health, closing only with the switch");
        {
            var save = CoreSaveData.Create(Guid.NewGuid());
            var unit = Guid.NewGuid();
            save.SetWoundFatal(unit, true);
            var noWound = !save.IsWoundFatal(unit);
            save.SetWoundBuffer(unit, 250);
            save.SetWoundFatal(unit, true);
            var fatal = save.IsWoundFatal(unit);
            save.SetWoundBuffer(unit, 0);
            var closed = !save.IsWoundFatal(unit);
            save.SetWoundBuffer(unit, 40);
            var reopened = !save.IsWoundFatal(unit);
            save.SetWoundBuffer(unit, 230);
            save.SetWoundFatal(unit, true);
            var loaded = CoreSaveData.ParseAny(save.Serialize());
            var loadedFatal = loaded != null && loaded.IsWoundFatal(unit);
            loaded?.SetWoundFatal(unit, false);
            Check(noWound && fatal && closed && reopened && loadedFatal && loaded != null && !loaded.IsWoundFatal(unit) && loaded.WoundBuffer(unit) == 230,
                "lethal wound: kept in Core's save only with an open wound; closing the wound ends it; a loaded mark ends on the way back, the buffer stays");
            save.SetWoundBuffer(unit, 0.0004);
            var restClosed = save.WoundBuffer(unit) == 0 && !save.IsWoundFatal(unit);
            save.SetWoundBuffer(unit, 25);
            Check(restClosed && !save.IsWoundFatal(unit),
                "lethal wound: a rest that is written as 0 closes the wound and ends the mark, so the next wound starts not lethal");
        }
        Check(WoundRules.TraitBleedChance == 0.30 && WoundRules.TraitBleedStacks == 2,
            "wound roll: the enemies' bleeding trait bleeds two stacks in 30 % of hits");
        Check(WoundRules.Cells(2, -1) == 2 && WoundRules.Cells(-1, -1) == 1 && WoundRules.Cells(0, 0) == 0,
            "wound trail: cells count diagonal steps as one");
    }

    static void LethalRecovery()
    {
        Check(WoundRules.FatalRecovery(true, 0, false, 332) == 332 && WoundRules.FatalRecovery(true, -3, false, 335) == 335
                && WoundRules.FatalRecovery(false, 0, false, 332) == 0 && WoundRules.FatalRecovery(true, 12, false, 320) == 0
                && WoundRules.FatalRecovery(true, 0, true, 332) == 0 && WoundRules.FatalRecovery(true, 0, false, 0) == 0
                && WoundRules.FatalRecovery(true, double.NaN, false, 332) == 0,
            "lethal wound: grows by the game's refill of an empty head on going down, only when lethal already and only that heal");
    }

    static void WoundTexts()
    {
        Check(WoundText.All.All(entry => entry.Text.AllLanguages.Count == 10
                && entry.Text.AllLanguages.All(text => !string.IsNullOrWhiteSpace(text) && text.IndexOf('–') < 0 && text.IndexOf('—') < 0))
                && WoundText.LightKey == "AFFECTER_DelversCoreWoundLight" && WoundText.DeepKey == "AFFECTER_DelversCoreWoundDeep"
                && WoundText.HeavyKey == "AFFECTER_DelversCoreWoundLethal"
                && WoundText.LightDescription.German == "Blutet leicht nach und heilt nicht von selbst. Heilung wirkt etwas schwächer."
                && WoundText.DeepDescription.English == "Bleeds heavily and does not heal on its own. Healing is weaker."
                && WoundText.HeavyDescription.German == "Blutet heftig und heilt nicht von selbst. Heilung wirkt deutlich schwächer."
                && new[] { WoundText.LightDescription, WoundText.DeepDescription, WoundText.HeavyDescription }
                    .All(text => text.AllLanguages.All(line => !line.Any(char.IsDigit)))
                && string.Format(WoundText.StatusLine.German, "Tiefe Wunde", 150) == "Tiefe Wunde: blutet ohne Behandlung noch 150 Leben aus."
                && string.Format(WoundText.StatusLine.English, "Deep Wound", 150) == "Deep Wound: bleeds out 150 more health without treatment."
                && WoundText.All.All(entry => entry.Text.AllLanguages.All(text => text.IndexOf('-') < 0)),
            "wound: words in all ten languages without long dashes, keys under Core's prefix with one underscore");
    }
}
