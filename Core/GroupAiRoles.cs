#if BEPINEX
using AffectTarget = global::Refactor.Combat.AffectTarget;
using AttackType = global::Refactor.Combat.AttackType;
using DamageType = global::Refactor.Combat.DamageType;
using TargetType = global::Refactor.Combat.TargetType;
#else
using AffectTarget = Il2CppRefactor.Combat.AffectTarget;
using AttackType = Il2CppRefactor.Combat.AttackType;
using DamageType = Il2CppRefactor.Combat.DamageType;
using TargetType = Il2CppRefactor.Combat.TargetType;
#endif

namespace DungeonSettlersDelvers.Core;


internal static class GroupAiRoles
{
    private static readonly Dictionary<string, (string Slots, GroupAiRole Role, GroupAiRole Kit)> cache = new(StringComparer.Ordinal);

    // The members whose role was read in this fight (OnGameTick).
    private static readonly HashSet<string> readInFight = new(StringComparer.Ordinal);
    private const float LookSeconds = 0.5f;
    private static float nextLook;

    internal static void Reset()
    {
        cache.Clear();
        readInFight.Clear();
        nextLook = 0f;
    }

    // The role of every member is read once at the start of a fight, or when it joins one: others ask for it (whom an enemy may turn to, who
    // heals) before a member has chosen anything, and one with its automatic attack off never chooses.
    internal static void OnGameTick()
    {
        var now = GameClock.Now;
        if (now < nextLook && nextLook - now <= LookSeconds) return;
        nextLook = now + LookSeconds;
        var party = Counts ? TacticalFormation.MapMembers() : null;
        if (party == null || !party.Exists(unit => !unit.IsDead && GroupAiFormation.InCombat(unit)))
        {
            readInFight.Clear();
            return;
        }
        foreach (var unit in party)
            if (!readInFight.Contains(unit.Guid.ToString()) && Read(unit) != null) readInFight.Add(unit.Guid.ToString());
    }

    internal static GroupAiRole? Known(string guid)
        => cache.TryGetValue(guid, out var entry) ? entry.Role : null;

    // What the member's equipment alone makes of it, whatever role the player gave it.
    internal static GroupAiRole? KitOf(string guid) => cache.TryGetValue(guid, out var entry) ? entry.Kit : null;

    internal static GroupAiRole Of(string guid, IReadOnlyList<string> slots, string basicAttack)
    {
        var player = PlayerOf(guid);
        var loadout = basicAttack + "|" + string.Join("+", slots) + "|" + player;
        if (cache.TryGetValue(guid, out var entry) && entry.Slots == loadout) return entry.Role;
        var basic = Sheet(basicAttack);
        var ranged = basic != null && basic.HitType == AttackType.Ranged;
        var magic = basic != null && basic.DamageType == DamageType.Magic;
        var kit = GroupAiRules.DetectRole(slots, basicAttack, IsAllySkill, ranged, magic);
        var role = GroupAiRoleRules.Effective(kit, player, ranged, magic);
        cache[guid] = (loadout, role, kit);
        DelversHost.Info(GroupAiRules.RoleLine(guid, role, basicAttack, slots));
        if (player != TacticalRole.Neutral) DelversHost.Info(GroupAiRoleRules.RoleLine(guid, player, kit, role));
        return role;
    }

    // The role a member acts by while a formation applies on the map, with or without the group AI (GroupAiRoleRules.Acting).
    internal static TacticalRole PlayerOf(string guid)
        => Guid.TryParse(guid, out var unit) ? GroupAiRoleRules.Acting(ChosenOf(guid), GroupAiSettings.Enabled, TacticalFormation.IsOn(unit), GroupAiMainTank.IsSecond(guid)) : TacticalRole.Neutral;

    // The role the player chose for a member, whether or not it acts by it: what the others see in it when they help or guard it.
    internal static TacticalRole ChosenOf(string guid)
        => GroupAiRoleRules.RolesRead(GroupAiSettings.Enabled, GroupAiFormation.Active) && Guid.TryParse(guid, out var unit)
            ? GroupAiFormation.RoleOf(unit) : TacticalRole.Neutral;

    // With the group AI, or while at least one member is under the formation: with everybody's switch off nobody acts by a role.
    private static bool Counts => GroupAiSettings.Enabled || GroupAiFormation.LeadsAny;

    // The role from what the member carries at this moment. It decides nothing, so it also works for one that waits for orders or has not
    // chosen anything yet. Null for a summon, and while neither the group AI nor any member's formation is on.
    internal static GroupAiRole? Read(UnitEntity unit)
    {
        if (unit == null || unit.IsDead || !Counts || !string.IsNullOrEmpty(CoreGame.SummonerGuid(unit.Cast<IEntity>()))) return null;
        var skills = CoreGame.Component<SkillComponent>(unit.Cast<IEntity>());
        return skills == null ? null : Of(unit.Guid.ToString(), GroupAiMainTank.BarOf(unit), skills.GetBasicAttackSkill() ?? "");
    }

    private static bool IsAllySkill(string key)
    {
        var data = Sheet(key);
        return data != null && (data.AffectTarget == AffectTarget.SingleAlly || data.AffectTarget == AffectTarget.MultipleAlly);
    }

    // A skill the unit casts on itself, also when it works on the enemies around, such as an area taunt. Aimed at one of them it is spent and
    // does nothing, so no choice of an enemy is for it.
    internal static bool OnItself(string key) => Sheet(key)?.TargetType == TargetType.SelfTarget;

    internal static SkillTableData Sheet(string key)
    {
        try
        {
            return string.IsNullOrEmpty(key) ? null : DataSheetManager.Instance?.GetSkillData(key);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
