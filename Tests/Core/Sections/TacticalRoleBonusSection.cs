using DungeonSettlersDelvers.Core;
using static TestKit;

// The role bonuses of the formation (TacticalRoleBonusRules): the values per role, who carries an effect, and that a unit never
// carries more than one, once.
internal static class TacticalRoleBonusSection
{
    internal static void Run()
    {
        Check(Values(TacticalRole.Tank) == "DamageTakenBonus_-5|GuardChance_5|DodgeChance_5"
                && Values(TacticalRole.Damage) == "CriticalChance_5|HitChance_3|DamageDealtBonus_3|CooldownReduction_3"
                && Values(TacticalRole.Support) == "CooldownReduction_10|SkillEnergyCostPerModifier_-10"
                && Values(TacticalRole.Neutral).Length == 0,
            "role bonus: the values of tank, damage and support; neutral has none");
        Check(TacticalRoleBonusRules.Effects.All(e => e.Key.StartsWith(CoreSaveEffects.Prefix, StringComparison.Ordinal)
                    && TacticalRoleBonusRules.KeyOf(e.Role) == e.Key && TacticalRoleBonusRules.RoleOf(e.Key) == e.Role)
                && TacticalRoleBonusRules.KeyOf(TacticalRole.Neutral) == null && TacticalRoleBonusRules.RoleOf("AFFECTER_IronWall") == TacticalRole.Neutral
                && TacticalRoleBonusRules.RoleOf(null) == TacticalRole.Neutral,
            "role bonus: one effect per role under the prefix kept out of the save");
        foreach (var (_, key) in TacticalRoleBonusRules.Effects)
        {
            var save = "[{\"Key\": \"AFFECTER_Human\", \"Stack\": 1, \"Duration\": 0.0}, {\"Key\": \"" + key + "\", \"Stack\": 1, \"Duration\": 0.0, \"InitialDuration\": 0.0}]";
            Check(CoreSaveEffects.Strip(save, out var removed) == "[{\"Key\": \"AFFECTER_Human\", \"Stack\": 1, \"Duration\": 0.0}]" && removed == 1,
                "role bonus: " + key + " never reaches the game's part of a save");
        }
        Check(TacticalRoleBonusRules.Wanted(true, true, true, false, TacticalRole.Tank) == TacticalRole.Tank
                && TacticalRoleBonusRules.Wanted(false, true, true, false, TacticalRole.Tank) == TacticalRole.Neutral
                && TacticalRoleBonusRules.Wanted(true, false, true, false, TacticalRole.Tank) == TacticalRole.Neutral
                && TacticalRoleBonusRules.Wanted(true, true, false, false, TacticalRole.Tank) == TacticalRole.Neutral
                && TacticalRoleBonusRules.Wanted(true, true, true, true, TacticalRole.Tank) == TacticalRole.Neutral,
            "role bonus: only a living member of the formation that applies, with its formation on");
        Check(Changes(TacticalRole.Tank) == "RoleTank+1" && Changes(TacticalRole.Tank, ("RoleTank", 1)) == ""
                && Changes(TacticalRole.Neutral) == "",
            "role bonus: the effect is given once and then left alone");
        Check(Changes(TacticalRole.Support, ("RoleTank", 1)) == "RoleTank-1|RoleSupport+1" && Changes(TacticalRole.Neutral, ("RoleDamage", 1)) == "RoleDamage-1",
            "role bonus: a change of the role swaps the effect, neutral or no formation takes it away");
        Check(Changes(TacticalRole.Damage, ("RoleDamage", 2), ("RoleSupport", 1)) == "RoleDamage-1|RoleSupport-1",
            "role bonus: a doubled or left over effect is put right");
        Check(BossEffectRules.HealWithBonus(100f, false, TacticalRoleBonusRules.SupportHealBonus) == 105f
                && BossEffectRules.HealWithBonus(100f, true, TacticalRoleBonusRules.SupportHealBonus) == 125f
                && BossEffectRules.HealWithBonus(-5f, true, TacticalRoleBonusRules.SupportHealBonus) == -5f,
            "role bonus: healing done +5 %, added to the staff's 20 %");
        Check(TacticalRoleBonusRules.MaxStack == -1, "role bonus: unstackable, so the effect bar shows no number");
        Check(TacticalRoleBonusRules.IconMargin(32, 26) == 3 && TacticalRoleBonusRules.IconMargin(35, 26) == 4,
            "role bonus: the 26x26 symbol stands in the middle of its ground");
        Check(TacticalRoleBonusRules.IconSideFor(1.1, 1080) == 35 && TacticalRoleBonusRules.IconSideFor(1.1, 2160) == 35
                && TacticalRoleBonusRules.IconSideFor(1.4, 1080) == 35 && TacticalRoleBonusRules.IconSideFor(1.1, 1440) == 35
                && TacticalRoleBonusRules.IconSideFor(1.0, 1080) == 32 && TacticalRoleBonusRules.IconSideFor(1.05, 1080) == 32
                && TacticalRoleBonusRules.IconSideFor(0.75, 1080) == 32 && TacticalRoleBonusRules.IconSideFor(1.0, 2160) == 32,
            "role bonus: the ground that brings the symbol closest to whole pixels, never one that shrinks it");
        Check(TacticalRoleBonusRules.Line("u", TacticalRole.Support, 2) == "CORE_TACTICAL_ROLE_BONUS unit=u role=support changes=2"
                && TacticalRoleBonusRules.Line("u", TacticalRole.Neutral, 1) == "CORE_TACTICAL_ROLE_BONUS unit=u role=neutral changes=1",
            "role bonus: the log line");
    }

    private static string Values(TacticalRole role)
        => string.Join("|", TacticalRoleBonusRules.Values(role).Select(value => TacticalRoleBonusRules.Entry(value.Stat, value.Value)));

    private static string Changes(TacticalRole wanted, params (string Name, int Stacks)[] carried)
        => string.Join("|", TacticalRoleBonusRules.Changes(wanted,
                key => carried.Where(entry => CoreSaveEffects.Prefix + entry.Name == key).Select(entry => entry.Stacks).FirstOrDefault())
            .Select(change => change.Key.Substring(CoreSaveEffects.Prefix.Length) + change.Delta.ToString("+0;-0")));
}
