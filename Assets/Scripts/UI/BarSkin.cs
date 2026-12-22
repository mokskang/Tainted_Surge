using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The look of the player's health and experience bars, built over the
/// plain sliders standing in each level's scene (their own pictures are
/// switched off; nothing in the scenes needs changing):
///
///   a dark frame with a thin bright edge, a deep trough, the fill with a
///   shine along its top and a shade along its bottom, quarter marks, and
///   a "ghost" behind the fill that shows for a moment what was just lost.
///
/// HealthBarUI / XpBarUI make one and feed it every frame.
public class BarSkin
{
    private RectTransform fill, ghost;
    private Image fillImage, edge, flash;
    private Color bright, edgeColor;
    private float shown = -1f, ghostAt, flashLeft;
    public TMP_Text label, number;

    /// 'width' x 'height' in canvas units, starting at the slider's left edge and centred on its height.
    public static BarSkin Dress(Slider slider, float width, float height, Color deep, Color brightColor, bool withGhost, bool marks)
    {
        if (slider == null) return null;
        var root = slider.GetComponent<RectTransform>();
        foreach (Image old in slider.GetComponentsInChildren<Image>(true)) old.enabled = false;
        slider.interactable = false;

        var skin = new BarSkin();
        skin.bright = brightColor;

        var box = new GameObject("Skin", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(root, false);
        box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
        box.pivot = new Vector2(0f, 0.5f);
        box.anchoredPosition = Vector2.zero;
        box.sizeDelta = new Vector2(width, height);

        // The frame: a soft shadow under it, then the dark body.
        Image shadow = Piece("Shadow", box, FlatCardArt.Panel, new Color(0f, 0f, 0f, 0.35f));
        HudBuilder.Stretch(shadow.rectTransform, -4f, -5f, -4f, -3f);
        Image frame = Piece("Frame", box, FlatCardArt.Panel, new Color(0.05f, 0.06f, 0.07f, 0.92f));
        HudBuilder.Stretch(frame.rectTransform, -3f, -3f, -3f, -3f);

        Image trough = Piece("Trough", box, FlatCardArt.Panel, new Color(deep.r * 0.45f, deep.g * 0.45f, deep.b * 0.45f, 1f));
        HudBuilder.Stretch(trough.rectTransform, 0f, 0f, 0f, 0f);
        // (darker along its top: it lies in the frame's shadow)
        Image dip = Piece("TroughShade", trough.transform, FlatCardArt.Panel, new Color(0f, 0f, 0f, 0.35f));
        HudBuilder.StretchFraction(dip.rectTransform, 0f, 0.5f, 1f, 1f);

        if (withGhost)
        {
            Image g = Piece("Ghost", trough.transform, FlatCardArt.Panel, new Color(1f, 0.9f, 0.75f, 0.85f));
            skin.ghost = g.rectTransform;
            skin.ghost.anchorMin = Vector2.zero;
            skin.ghost.anchorMax = new Vector2(1f, 1f);
            skin.ghost.offsetMin = skin.ghost.offsetMax = Vector2.zero;
        }

        skin.fillImage = Piece("Fill", trough.transform, FlatCardArt.Panel, brightColor);
        skin.fill = skin.fillImage.rectTransform;
        skin.fill.anchorMin = Vector2.zero;
        skin.fill.anchorMax = new Vector2(1f, 1f);
        skin.fill.offsetMin = skin.fill.offsetMax = Vector2.zero;
        // Its body turns to the deep colour toward the bottom, and a line of light lies along the top.
        Image shade = Piece("Shade", skin.fill, FlatCardArt.Panel, new Color(deep.r, deep.g, deep.b, 0.55f));
        HudBuilder.StretchFraction(shade.rectTransform, 0f, 0f, 1f, 0.48f);
        Image shine = Piece("Shine", skin.fill, FlatCardArt.Panel, new Color(1f, 1f, 1f, 0.32f));
        HudBuilder.StretchFraction(shine.rectTransform, 0.01f, 0.58f, 0.99f, 0.9f);
        skin.flash = Piece("Flash", skin.fill, FlatCardArt.Panel, new Color(1f, 1f, 1f, 0f));
        HudBuilder.Stretch(skin.flash.rectTransform, 0f, 0f, 0f, 0f);

        if (marks)
            for (int i = 1; i < 4; i++)
            {
                Image mark = HudBuilder.CreateImage("Mark" + i, trough.transform, new Color(0f, 0f, 0f, 0.4f));
                mark.raycastTarget = false;
                var rt = mark.rectTransform;
                rt.anchorMin = new Vector2(i * 0.25f, 0.12f);
                rt.anchorMax = new Vector2(i * 0.25f, 0.88f);
                rt.sizeDelta = new Vector2(1.2f, 0f);
                rt.anchoredPosition = Vector2.zero;
            }

        skin.edgeColor = new Color(1f, 1f, 1f, 0.3f);
        skin.edge = Piece("Edge", box, FlatCardArt.Outline, skin.edgeColor);
        HudBuilder.Stretch(skin.edge.rectTransform, -3f, -3f, -3f, -3f);

        skin.label = Text("Label", box, Mathf.Min(10f, height * 0.72f), TextAlignmentOptions.MidlineLeft);
        HudBuilder.Stretch(skin.label.rectTransform, 7f, 0f, 0f, 0f);
        skin.number = Text("Number", box, Mathf.Min(10f, height * 0.72f), TextAlignmentOptions.MidlineRight);
        HudBuilder.Stretch(skin.number.rectTransform, 0f, 0f, 7f, 0f);
        return skin;
    }

    private static Image Piece(string name, Transform parent, Sprite sprite, Color color)
    {
        Image img = HudBuilder.CreateImage(name, parent, color);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 2.6f;   // tighter corners: these bars are thin
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Text(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        TMP_Text t = HudBuilder.CreateText(name, parent, size, align, Color.white);
        t.fontStyle = FontStyles.Bold;
        t.enableWordWrapping = false;
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color32(0, 0, 0, 200);
        return t;
    }

    /// 'ratio' 0-1 of the bar filled; 'warn' 0-1 makes it throb (low health). Call every frame.
    public void Show(float ratio, float warn)
    {
        ratio = Mathf.Clamp01(ratio);
        float dt = Time.unscaledDeltaTime;
        if (shown < 0f) { shown = ghostAt = ratio; }

        // A loss: the fill drops at once, flashes, and the ghost follows after a beat. A gain: the fill glides up.
        if (ratio < shown - 0.001f) { shown = ratio; flashLeft = 0.18f; }
        else shown = Mathf.MoveTowards(shown, ratio, dt * 1.6f);
        ghostAt = ghostAt > shown ? Mathf.MoveTowards(ghostAt, shown, dt * 0.45f) : shown;

        fill.anchorMax = new Vector2(shown, 1f);
        fill.gameObject.SetActive(shown > 0.004f);
        if (ghost != null)
        {
            ghost.anchorMax = new Vector2(ghostAt, 1f);
            ghost.gameObject.SetActive(ghostAt > shown + 0.002f);
        }

        if (flashLeft > 0f) flashLeft -= dt;
        flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(flashLeft / 0.18f) * 0.7f);

        float throb = warn > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f) : 0f;
        fillImage.color = Color.Lerp(bright, Color.white, throb * warn * 0.35f);
        edge.color = Color.Lerp(edgeColor, new Color(1f, 0.25f, 0.2f, 0.95f), throb * warn);
    }

    /// A short flash over the fill (a level gained).
    public void Flash()
    {
        flashLeft = 0.3f;
    }
}
