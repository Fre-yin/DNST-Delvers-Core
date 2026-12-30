using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonSettlersDelvers.Core;

internal sealed class CoreShieldBand
{
    internal sealed class Layer
    {
        internal RectTransform Clip;
        internal RectTransform Mask;
        internal RectTransform Tiles;
        internal RawImage[] Strips;
        internal float[] Centres;
        internal Color Colour;
        internal Image[] Frame;
    }

    private Layer under;
    private Layer top;
    private Layer blood;
    private float full;
    private float leftX;
    private (float MinX, float MinY, float MaxX, float MaxY) area;
    private bool frameFollows;

    internal int Rows { get; private set; }

    internal Layer Under => under;
    internal Layer Top => top;
    internal Layer Blood => blood;
    internal bool IsParty => frameFollows;

    // False once Unity destroyed the band (a scene change).
    internal bool Alive => top?.Clip != null;

    internal static CoreShieldBand Create(RectTransform parent, string name, float left, float bottom, float right, float top, float cell,
        byte? cellAlpha = null, bool frameFollows = false)
    {
        var honeycomb = Honeycomb(cellAlpha);
        var band = new CoreShieldBand { full = Math.Max(0f, right - left), frameFollows = frameFollows };
        band.under = MakeLayer(parent, name + "_Below", honeycomb, left, bottom, top, cell, band.full, out var rows);
        band.top = MakeLayer(parent, name, honeycomb, left, bottom, top, cell, band.full, out _);
        band.blood = MakeLayer(parent, name + "_Blood", honeycomb, left, bottom, top, cell, band.full, out _);
        band.leftX = band.top.Clip.anchoredPosition.x;
        band.Rows = rows;
        band.Show(0f, 0f);
        CoreShieldWave.Register(band);
        return band;
    }

    internal void Show(float share, float alpha, float bloodShare = 0f)
    {
        if (bloodShare > 0f)
        {
            var (bloodWidth, otherOffset, otherWidth, otherLayer) = ShieldRules.BloodSections(full, share, bloodShare);
            Set(blood, BloodLayer, 0f, bloodWidth, alpha, true, true);
            Set(top, otherLayer, otherOffset, otherWidth, alpha, true, true);
            Set(under, -1, 0f, 0f, alpha, true, true);
            return;
        }
        Set(blood, -1, 0f, 0f, alpha, true, true);
        var (below, layer, part) = ShieldRules.ShieldLayers(share, ShieldRules.ShieldLayerCount);
        var (offset, remain) = ShieldRules.LowerSpan(full, part);
        var divider = below < 0 || BanditBossBarRules.ViewOn(CoreSettings.Number(ShieldRules.DividerKey));
        Set(top, layer, 0f, ShieldRules.ShieldWidth(full, part), alpha, true, divider);
        Set(under, below, below >= 0 ? offset : 0f, below >= 0 ? remain : 0f, alpha, offset <= 0f, true);
    }

    private const int BloodLayer = 1;

    internal void Destroy()
    {
        CoreShieldWave.Unregister(this);
        DropLifted();
        if (under?.Clip != null) UnityEngine.Object.Destroy(under.Clip.gameObject);
        if (top?.Clip != null) UnityEngine.Object.Destroy(top.Clip.gameObject);
        if (blood?.Clip != null) UnityEngine.Object.Destroy(blood.Clip.gameObject);
    }

    private readonly List<(TMP_Text Original, TMP_Text Copy)> lifted = new();
    private const string LiftedSuffix = "_DelversAboveShield";

    internal int Lift()
    {
        var parent = top?.Clip != null ? top.Clip.parent : null;
        if (parent == null) return 0;
        var index = top.Clip.GetSiblingIndex();
        var found = new List<TMP_Text>();
        for (var i = 0; i < index && i < parent.childCount; i++)
        {
            var texts = parent.GetChild(i).GetComponentsInChildren<TMP_Text>(true);
            for (var j = 0; texts != null && j < texts.Length; j++)
            {
                if (texts[j] == null || texts[j].name.EndsWith(LiftedSuffix, StringComparison.Ordinal)) continue;
                var c = CoreShieldLayout.Corners(texts[j].rectTransform, parent);
                if (ShieldRules.Overlaps(c[0].x, c[0].y, c[2].x, c[2].y, area.MinX, area.MinY, area.MaxX, area.MaxY)) found.Add(texts[j]);
            }
        }
        foreach (var original in found)
        {
            var copyObject = UnityEngine.Object.Instantiate(original.gameObject, parent, true);
            copyObject.name = original.name + LiftedSuffix;
            copyObject.transform.SetSiblingIndex(Math.Min(top.Clip.GetSiblingIndex() + 1, parent.childCount - 1));
            var copy = copyObject.GetComponent<TMP_Text>();
            if (copy == null)
            {
                UnityEngine.Object.Destroy(copyObject);
                continue;
            }
            lifted.Add((original, copy));
            original.enabled = false;
        }
        SyncLifted();
        return lifted.Count;
    }

    internal void SyncLifted()
    {
        for (var i = lifted.Count - 1; i >= 0; i--)
        {
            if (lifted[i].Original != null) continue;
            if (lifted[i].Copy != null) UnityEngine.Object.Destroy(lifted[i].Copy.gameObject);
            lifted.RemoveAt(i);
        }
        foreach (var (original, copy) in lifted)
        {
            if (original == null || copy == null) continue;
            if (copy.text != original.text) copy.text = original.text;
            copy.color = original.color;
            if (copy.gameObject.activeSelf != original.gameObject.activeInHierarchy) copy.gameObject.SetActive(original.gameObject.activeInHierarchy);
        }
    }

    private int placedFrames;
    private const int PlacedLineFrame = 3;
    private const int PlacedLineLimit = 8;
    private static int placedLines;

    internal static void ResetLines() => placedLines = 0;

    // Each frame: the copies stand where the originals stand, at their size. Since 0.4.41 the head numbers of the status window
    // have no place of their own in the game's prefab; a layout group arranges them only after the window was filled, so a copy
    // made at that moment would stay at the row's start. The switched off original is still arranged and leads its copy.
    internal void FollowLifted()
    {
        if (lifted.Count == 0) return;
        var shown = false;
        foreach (var (original, copy) in lifted)
        {
            if (original == null || copy == null) continue;
            shown |= original.gameObject.activeInHierarchy;
            var from = original.rectTransform;
            var to = copy.rectTransform;
            var place = to.parent.InverseTransformPoint(from.position);
            if (ShieldRules.Apart(place.x - to.localPosition.x, place.y - to.localPosition.y)) to.localPosition = place;
            var size = from.rect.size;
            if (!ShieldRules.Apart(size.x - to.rect.width, size.y - to.rect.height)) continue;
            to.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
            to.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
        }
        if (!shown || placedFrames >= PlacedLineFrame || ++placedFrames < PlacedLineFrame || placedLines++ >= PlacedLineLimit) return;
        DelversHost.Info("CORE_SHIELD_TEXTS band=" + top.Clip.name + PlacedLine());
    }

    private string PlacedLine()
    {
        var line = "";
        foreach (var (original, copy) in lifted)
        {
            if (original == null || copy == null) continue;
            line += " " + original.name + "=" + Box(copy.rectTransform) + "/" + Box(original.rectTransform);
        }
        return line;
    }

    private string Box(RectTransform rect)
    {
        var c = CoreShieldLayout.Corners(rect, top.Clip.parent);
        return FormattableString.Invariant($"{c[0].x:0.#},{c[0].y:0.#},{c[2].x - c[0].x:0.#}x{c[2].y - c[0].y:0.#}");
    }

    private void DropLifted()
    {
        foreach (var (original, copy) in lifted)
        {
            if (original != null) original.enabled = true;
            if (copy != null) UnityEngine.Object.Destroy(copy.gameObject);
        }
        lifted.Clear();
    }

    private Transform[] bars;

    internal void ToFront() => Place();

    private void Place()
    {
        var parent = top?.Clip != null ? top.Clip.parent : null;
        if (parent == null) return;
        var index = CoreShieldLayout.AfterBars(parent, bars);
        if (index < 0)
        {
            under?.Clip?.SetAsLastSibling();
            blood?.Clip?.SetAsLastSibling();
            top?.Clip?.SetAsLastSibling();
            return;
        }
        var next = index;
        foreach (var layer in new[] { under, blood, top })
        {
            if (layer?.Clip == null) continue;
            layer.Clip.SetSiblingIndex(Math.Min(next, parent.childCount - 1));
            next = layer.Clip.GetSiblingIndex() + 1;
        }
    }

    internal string TextsBelow()
    {
        var parent = top?.Clip != null ? top.Clip.parent : null;
        if (parent == null) return "-";
        var index = top.Clip.GetSiblingIndex();
        var names = new List<string>();
        for (var i = 0; i < index && i < parent.childCount; i++)
        {
            var texts = parent.GetChild(i).GetComponentsInChildren<TMP_Text>(true);
            for (var j = 0; texts != null && j < texts.Length; j++) if (texts[j] != null) names.Add(texts[j].name);
        }
        return names.Count == 0 ? "none" : string.Join("+", names);
    }

    private void Set(Layer item, int layer, float offset, float width, float alpha, bool leftEdge, bool rightEdge)
    {
        if (item?.Clip == null || item.Strips == null) return;
        var shown = layer >= 0 && ShieldRules.ShieldShown(width);
        if (item.Clip.gameObject.activeSelf != shown) item.Clip.gameObject.SetActive(shown);
        if (!shown) return;
        item.Clip.anchoredPosition = new Vector2(leftX + offset, item.Clip.anchoredPosition.y);
        item.Clip.sizeDelta = new Vector2(width, item.Clip.sizeDelta.y);
        if (item.Tiles != null) item.Tiles.anchoredPosition = new Vector2(-offset, 0f);
        var (r, g, b) = item == blood
            ? ShieldRules.ShieldColour(CoreSettings.Number(ShieldRules.BloodColourKey), ShieldRules.BloodColourDefault)
            : ShieldRules.ShieldColour(CoreSettings.Number(ShieldRules.ShieldColourKey(layer)), ShieldRules.ShieldColourDefault(layer));
        if (frameFollows) alpha = ShieldRules.LayerOpacity(alpha, layer, CoreSettings.Number(ShieldRules.PartyBoostKey));
        item.Colour = new Color(r, g, b, alpha);
        CoreShieldWave.Paint(this, item, CoreShieldWave.Time());
        for (var i = 0; item.Frame != null && i < item.Frame.Length; i++)
        {
            if (item.Frame[i] == null) continue;
            if (frameFollows) item.Frame[i].color = new Color(1f, 1f, 1f, alpha);
            var on = i == 0 ? leftEdge : i != 1 || rightEdge;
            if (item.Frame[i].gameObject.activeSelf != on) item.Frame[i].gameObject.SetActive(on);
        }
    }

    private static Layer MakeLayer(RectTransform parent, string name, Sprite honeycomb, float left, float bottom, float top, float cell, float fullWidth, out int rows)
    {
        var clipObject = new GameObject(name);
        var clip = clipObject.AddComponent<RectTransform>();
        clip.SetParent(parent, false);
        var (centreY, height) = ShieldRules.ShieldBand(bottom, top, cell);
        var middle = parent.rect.center;
        clip.anchorMin = clip.anchorMax = new Vector2(0.5f, 0.5f);
        clip.pivot = new Vector2(0f, 0.5f);
        clip.anchoredPosition = new Vector2(left - middle.x, centreY - middle.y);
        clip.sizeDelta = new Vector2(0f, height);
        clip.SetAsLastSibling();
        var maskObject = new GameObject("DelversShieldMask");
        var mask = maskObject.AddComponent<RectTransform>();
        mask.SetParent(clip, false);
        mask.anchorMin = Vector2.zero;
        mask.anchorMax = Vector2.one;
        mask.pivot = new Vector2(0f, 0.5f);
        mask.anchoredPosition = Vector2.zero;
        mask.sizeDelta = Vector2.zero;
        maskObject.AddComponent<RectMask2D>();
        var tilesObject = new GameObject("DelversShieldTiles");
        var tiles = tilesObject.AddComponent<RectTransform>();
        tiles.SetParent(mask, false);
        tiles.anchorMin = new Vector2(0f, 0f);
        tiles.anchorMax = new Vector2(0f, 1f);
        tiles.pivot = new Vector2(0f, 0.5f);
        tiles.anchoredPosition = Vector2.zero;
        tiles.sizeDelta = new Vector2(fullWidth, 0f);
        rows = ShieldRules.TileRows(height, cell);
        var tileHeight = height / rows;
        var tileWidth = tileHeight * ShieldRules.HoneyWidth / ShieldRules.HoneyHeight;
        var count = ShieldRules.WaveStrips(fullWidth);
        var stripWidth = fullWidth / count;
        var strips = new RawImage[count];
        var centres = new float[count];
        for (var i = 0; i < count; i++)
        {
            var stripObject = new GameObject("DelversShieldStrip");
            var strip = stripObject.AddComponent<RectTransform>();
            strip.SetParent(tiles, false);
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(0f, 1f);
            strip.pivot = new Vector2(0f, 0.5f);
            strip.anchoredPosition = new Vector2(i * stripWidth, 0f);
            strip.sizeDelta = new Vector2(stripWidth, 0f);
            var raw = stripObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.texture = honeycomb.texture;
            raw.uvRect = new Rect(i * stripWidth / tileWidth, 0f, stripWidth / tileWidth, rows);
            strips[i] = raw;
            centres[i] = (i + 0.5f) * stripWidth;
        }
        var border = ShieldRules.ShieldBorder;
        var frame = new[]
        {
            Edge(clip, "Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(border, 2f * border)),
            Edge(clip, "Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(border, 2f * border)),
            Edge(clip, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, border)),
            Edge(clip, "Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, border))
        };
        return new Layer { Clip = clip, Mask = mask, Tiles = tiles, Strips = strips, Centres = centres, Frame = frame };
    }

    private static Image Edge(RectTransform band, string side, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
    {
        var strip = new GameObject("DelversShieldBorder_" + side);
        var rect = strip.AddComponent<RectTransform>();
        rect.SetParent(band, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        var image = strip.AddComponent<Image>();
        image.color = Color.white;
        image.raycastTarget = false;
        return image;
    }

    private static readonly Dictionary<int, Sprite> honeycombTiles = new();

    internal static Sprite Honeycomb(byte? cellAlpha = null)
    {
        var key = cellAlpha ?? -1;
        if (honeycombTiles.TryGetValue(key, out var cached) && cached) return cached;
        int width = ShieldRules.HoneyWidth, height = ShieldRules.HoneyHeight;
        var pixels = new Il2CppStructArray<Color32>(width * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var kind = ShieldRules.HoneyKind(x, y);
                var c = ShieldRules.HoneyColours[kind];
                pixels[y * width + x] = new Color32(c[0], c[1], c[2], kind == 0 && cellAlpha is byte a ? a : c[3]);
            }
        Texture2D texture = null;
        try
        {
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.Apply();
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var tile = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
            tile.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tile.name = "DelversHoneycomb" + (cellAlpha is byte b ? "_" + b : "");
            honeycombTiles[key] = tile;
            return tile;
        }
        catch
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
            honeycombTiles.Remove(key);
            throw;
        }
    }

    private static (float, float, float, float) AreaOf(float left, float bottom, float right, float top)
        => (left - ShieldRules.ShieldBorder, bottom - ShieldRules.ShieldBorder, right + ShieldRules.ShieldBorder, top + ShieldRules.ShieldBorder);

    internal static (CoreShieldBand Body, CoreShieldBand Head, string Line) Over(RectTransform body, RectTransform head, string name,
        byte? cellAlpha = null, bool frameFollows = false, RectTransform bodyOuter = null, RectTransform headOuter = null)
    {
        if (body == null) return (null, null, "nobody");
        var parent = CoreShieldLayout.CommonParent(body, head)?.TryCast<RectTransform>();
        if (parent == null) return (null, null, "noparent");
        var bodyCorners = CoreShieldLayout.Corners(bodyOuter ?? body, parent);
        var headCorners = head != null ? CoreShieldLayout.Corners(headOuter ?? head, parent) : null;
        var (left, right) = ShieldRules.ShieldEdges(bodyCorners[0].x, bodyCorners[2].x, headCorners != null,
            headCorners?[0].x ?? 0f, headCorners?[2].x ?? 0f);
        var cell = ShieldRules.ShieldCell(CoreSettings.Number(ShieldRules.ShieldCellKey));
        var overGap = headCorners == null || BanditBossBarRules.ViewOn(CoreSettings.Number(ShieldRules.ShieldGapKey));
        var bottom = bodyCorners[0].y;
        var top = bodyCorners[1].y;
        if (headCorners != null && overGap)
        {
            bottom = Math.Min(bottom, headCorners[0].y);
            top = Math.Max(top, headCorners[1].y);
        }
        var bodyBand = Create(parent, name, left, bottom, right, top, cell, cellAlpha, frameFollows);
        bodyBand.area = AreaOf(left, bottom, right, top);
        CoreShieldBand headBand = null;
        if (!overGap)
        {
            headBand = Create(parent, name + "_Head", left, headCorners[0].y, right, headCorners[1].y, cell, cellAlpha, frameFollows);
            headBand.area = AreaOf(left, headCorners[0].y, right, headCorners[1].y);
        }
        var placed = head != null ? new Transform[] { body, head } : new Transform[] { body };
        bodyBand.bars = placed;
        bodyBand.Place();
        if (headBand != null)
        {
            headBand.bars = placed;
            headBand.Place();
        }
        var line = FormattableString.Invariant($"band={right - left:0.#}x{top - bottom:0.#} left={left:0.#} right={right:0.#} bottom={bottom:0.#} top={top:0.#} head={(headCorners != null ? 1 : 0)} outer={(bodyOuter != null ? bodyOuter.name : "-")}/{(headOuter != null ? headOuter.name : "-")} gap={(overGap ? "over" : "split")} parent={parent.name} clips={CoreShieldLayout.ClipsBetween(body, parent)}/{CoreShieldLayout.ClipsBetween(head, parent)} textsBelow={bodyBand.TextsBelow()} cell={cell:0.#} rows={bodyBand.Rows}");
        return (bodyBand, headBand, line);
    }
}
