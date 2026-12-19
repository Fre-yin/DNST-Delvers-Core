using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class LifebloomSlotCooldownRules
{
    internal static (string Mode, float Fill, float Seconds) Show(int charges, double nextAt, double now, double cooldown)
    {
        if (charges >= LifebloomRules.MaxCharges) return ("none", 0f, 0f);
        var left = Math.Max(0, nextAt - now);
        var fill = cooldown > 0 ? (float)Math.Min(1, left / cooldown) : 0f;
        return (charges <= 0 ? "game" : "ours", fill, (float)Math.Ceiling(left));
    }

    internal static bool SlotClockwise(bool gameClockwise) => !gameClockwise;

    internal const float OursShade = 0.45f;

    internal static float SlotAlpha(string mode, float gameAlpha) => mode == "ours" ? gameAlpha * OursShade : gameAlpha;

    internal static string ShowLine(Guid caster, int charges, string mode, float seconds, int slots)
        => string.Format(CultureInfo.InvariantCulture, "CORE_LIFEBLOOM_CD_SHOW caster={0:D} charges={1} mode={2} left={3:0} slots={4}",
            caster, charges, mode, seconds, slots);

    internal static string ProbeLine(string skill, float cooldown, float duration, float cooldownFill, float durationFill, float durationBarFill)
        => string.Format(CultureInfo.InvariantCulture,
            "CORE_LIFEBLOOM_CD_PROBE skill={0} cooldown={1:0.00} duration={2:0.00} imgCooldown={3:0.00} imgSkillduration={4:0.00} imgSkillDurationBar={5:0.00}",
            skill ?? "-", cooldown, duration, cooldownFill, durationFill, durationBarFill);
}
