using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class BanditSerratedRules
{
    internal const string SkillKey = "SKILL_DelversCoreSerratedBlade";
    internal const string IconFile = "SerratedBlade_32x32.png";
    internal const string BladeUnitKey = CoreUnitRules.Prefix + "ForestBanditBlade";
    internal const string InscriptionKey = "AFFECTER_ExcessiveBleedingInscription";
    internal const string ChanceKey = "bandits.blade.serrated.chance";
    internal const string StacksKey = "bandits.blade.serrated.stacks";
    internal const int MaxStacks = 10;
    internal const double DefaultChancePercent = 75.0;
    internal const int DefaultStacks = 3;

    internal static (double Chance, int Stacks)? Of(double? chancePercent, double? stacks)
    {
        var c = chancePercent is double cp && !double.IsNaN(cp) ? cp : DefaultChancePercent;
        var s = stacks is double sv && !double.IsNaN(sv) ? sv : DefaultStacks;
        return (Math.Clamp(c, 0.0, 100.0) / 100.0, (int)Math.Clamp(Math.Round(s), 1.0, MaxStacks));
    }

    internal static float[] TooltipValues(float damage, float accuracy, (double Chance, int Stacks)? extra)
        => extra is { } e ? new[] { damage, accuracy, (float)e.Stacks, (float)Math.Round(e.Chance * 100.0) } : new[] { damage, accuracy, 0f, 0f };

    internal static readonly (string From, string To)[] Migration =
    {
        ("SKILL_BladeGrinding", SkillKey),
        ("SKILL_SweepingCleave", BanditFearRules.SkillKey)
    };

    internal static string MigrateLine(string unit, string changes) => "CORE_BANDIT_BLADE_KIT_MIGRATED unit=" + unit + " changes=" + changes;

    internal static bool BuffSkips(string skillKey) => skillKey == SkillKey;

    internal const int BuffLogCap = 300;

    internal static int OldPenalty(float liveHit, float defaultHit, float liveDealt, float defaultDealt, float hitStep, float dealtStep)
    {
        if (!(hitStep > 0f) || !(dealtStep > 0f)) return 0;
        var hitSteps = (defaultHit - liveHit) / hitStep;
        var dealtSteps = (defaultDealt - liveDealt) / dealtStep;
        var k = (int)Math.Round(hitSteps);
        if (k < 1 || Math.Abs(hitSteps - k) > 0.01 || Math.Abs(dealtSteps - k) > 0.01) return 0;
        return k;
    }

    internal static string PenaltyLine(string unit, int steps, float hit, float dealt)
        => string.Format(CultureInfo.InvariantCulture, "CORE_BANDIT_SERRATED_PENALTY_RESET unit={0} steps={1} hit={2:0.#} dealt={3:0.#}", unit, steps, hit, dealt);

    internal static string BuffLine(string at, string owner, string skill, bool skipped)
        => "CORE_BANDIT_SERRATED_BUFF at=" + at + " owner=" + (owner ?? "-") + " skill=" + (skill ?? "-") + " skipped=" + (skipped ? 1 : 0);

    internal static string NameKey => "TEXTKEY_" + SkillKey + "_NAME";
    internal static string DescKey => "TEXTKEY_" + SkillKey + "_DESC";

    internal static readonly UniqueCandidateTranslations Name = new(
        "Serrated Blade", "Serrated Blade", "Serrated Blade", "Serrated Blade", "Serrated Blade",
        "Serrated Blade", "Serrated Blade", "Serrated Blade", "Serrated Blade", "Serrated Blade");

    internal static readonly UniqueCandidateTranslations Description = new(
        "Your next melee skill deals {0}% more damage and has {1}% more accuracy. Each hit has a {3}% chance to leave {2} [AFFECTER_Bleeding].",
        "다음 근접 스킬의 피해량이 {0}% 증가하고 적중률이 {1}% 증가합니다. 적중할 때마다 {3}% 확률로 {2}의 [AFFECTER_Bleeding]을 남깁니다.",
        "Votre prochaine compétence de mêlée inflige {0} % de dégâts en plus et gagne {1} % de précision. Chaque coup a {3} % de chances de laisser {2} [AFFECTER_Bleeding].",
        "Der nächste Nahkampfskill verursacht {0}% mehr Schaden und hat {1}% mehr Treffergenauigkeit. Jeder Treffer hinterlässt mit {3}% Chance {2} [AFFECTER_Bleeding].",
        "Следующий навык ближнего боя наносит на {0}% больше урона и получает на {1}% больше точности. Каждый удар с шансом {3}% оставляет {2} [AFFECTER_Bleeding].",
        "下一个近战技能的伤害提高{0}%，命中率提高{1}%。每次命中有{3}%的几率造成{2}层[AFFECTER_Bleeding]。",
        "下一個近戰技能的傷害提高{0}%，命中率提高{1}%。每次命中有{3}%的機率造成{2}層[AFFECTER_Bleeding]。",
        "次の近接スキルのダメージが{0}%、命中率が{1}%上昇する。命中するたびに{3}%の確率で[AFFECTER_Bleeding]を{2}付与する。",
        "Tu próxima habilidad cuerpo a cuerpo inflige un {0}% más de daño y tiene un {1}% más de precisión. Cada golpe tiene un {3}% de probabilidad de dejar {2} [AFFECTER_Bleeding].",
        "Sua próxima habilidade corpo a corpo causa {0}% a mais de dano e tem {1}% a mais de precisão. Cada golpe tem {3}% de chance de deixar {2} [AFFECTER_Bleeding].");

    internal static IEnumerable<(string Name, UniqueCandidateTranslations Text)> All => new[] { (NameKey, Name), (DescKey, Description) };

    internal static string ProbeLine(string what, string value) => "CORE_BANDIT_BLADE_PROBE " + what + "=" + (value ?? "-");
}
