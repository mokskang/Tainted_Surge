using UnityEngine;
using TMPro;

/// The numbers that pop out of whatever is hurt: each floats up from the
/// spot, swells for a moment and fades. Bigger hits are bigger and warmer
/// in colour; what the player loses is red. EnemyChase and PlayerHealth
/// call Show; the canvas and a fixed pool of texts are made the first time.
/// (When every text is busy the oldest is taken over, so a crowded fight
/// never costs more than the pool.)
public class DamageNumbers : MonoBehaviour
{
    /// Off: nothing is shown.
    public static bool On = true;

    private const int Pool = 90;
    private const float Life = 0.75f;
    private const float Rise = 1.5f;          // metres it floats up
    private const float SmallSize = 13f, BigSize = 26f;
    private const float BigHit = 60f;         // a hit this hard (or more) is drawn at full size

    private static readonly Color Light = new Color(1f, 0.97f, 0.85f);
    private static readonly Color Heavy = new Color(1f, 0.62f, 0.18f);
    private static readonly Color Critical = new Color(1f, 0.25f, 0.42f);
    private static readonly Color PlayerLoss = new Color(1f, 0.28f, 0.25f);
    private static readonly Color PlayerGain = new Color(0.45f, 1f, 0.5f);

    private struct Entry
    {
        public TMP_Text text;
        public Vector3 at;
        public float age, drift, size;
        public Color color;
        public bool live;
    }

    private static DamageNumbers instance;
    private Entry[] entries;
    private RectTransform canvasRect;
    private Camera cam;
    private int next;

    /// 'amount' of damage done to an enemy standing at 'at' (a point at its head).
    public static void Show(Vector3 at, float amount, bool critical = false)
    {
        float k = Mathf.Clamp01(amount / BigHit);
        string words = Mathf.Max(1, Mathf.RoundToInt(amount)).ToString();
        float size = Mathf.Lerp(SmallSize, BigSize, Mathf.Sqrt(k));
        // A critical hit: its own colour, half as big again (and never small), with a mark after it.
        if (critical) Spawn(at, words + "!", Critical, Mathf.Max(size * 1.5f, SmallSize * 1.9f));
        else Spawn(at, words, Color.Lerp(Light, Heavy, k), size);
    }

    /// What the player just lost.
    public static void ShowPlayerLoss(Vector3 at, float amount)
    {
        Spawn(at, "-" + Mathf.Max(1, Mathf.RoundToInt(amount)), PlayerLoss, 22f);
    }

    /// Whole points of health the player just won back.
    public static void ShowPlayerGain(Vector3 at, int amount)
    {
        if (amount > 0) Spawn(at, "+" + amount, PlayerGain, 18f);
    }

    private static void Spawn(Vector3 at, string words, Color color, float size)
    {
        if (!On || !Application.isPlaying) return;
        if (instance == null)
        {
            instance = new GameObject("DamageNumbers").AddComponent<DamageNumbers>();
            instance.Build();
        }
        instance.Add(at, words, color, size);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Build()
    {
        // Under the HUD (its canvases start at 10).
        Canvas canvas = HudBuilder.CreateCanvas(transform, "DamageNumbersCanvas", 3);
        canvasRect = canvas.GetComponent<RectTransform>();
        entries = new Entry[Pool];
        for (int i = 0; i < Pool; i++)
        {
            TMP_Text t = HudBuilder.CreateText("Number", canvas.transform, SmallSize, TextAlignmentOptions.Center, Color.clear);
            t.fontStyle = FontStyles.Bold;
            t.enableWordWrapping = false;
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(20, 12, 8, 255);
            HudBuilder.Pin(t.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 34f));
            t.gameObject.SetActive(false);
            entries[i].text = t;
        }
    }

    private void Add(Vector3 at, string words, Color color, float size)
    {
        // The next text round the ring: a free one if there is one, else the oldest.
        int pick = next;
        for (int i = 0; i < Pool; i++)
        {
            int k = (next + i) % Pool;
            if (!entries[k].live) { pick = k; break; }
        }
        next = (pick + 1) % Pool;

        Entry e = entries[pick];
        e.at = at + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.3f), 0f);
        e.age = 0f;
        e.drift = Random.Range(-0.5f, 0.5f);
        e.size = size;
        e.color = color;
        e.live = true;
        e.text.text = words;
        e.text.fontSize = size;
        e.text.gameObject.SetActive(true);
        entries[pick] = e;
        Place(ref entries[pick]);
    }

    private void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        float dt = Time.deltaTime;
        for (int i = 0; i < Pool; i++)
        {
            if (!entries[i].live) continue;
            entries[i].age += dt;
            if (entries[i].age >= Life)
            {
                entries[i].live = false;
                entries[i].text.gameObject.SetActive(false);
                continue;
            }
            Place(ref entries[i]);
        }
    }

    private void Place(ref Entry e)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float k = e.age / Life;
        // Up fast at first, slowing; a little to one side.
        float up = 1f - (1f - k) * (1f - k);
        Vector3 world = e.at + Vector3.up * (Rise * up) + cam.transform.right * (e.drift * up);
        Vector3 screen = cam.WorldToScreenPoint(world);
        bool seen = screen.z > 0f;
        if (e.text.enabled != seen) e.text.enabled = seen;
        if (!seen) return;

        // Screen pixels -> the canvas's own units.
        Vector2 size = canvasRect.rect.size;
        e.text.rectTransform.anchoredPosition = new Vector2(screen.x / Screen.width * size.x, screen.y / Screen.height * size.y);
        // Swells as it appears, settles, and fades over its last third.
        float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.25f, k / 0.15f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
        e.text.rectTransform.localScale = Vector3.one * pop;
        Color c = e.color;
        c.a = Mathf.Clamp01((1f - k) / 0.35f);
        e.text.color = c;
    }
}
