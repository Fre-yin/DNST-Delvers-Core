using DungeonSettlersDelvers.Core;
using static TestKit;

// Effects on a place: who has them while walking in and out, their end, and the skills nothing stops.
internal static class GroundEffectSection
{
    const string Shelter = "AFFECTER_DelversTestShelter";
    const int Dungeon = 1;
    const int Floor = 77;

    internal static void Run()
    {
        Definition();
        InAndOut();
        Ends();
        Several();
        Skills();
        Silenced();
        LongBasics();
        BlockedWays();
    }

    static DelversGroundEffect Ground(float seconds = 6f) => new() { Effect = Shelter, Seconds = seconds, Cells = new[] { (0, 0), (1, 0), (-1, 0) } };

    static GroundEffectBook.Member At(string id, int x, int y = 0, int map = Dungeon, bool alive = true) => new(id, map, x, y, alive);

    static string Step(GroundEffectBook book, long now, params GroundEffectBook.Member[] members)
        => string.Join(" ", book.Step(now, members).OrderBy(change => change.Id, StringComparer.Ordinal).Select(change => change.Id + ":" + change.Ticks));

    static void Definition()
    {
        bool Refused(Action<DelversGroundEffect> change)
        {
            var ground = Ground();
            change(ground);
            return GroundEffectRules.Problem(ground) != null;
        }
        Check(GroundEffectRules.Problem(Ground()) == null && GroundEffectRules.Problem(null) != null && Refused(g => g.Effect = "AFFECTER_Stun") && Refused(g => g.Seconds = 0f)
            && Refused(g => g.Seconds = float.NaN) && Refused(g => g.Cells = null) && Refused(g => g.Cells = Array.Empty<(int, int)>()), "places: effect, seconds and cells are checked");
        var registry = new GroundEffectRegistry();
        var own = Ground();
        var lease = registry.Register("test", own);
        own.Seconds = 99f;
        Check(registry.TryGet(Shelter, out var kept) && kept.Seconds == 6f && Throws<InvalidOperationException>(() => registry.Register("other", Ground())),
            "places: a later change of the mod's object changes nothing, and an effect belongs to one mod");
        lease.Dispose();
        Check(!registry.TryGet(Shelter, out _), "places: a disposed lease ends the registration");
    }

    static void InAndOut()
    {
        var book = new GroundEffectBook();
        Check(book.Idle && Step(book, 1000, At("tank", 5)) == "", "places: without one nobody gets anything");
        book.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
        Check(Step(book, 1000, At("tank", 5), At("near", 6), At("far", 7)) == "near:360 tank:360", "places: whoever stands inside has the effect for its whole time, nobody outside");
        Check(Step(book, 1001, At("tank", 5), At("near", 6), At("far", 7)) == "" && Step(book, 1002, At("tank", 4), At("near", 5), At("far", 7)) == "",
            "places: staying inside and moving inside change nothing");
        Check(Step(book, 1060, At("tank", 5), At("near", 7), At("far", 6)) == "far:300 near:0", "places: walking out ends it at once, walking in later gives the time that is left");
        Check(Step(book, 1120, At("tank", 5), At("near", 6), At("far", 6)) == "near:240", "places: whoever comes back has it again");
        Check(Step(book, 1121, At("tank", 5, map: 0), At("near", 6), At("far", 6)) == "tank:0", "places: the same cell on another map is outside");
    }

    static void Ends()
    {
        var book = new GroundEffectBook();
        int? Same(int map) => Floor;
        book.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
        Step(book, 1000, At("tank", 5), At("near", 6));
        Check(Step(book, 1010, At("tank", 5, alive: false), At("near", 6)) == "" && book.TakeEnded(1010, Same).Count == 0, "places: the place stays when the one who made it dies");
        Check(Step(book, 1020, At("near", 6)) == "" && book.TakeEnded(1020, Same).Count == 0 && Step(book, 1030, At("near", 6), At("late", 5)) == "late:330",
            "places: the place stays when the one who made it is gone from the map, and still takes others in");
        Check(Step(book, 1040, At("tank", 5), At("near", 6), At("late", 5)) == "tank:320", "places: who gets up inside has the effect again");
        Check(book.TakeEnded(1359, Same).Count == 0 && book.TakeEnded(1360, Same).Count == 1 && Step(book, 1360, At("tank", 5), At("near", 6), At("late", 5)) == "late:0 near:0 tank:0" && book.Idle,
            "places: it ends for all with its time");
        foreach (var (now, floor) in new (long, int?)[] { (1010, 78), (1010, null), (999, Floor) })
        {
            book.Clear();
            book.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
            Step(book, 1000, At("near", 6));
            Check(book.TakeEnded(now, _ => floor).Count == 1 && Step(book, now, At("near", 6)) == "near:0" && book.Idle, "places: another floor, an unloaded map or an earlier clock ends it");
        }
        book.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
        Step(book, 1000, At("near", 6));
        Check(Step(book, 1100) == "" && !book.Idle && Step(book, 1110, At("near", 6, map: 0)) == "near:0", "places: who is on no map for a moment loses it on arriving elsewhere");
    }

    static void Several()
    {
        var book = new GroundEffectBook();
        book.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
        book.Add(Ground(), Dungeon, Floor, (7, 0), 1100);
        Check(Step(book, 1100, At("a", 6)) == "a:360" && Step(book, 1110, At("a", 5)) == "" && Step(book, 1120, At("a", 6)) == "", "places: in two of them the longer time counts, and one of them is enough");
        Check(book.TakeEnded(1360, _ => Floor).Count == 1 && Step(book, 1360, At("a", 6)) == "" && Step(book, 1361, At("a", 5)) == "a:0", "places: when one ends the other goes on");
        var first = new GroundEffectBook();
        first.Add(Ground(), Dungeon, Floor, (5, 0), 1000);
        Step(first, 1000, At("a", 6));
        first.Add(Ground(), Dungeon, Floor, (7, 0), 1100);
        Check(Step(first, 1100, At("a", 6)) == "a:360", "places: a later one makes the time longer for who stands in both");
    }

    static void Skills()
    {
        const string Spell = "SKILL_FireMissile";
        Check(SkillBreakRules.CanStop(Spell, 1) && SkillBreakRules.CanStop(Spell, 2) && !SkillBreakRules.CanStop(Spell, 0) && !SkillBreakRules.CanStop(Spell, 3)
            && SkillBreakRules.IsLocked(2) && !SkillBreakRules.IsLocked(1), "breaking off: a skill being prepared or taking effect, not one whose effect is over");
        foreach (var skill in new[] { "SKILL_CallGloth", "SKILL_CallFemaleGloth", "SKILL_RatSwarm", "SKILL_SummonLadybug", "SKILL_Evolve", "SKILL_SentinelWarning", "SKILL_StoneCharge", "SKILL_StoneThrow", "SKILL_Split", "SKILL_ResurrectionGoblin" })
            Check(SkillBreakRules.CanStop(skill, 1) && !SkillBreakRules.CanStop(skill, 2), "breaking off: " + skill + " needs its last step, so only while it is being prepared");
        Check(SkillProtectionRules.Allows(false, false, false, true) && !SkillProtectionRules.Allows(false, false, true, true) && !SkillProtectionRules.Allows(false, false, false, false),
            "unstoppable: silence does not keep it from beginning, a stun does");
        Check(SkillProtectionRules.Allows(true, false, true, true) && !SkillProtectionRules.Allows(true, true, false, false), "unstoppable: once begun neither stun nor silence ends it, unconsciousness does");
    }

    static void Silenced()
    {
        SilencedEnemyRules.Answer Wants(string skill, bool enemy = true, bool silenced = true, bool free = false, string basic = "SKILL_BasicMonsterBlunt", string pattern = "Pattern_MaleGloth")
            => SilencedEnemyRules.Choose(enemy, silenced, skill, free, basic, pattern);
        Check(new[] { "SKILL_CallGloth", "SKILL_GlothCharge", "SKILL_ResurrectionGoblin", "SKILL_Swallow", "SKILL_AnyOther" }.All(skill => Wants(skill) == SilencedEnemyRules.Answer.Basic),
            "silence: an enemy that wants a blocked skill strikes instead");
        Check(Wants("SKILL_CallGloth", silenced: false) == SilencedEnemyRules.Answer.Keep && Wants("SKILL_CallGloth", enemy: false) == SilencedEnemyRules.Answer.Keep
                && Wants("SKILL_BasicMonsterBlunt", free: true) == SilencedEnemyRules.Answer.Keep,
            "silence: without Core's silence, for the party, and for a basic attack or an item the choice stays");
        Check(new[] { "Pattern_GoblinWorker", "Pattern_GoblinBrawler", "Pattern_GoblinRider" }.All(pattern => Wants("SKILL_GoblinRun", pattern: pattern) == SilencedEnemyRules.Answer.Keep
                && Wants("SKILL_UseOintment", pattern: pattern) == SilencedEnemyRules.Answer.Basic)
                && new[] { "Pattern_GlothPup", "Pattern_FemaleGloth" }.All(pattern => Wants("SKILL_NoneAttack", pattern: pattern) == SilencedEnemyRules.Answer.Keep),
            "silence: who runs away hurt or leaves the fight does not strike instead");
        Check(new[] { "Pattern_GoblinShaman", "Pattern_AcidSlogel", "Pattern_FrostSpider", "Pattern_LowHealthFirstAvoidMelee", "Pattern_GoblinChiefShaman" }
                .All(pattern => Wants("SKILL_Run", pattern: pattern) == SilencedEnemyRules.Answer.Basic && Wants("SKILL_GoblinRun", pattern: pattern) == SilencedEnemyRules.Answer.Basic),
            "silence: who runs only to keep its distance strikes instead");
        Check(Wants("SKILL_CallGloth", basic: null) == SilencedEnemyRules.Answer.NoBasic && Wants("SKILL_CallGloth", basic: "") == SilencedEnemyRules.Answer.NoBasic
                && Wants("SKILL_GoblinRun", basic: null, pattern: "Pattern_GoblinRider") == SilencedEnemyRules.Answer.Keep,
            "silence: an enemy without a basic attack stands, and the log says so");
        Check(SilencedEnemyRules.KeepsTarget(true, false) && !SilencedEnemyRules.KeepsTarget(true, true) && !SilencedEnemyRules.KeepsTarget(false, false),
            "silence: the enemy a skill was meant for stays the target, an ally, itself or a cell does not become one");
        Check(SilencedEnemyRules.Line("u", "UNIT_MaleGloth", "SKILL_CallGloth", "SKILL_BasicMonsterBlunt", 7) == "CORE_SILENCED_ATTACK unit=u key=UNIT_MaleGloth skill=SKILL_CallGloth basic=SKILL_BasicMonsterBlunt tick=7"
                && SilencedEnemyRules.Line("u", "k", "s", null, 7).Contains("basic=none"), "silence: the log line names the enemy, the blocked skill, the basic attack and the tick");
    }

    static void BlockedWays()
    {
        var looks = 0;
        bool Free(bool free) { looks++; return free; }
        Check(SkillReachRules.RefusesChoice(true, 6, 6, () => Free(false)) && !SkillReachRules.RefusesChoice(true, 6, 6, () => Free(true)) && looks == 2,
            "blocked way: in range a skill is refused when something stands between");
        Check(!SkillReachRules.RefusesChoice(true, 7, 6, () => Free(false)) && !SkillReachRules.RefusesChoice(false, 1, 6, () => Free(false)) && looks == 2,
            "blocked way: before the walk and for other skills nothing is asked");
        var pause = new SkillPause();
        pause.Note("tank", "throw", 10f);
        Check(pause.Holds("tank", "throw", 10f) && pause.Holds("tank", "throw", 10.9f) && !pause.Holds("tank", "harpoon", 10.5f) && !pause.Holds("other", "throw", 10.5f)
                && !pause.Holds("tank", "throw", 11f) && !pause.Holds("tank", "throw", 10.5f), "blocked way: a refused skill rests one second, for this unit alone");
        pause.Note("tank", "throw", 10f);
        Check(!pause.Holds("tank", "throw", 3f), "blocked way: an earlier time of another campaign holds nothing back");
        Check(SkillReachRules.Line("s", "u", "t", true, true, 7) == "CORE_SKILL_NO_WAY skill=s user=u target=t by=player step=start tick=7"
                && SkillReachRules.Line("s", "u", "t", false, false, 7) == "CORE_SKILL_NO_WAY skill=s user=u target=t by=itself step=choice tick=7", "blocked way: the line of a refusal");
    }

    static void LongBasics()
    {
        // The magical basic attacks of the game's skill table with their preparation, and two physical ones.
        Check(SkillBreakRules.IsLongBasic(true, true, 3f) && !SkillBreakRules.IsLongBasic(true, true, 1.2f) && !SkillBreakRules.IsLongBasic(true, true, 0.8f)
                && !SkillBreakRules.IsLongBasic(true, false, 0.8f) && !SkillBreakRules.IsLongBasic(true, false, 3f) && !SkillBreakRules.IsLongBasic(false, true, 3f),
            "breaking off: of the basic attacks only a magical one with a long preparation");
        Check(SkillBreakRules.CanStopBasic(true, 1) && !SkillBreakRules.CanStopBasic(true, 2) && !SkillBreakRules.CanStopBasic(true, 0) && !SkillBreakRules.CanStopBasic(true, 3)
                && !SkillBreakRules.CanStopBasic(false, 1), "breaking off: a long basic attack only while it is being prepared");
        SilencedEnemyRules.Answer Shaman(string skill, bool free = false) => SilencedEnemyRules.Choose(true, true, skill, free, "SKILL_BlazingEchoGoblin", "Pattern_GoblinChiefShaman");
        Check(Shaman("SKILL_BlazingEchoGoblin", free: true) == SilencedEnemyRules.Answer.Keep && Shaman("SKILL_ResurrectionGoblin") == SilencedEnemyRules.Answer.Basic
                && Shaman("SKILL_GoblinRun") == SilencedEnemyRules.Answer.Basic && Shaman("SKILL_NoneAttack") == SilencedEnemyRules.Answer.Keep,
            "silence: the caster of a long basic attack begins it anew, also where it would run to keep its distance");
        var idle = new SilencedIdle();
        Check(!idle.Step(10f, true) && !idle.Step(11.5f, true) && idle.Step(11.6f, true) && !idle.Step(14f, true) && !idle.Step(14.1f, false) && !idle.Step(14.2f, true)
                && !idle.Step(15.6f, true) && idle.Step(15.8f, true), "silence: standing longer than 1.5 seconds is told once, and again after it did something");
        Check(SilencedEnemyRules.IdleLine("u", "k", "SKILL_CallGloth", "t", 1.52f, 7) == "CORE_SILENCED_IDLE unit=u key=k wanted=SKILL_CallGloth target=t seconds=1.5 tick=7",
            "silence: the line of a standing enemy");
    }

    static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }
}
