using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Builds menu widgets in code (clickable ones, unlike the HUD's): a canvas
/// that takes clicks, buttons, sliders, a dimmed backdrop and a Yes / No
/// box. Sizes are in the HUD's 800 x 600 reference units.
public static class MenuBuilder
{
    /// How the widgets look; a menu can hand in its own.
    public class Style
    {
        public Sprite buttonSprite;
        public TMP_FontAsset font;
        public Color buttonColor = new Color(0.10f, 0.14f, 0.12f, 0.88f);
        public Color buttonHover = new Color(0.22f, 0.42f, 0.30f, 0.95f);
        public Color buttonPressed = new Color(0.30f, 0.60f, 0.42f, 1f);
        public Color buttonDisabled = new Color(0.10f, 0.10f, 0.10f, 0.5f);
        public Color textColor = Color.white;
        public Color accent = new Color(0.55f, 1f, 0.75f);
        public Color boxColor = new Color(0.05f, 0.07f, 0.06f, 0.96f);
        public Color dimColor = new Color(0f, 0f, 0f, 0.65f);
    }

    public static readonly Style DefaultStyle = new Style();

    /// A screen canvas that takes clicks; makes sure the scene can send them.
    public static Canvas Canvas(string name, int sortingOrder)
    {
        Canvas canvas = HudBuilder.CreateCanvas(null, name, sortingOrder);
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();
        return canvas;
    }

    public static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    public static RectTransform Group(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        HudBuilder.Stretch(rt, 0f, 0f, 0f, 0f);
        return rt;
    }

    /// Covers the parent and swallows clicks, so nothing under it can be pressed.
    public static Image Backdrop(Transform parent, Color color)
    {
        Image img = HudBuilder.CreateImage("Backdrop", parent, color);
        img.raycastTarget = true;
        HudBuilder.Stretch(img.rectTransform, 0f, 0f, 0f, 0f);
        return img;
    }

    public static TMP_Text Label(Transform parent, string text, float size, TextAlignmentOptions align, Style style = null)
    {
        style = style ?? DefaultStyle;
        TMP_Text t = HudBuilder.CreateText("Label", parent, size, align, style.textColor);
        if (style.font != null) t.font = style.font;
        Loc.Set(t, text);
        return t;
    }

    public static Button Button(Transform parent, string label, System.Action onClick, Vector2 size, Style style = null)
    {
        style = style ?? DefaultStyle;
        Image img = HudBuilder.CreateImage(label + "Button", parent, Color.white);
        img.raycastTarget = true;
        if (style.buttonSprite != null) { img.sprite = style.buttonSprite; img.type = Image.Type.Sliced; }
        img.rectTransform.sizeDelta = size;

        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        ColorBlock colors = button.colors;
        colors.normalColor = style.buttonColor;
        colors.highlightedColor = style.buttonHover;
        colors.selectedColor = style.buttonColor;
        colors.pressedColor = style.buttonPressed;
        colors.disabledColor = style.buttonDisabled;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(AudioManager.Click);
        if (onClick != null) button.onClick.AddListener(() => onClick());

        TMP_Text text = Label(img.transform, label, Mathf.Min(18f, size.y * 0.42f), TextAlignmentOptions.Center, style);
        HudBuilder.Stretch(text.rectTransform, 6f, 2f, 6f, 2f);
        text.enableWordWrapping = false;
        return button;
    }

    public static void SetLabel(Button button, string label)
    {
        var t = button != null ? button.GetComponentInChildren<TMP_Text>() : null;
        Loc.Set(t, label);
    }

    /// A 0-1 slider, 'size' wide and high.
    public static Slider Slider(Transform parent, float value, System.Action<float> onChanged, Vector2 size, Style style = null)
    {
        style = style ?? DefaultStyle;
        var root = new GameObject("Slider", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var rt = (RectTransform)root.transform;
        rt.sizeDelta = size;

        Image back = HudBuilder.CreateImage("Background", rt, new Color(0f, 0f, 0f, 0.6f));
        HudBuilder.StretchFraction(back.rectTransform, 0f, 0.35f, 1f, 0.65f);
        back.raycastTarget = true;

        RectTransform fillArea = Group("Fill Area", rt);
        HudBuilder.StretchFraction(fillArea, 0f, 0.35f, 1f, 0.65f);
        Image fill = HudBuilder.CreateImage("Fill", fillArea, style.accent);
        HudBuilder.Stretch(fill.rectTransform, 0f, 0f, 0f, 0f);

        RectTransform handleArea = Group("Handle Slide Area", rt);
        HudBuilder.Stretch(handleArea, 6f, 0f, 6f, 0f);
        Image handle = HudBuilder.CreateImage("Handle", handleArea, Color.white);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(12f, 0f);

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = value;
        if (onChanged != null) slider.onValueChanged.AddListener(v => onChanged(v));
        return slider;
    }

    /// A box in the middle of the screen over a dimmed backdrop. Returns the
    /// backdrop (destroy it to close) and hands back the box to fill.
    public static GameObject Box(Transform canvas, Vector2 size, out RectTransform box, Style style = null)
    {
        style = style ?? DefaultStyle;
        Image dim = Backdrop(canvas, style.dimColor);
        Image panel = HudBuilder.CreateImage("Box", dim.transform, style.boxColor);
        panel.raycastTarget = true;
        box = panel.rectTransform;
        HudBuilder.Pin(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        return dim.gameObject;
    }

    /// "Are you sure?" - Yes runs onYes; either answer closes the box.
    public static GameObject Confirm(Transform canvas, string message, string yes, string no, System.Action onYes, Style style = null)
    {
        RectTransform box;
        GameObject root = Box(canvas, new Vector2(340f, 150f), out box, style);
        root.name = "Confirm";

        TMP_Text text = Label(box, message, 16f, TextAlignmentOptions.Center, style);
        HudBuilder.StretchFraction(text.rectTransform, 0.06f, 0.45f, 0.94f, 0.94f);

        Button y = Button(box, yes, () => { Object.Destroy(root); if (onYes != null) onYes(); }, new Vector2(120f, 36f), style);
        HudBuilder.Pin((RectTransform)y.transform, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 18f), new Vector2(120f, 36f));
        y.gameObject.name = "Yes";
        Button n = Button(box, no, () => Object.Destroy(root), new Vector2(120f, 36f), style);
        HudBuilder.Pin((RectTransform)n.transform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 18f), new Vector2(120f, 36f));
        n.gameObject.name = "No";
        return root;
    }
}
