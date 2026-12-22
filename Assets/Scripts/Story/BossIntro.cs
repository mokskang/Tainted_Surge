using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// A boss's entrance: the game holds its breath, black bars close in from
/// the top and bottom, the camera swings over to the boss and moves in, a
/// flash - and its name lands on the screen with its title under it. Then
/// the bars open, the camera goes back to the player and the fight begins.
///
/// It runs on real time (the game is frozen meanwhile) and builds its own
/// canvas the first time it is needed. PollutionManager calls it when a
/// pollution boss appears, HandBoss when the hand does. The names are in
/// the table just below.
public class BossIntro : MonoBehaviour
{
    // ---------- the bosses' names (change them here) ----------

    public static string NameOf(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air:   return "SMOG TYRANT";
            case PollutionType.Water: return "SLUDGE LEVIATHAN";
            case PollutionType.Waste: return "SCRAP COLOSSUS";
            default:                  return "BLIGHT ROOT";
        }
    }

    public static string TitleOf(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air:   return "Breath of the Dead City";
            case PollutionType.Water: return "What the Drains Remember";
            case PollutionType.Waste: return "Built From What Was Thrown Away";
            default:                  return "The Poisoned Ground Itself";
        }
    }

    // ---------- timing (seconds, real time) ----------

    private const float BarsIn = 0.35f;      // the bars close, the camera starts over
    private const float NameAt = 0.75f;      // the flash and the name
    private const float TitleAt = 1.15f;     // the title under it
    private const float HoldUntil = 2.6f;    // everything stays this long
    private const float Out = 0.45f;         // then leaves in this
    private const float BarShare = 0.12f;    // each bar's share of the screen's height
    private const float Zoom = 0.62f;        // how close the camera comes (1 = as usual)

    /// An entrance is playing (the boss bar waits for it to end).
    public static bool Playing { get; private set; }

    private static BossIntro instance;

    private RectTransform topBar, bottomBar, line;
    private Image flash;
    private TMP_Text nameText, titleText;
    private Coroutine running;

    /// Plays the entrance of 'boss'. 'focus' = the camera goes over to it
    /// (off for a boss that is not on the ground in front of the player).
    public static void Play(Transform boss, string bossName, string title, Color color, bool focus = true)
    {
        if (instance == null)
        {
            instance = new GameObject("BossIntro").AddComponent<BossIntro>();
            instance.Build();
        }
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = instance.StartCoroutine(instance.Run(boss, bossName, title, color, focus));
    }

    public static void Play(Transform boss, PollutionType type)
    {
        // (a pollution boss comes in under its name alone: only JIM has a title - TitleOf is kept, not shown)
        Play(boss, NameOf(type), "", PollutionPalette.ColorOf(type));
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        // Cut off by the scene ending: nothing is left on screen to clear.
        Playing = false;
        CameraFollow.Release();
    }

    private void Build()
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "BossIntroCanvas", 55);

        flash = HudBuilder.CreateImage("Flash", canvas.transform, Color.clear);
        HudBuilder.Stretch(flash.rectTransform, 0f, 0f, 0f, 0f);

        topBar = HudBuilder.CreateImage("TopBar", canvas.transform, Color.black).rectTransform;
        bottomBar = HudBuilder.CreateImage("BottomBar", canvas.transform, Color.black).rectTransform;

        nameText = HudBuilder.CreateText("BossName", canvas.transform, 46f, TextAlignmentOptions.Center, Color.clear);
        nameText.fontStyle = FontStyles.Bold;
        nameText.characterSpacing = 8f;
        nameText.enableWordWrapping = false;
        HudBuilder.Pin(nameText.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 60f));

        line = HudBuilder.CreateImage("Line", canvas.transform, Color.clear).rectTransform;
        HudBuilder.Pin(line, new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(0f, 2f));

        titleText = HudBuilder.CreateText("BossTitle", canvas.transform, 17f, TextAlignmentOptions.Center, Color.clear);
        titleText.fontStyle = FontStyles.Italic;
        titleText.characterSpacing = 4f;
        titleText.enableWordWrapping = false;
        HudBuilder.Pin(titleText.rectTransform, new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(780f, 28f));

        SetBars(0f);
    }

    /// 'shut' 0 = the bars are off the screen, 1 = fully in.
    private void SetBars(float shut)
    {
        float h = BarShare * shut;
        topBar.anchorMin = new Vector2(0f, 1f - h); topBar.anchorMax = new Vector2(1f, 1f);
        bottomBar.anchorMin = new Vector2(0f, 0f); bottomBar.anchorMax = new Vector2(1f, h);
        topBar.offsetMin = topBar.offsetMax = bottomBar.offsetMin = bottomBar.offsetMax = Vector2.zero;
    }

    private IEnumerator Run(Transform boss, string bossName, string title, Color color, bool focus)
    {
        // Something else already holds the game still (a menu, the level-up
        // cards): the name is still shown, but time and the camera are left alone.
        float timeBefore = Time.timeScale;
        bool own = timeBefore > 0f;
        if (own) Time.timeScale = 0f;
        if (own && focus && boss != null) CameraFollow.FocusOn(boss, Zoom);
        Playing = true;

        Color bright = Color.Lerp(color, Color.white, 0.35f);
        nameText.text = Loc.T(bossName);
        titleText.text = Loc.T(title);
        nameText.color = titleText.color = Color.clear;
        line.GetComponent<Image>().color = Color.clear;
        bool struck = false;

        for (float t = 0f; t < HoldUntil; t += Time.unscaledDeltaTime)
        {
            SetBars(Ease(t / BarsIn));

            if (t >= NameAt)
            {
                if (!struck)
                {
                    struck = true;
                    CameraFollow.Shake(0.5f, 0.45f);
                    AudioManager.Play("BossName", 1f, 0f);
                }
                float k = Mathf.Clamp01((t - NameAt) / 0.22f);
                // Lands from big to its own size.
                nameText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, Ease(k));
                nameText.color = new Color(bright.r, bright.g, bright.b, k);
                flash.color = new Color(1f, 1f, 1f, 0.45f * (1f - Mathf.Clamp01((t - NameAt) / 0.35f)));
                // The line under it grows out from the middle.
                float grow = Ease((t - NameAt) / 0.5f);
                line.sizeDelta = new Vector2(360f * grow, 2f);
                line.GetComponent<Image>().color = new Color(color.r, color.g, color.b, grow);
            }
            if (t >= TitleAt)
                titleText.color = new Color(0.92f, 0.92f, 0.92f, Mathf.Clamp01((t - TitleAt) / 0.4f));

            yield return null;
        }

        if (own && focus) CameraFollow.Release();

        for (float t = 0f; t < Out; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Ease(t / Out);
            SetBars(k);
            nameText.color = new Color(bright.r, bright.g, bright.b, k);
            titleText.color = new Color(0.92f, 0.92f, 0.92f, k);
            line.GetComponent<Image>().color = new Color(color.r, color.g, color.b, k);
            yield return null;
        }

        running = null;
        Finish(own ? timeBefore : -1f);
    }

    /// Clears the screen and gives time back ('timeScale' below 0 = it was never taken).
    private void Finish(float timeScale)
    {
        Playing = false;
        CameraFollow.Release();
        if (timeScale >= 0f && Time.timeScale == 0f) Time.timeScale = timeScale;
        if (nameText == null) return;
        SetBars(0f);
        nameText.color = titleText.color = flash.color = Color.clear;
        line.GetComponent<Image>().color = Color.clear;
    }

    private static float Ease(float k)
    {
        k = Mathf.Clamp01(k);
        return k * k * (3f - 2f * k);
    }
}
