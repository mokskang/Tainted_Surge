using TMPro;
using UnityEngine;

/// A line of text that won't hold still (JIM has broken the menu): it
/// jumps about its place, some of its letters turn into junk for a moment,
/// and its colour flickers. Now and then it settles and can be read.
public class GlitchText : MonoBehaviour
{
    [Tooltip("How far it jumps from its place, in canvas units.")]
    public float jump = 5f;
    [Tooltip("Share of its letters that are junk while it glitches.")]
    [Range(0f, 1f)] public float junk = 0.35f;
    [Tooltip("Seconds between changes (shortest, longest).")]
    public Vector2 every = new Vector2(0.04f, 0.16f);
    [Tooltip("Chance, at each change, that it settles and reads right for a moment.")]
    [Range(0f, 1f)] public float settles = 0.3f;
    public Color flickerTo = new Color(1f, 0.45f, 0.6f);

    private const string Junk = "#%&@$?!/\\<>=+*";

    private TMP_Text text;
    private RectTransform rt;
    private string words = "";
    private Vector2 home;
    private Color own;
    private float wait;
    private bool started;

    private void Start()
    {
        text = GetComponent<TMP_Text>();
        rt = transform as RectTransform;
        if (text == null || rt == null) { enabled = false; return; }
        words = text.text;
        own = text.color;
        home = rt.anchoredPosition;
        text.richText = false;   // junk like '<' is shown, not read as a tag
        started = true;
    }

    private void OnDisable()
    {
        if (!started) return;
        rt.anchoredPosition = home;
        text.text = words;
        text.color = own;
    }

    private void Update()
    {
        wait -= Time.unscaledDeltaTime;
        if (wait > 0f) return;

        if (Random.value < settles)
        {
            // Still, and itself - a little longer than a glitch lasts.
            rt.anchoredPosition = home;
            text.text = words;
            text.color = own;
            wait = Random.Range(every.y, every.y * 4f);
            return;
        }

        wait = Random.Range(every.x, every.y);
        rt.anchoredPosition = home + new Vector2(Random.Range(-jump, jump), Random.Range(-jump * 0.6f, jump * 0.6f));
        var letters = words.ToCharArray();
        for (int i = 0; i < letters.Length; i++)
            if (letters[i] != ' ' && Random.value < junk) letters[i] = Junk[Random.Range(0, Junk.Length)];
        text.text = new string(letters);
        text.color = Random.value < 0.5f ? own : Color.Lerp(own, flickerTo, Random.Range(0.4f, 1f));
    }
}
