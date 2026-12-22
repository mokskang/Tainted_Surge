using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The two ways the story is shown, both built in code:
///
///  - Subtitles: a bar at the bottom with the speaker's name and one line.
///    Lines queue up and play by themselves; the game carries on.
///  - Pages: a black screen where lines appear one under the other, then
///    wait for any key.
///
/// Plus a full-screen colour to fade to and from (white flash, black).
/// Everything runs on unscaled time, so it also plays while the game is
/// frozen. One per scene, made the first time it is asked for.
public class StoryUI : MonoBehaviour
{
    private static StoryUI instance;
    public static StoryUI Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("StoryUI").AddComponent<StoryUI>();
            return instance;
        }
    }

    private static readonly Color GuideColor = new Color(0.55f, 0.95f, 1f);
    private static readonly Color HandColor = new Color(1f, 0.45f, 0.6f);
    private static readonly Color NarratorColor = new Color(0.85f, 0.85f, 0.85f);

    private Canvas canvas;
    private Image fade;
    private CanvasGroup barGroup;
    private TMP_Text speakerText, lineText;
    private Image pageBack;
    private TMP_Text pageText, pageHint;

    private readonly Queue<string> queue = new Queue<string>();
    private float lineTimer;
    private bool showing;
    private float shownFor;
    private TMP_Text keyHint;

    /// While on, a subtitle stays until the player presses a key (any key or mouse button) instead of
    /// moving on by itself - for the scenes that shouldn't be hurried.
    public bool WaitForKey { get; set; }

    /// A subtitle is on screen or waiting.
    /// The line on the bar now, or the last one that was, as written in StoryScript (English, with its speaker).
    public string Line { get; private set; }
    /// The bar the lines are shown on.
    public RectTransform Bar { get { return barGroup != null ? (RectTransform)barGroup.transform : null; } }

    public bool Talking { get { return showing || queue.Count > 0; } }

    private void Awake()
    {
        instance = this;
        canvas = HudBuilder.CreateCanvas(transform, "StoryCanvas", 60);

        fade = HudBuilder.CreateImage("Fade", canvas.transform, Color.clear);
        HudBuilder.Stretch(fade.rectTransform, 0f, 0f, 0f, 0f);
        fade.raycastTarget = false;

        pageBack = HudBuilder.CreateImage("PageBack", canvas.transform, Color.black);
        HudBuilder.Stretch(pageBack.rectTransform, 0f, 0f, 0f, 0f);
        pageBack.raycastTarget = false;
        pageText = HudBuilder.CreateText("PageText", pageBack.transform, 22f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.StretchFraction(pageText.rectTransform, 0.12f, 0.25f, 0.88f, 0.85f);
        pageHint = HudBuilder.CreateText("PageHint", pageBack.transform, 13f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.6f));
        HudBuilder.StretchFraction(pageHint.rectTransform, 0.2f, 0.1f, 0.8f, 0.16f);
        pageHint.text = Loc.T("Press any key");
        pageBack.gameObject.SetActive(false);

        var bar = HudBuilder.CreateImage("SubtitleBar", canvas.transform, new Color(0f, 0f, 0f, 0.72f));
        HudBuilder.StretchFraction(bar.rectTransform, 0.14f, 0.05f, 0.86f, 0.17f);
        bar.raycastTarget = false;
        barGroup = bar.gameObject.AddComponent<CanvasGroup>();
        barGroup.alpha = 0f;
        barGroup.blocksRaycasts = false;
        speakerText = HudBuilder.CreateText("Speaker", bar.transform, 14f, TextAlignmentOptions.TopLeft, GuideColor);
        speakerText.fontStyle = FontStyles.Bold;
        HudBuilder.StretchFraction(speakerText.rectTransform, 0.03f, 0.62f, 0.97f, 0.95f);
        lineText = HudBuilder.CreateText("Line", bar.transform, 15f, TextAlignmentOptions.TopLeft, Color.white);
        HudBuilder.StretchFraction(lineText.rectTransform, 0.03f, 0.06f, 0.97f, 0.62f);
        keyHint = HudBuilder.CreateText("KeyHint", bar.transform, 11f, TextAlignmentOptions.BottomRight, new Color(1f, 1f, 1f, 0.6f));
        HudBuilder.StretchFraction(keyHint.rectTransform, 0.6f, 0.04f, 0.98f, 0.4f);
        keyHint.text = Loc.T("Press any key");
        keyHint.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------- subtitles ----------

    /// Queues lines ("SPEAKER: text"); they play one after another.
    public void Say(params string[] lines)
    {
        if (lines == null) return;
        foreach (string line in lines)
            if (!string.IsNullOrEmpty(line)) queue.Enqueue(line);
    }

    /// Drops whatever is on screen and waiting.
    public void Hush()
    {
        queue.Clear();
        showing = false;
        lineTimer = 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (showing)
        {
            shownFor += dt;
            if (WaitForKey)
            {
                // (not in the first moment, so a key still held from the fight doesn't skip the line)
                if (shownFor > 0.5f && Input.anyKeyDown) showing = false;
            }
            else
            {
                lineTimer -= dt;
                if (lineTimer <= 0f) showing = false;
            }
        }
        if (keyHint != null)
        {
            bool hint = showing && WaitForKey && shownFor > 0.5f;
            if (keyHint.gameObject.activeSelf != hint) keyHint.gameObject.SetActive(hint);
            if (hint) keyHint.alpha = 0.45f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f);
        }

        if (!showing && queue.Count > 0)
        {
            string raw = queue.Dequeue();
            Line = raw;
            string line = Loc.T(raw);
            string speaker = "";
            int cut = line.IndexOf(": ");
            if (cut > 0 && cut <= 12)
            {
                speaker = line.Substring(0, cut);
                line = line.Substring(cut + 2);
            }

            speakerText.text = speaker;
            speakerText.color = speaker == StoryScript.Hand ? HandColor : speaker == StoryScript.Guide ? GuideColor : NarratorColor;
            lineText.text = line;
            lineTimer = Mathf.Clamp(2.2f + line.Length * 0.05f, 2.8f, 7f);
            showing = true;
            shownFor = 0f;
        }

        barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, showing ? 1f : 0f, dt * 5f);
    }

    // ---------- full-screen colour ----------

    /// Sets the full-screen colour at once (alpha 0 = nothing).
    public void SetFade(Color color, float alpha)
    {
        color.a = alpha;
        fade.color = color;
    }

    /// Fades the full-screen colour from one alpha to another.
    public IEnumerator Fade(Color color, float from, float to, float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            SetFade(color, Mathf.Lerp(from, to, seconds > 0f ? t / seconds : 1f));
            yield return null;
        }
        SetFade(color, to);
    }

    // ---------- pages ----------

    /// A black screen: the lines appear one under the other, then any key
    /// goes on. With 'stayBlack' the screen is left black afterwards.
    public IEnumerator Pages(string[] lines, bool stayBlack)
    {
        pageBack.gameObject.SetActive(true);
        pageText.text = "";
        pageHint.gameObject.SetActive(false);

        Color back = Color.black;
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            back.a = t / 0.6f;
            pageBack.color = back;
            yield return null;
        }
        back.a = 1f;
        pageBack.color = back;

        string shown = "";
        bool skip = false;
        foreach (string line in lines)
        {
            shown += (shown.Length > 0 ? "\n\n" : "") + Loc.T(line);
            pageText.text = shown;
            // The next line after a pause - at once if a key is pressed.
            for (float t = 0f; t < 1.8f && !skip; t += Time.unscaledDeltaTime)
            {
                yield return null;
                if (Input.anyKeyDown) skip = true;
            }
        }

        yield return null;
        pageHint.gameObject.SetActive(true);
        while (!Input.anyKeyDown) yield return null;

        if (stayBlack)
        {
            pageText.text = "";
            pageHint.gameObject.SetActive(false);
            yield break;
        }

        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            back.a = 1f - t / 0.5f;
            pageBack.color = back;
            pageText.alpha = back.a;
            yield return null;
        }
        pageText.alpha = 1f;
        pageBack.gameObject.SetActive(false);
    }
}
