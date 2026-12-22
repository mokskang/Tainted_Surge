using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// Small helpers shared by the HUDs that are built entirely in code
/// (PollutionHUD, LevelHUD), so each one reads as layout rather than as
/// GameObject plumbing.
public static class HudBuilder
{
    /// The Editor-built HUD canvas (health bar, XP bar, timer, level-up
    /// cards) scales from 800x600 matching width. Using the same reference
    /// here makes the pixel offsets in code line up with those hand-placed
    /// bars and gives everything the same visual weight.
    public static readonly Vector2 ReferenceResolution = new Vector2(800f, 600f);

    /// A screen-space overlay canvas that never takes clicks (no
    /// GraphicRaycaster on purpose). Higher sortingOrder draws on top.
    public static Canvas CreateCanvas(Transform parent, string canvasName, int sortingOrder)
    {
        var go = new GameObject(canvasName);
        go.transform.SetParent(parent, false);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0f;

        return canvas;
    }

    public static Image CreateImage(string imageName, Transform parent, Color color)
    {
        var go = new GameObject(imageName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Image CreateFullscreenImage(string imageName, Transform parent, Color color, Sprite sprite)
    {
        Image img = CreateImage(imageName, parent, color);
        img.sprite = sprite;
        Stretch(img.rectTransform, 0f, 0f, 0f, 0f);
        return img;
    }

    public static TMP_Text CreateText(string textName, Transform parent, float size,
                                      TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(textName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    /// Fills the parent, inset by the given pixel margins.
    public static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    /// Fills a fractional region of the parent (0-1 on each axis).
    public static void StretchFraction(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
    {
        rt.anchorMin = new Vector2(xMin, yMin);
        rt.anchorMax = new Vector2(xMax, yMax);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// Pins a fixed-size box to a point on the parent: 'anchor' is the
    /// parent corner / edge it hangs from, 'pivot' the box's own matching
    /// point, 'position' the offset between the two.
    public static void Pin(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }
}
