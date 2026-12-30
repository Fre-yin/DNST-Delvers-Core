#if BEPINEX
using ActiveSkill_Base = global::Refactor.Combat.ActiveSkill_Base;
using DamageExecutionData = global::Refactor.Combat.DamageExecutionData;
using DamageExecutionLog = global::Refactor.Combat.DamageExecutionLog;
using DamageType = global::Refactor.Combat.DamageType;
#else
using ActiveSkill_Base = Il2CppRefactor.Combat.ActiveSkill_Base;
using DamageExecutionData = Il2CppRefactor.Combat.DamageExecutionData;
using DamageExecutionLog = Il2CppRefactor.Combat.DamageExecutionLog;
using DamageType = Il2CppRefactor.Combat.DamageType;
#endif

namespace DungeonSettlersDelvers.Core;

// GroupAiBandits, the areas that hit comrades: a skill around the bandit itself goes only with a foe in its area and rests after comrades
// stayed in the way of it, no charge ends in another bandit's area, and an announcement ends with its fight. The walks ask in GroupAiZones.
// A held or taunted bandit minds only the first of these: without a foe in the area no skill around itself.
internal static partial class GroupAiBandits
{
    private static readonly Dictionary<string, float> areaBlockedAt = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (string Why, float At)> passedLogged = new(StringComparer.Ordinal);
    private const float PassedLogSeconds = 2f;

    private static void ResetOwnAreas()
    {
        areaBlockedAt.Clear();
        passedLogged.Clear();
    }

    // Whether the bandit heeds a player's taunt now, as of the last look at it.
    internal static bool HeedsTaunt(string guid) => taunts.TryGetValue(guid, out var track) && track is { Ended: false, Own: false };

    private static bool MindsAreas(Situation s) => GroupAiZoneRules.BanditMinds(true, false, s.Taunter != null, GroupAiMoveWatch.IsHeld(s.Unit));

    private static bool StrikesAround(Slot slot)
        => GroupAiRules.StrikesAround((int)slot.Data.TargetType, slot.Data.DamageType != DamageType.None, (int)slot.Data.AffectTarget)
            && GroupAiRules.CanHitAllies((int)slot.Data.AffectTarget);

    // Whether a skill around the bandit is left out for the next free one. One already announced waits on, its hold ends in Redeem.
    private static bool PassesAround(Situation s, Slot slot, string waitingOn)
    {
        if (!StrikesAround(slot)) return false;
        var why = RestsAfterBlock(s, slot) ? "allies"
            : slot.Key != waitingOn && !HitsFoeAround(s, slot) ? "nobody" : null;
        if (why == null) return false;
        NotePassed(s, slot.Key, why);
        return true;
    }

    private static bool RestsAfterBlock(Situation s, Slot slot)
        => MindsAreas(s) && areaBlockedAt.TryGetValue(s.Guid + "|" + slot.Key, out var blocked) && GroupAiRules.BlockedRests(blocked, GameClock.Now);

    // The same for an area skill at a target that did not begin because of a comrade (GroupAiAreaStart).
    private static bool PassesAtTarget(Situation s, Slot slot)
    {
        if (!RestsAfterBlock(s, slot)) return false;
        NotePassed(s, slot.Key, "allies");
        return true;
    }

    internal static void RestAtStart(string guid, string skill)
    {
        friendlyFireSkips++;
        areaBlockedAt[guid + "|" + skill] = GameClock.Now;
    }

    // A bandit in the area of a comrade's skill that has just begun steps out of it, when it minds its own side now.
    internal static void StepsOut(UnitEntity unit, IInMapDataSupplier inMap)
    {
        if (GroupAiZones.SideOf(unit) == GroupAiZones.Bandits && GroupAiZones.TryDodge(GroupAiZones.Bandits, unit, inMap, CombatTargetOf(unit), IsMelee(KitOf(unit)))) dodges++;
    }

    // An announced one is dropped at the end of its hold when no foe is left in its free area.
    private static bool DropsAround(Situation s, Slot slot)
        => StrikesAround(slot) && GroupAiRules.DropsAround(true, HitsFoeAround(s, slot), AlliesInArea(s, slot, s.Self.Position).Count);

    private static void RestAfterBlock(Situation s, Slot slot, float now)
    {
        if (StrikesAround(slot) && MindsAreas(s)) areaBlockedAt[s.Guid + "|" + slot.Key] = now;
    }

    private static bool HitsFoeAround(Situation s, Slot slot)
    {
        try
        {
            var targets = slot.Skill?.GetAffectTargets(s.InMap, s.Unit.Cast<IEntity>(), s.Self.Position);
            for (var i = 0; targets != null && i < targets.Count; i++)
            {
                var guid = targets[i]?.Guid.ToString();
                if (guid != null && s.Hostiles.Exists(h => h.Guid == guid)) return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            Warn("CORE_AI_BANDIT_AREA_FAILED slot=" + slot.Key + ": " + ex.Message);
            return true;
        }
    }

    // Whether a skill that carries the bandit along would set it down in an announced or running area of another one.
    private static bool LandsInOwnArea(Situation s, Slot slot, IEntity target)
    {
        if (target == null || slot?.Data == null || !GroupAiZones.Any || !GroupAiLeapRules.Leaps(slot.Key) || !MindsAreas(s)) return false;
        var at = GroupAiFormation.NearestCell(s.InMap, s.Self.Position, target);
        var from = GroupAiRules.CastCell(s.Self.Position.x, s.Self.Position.y, at.x, at.y, slot.Data.Range);
        if (GroupAiLeapRules.Landing(slot.Key, from, (at.x, at.y), cell => s.InMap.IsBlocked(new UnityEngine.Vector2Int(cell.X, cell.Y))) is not { } landing
            || !GroupAiZones.InOwnZone(s.Guid, landing.X, landing.Y, GroupAiZones.Bandits)) return false;
        NotePassed(s, slot.Key, "zone");
        return true;
    }

    private static void NotePassed(Situation s, string skill, string why)
    {
        var key = s.Guid + "|" + skill;
        var now = GameClock.Now;
        if (passedLogged.TryGetValue(key, out var last) && last.Why == why && !GameClockRules.Elapsed(now, last.At, PassedLogSeconds)) return;
        passedLogged[key] = (why, now);
        Log(GroupAiZoneRules.BanditPassedLine(s.Guid, GroupAiRules.Short(skill), why, Tick()));
    }

    // Every game tick: an announcement whose bandit is gone or fights no more goes with its area.
    internal static void DropAnnouncements()
    {
        if (holdSince.Count == 0) return;
        foreach (var key in new List<string>(holdSince.Keys))
        {
            var split = key.IndexOf('|');
            var guid = key.Substring(0, split);
            var unit = Guid.TryParse(guid, out var parsed) ? CoreGame.FindUnit(parsed) : null;
            var gone = unit == null || unit.IsDead;
            var fights = !gone && CoreGame.Component<CombatInfoComponent>(unit.Cast<IEntity>())?.GetCombatState() != CombatState.Unawared;
            if (!GroupAiRules.ForgetsAnnouncement(gone, fights, false)) continue;
            holdSince.Remove(key);
            announcedDropped++;
            GroupAiZones.Clear(guid, key.Substring(split + 1));
            Log(GroupAiRules.AnnouncedLine(GroupAiZones.Bandits, guid, key.Substring(split + 1), gone ? "gone" : "fight-over", Tick()));
        }
    }

    // The bandit's walk to a seed was turned away from a new area: it is given anew instead of counting as done.
    internal static void WalkTurned(string guid, string reason)
    {
        if (reason == SeedWalk && stays.TryGetValue(guid, out var stay)) stay.Ordered = false;
    }

    // A bandit's skill that hurt another one, once per hit, with the health left.
    private static void NoteOwnHit(DamageExecutionData damage, UnitEntity attacker, UnitEntity target)
    {
        if (attacker.Guid == target.Guid || !CoreUnitRules.IsCoreUnit(attacker.Key) || !CoreUnitRules.IsCoreUnit(target.Key)) return;
        var skill = damage.BaseExecution?.Context?.Publisher?.TryCast<ActiveSkill_Base>();
        var dealt = damage.GetLog()?.TryCast<DamageExecutionLog>()?.TotalDamage ?? 0f;
        if (skill == null || dealt <= 0f) return;
        var at = CoreGame.Position(target);
        Log(FormattableString.Invariant(
            $"CORE_AI_OWN_HIT unit={attacker.Guid} skill={GroupAiRules.Short(skill.Key)} target={target.Guid} at={at.x},{at.y} damage={dealt:0.#} hp={GroupAiSituation.ShareOf(target):0.00} side=bandits tick={Tick()}"));
    }
}
