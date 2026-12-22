using UnityEngine;
using UnityEngine.UI;

/// The mouse pointer of the whole game: a round glowing dot drawn over everything (the system's own pointer
/// is hidden), which leaves a few little lights behind it as it moves and gives a small pulse on a click.
/// It makes itself when the game starts and stays through every scene; nothing has to be placed.
public class GlowCursor : MonoBehaviour
{
    [Tooltip("The dot's size, in pixels on a screen 1080 high.")]
    public float size = 19f;
    public Color core = Color.white;
    public Color glow = new Color(0.55f, 1f, 0.45f, 0.85f);
    public Color rim = new Color(0.05f, 0.18f, 0.1f, 0.9f);
    [Tooltip("One little light is left behind for every this many pixels the pointer moves.")]
    public float sparkEvery = 16f;
    public float sparkSeconds = 0.5f;
    public int sparks = 28;

    private RectTransform dot;
    private Image halo;
    private RectTransform[] spark;
    private Image[] sparkImage;
    private Vector2[] sparkDrift;
    private float[] sparkAge;
    private int next;
    private Vector2 last;
    private float owed, pulse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindObjectOfType<GlowCursor>() != null) return;
        var go = new GameObject("GlowCursor");
        DontDestroyOnLoad(go);
        go.AddComponent<GlowCursor>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // over every screen there is

        spark = new RectTransform[sparks];
        sparkImage = new Image[sparks];
        sparkDrift = new Vector2[sparks];
        sparkAge = new float[sparks];
        for (int i = 0; i < sparks; i++)
        {
            sparkImage[i] = Piece("Spark", transform, UiSprites.Get.glow, Color.clear);
            spark[i] = sparkImage[i].rectTransform;
            sparkAge[i] = 99f;
        }

        var holder = new GameObject("Dot", typeof(RectTransform));
        holder.transform.SetParent(transform, false);
        dot = holder.GetComponent<RectTransform>();
        halo = Piece("Halo", dot, UiSprites.Get.glow, glow);
        halo.rectTransform.sizeDelta = Vector2.one * 3.4f;
        Piece("Rim", dot, UiSprites.Get.disc, rim).rectTransform.sizeDelta = Vector2.one * 1.28f;
        Piece("Core", dot, UiSprites.Get.disc, core).rectTransform.sizeDelta = Vector2.one;
        last = Input.mousePosition;
    }

    private static Image Piece(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Texture2D blank;

    /// The system's own pointer is given an empty picture as well as being hidden: where it is shown regardless (the
    /// Editor shows it after Esc; a window that has just got the mouse back), there is still nothing to see of it.
    public static void BlankSystemPointer()
    {
        if (blank == null)
        {
            blank = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            blank.SetPixels32(new Color32[32 * 32]);
            blank.Apply();
            blank.hideFlags = HideFlags.HideAndDontSave;
        }
        Cursor.SetCursor(blank, Vector2.zero, CursorMode.Auto);
    }

    private void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
        BlankSystemPointer();
    }

    private void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) { BlankSystemPointer(); }

    private void OnApplicationFocus(bool focused) { if (focused) BlankSystemPointer(); }

    private void LateUpdate()
    {
        Cursor.visible = false;
        float dt = Time.unscaledDeltaTime;
        float unit = size * Screen.height / 1080f;
        Vector2 at = Input.mousePosition;

        // The dot: breathing a little, swelling for a moment on a click.
        if (Input.GetMouseButtonDown(0)) pulse = 1f;
        pulse = Mathf.MoveTowards(pulse, 0f, dt / 0.22f);
        dot.position = at;
        dot.localScale = Vector3.one * unit * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 5f) + 0.45f * pulse);
        halo.color = new Color(glow.r, glow.g, glow.b, glow.a * (0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 3.1f)));

        // Little lights left along the way it came.
        float moved = (at - last).magnitude;
        if (moved < 400f)   // (not across a jump: the pointer coming back into the window)
        {
            owed += moved;
            while (owed >= sparkEvery && sparkEvery > 0f)
            {
                owed -= sparkEvery;
                int i = next; next = (next + 1) % sparks;
                spark[i].position = Vector2.Lerp(last, at, Random.value) + Random.insideUnitCircle * unit * 0.35f;
                sparkDrift[i] = Random.insideUnitCircle * unit * 1.2f + Vector2.down * unit * 0.6f;
                sparkAge[i] = 0f;
            }
        }
        else owed = 0f;
        last = at;

        for (int i = 0; i < sparks; i++)
        {
            if (sparkAge[i] >= sparkSeconds) { if (sparkImage[i].color.a != 0f) sparkImage[i].color = Color.clear; continue; }
            sparkAge[i] += dt;
            float k = Mathf.Clamp01(sparkAge[i] / sparkSeconds);
            spark[i].position += (Vector3)(sparkDrift[i] * dt);
            spark[i].sizeDelta = Vector2.one * unit * Mathf.Lerp(1.1f, 0.25f, k);
            sparkImage[i].color = new Color(Mathf.Lerp(1f, glow.r, k), Mathf.Lerp(1f, glow.g, k), Mathf.Lerp(1f, glow.b, k), (1f - k) * 0.9f);
        }
    }

    private void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        Cursor.visible = true;
    }
}
