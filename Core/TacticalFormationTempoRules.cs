using System.Globalization;

namespace DungeonSettlersDelvers.Core;

internal static class TacticalFormationTempoRules
{
    // Core's hidden effect, one stack takes about one point of MovementSpeed; the prefix keeps it out of the game's save
    // (CoreSaveEffects).
    internal const string EffectKey = CoreSaveEffects.Prefix + "Tempo";
    internal const int MaxStacks = 999;
    internal const float FirstPerStack = 1f;
    private const float MinPerStack = 0.05f, MaxPerStack = 10f;

    internal static float? Cap(bool on, bool fight, IEnumerable<float> speeds)
    {
        if (!on || fight) return null;
        var count = 0;
        var slowest = float.PositiveInfinity;
        foreach (var speed in speeds)
        {
            if (float.IsNaN(speed) || !(speed > 0f)) continue;
            count++;
            if (speed < slowest) slowest = speed;
        }
        return count >= 2 ? slowest : null;
    }

    internal static float Own(float speed, int stacks, float perStack) => speed + stacks * perStack;

    internal static int Stacks(int stacks, float speed, float cap, float perStack)
    {
        if (float.IsNaN(speed) || float.IsNaN(cap) || !(perStack > 0f)) return stacks;
        var target = stacks;
        if (speed > cap) target = stacks + (int)Math.Ceiling((speed - cap) / perStack - 0.0001f);
        else if (cap - speed >= perStack) target = stacks - (int)Math.Floor((cap - speed) / perStack + 0.0001f);
        return Math.Clamp(target, 0, MaxStacks);
    }

    internal static float PerStack(int stacksBefore, float speedBefore, int stacks, float speed, float old)
    {
        if (stacks == stacksBefore || float.IsNaN(speedBefore) || float.IsNaN(speed)) return old;
        var measured = (speedBefore - speed) / (stacks - stacksBefore);
        return measured >= MinPerStack && measured <= MaxPerStack ? measured : old;
    }

    internal static string Line(bool on, bool fight, float? cap, int members, string left = "", string slowed = "")
        => "CORE_TACTICAL_TEMPO on=" + (on ? "1" : "0") + " fight=" + (fight ? "1" : "0") + " cap="
           + (cap is { } value ? value.ToString("0.###", CultureInfo.InvariantCulture) : "-") + " members=" + members
           + " left=" + (string.IsNullOrEmpty(left) ? "-" : left) + " slowed=" + (string.IsNullOrEmpty(slowed) ? "-" : slowed);
}
