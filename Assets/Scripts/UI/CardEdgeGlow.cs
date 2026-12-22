using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The skill card under the mouse gets a light running round its frame:
/// one bright point with a fading tail that circles the whole frame, again
/// and again while the mouse stays. The light is the colour of the card's
/// own line (its category). Only the card (or the half of a pair card) the
/// mouse is on has it. Runs on real time, since the game is paused while
/// the cards are up. SkillUpgradeUI adds it.
public class CardEdgeGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("Seconds the light takes to go once round the frame.")]
    public float lapTime = 2.2f;
    [Tooltip("How many dots of light make up its tail, how far apart they are, and how big the leading one is.")]
    public int dots = 22;
    public float spacing = 6f;
    public float headSize = 24f;
    [Range(0f, 1f)] public float brightness = 0.95f;
    [Tooltip("The frame's corner radius (the flat card's is 14).")]
    public float corner = 14f;

    private RectTransform rect, holder;
    private Image[] trail;
    private bool over;
    private float shown, clock;

    public void OnPointerEnter(PointerEventData e) { over = true; clock = 0f; }
    public void OnPointerExit(PointerEventData e) { over = false; }

    private void OnDisable()
    {
        over = false;
        shown = 0f;
        if (holder != null) holder.gameObject.SetActive(false);
    }

    private void Build()
    {
        rect = (RectTransform)transform;
        var go = new GameObject("EdgeGlow", typeof(RectTransform));
        holder = (RectTransform)go.transform;
        holder.SetParent(rect, false);
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
        holder.sizeDelta = Vector2.zero;
        go.AddComponent<LayoutElement>().ignoreLayout = true;   // not laid out with the card's own parts

        trail = new Image[dots];
        for (int i = 0; i < dots; i++) trail[i] = Dot("Dot" + i);
    }

    private Image Dot(string name)
    {
        Image img = HudBuilder.CreateImage(name, holder, Color.clear);
        img.sprite = FlatCardArt.Glow;
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        return img;
    }

    private void Update()
    {
        if (!over && shown <= 0f) return;
        if (holder == null) Build();

        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, over ? 1f : 0f, dt * 6f);
        if (shown <= 0f) { holder.gameObject.SetActive(false); return; }
        if (!holder.gameObject.activeSelf) holder.gameObject.SetActive(true);
        holder.SetAsLastSibling();
        clock += dt;

        // The card's line gives the colour.
        Color color = Color.white;
        Transform line = rect.Find("FlatBorder");
        var lineImage = line != null ? line.GetComponent<Image>() : null;
        if (lineImage != null) color = lineImage.color;
        color = Color.Lerp(color, Color.white, 0.35f);

        // Once round the frame, clockwise from the middle of the top.
        Rect r = rect.rect;
        float halfW = r.width * 0.5f, halfH = r.height * 0.5f;
        float c = Mathf.Min(corner, Mathf.Min(halfW, halfH));
        float lap = 4f * (halfW - c) + 4f * (halfH - c) + 2f * Mathf.PI * c;
        float head = clock / Mathf.Max(0.1f, lapTime) * lap;

        for (int i = 0; i < dots; i++)
        {
            float fade = 1f - (float)i / dots;
            float size = Mathf.Lerp(headSize * 0.3f, headSize, fade);
            Vector2 p = Around(Mathf.Repeat(head - i * spacing, lap), c, halfW, halfH);
            Place(trail[i], p, size, i == 0 ? Color.Lerp(color, Color.white, 0.4f) : color, brightness * shown * fade * fade);
        }
    }

    /// The point 's' along the frame (a rounded rectangle), clockwise
    /// from the middle of the top edge, measured from the card's middle.
    private static Vector2 Around(float s, float c, float halfW, float halfH)
    {
        float flatW = halfW - c, flatH = halfH - c, bend = Mathf.PI * 0.5f * c;
        // top edge, right half
        if (s <= flatW) return new Vector2(s, halfH);
        s -= flatW;
        // top right corner
        if (s <= bend) return Arc(flatW, flatH, c, 90f - s / bend * 90f);
        s -= bend;
        // right edge, going down
        if (s <= 2f * flatH) return new Vector2(halfW, flatH - s);
        s -= 2f * flatH;
        // bottom right corner
        if (s <= bend) return Arc(flatW, -flatH, c, -s / bend * 90f);
        s -= bend;
        // bottom edge, going left
        if (s <= 2f * flatW) return new Vector2(flatW - s, -halfH);
        s -= 2f * flatW;
        // bottom left corner
        if (s <= bend) return Arc(-flatW, -flatH, c, -90f - s / bend * 90f);
        s -= bend;
        // left edge, going up
        if (s <= 2f * flatH) return new Vector2(-halfW, -flatH + s);
        s -= 2f * flatH;
        // top left corner
        if (s <= bend) return Arc(-flatW, flatH, c, 180f - s / bend * 90f);
        s -= bend;
        // top edge, left half
        return new Vector2(-flatW + s, halfH);
    }

    /// A point on the corner circle round (x, y): 'degrees' 0 = to the right, 90 = up.
    private static Vector2 Arc(float x, float y, float c, float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(x + Mathf.Cos(a) * c, y + Mathf.Sin(a) * c);
    }

    private static void Place(Image img, Vector2 at, float size, Color color, float alpha)
    {
        bool seen = alpha > 0.003f;
        if (img.enabled != seen) img.enabled = seen;
        if (!seen) return;
        img.rectTransform.anchoredPosition = at;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        color.a = alpha;
        img.color = color;
    }
}
