using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonSettlersDelvers.Core;

internal static class CoreShieldLayout
{
    internal static int AfterBars(Transform parent, Transform[] bars)
    {
        var last = -1;
        for (var i = 0; bars != null && i < bars.Length; i++)
        {
            var t = bars[i];
            while (t != null && t.parent != null && t.parent.Pointer != parent.Pointer) t = t.parent;
            if (t != null && t.parent != null && t.parent.Pointer == parent.Pointer) last = Math.Max(last, t.GetSiblingIndex());
        }
        return last < 0 ? -1 : last + 1;
    }

    internal static Vector3[] Corners(Transform transform, Transform space)
    {
        var corners = new Vector3[4];
        var rect = transform.TryCast<RectTransform>();
        if (rect == null)
        {
            for (var c = 0; c < 4; c++) corners[c] = space.InverseTransformPoint(transform.position);
            return corners;
        }
        var world = new Il2CppStructArray<Vector3>(4);
        rect.GetWorldCorners(world);
        for (var c = 0; c < 4; c++) corners[c] = space.InverseTransformPoint(world[c]);
        return corners;
    }

    internal static Transform CommonParent(Transform a, Transform b)
    {
        if (a == null) return b?.parent;
        if (b == null) return a.parent;
        var above = new HashSet<IntPtr>();
        for (var t = a.parent; t != null; t = t.parent) above.Add(t.Pointer);
        for (var t = b.parent; t != null; t = t.parent)
            if (above.Contains(t.Pointer)) return t;
        return a.parent;
    }

    internal static RectTransform OuterOf(RectTransform fill, RectTransform background, Transform stop)
    {
        for (var t = fill != null ? fill.parent : null; t != null && (stop == null || t.Pointer != stop.Pointer); t = t.parent)
            if (t.GetComponent<RectMask2D>() != null || t.GetComponent<Mask>() != null) return t.TryCast<RectTransform>() ?? fill;
        return background ?? fill;
    }

    internal static int ClipsBetween(Transform bar, Transform parent)
    {
        var clips = 0;
        for (var t = bar != null ? bar.parent : null; t != null && t.Pointer != parent.Pointer; t = t.parent)
            if (t.GetComponent<RectMask2D>() != null || t.GetComponent<Mask>() != null) clips++;
        return clips;
    }
}
