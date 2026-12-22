using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// The card a level opens on: a black screen with "STAGE 2", the place's
/// name and one line about it, which then fades away onto the level. The
/// game stands still until the card starts to lift.
///
/// StoryDirector shows it at the start of each level (after the opening
/// pages in the first). The words are in the table just below, by scene name.
public class StageTitleCard : MonoBehaviour
{
    private class Card { public string number, title, line; }

    // ---------- the words (change them here) ----------
    private static readonly Dictionary<string, Card> Cards = new Dictionary<string, Card>
    {
        { "Stage1-City",   new Card { number = "STAGE 1", title = "THE CITY",          line = "Find a way out" } },
        { "Stage2-Sewer",  new Card { number = "STAGE 2", title = "THE SEWERS",        line = "Awaken the altars" } },
        { "Stage3-Forest", new Card { number = "STAGE 3", title = "THE SICK FOREST",   line = "Clear the sources" } },
        { "Stage4-Source", new Card { number = "STAGE 4", title = "THE SOURCE",        line = "The land of the source" } },
    };

    private const float TextIn = 0.5f;      // the words come in over this
    private const float Hold = 1.9f;        // and stay this long
    private const float Lift = 0.9f;        // then the black lifts in this

    /// A card is covering the screen (the HUD's own "mission" text waits for it).
    public static bool Showing { get; private set; }
    /// This level opened on a card.
    public static bool Shown { get; private set; }

    private Image back;
    private RectTransform rule;
    private TMP_Text numberText, titleText, lineText;
    private Card card;

    /// Covers the screen in black at once (so the level is never seen
    /// before its card) and returns the card, or null for a scene without one.
    public static StageTitleCard Cover(string sceneName)
    {
        Shown = false;
        Card found;
        if (!Cards.TryGetValue(sceneName, out found)) return null;

        var made = new GameObject("StageTitleCard").AddComponent<StageTitleCard>();
        made.card = found;
        made.Build();
        Showing = Shown = true;
        return made;
    }

    private void OnDestroy()
    {
        Showing = false;
    }

    private void Build()
    {
        // Under the story's own canvas (60), over the HUD.
        Canvas canvas = HudBuilder.CreateCanvas(transform, "StageTitleCanvas", 58);

        back = HudBuilder.CreateImage("Black", canvas.transform, Color.black);
        HudBuilder.Stretch(back.rectTransform, 0f, 0f, 0f, 0f);

        numberText = HudBuilder.CreateText("Number", canvas.transform, 16f, TextAlignmentOptions.Center, Color.clear);
        numberText.characterSpacing = 14f;
        HudBuilder.Pin(numberText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 52f), new Vector2(700f, 24f));

        titleText = HudBuilder.CreateText("Title", canvas.transform, 50f, TextAlignmentOptions.Center, Color.clear);
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 6f;
        titleText.enableWordWrapping = false;
        HudBuilder.Pin(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(780f, 64f));

        rule = HudBuilder.CreateImage("Rule", canvas.transform, Color.clear).rectTransform;
        HudBuilder.Pin(rule, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(0f, 2f));

        lineText = HudBuilder.CreateText("Line", canvas.transform, 17f, TextAlignmentOptions.Center, Color.clear);
        lineText.fontStyle = FontStyles.Italic;
        HudBuilder.Pin(lineText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(700f, 28f));

        numberText.text = Loc.T(card.number);
        titleText.text = Loc.T(card.title);
        lineText.text = Loc.T(card.line);
    }

    /// The words come in, stay, and the card lifts off the level. Yield on it.
    public IEnumerator Run()
    {
        Time.timeScale = 0f;
        AudioManager.Play("StageTitle", 1f, 0f);
        Color dim = new Color(0.72f, 0.74f, 0.74f), white = Color.white;
        var ruleImage = rule.GetComponent<Image>();

        for (float t = 0f; t < TextIn + Hold; t += Time.unscaledDeltaTime)
        {
            float a = Ease(t / TextIn), late = Ease((t - 0.35f) / TextIn);
            numberText.color = new Color(dim.r, dim.g, dim.b, a);
            titleText.color = new Color(white.r, white.g, white.b, a);
            // The title settles as it arrives.
            titleText.characterSpacing = Mathf.Lerp(16f, 6f, a);
            rule.sizeDelta = new Vector2(300f * late, 2f);
            ruleImage.color = new Color(1f, 1f, 1f, 0.7f * late);
            lineText.color = new Color(dim.r, dim.g, dim.b, late);
            yield return null;
        }

        // The level starts moving as the black lifts - unless a weapon card is still to come: then it waits for that.
        Time.timeScale = WeaponIntroCard.Waiting ? 0f : 1f;
        for (float t = 0f; t < Lift; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Ease(t / Lift);
            back.color = new Color(0f, 0f, 0f, k);
            // The words go a little quicker than the black.
            float words = Mathf.Clamp01(k * 1.6f - 0.6f);
            numberText.color = new Color(dim.r, dim.g, dim.b, words);
            titleText.color = new Color(white.r, white.g, white.b, words);
            lineText.color = new Color(dim.r, dim.g, dim.b, words);
            ruleImage.color = new Color(1f, 1f, 1f, 0.7f * words);
            yield return null;
        }

        Showing = false;
        Destroy(gameObject);
    }

    private static float Ease(float k)
    {
        k = Mathf.Clamp01(k);
        return k * k * (3f - 2f * k);
    }
}
