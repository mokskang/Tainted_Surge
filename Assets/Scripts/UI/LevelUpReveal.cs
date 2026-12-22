using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// How the skill cards arrive on a level-up. Light in the character's
/// colour wells up from the player and rises; it gathers into a ball
/// above their head, which breaks into one streak of light per card; each
/// streak flies out across the screen to where its card belongs and the
/// card bursts out of it.
///
/// It is all drawn on the screen (over the game, under the cards) and
/// runs on real time, because the game is paused the moment the level is
/// gained. The cards cannot be clicked until they have all arrived.
public class LevelUpReveal : MonoBehaviour
{
    public float riseTime = 0.55f;
    public float flyTime = 0.5f;
    [Tooltip("Each streak sets off this long after the one before.")]
    public float stagger = 0.09f;
    public float popTime = 0.28f;
    [Tooltip("How far above the player the light rises, in screen units (the screen is 800 wide).")]
    public float riseHeight = 150f;

    private const int TailDots = 14;

    private RectTransform area;
    private Coroutine running;

    /// 'from' is where the player is, in this object's own space; 'cards'
    /// the cards to bring in and 'rest' the size each should end at; 'dim'
    /// what darkens the game behind them, up to 'dimAlpha'.
    public void Play(Vector2 from, RectTransform[] cards, Vector3[] rest, Color color, Graphic dim, float dimAlpha, CanvasGroup clicks)
    {
        if (running != null) StopCoroutine(running);
        Clear();
        running = StartCoroutine(Run(from, cards, rest, color, dim, dimAlpha, clicks));
    }

    /// Where a point of the world is on this canvas.
    public static Vector2 OnCanvas(RectTransform canvas, Vector3 world)
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector2.zero;
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, cam.WorldToScreenPoint(world), null, out local);
        return local;
    }

    private void Clear()
    {
        if (area == null)
        {
            var go = new GameObject("Reveal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            area = (RectTransform)go.transform;
            HudBuilder.Stretch(area, 0f, 0f, 0f, 0f);
        }
        for (int i = area.childCount - 1; i >= 0; i--) Destroy(area.GetChild(i).gameObject);
    }

    private Image Glow(Color color, float size)
    {
        Image img = HudBuilder.CreateImage("Glow", area, color);
        img.sprite = FlatCardArt.Glow;
        HudBuilder.Pin(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
        return img;
    }

    private static void Put(Image img, Vector2 at, float size, float alpha)
    {
        img.rectTransform.anchoredPosition = at;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        Color c = img.color; c.a = alpha; img.color = c;
    }

    private IEnumerator Run(Vector2 from, RectTransform[] cards, Vector3[] rest, Color color, Graphic dim, float dimAlpha, CanvasGroup clicks)
    {
        if (clicks != null) clicks.blocksRaycasts = false;
        for (int i = 0; i < cards.Length; i++) cards[i].localScale = Vector3.zero;
        if (dim != null) SetAlpha(dim, 0f);

        Color soft = color; soft.a = 1f;
        Vector2 top = from + Vector2.up * riseHeight;

        // ---- 1. it wells up from the player and rises ----
        Image pillar = Glow(soft, 10f);
        pillar.rectTransform.pivot = new Vector2(0.5f, 0f);
        Image halo = Glow(soft, 10f), core = Glow(Color.white, 10f);
        var motes = new Image[10];
        var moteOffset = new Vector2[motes.Length];
        var moteDelay = new float[motes.Length];
        for (int m = 0; m < motes.Length; m++)
        {
            motes[m] = Glow(m % 2 == 0 ? Color.white : soft, 6f);
            moteOffset[m] = new Vector2(Random.Range(-38f, 38f), Random.Range(-10f, 25f));
            moteDelay[m] = Random.Range(0f, 0.35f);
        }

        for (float t = 0f; t < riseTime; t += Time.unscaledDeltaTime)
        {
            float u = t / riseTime, eased = 1f - (1f - u) * (1f - u);
            // A column of light standing on the player, thinning as the ball takes it up.
            pillar.rectTransform.anchoredPosition = from + Vector2.down * 10f;
            pillar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(120f, 46f, u), Mathf.Lerp(40f, riseHeight * 1.5f, eased));
            Color pc = pillar.color; pc.a = Mathf.Sin(Mathf.Clamp01(u * 1.15f) * Mathf.PI) * 0.75f; pillar.color = pc;

            Vector2 ball = Vector2.Lerp(from, top, eased);
            Put(halo, ball, Mathf.Lerp(40f, 150f, eased), Mathf.Lerp(0.4f, 0.9f, u));
            Put(core, ball, Mathf.Lerp(12f, 52f, eased), Mathf.Clamp01(u * 3f));

            for (int m = 0; m < motes.Length; m++)
            {
                float mu = Mathf.Clamp01((u - moteDelay[m]) / (1f - moteDelay[m]));
                Vector2 at = from + new Vector2(moteOffset[m].x * (1f - mu * 0.7f), moteOffset[m].y + riseHeight * 1.1f * mu);
                Put(motes[m], at, Mathf.Lerp(9f, 3f, mu), Mathf.Sin(mu * Mathf.PI));
            }
            yield return null;
        }
        Destroy(pillar.gameObject);
        foreach (Image mote in motes) Destroy(mote.gameObject);

        // ---- 2. the ball breaks into a streak for each card ----
        int n = cards.Length;
        var heads = new Image[n];
        var tails = new Image[n][];
        var targets = new Vector2[n];
        var bends = new Vector2[n];
        var arrived = new bool[n];
        for (int i = 0; i < n; i++)
        {
            targets[i] = area.InverseTransformPoint(cards[i].position);
            // Each takes its own curve: out to its side and up before coming down on its place.
            float side = n > 1 ? (i / (float)(n - 1) - 0.5f) * 2f : 0f;
            bends[i] = Vector2.Lerp(top, targets[i], 0.35f) + new Vector2(side * 110f, 150f - Mathf.Abs(side) * 40f);
            tails[i] = new Image[TailDots];
            for (int d = TailDots - 1; d >= 0; d--) tails[i][d] = Glow(soft, 4f);
            heads[i] = Glow(Color.white, 4f);
        }

        float total = flyTime + stagger * (n - 1) + popTime;
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            // The ball gives itself up to the streaks; the game behind dims.
            float gone = Mathf.Clamp01(t / 0.18f);
            Put(halo, top, Mathf.Lerp(150f, 230f, gone), 0.9f * (1f - gone));
            Put(core, top, Mathf.Lerp(52f, 20f, gone), 1f - gone);
            if (dim != null) SetAlpha(dim, dimAlpha * Mathf.Clamp01(t / flyTime));

            for (int i = 0; i < n; i++)
            {
                float u = Mathf.Clamp01((t - stagger * i) / flyTime);
                float eased = u * u * (3f - 2f * u);
                Put(heads[i], Curve(top, bends[i], targets[i], eased), Mathf.Lerp(34f, 46f, u), u < 1f ? 1f : 0f);
                for (int d = 0; d < TailDots; d++)
                {
                    // The tail: where the head was a moment ago, smaller and fainter the further back.
                    float back = Mathf.Clamp01(eased - (d + 1) * 0.028f);
                    float fade = 1f - (d + 1f) / (TailDots + 1f);
                    Put(tails[i][d], Curve(top, bends[i], targets[i], back), Mathf.Lerp(8f, 40f, fade), u >= 1f || eased <= 0f ? 0f : fade * 0.7f);
                }

                // Arrived: the card bursts out of it.
                float since = t - stagger * i - flyTime;
                if (since < 0f) continue;
                if (!arrived[i])
                {
                    arrived[i] = true;
                    AudioManager.Play("CardAppear", 0.8f, 0.05f);
                    StartCoroutine(Flash(targets[i], soft));
                }
                float p = Mathf.Clamp01(since / popTime);
                // 0 -> a little too big -> its own size
                float grow = p < 0.65f ? Mathf.Lerp(0f, 1.1f, Mathf.Sin(p / 0.65f * Mathf.PI * 0.5f)) : Mathf.Lerp(1.1f, 1f, (p - 0.65f) / 0.35f);
                cards[i].localScale = rest[i] * grow;
            }
            yield return null;
        }

        for (int i = 0; i < n; i++) cards[i].localScale = rest[i];
        if (dim != null) SetAlpha(dim, dimAlpha);
        if (clicks != null) clicks.blocksRaycasts = true;
        Destroy(halo.gameObject); Destroy(core.gameObject);
        for (int i = 0; i < n; i++)
        {
            Destroy(heads[i].gameObject);
            foreach (Image dot in tails[i]) Destroy(dot.gameObject);
        }
        running = null;
    }

    /// A burst of light where a card lands.
    private IEnumerator Flash(Vector2 at, Color color)
    {
        Image burst = Glow(color, 10f);
        const float seconds = 0.35f;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float u = t / seconds;
            Put(burst, at, Mathf.Lerp(120f, 520f, 1f - (1f - u) * (1f - u)), 0.8f * (1f - u) * (1f - u));
            yield return null;
        }
        Destroy(burst.gameObject);
    }

    private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, float u)
    {
        float k = 1f - u;
        return a * (k * k) + b * (2f * k * u) + c * (u * u);
    }

    private static void SetAlpha(Graphic g, float alpha)
    {
        Color c = g.color; c.a = alpha; g.color = c;
    }
}
