using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The card a character's first level opens on, once its title card has lifted: the weapon it was born with -
/// its picture, its name and what it does. The level does not begin until the player clicks (or presses Space /
/// Enter): from the moment it loads the game stands still - no weapon fires, no enemy comes.
/// Shown once for each character each time the game is run.
public class WeaponIntroCard : MonoBehaviour
{
    // (name: as in the skills' icon list; line: what it does; note: its owner's own words about it)
    private class Weapon { public string name, line, note; public Color color; }

    // ---------- the words (change them here) ----------
    private static readonly Weapon Blaster = new Weapon {
        name = "Green Blaster",
        line = "Shoots the nearest enemy from a distance.",
        note = "\"Pew pew!\"",
        color = new Color(0.45f, 0.8f, 1f) };
    private static readonly Weapon Flame = new Weapon {
        name = "Flamethrower",
        line = "Sprays fire toward the pointer, burning everything in front of it.",
        note = "\"Burns!!\"",
        color = new Color(1f, 0.55f, 0.85f) };
    private static readonly Weapon Leaf = new Weapon {
        name = "Sapling Boomerang",
        line = "Thrown toward the pointer, then home from the side the pointer is on.",
        note = "\"Don't get hurt, please....\"",
        color = new Color(0.6f, 1f, 0.5f) };

    private static readonly HashSet<string> shown = new HashSet<string>();

    /// The weapon a character was born with, for whoever else wants to show it (the pause screen): its name (as
    /// in the skills' icon list), what it does, its owner's words about it and its colour. False for a character without one.
    public static bool Describe(PlayerCharacter who, out string name, out string line, out string note, out Color color)
    {
        name = line = note = "";
        color = Color.white;
        Behaviour carried = who != null && who.Current != null ? who.Current.weapon : null;
        Weapon weapon = carried is PlayerBoomerang ? Leaf : carried is PlayerFlamethrower ? Flame : carried is PlayerShoot ? Blaster : null;
        if (weapon == null) return false;
        name = weapon.name; line = weapon.line; note = weapon.note; color = weapon.color;
        return true;
    }

    /// Called by PlayerCharacter once the character is chosen.
    public static void Offer(PlayerCharacter who)
    {
        if (who == null || who.Current == null) return;
        // (the ending flies over the levels with nobody playing them: no card)
        if (EndingSequence.Active) return;
        Behaviour carried = who.Current.weapon;
        Weapon weapon = carried is PlayerBoomerang ? Leaf : carried is PlayerFlamethrower ? Flame : carried is PlayerShoot ? Blaster : null;
        if (weapon == null || !shown.Add(weapon.name)) return;
        var go = new GameObject("WeaponIntroCard");
        // Nothing starts until the card has been clicked away: no weapon fires, no enemy comes.
        Waiting = true;
        Time.timeScale = 0f;
        var card = go.AddComponent<WeaponIntroCard>();
        card.holding = true;
        card.StartCoroutine(Run(card, go, weapon, who.Current.name));
    }

    /// A weapon card is still to be clicked away: the level has not begun (its title card leaves the game standing still).
    public static bool Waiting { get; private set; }

    private bool holding;   // the game is standing still for this card

    private void OnDestroy()
    {
        // (the level left while the card was up: the game must not stay frozen)
        if (holding) Waiting = false;
        if (holding && Time.timeScale == 0f) Time.timeScale = 1f;
    }

    private static IEnumerator Run(WeaponIntroCard self, GameObject go, Weapon weapon, string owner)
    {
        // After the level's title card (and whatever opens the first level) has gone.
        yield return null;
        yield return null;   // (the level's title card, if it has one, is up by now)
        while (StageTitleCard.Showing) { Time.timeScale = 0f; yield return null; }
        yield return new WaitForSecondsRealtime(0.15f);
        Time.timeScale = 0f;

        var skills = FindObjectOfType<SkillUpgradeUI>(true);
        yield return Present(go.transform, (string.IsNullOrEmpty(owner) ? "YOUR" : owner.ToUpper() + "'S") + " COMPANION WEAPON",
                             skills != null ? skills.IconFor(weapon.name) : null, weapon.name, weapon.line, weapon.note, weapon.color, "CLICK TO BEGIN");

        self.holding = false;
        Waiting = false;
        Time.timeScale = 1f;
        Destroy(go);
    }

    /// The card itself, in the middle of the screen over a dimmed game, until it is clicked away (or Space / Enter):
    /// a heading, a picture with a soft light behind it, a name in 'color', what it does, a line in italics, and
    /// the hint at the bottom. The weapons' cards and the items' (ItemRewardCard) are both this.
    public static IEnumerator Present(Transform parent, string heading, Sprite picture, string title, string line, string note, Color color, string hintWords)
    {
        Canvas canvas = HudBuilder.CreateCanvas(parent, "Card", 70);
        var group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image dim = HudBuilder.CreateImage("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.6f));
        HudBuilder.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

        Image card = HudBuilder.CreateImage("Card", canvas.transform, new Color(0.04f, 0.06f, 0.07f, 0.96f));
        card.sprite = FlatCardArt.Panel;
        card.type = Image.Type.Sliced;
        HudBuilder.Pin(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(330f, 300f));
        Image edge = HudBuilder.CreateImage("Edge", card.transform, new Color(color.r, color.g, color.b, 0.75f));
        edge.sprite = FlatCardArt.Outline;
        edge.type = Image.Type.Sliced;
        HudBuilder.Stretch(edge.rectTransform, 0f, 0f, 0f, 0f);

        TMP_Text top = Line(card.transform, heading, 11f, new Color(1f, 1f, 1f, 0.6f), -18f, 16f);
        top.characterSpacing = 6f;

        // Its picture, with a soft light behind it.
        Image light = HudBuilder.CreateImage("Light", card.transform, new Color(color.r, color.g, color.b, 0.35f));
        light.sprite = FlatCardArt.Glow;
        HudBuilder.Pin(light.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(190f, 190f));
        RectTransform icon = null;
        if (picture != null)
        {
            Image image = HudBuilder.CreateImage("Icon", card.transform, Color.white);
            image.sprite = picture;
            image.preserveAspect = true;
            icon = image.rectTransform;
            HudBuilder.Pin(icon, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(104f, 104f));
        }

        TMP_Text name = Line(card.transform, title.ToUpper(), 20f, color, -172f, 26f);
        name.fontStyle = FontStyles.Bold;
        Line(card.transform, line, 11.5f, Color.white, -200f, 34f);
        // (a last line in italics: what the weapon's bearer says of it, what an item costs)
        TMP_Text said = Line(card.transform, note, 11f, Color.Lerp(color, Color.white, 0.45f), -238f, 26f);
        said.fontStyle = FontStyles.Italic;
        TMP_Text hint = Line(card.transform, hintWords, 9.5f, new Color(1f, 0.9f, 0.4f), -274f, 14f);
        hint.characterSpacing = 8f;

        foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;

        // In: the card swells into place. Then it waits. Out: it fades.
        float t = 0f;
        bool leaving = false;
        while (true)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            if (!leaving)
            {
                float k = Mathf.Clamp01(t / 0.3f);
                group.alpha = k;
                card.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, 1f - (1f - k) * (1f - k));
                hint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f);
                if (icon != null) icon.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * 2.2f));
                if (t > 0.5f && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
                {
                    leaving = true; t = 0f;
                    AudioManager.Click();
                }
            }
            else
            {
                group.alpha = 1f - Mathf.Clamp01(t / 0.2f);
                if (t >= 0.2f) break;
            }
            yield return null;
        }
        Destroy(canvas.gameObject);
    }

    /// A line of text across the card, 'top' below its top edge.
    private static TMP_Text Line(Transform card, string words, float size, Color color, float top, float tall)
    {
        TMP_Text text = HudBuilder.CreateText("Text", card, size, TextAlignmentOptions.Center, color);
        text.text = Loc.T(words);
        text.enableWordWrapping = true;
        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(22f, top - tall); rt.offsetMax = new Vector2(-22f, top);
        return text;
    }
}
