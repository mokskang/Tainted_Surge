using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// JIM reaches past the game itself. While he is fought, the HUD stops
/// telling the truth: the four pollution meters lose their colour and jump
/// about at random, and so does the clock. And there is no way out of his
/// fight but through it: try to start over (R after dying, or Restart on the
/// pause screen) or to leave for the menu, and he answers - one line for each -
/// then the picture breaks up into television snow, the screen goes out like
/// a set that has had its plug pulled (white, drawn in to a line, to a point,
/// to black) and the game is thrown back to the main menu, which is now broken
/// too: no music, only the hiss of the snow that flickers over it, and every stage's cover is nothing but snow. It stays
/// that way until JIM is beaten - closing the game does not mend it (it is kept with the player's settings).
///
/// From the broken menu there is one stage left to choose, his; it opens straight on his fight, with the
/// player as they were when he threw them out: the same character, level, talents, skills and items. For
/// that, every pick of a run is noted as it is made, and the notes are kept when he throws the player out.
///
/// All of it is one setting (Settings > Fourth-wall effects); with it off
/// the fight, the meters, the clock, losing and the menu are as usual.
public static class FourthWall
{
    /// The setting is on.
    public static bool On { get { return GameSettings.FourthWall; } }

    /// JIM has killed the player and has not been beaten since: the menu is broken.
    public static bool MenuBroken { get { Recall(); return On && menuBroken; } }
    private static bool menuBroken, recalled;

    private const string BrokenKey = "jim.broken", BuildKey = "jim.build";

    /// (kept between one run of the game and the next: read once)
    private static void Recall()
    {
        if (recalled) return;
        recalled = true;
        menuBroken = PlayerPrefs.GetInt(BrokenKey, 0) == 1;
    }

    // ---------- the fight taken up again ----------

    /// Every pick of the level being played, in order: "S:skill", "B:skill|branch", "M:skill" (a small bonus), "I:item".
    private static readonly List<string> picks = new List<string>();
    private static bool regaining;
    /// The picks kept are being made again right now (nothing they would do to the pollution is done).
    public static bool Regaining { get { return regaining; } }
    private static int keptLevel = 1;

    /// The level about to start is JIM's fight, taken up again from the broken menu.
    public static bool Resuming { get; private set; }
    private static bool takenUp;
    /// The level about to start, or the one being played, is JIM's fight taken up again.
    public static bool TakenUp { get { return Resuming || takenUp; } }

    /// A pick has just been made (SkillUpgradeUI, ItemSystem).
    public static void Note(string pick)
    {
        if (!regaining && !string.IsNullOrEmpty(pick)) picks.Add(pick);
    }

    /// He throws the player out: the broken menu and the player as they are now are kept, past closing the game.
    private static void Keep()
    {
        var who = Object.FindObjectOfType<PlayerCharacter>();
        var xp = Object.FindObjectOfType<PlayerXP>();
        var talents = new List<string>();
        foreach (Talents.Talent t in Talents.Chosen) talents.Add(t.name);
        string head = "1|" + (who != null ? who.current : 0) + "|" + (xp != null ? xp.level : 1) + "|" + string.Join(";", talents.ToArray());
        PlayerPrefs.SetInt(BrokenKey, 1);
        PlayerPrefs.SetString(BuildKey, head + "\n" + string.Join("\n", picks.ToArray()));
        PlayerPrefs.Save();
        Debug.Log("JIM throws the player out: kept " + picks.Count + " picks (" + head + ").");
    }

    /// Called by the menu as the one stage left is chosen. True = it is to open on his fight (the level's own
    /// start is told by WaveDirector.CheatStart): the character, the talents and the picks kept are put back in hand.
    public static bool TakeUpAgain()
    {
        if (!MenuBroken) return false;
        string kept = PlayerPrefs.GetString(BuildKey, "");
        string[] lines = kept.Split('\n');
        string[] head = lines.Length > 0 ? lines[0].Split('|') : new string[0];
        int character, level;
        if (head.Length < 4 || head[0] != "1" || !int.TryParse(head[1], out character) || !int.TryParse(head[2], out level))
        {
            Debug.LogWarning("JIM's fight taken up again: nothing kept to take up ('" + (lines.Length > 0 ? lines[0] : "") + "') - the level starts as usual.");
            return false;
        }

        PlayerCharacter.chosen = character;
        keptLevel = Mathf.Max(1, level);
        var talents = new List<Talents.Talent>();
        foreach (string name in head[3].Split(';'))
            foreach (Talents.Talent t in Talents.All)
                if (t.name == name) { talents.Add(t); break; }
        Talents.Choose(talents);

        picks.Clear();
        for (int i = 1; i < lines.Length; i++) if (lines[i].Length > 2) picks.Add(lines[i]);
        Resuming = true;
        WaveDirector.CheatStart = 2;   // (straight to the void)
        Debug.Log("JIM's fight taken up again: " + picks.Count + " picks in hand (" + lines[0] + ").");
        return true;
    }

    /// A level has started (SkillUpgradeUI, once its skills are made). An ordinary level: its notes begin
    /// empty. JIM's fight taken up again: every pick kept is made again, without cards, sounds or pollution.
    public static void LevelBegins(SkillUpgradeUI skills)
    {
        takenUp = Resuming;
        if (!Resuming) { picks.Clear(); return; }
        Resuming = false;
        // (on an object of its own: nothing that is switched off in the level can stop it half-way)
        new GameObject("FourthWallRegain").AddComponent<Regainer>().skills = skills;
    }

    private class Regainer : MonoBehaviour
    {
        public SkillUpgradeUI skills;

        private IEnumerator Start()
        {
            yield return Regain(skills);
            Destroy(gameObject);
        }
    }

    private static IEnumerator Regain(SkillUpgradeUI skills)
    {
        // (everything else in the level has had its own start by then)
        yield return null;
        yield return null;
        if (skills == null) skills = Object.FindObjectOfType<SkillUpgradeUI>(true);

        regaining = true;
        try
        {
            foreach (string pick in new List<string>(picks))
            {
                // (one pick that fails must not cost the player all the ones after it)
                try
                {
                    if (pick.StartsWith("I:"))
                    {
                        var items = ItemSystem.Instance;
                        ItemSystem.Item item = items != null ? items.Find(pick.Substring(2)) : null;
                        if (item != null) items.Grant(item);
                        else Debug.LogWarning("JIM's fight taken up again: no item '" + pick.Substring(2) + "' to give back.");
                    }
                    else if (skills != null) skills.Regain(pick);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("JIM's fight taken up again: '" + pick + "' could not be given back - " + e);
                }
            }
        }
        finally { regaining = false; }

        var xp = Object.FindObjectOfType<PlayerXP>();
        if (xp != null) { xp.level = keptLevel; xp.xp = 0f; }
        var health = xp != null ? xp.GetComponent<PlayerHealth>() : Object.FindObjectOfType<PlayerHealth>();
        if (health != null) health.Heal(health.maxHp);
        Debug.Log("JIM's fight taken up again: " + picks.Count + " picks given back, level " + keptLevel + ".");
    }

    /// JIM is being fought right now (the HUD lies).
    public static bool HandFight
    {
        get { return On && HandBoss.Instance != null && HandBoss.Instance.InFight && !HandBoss.Defeated; }
    }

    /// JIM has fallen: the menu is whole again.
    public static void Mend()
    {
        Recall();
        menuBroken = false;
        PlayerPrefs.DeleteKey(BrokenKey);
        PlayerPrefs.DeleteKey(BuildKey);
        PlayerPrefs.Save();
    }

    /// A colour with its colour taken out.
    public static Color Grey(Color c)
    {
        float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        return new Color(l, l, l, c.a);
    }

    /// What JIM says when the player tries to start the fight over, and when they try to walk out of it.
    public const string RestartLine = "You think you can start over?";
    public const string LeaveLine = "Leaving? You don't get to leave.";

    private static bool kicking;

    /// The player asked to restart during JIM's fight (R after dying, or Restart on the pause screen).
    /// True = JIM has taken over: he says his line and throws the game back to a broken menu - the
    /// caller does nothing more. False (not his fight, or the setting is off): restart as usual.
    public static bool TakeOverRestart() { return TakeOver(RestartLine); }

    /// The same for leaving to the main menu (M after dying, or Main Menu on the pause screen).
    public static bool TakeOverLeave() { return TakeOver(LeaveLine); }

    private static bool TakeOver(string line)
    {
        if (kicking) return true;
        if (!HandFight || !MainMenu.Available) return false;
        kicking = true;
        Recall();
        menuBroken = true;
        Keep();
        new GameObject("FourthWallKick").AddComponent<Kick>().says = line;
        return true;
    }

    /// The picture stutters, JIM speaks over the frozen game, then snow closes over it all and the menu is loaded behind it.
    private class Kick : MonoBehaviour
    {
        public string says = RestartLine;

        private void OnDestroy()
        {
            kicking = false;
        }

        private IEnumerator Start()
        {
            Time.timeScale = 0f;
            AudioManager.StopMusic();
            AudioManager.Play("Glitch", 1f, 0f);

            Canvas canvas = HudBuilder.CreateCanvas(transform, "FourthWallCanvas", 200);
            StaticScreen snow = StaticScreen.Cover(canvas.transform, 150f, 26f);

            // A stutter of snow, then his words across the middle of the frozen picture - unsteady, like everything he touches.
            snow.strength = 0.6f;
            yield return new WaitForSecondsRealtime(0.08f);
            snow.strength = 0f;
            yield return new WaitForSecondsRealtime(0.5f);
            snow.strength = 0.22f;

            Image band = HudBuilder.CreateImage("Band", canvas.transform, new Color(0f, 0f, 0f, 0.75f));
            band.raycastTarget = false;
            HudBuilder.StretchFraction(band.rectTransform, 0f, 0.4f, 1f, 0.6f);
            TMPro.TMP_Text who = HudBuilder.CreateText("Who", band.transform, 13f, TMPro.TextAlignmentOptions.Center, new Color(1f, 0.45f, 0.6f));
            who.text = StoryScript.Hand;
            who.fontStyle = TMPro.FontStyles.Bold;
            who.characterSpacing = 10f;
            HudBuilder.StretchFraction(who.rectTransform, 0.1f, 0.68f, 0.9f, 0.92f);
            TMPro.TMP_Text line = HudBuilder.CreateText("Line", band.transform, 26f, TMPro.TextAlignmentOptions.Center, Color.white);
            line.fontStyle = TMPro.FontStyles.Bold;
            line.enableWordWrapping = false;
            HudBuilder.StretchFraction(line.rectTransform, 0.05f, 0.12f, 0.95f, 0.66f);

            // Letter by letter, then held; near the end it starts to break up.
            string words = Loc.T(says);
            for (int i = 1; i <= words.Length; i++)
            {
                line.text = words.Substring(0, i);
                yield return new WaitForSecondsRealtime(0.045f);
            }
            yield return new WaitForSecondsRealtime(1.1f);
            var breaking = line.gameObject.AddComponent<GlitchText>();
            breaking.jump = 7f;
            breaking.settles = 0.15f;
            yield return new WaitForSecondsRealtime(0.9f);

            // In stutters, not smoothly: a few flashes of snow, then all of it (his words go under with the picture).
            AudioManager.PlayLoop("TvStatic", 0.8f);
            float[] flashes = { 0.5f, 0f, 0.8f, 0.15f, 1f, 0.4f, 1f };
            foreach (float strength in flashes)
            {
                band.gameObject.SetActive(strength < 0.5f);
                snow.strength = strength;
                yield return new WaitForSecondsRealtime(Random.Range(0.05f, 0.14f));
            }
            band.gameObject.SetActive(false);
            snow.strength = 1f;
            yield return new WaitForSecondsRealtime(1.1f);

            // The plug is pulled: the whole picture white, drawn in to a line, the line to a point, the point out.
            AudioManager.StopLoop("TvStatic");
            AudioManager.Play("PowerOff", 1f, 0f);
            Image dark = HudBuilder.CreateImage("Off", canvas.transform, Color.black);
            dark.raycastTarget = false;
            HudBuilder.Stretch(dark.rectTransform, 0f, 0f, 0f, 0f);
            Image glow = HudBuilder.CreateImage("Picture", canvas.transform, Color.white);
            glow.raycastTarget = false;
            const float white = 0.1f, toLine = 0.38f, toPoint = 0.3f, out_ = 0.22f;
            float thin = 0.006f, dot = 0.008f;
            for (float t = 0f; t < white + toLine + toPoint + out_; t += Time.unscaledDeltaTime)
            {
                float wide = 1f, tall = 1f, bright = 1f;
                if (t >= white)
                {
                    float k = Mathf.Clamp01((t - white) / toLine);
                    tall = Mathf.Lerp(1f, thin, 1f - (1f - k) * (1f - k) * (1f - k));     // fast at first, settling into the line
                    float m = Mathf.Clamp01((t - white - toLine) / toPoint);
                    wide = Mathf.Lerp(1f, dot, m * m);
                    bright = 1f - Mathf.Clamp01((t - white - toLine - toPoint) / out_);
                }
                HudBuilder.StretchFraction(glow.rectTransform, 0.5f - wide * 0.5f, 0.5f - tall * 0.5f, 0.5f + wide * 0.5f, 0.5f + tall * 0.5f);
                glow.color = new Color(1f, 1f, 1f, bright);
                yield return null;
            }
            glow.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Load();
        }
    }
}
