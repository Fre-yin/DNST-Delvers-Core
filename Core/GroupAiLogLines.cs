using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static partial class GroupAiRules
{
    internal static string SeedCheckLine(string unit, string stage, string upgrade, bool free, int seeds, int own, string summoner,
                                         string self, int? distance, int? range, float? lowest, bool bloomFree, long tick)
        => $"CORE_AI_SEED_BURST_CHECK unit={unit} stage={stage} ok={(stage == "burst" ? 1 : 0)} upgrade={Short(upgrade ?? "-")} "
           + $"free={(free ? 1 : 0)} seeds={seeds} own={own} summoner={(string.IsNullOrEmpty(summoner) ? "-" : summoner)} self={self} "
           + $"dist={distance?.ToString(CultureInfo.InvariantCulture) ?? "-"} range={range?.ToString(CultureInfo.InvariantCulture) ?? "-"} lowest={(lowest is { } share ? share.ToString("0.00", CultureInfo.InvariantCulture) : "-")} "
           + $"bloomFree={(bloomFree ? 1 : 0)} tick={tick}";

    internal static string SkippedText(string skill, string ally, string flag)
        => string.IsNullOrEmpty(skill) ? "" : " skipped=friendly-fire ffSkill=" + Short(skill) + " ffAlly=" + (ally ?? "-") + " " + (flag ?? "ffFlag=-");

    internal static string HoldEndLine(string side, string unit, string skill, bool free, double waited, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_HOLD_END side={0} unit={1} skill={2} result={3} waited={4:0.0} tick={5}",
            side, unit, Short(skill), free ? "free" : "blocked", waited, tick);

    internal static string AnnouncedLine(string side, string unit, string skill, string blocker, long tick)
        => blocker == null
            ? string.Format(CultureInfo.InvariantCulture, "CORE_AI_ANNOUNCED_CAST side={0} unit={1} skill={2} tick={3}", side, unit, Short(skill), tick)
            : string.Format(CultureInfo.InvariantCulture, "CORE_AI_ANNOUNCED_DROPPED side={0} unit={1} skill={2} reason={3} tick={4}", side, unit, Short(skill), blocker, tick);

    internal static string VinesLine(bool player, string unit, string result, int dirX, int dirY, string target, bool threat, int near, long tick)
        => string.Format(CultureInfo.InvariantCulture, "{0} unit={1} result={2} dir={3},{4} target={5} threat={6} near={7} tick={8}",
            player ? "CORE_AI_PLAYER_VINES" : "CORE_AI_BANDIT_VINES", unit, result, dirX, dirY, target, threat ? 1 : 0, near, tick);

    internal static string MoveOrderFields(int fromX, int fromY, string path, int deadline, long tick)
        => string.Format(CultureInfo.InvariantCulture, " from={0},{1} path={2} deadline={3} tick={4}", fromX, fromY, path, deadline, tick);

    internal static string MoveDoneLine(bool player, string unit, int fromX, int fromY, int toX, int toY, int atX, int atY,
        string result, string reason, string path, int moved, long ticks, string task, bool own, string by, int waits, int stops,
        double speed, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "{0} unit={1} from={2},{3} to={4},{5} at={6},{7} result={8} arrived={9} reason={10} path={11} moved={12} ticks={13} task={14} own={15} by={16} waits={17} stops={18} slowed={19} speed={20:0.00} tick={21}",
            player ? "CORE_AI_PLAYER_MOVE_DONE" : "CORE_AI_BANDIT_MOVE_DONE", unit, fromX, fromY, toX, toY, atX, atY,
            result, result == "arrived" ? "True" : "False", reason, path, moved, ticks, task, own ? 1 : 0, by, waits, stops,
            Slowed(speed) ? 1 : 0, speed, tick);

    internal static string SkipDownedLine(string unit, string downed, string to, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_SKIP_DOWNED unit={0} downed={1} to={2} tick={3}", unit, downed, to, tick);

    internal static string ExcludedRetargetLine(string unit, string to, string source, string action, long tick)
        => $"CORE_AI_BANDIT_RETARGET unit={unit} to={to ?? "-"} rule=skip-excluded source={source} action={action} tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static string FocusLine(string unit, string target, string previous, int rank, string role, string reason, long tick)
        => $"CORE_AI_TARGET unit={unit} rule=focus rank={rank} role={role} target={target ?? "-"} previous={previous ?? "-"} reason={reason} tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static string StanceOrderLine(string unit, string source, string task, string forced, long tick, string via = null)
        => $"CORE_AI_ORDER unit={unit} source={source} task={task ?? "-"} forced={forced ?? "-"}" + (via == null ? "" : " via=" + via)
            + $" tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static string OrderVia(IReadOnlyList<string> senders) => senders == null || senders.Count == 0 ? "-" : string.Join(">", senders);

    internal static string ClickSender(bool alt, bool shift) => "left-click" + (shift ? "+shift" : "") + (alt ? "+alt" : "");

    internal static string OrderSourceLine(string unit, string via, string task, long tick)
        => $"CORE_AI_ORDER_SOURCE unit={unit ?? "-"} via={via ?? "-"} task={task ?? "-"} tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static string StanceLine(string unit, string mode, int nearest, string to, string reason, long tick, float hp = -1f)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_STANCE unit={0} mode={1} nearest={2} to={3} reason={4}{6} tick={5}",
            unit, mode, nearest == int.MaxValue ? -1 : nearest, to ?? "-", reason ?? "-", tick,
            hp < 0f ? "" : " hp=" + hp.ToString("0.00", CultureInfo.InvariantCulture));

    internal static string HealPathEndLine(string unit, string target, string result, int steps, int walked, float seconds, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_HEALPATH_END unit={0} target={1} result={2} steps={3} walked={4} seconds={5:0.0} tick={6}",
            unit, target, result, steps, walked, seconds, tick);

    internal static string HealPathSkipLine(string unit, string target, string why, string slot, double waited, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_HEALPATH_SKIP unit={0} target={1} why={2} slot={3} waited={4:0.0} tick={5}",
            unit, target, why, slot, waited, tick);

    internal static string GroupWakeLine(string trigger, int woken, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_GROUP_WAKE trigger={0} woken={1} radius={2} tick={3}", trigger, woken, GroupWakeCells, tick);

    internal static string VinesFilterLine(string unit, int skipped, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_VINES_FILTER unit={0} skipped={1} tick={2}", unit, skipped, tick);

    internal static string PierceFilterLine(string unit, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_PIERCE_FILTER unit={0} tick={1}", unit, tick);

    internal static string AreaDownedLine(string unit, string skill, int downed, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_AREA_DOWNED unit={0} skill={1} downed={2} tick={3}", unit, Short(skill), downed, tick);

    internal static string FinishLine(string unit, string target, string reason, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_FINISH unit={0} target={1} reason={2} tick={3}", unit, target, reason, tick);

    internal static string HealerOrderLine(string unit, bool near, int closest, bool attacked, string rule, int stacks, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_HEALER_ORDER unit={0} near={1} closest={2} attacked={3} rule={4} stacks={5} tick={6}",
            unit, near ? "true" : "false", closest, attacked ? "true" : "false", rule, stacks, tick);

    internal static string ProtectLine(string healer, string target, string by, float damage, int hitters, int distance, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_PROTECT healer={0} target={1} by={2} dmg3s={3:0} hitters={4} dist={5} tick={6}",
            healer, target, by, damage, hitters, distance, tick);

    internal static string ShieldUpOutsideLine(string unit, string reason, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_SHIELDUP_OUTSIDE unit={0} reason={1} tick={2}", unit, reason ?? "-", tick);

    internal const bool NativeSkipsCooldown = true;

    internal static string NativeStep(bool globalCooldown, bool hasData, bool onCooldown, bool autoUse, bool energy, bool hasSkill)
        => globalCooldown ? "gcd" : !hasData ? "nodata" : onCooldown ? "cd" : !autoUse ? "auto" : !energy ? "energy" : !hasSkill ? "noskill" : null;

    internal static string NativeProbeLine(string unit, string slotState, string slotNative, string chosen, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_NATIVE_PROBE unit={0} skill=DelversLifebloom slotState={1} slotNative={2} chosen={3} tick={4}",
            unit, slotState, slotNative, string.IsNullOrEmpty(chosen) ? "-" : Short(chosen), tick);

    internal static string ShieldWallLine(string unit, string reason, string enemy, float share, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_SHIELDWALL unit={0} reason={1} enemy={2} hp={3:0.00} tick={4}", unit, reason, enemy, share, tick);

    internal static string TauntOwnLine(string unit, string by, long tick)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_TAUNT_OWN unit={0} by={1} skill=ChainGrap tick={2}", unit, by, tick);

    internal static string TauntedLine(string unit, string by, double nativeSeconds, double factor, double heedSeconds, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_TAUNTED unit={0} by={1} native={2:0.0} factor={3:0.00} until={4:0.0} tick={5}", unit, by, nativeSeconds, factor, heedSeconds, tick);

    internal static string SlowRingLine(string unit, int targets, double seconds, long tick, IReadOnlyList<string> units = null, int renewed = 0)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_BANDIT_SLOW_RING unit={0} targets={1} effect={2} seconds={3:0.0} tick={4}",
            unit, targets, SlowKey, seconds, tick)
            + (units == null ? "" : " units=" + (units.Count == 0 ? "-" : string.Join("+", units)) + " renewed=" + renewed.ToString(CultureInfo.InvariantCulture));

    internal static string TauntEndLine(string unit, string by, string cause, string detail, long tick)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_AI_BANDIT_TAUNT_END unit={0} by={1} cause={2} detail={3} tick={4}", unit, by, cause, detail ?? "-", tick);

    internal static string ChosenSkillText(string skill) => skill.Length > 0 ? Short(skill) : "basic";

    internal static string BanditRuleLine(string unit, string kit, string rule, string skill, string target, float hp, float lowest,
        int hostiles, int downed, string focus, bool globalCooldown, string state, string slots,
        string skippedSkill, string skippedAlly, string skippedFlag, string lowestUnit, long tick)
        => string.Format(CultureInfo.InvariantCulture,
               "CORE_AI_BANDIT_RULE unit={0} kit={1} rule={2} skill={3} target={4} hp={5:0.00} lowest={6:0.00} hostiles={7} downed={12} focus={8} gcd={9} state={10} slots={11}",
               unit, kit, rule, ChosenSkillText(skill), target, hp, lowest, hostiles, focus, globalCooldown ? 1 : 0, state, slots, downed)
           + SkippedText(skippedSkill, skippedAlly, skippedFlag)
           + " lowestUnit=" + lowestUnit
           + " tick=" + tick.ToString(CultureInfo.InvariantCulture);

    internal static string PartyRuleLine(string unit, GroupAiRole role, string rule, string skill, string target, float hp, float lowest,
        float energy, float maxEnergy, bool globalCooldown, string state, string slots, string lowestUnit,
        string skippedSkill, string skippedAlly, string skippedFlag, string passed = null)
        => string.Format(CultureInfo.InvariantCulture,
               "CORE_AI_RULE unit={0} role={1} rule={2} skill={3} target={4} hp={5:0.00} lowest={6:0.00} lowestUnit={12} energy={7:0}/{8:0} gcd={9} state={10} slots={11}",
               unit, role, rule, ChosenSkillText(skill), target, hp, lowest, energy, maxEnergy, globalCooldown ? 1 : 0, state, slots, lowestUnit)
           + SkippedText(skippedSkill, skippedAlly, skippedFlag) + (string.IsNullOrEmpty(passed) ? "" : " passed=" + passed);

    // A member the player steers that an area skill waits for, because it is about to walk into the area.
    internal static string EntersLine(string unit, string skill, string member, int x, int y, long tick)
        => FormattableString.Invariant($"CORE_AI_AREA_ENTERS unit={unit} skill={Short(skill)} member={member} at={x},{y} tick={tick}");

    // A free skill left out for the basic attack and why: reserve, allies (in its area), running, taunt, nobody (around), target (none), zone
    // (it would carry the member into another's area) or reach with the distance to the target and the skill's range.
    internal static string PassedText(string skill, string reason, int distance = 0, int range = 0)
        => Short(skill) + ":" + reason + (reason == "reach" ? "(" + distance.ToString(CultureInfo.InvariantCulture) + ">" + range.ToString(CultureInfo.InvariantCulture) + ")" : "");

    internal static string OffGcdRuleLine(string unit, string rule, string skill, string target, string lowestUnit)
        => $"CORE_AI_RULE unit={unit} role=Heal rule={rule} skill={Short(skill)} target={target} lowestUnit={lowestUnit} gcd=1 offgcd=1";

    internal static string AddsFirstLine(string unit, string target, string boss)
        => $"CORE_AI_TARGET unit={unit} rule=adds-first target={target} boss={boss}";

    internal static string SeedBurstLine(string unit, string seed, string skill, float? lowest, long tick)
        => $"CORE_AI_SEED_BURST unit={unit} seed={seed} skill={Short(skill)} lowest={(lowest ?? 1f).ToString("0.00", CultureInfo.InvariantCulture)} tick={tick.ToString(CultureInfo.InvariantCulture)}";

    internal static string LifebloomLine(string unit, string target, int stacks, double secondsLeft, int charges, string rule)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_LIFEBLOOM unit={0} target={1} stacks={2} left={3} charges={4} rule={5}",
            unit, target, stacks, secondsLeft.ToString("0.0", CultureInfo.InvariantCulture), charges, rule);

    internal static string AnnounceLine(bool bandit, string unit, string skill, IReadOnlyList<string> allies, string flag)
        => (bandit ? "CORE_AI_BANDIT_ANSAGE" : "CORE_AI_ANSAGE") + $" unit={unit} skill={Short(skill)} allies={string.Join("+", allies)} {flag} hold={HoldSeconds.ToString("0", CultureInfo.InvariantCulture)}s";

    internal static string RoleLine(string unit, GroupAiRole role, string basicAttack, IReadOnlyList<string> slots)
    {
        var shown = new List<string>();
        foreach (var slot in slots) shown.Add(Short(slot));
        return $"CORE_AI_ROLE unit={unit} role={role} basic={basicAttack} slots={string.Join("+", shown)}";
    }

    internal static string BanditKitLine(string unit, string key, string kit)
        => $"CORE_AI_BANDIT_KIT unit={unit} key={key} kit={kit}";

    internal static string BandageGateLine(string unit, string reason, WoundRules.Stage stage)
        => $"CORE_AI_BANDAGE_GATE unit={unit} reason={reason} stage={WoundRules.Describe(stage)}";

    internal static string BandageSlotsLine(string extra) => "CORE_AI_BANDAGE_SLOTS extra=" + extra;

    internal static string VinesProbeLine(int x, int y)
        => string.Format(CultureInfo.InvariantCulture, "CORE_AI_VINES_PROBE cell={0},{1} blocked=1 occupied=1", x, y);
}
