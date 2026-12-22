using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The cheat screen, for showing the game: F3 (Fn + F3 on a laptop) asks for the password - DOI, typed on the
/// keyboard - and from then on, until the game is closed, F3 opens and closes the screen:
///   - god mode, damage x10, a level-up, full health, every enemy dead, every item, the pollution cleared or
///     any one meter pushed up,
///     the level won (its result screen at once), Level 1's clock run to its end (the manhole appears), the
///     ending played, and a jump to any level or to the menu;
///   - the map's own spawning stopped, and any enemy, elite or boss put in front of the player; altars that take
///     5 seconds to repair;
///   - every skill of the character being played, straight to Lv 5 at a click - and, for a skill with branches,
///     Lv 5 with the branch clicked (what the Skill test box does in the Inspector).
/// It makes itself when the game starts and lives through every scene; nothing has to be placed.
public class CheatMode : MonoBehaviour
{
    private const string Password = "DOI";
    private const KeyCode OpenKey = KeyCode.F3;
    private const float PollutionStep = 25f;

    private static readonly Color PanelColor = new Color(0.03f, 0.05f, 0.06f, 0.94f);
    private static readonly Color ButtonColor = new Color(0.16f, 0.22f, 0.25f, 1f);
    private static readonly Color OnColor = new Color(0.16f, 0.5f, 0.24f, 1f);
    private static readonly Color OffColor = new Color(0.1f, 0.12f, 0.13f, 1f);
    private static readonly Color Gold = new Color(1f, 0.85f, 0.35f);

    private static bool unlocked;

    private Canvas canvas;
    private GameObject askBox, panel;
    private TMP_Text askText;
    private RectTransform skillArea;
    private string typed = "";
    private float wrongFor;

    private bool god, strong;
    private PlayerStats strongOn;
    private readonly List<System.Action> relabel = new List<System.Action>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindObjectOfType<CheatMode>() != null) return;
        var go = new GameObject("CheatMode");
        DontDestroyOnLoad(go);
        go.AddComponent<CheatMode>();
    }

    private bool Open { get { return canvas != null && canvas.gameObject.activeSelf; } }

    private void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene; }
    private void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene; }

    // (another level: another player, with its weapon and skills on)
    private void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) { silenced = null; }

    private void Update()
    {
        if (Input.GetKeyDown(OpenKey))
        {
            if (Open) Close();
            else Show();
        }

        // The password, typed while its box is up.
        if (Open && !unlocked)
        {
            wrongFor -= Time.unscaledDeltaTime;
            foreach (char c in Input.inputString)
            {
                if (!char.IsLetterOrDigit(c)) continue;
                typed += char.ToUpperInvariant(c);
                if (typed.Length < Password.Length) continue;
                if (typed == Password)
                {
                    unlocked = true;
                    Show();
                    return;
                }
                typed = "";
                wrongFor = 1.2f;
            }
            if (askText != null)
                askText.text = wrongFor > 0f ? "<color=#ff6060>WRONG</color>" : "PASSWORD:  " + new string('*', typed.Length) + "_";
        }

        // What stays on, level after level.
        if (god)
        {
            PlayerHealth health = Health();
            if (health != null) health.GrantInvincibility(1f);
        }
        if (strong)
        {
            PlayerStats stats = Stats();
            if (stats != null && stats != strongOn) { stats.damageBonus += 9f; strongOn = stats; }
        }
    }

    // ---------- the screen ----------

    private void Show()
    {
        if (canvas == null)
        {
            canvas = HudBuilder.CreateCanvas(transform, "CheatCanvas", 30000);   // over the game's screens, under the pointer
            canvas.gameObject.AddComponent<GraphicRaycaster>();
        }
        canvas.gameObject.SetActive(true);
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        if (!unlocked)
        {
            typed = "";
            wrongFor = 0f;
            if (askBox == null)
            {
                Image box = Box("Password", canvas.transform, PanelColor);
                HudBuilder.Pin(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(230f, 46f));
                askBox = box.gameObject;
                askText = HudBuilder.CreateText("Text", box.transform, 12f, TextAlignmentOptions.Center, Color.white);
                askText.raycastTarget = false;
                HudBuilder.Stretch(askText.rectTransform, 0f, 0f, 0f, 0f);
            }
            askBox.SetActive(true);
            if (panel != null) panel.SetActive(false);
            return;
        }

        if (askBox != null) askBox.SetActive(false);
        if (panel == null) BuildPanel();
        panel.SetActive(true);
        Refresh();
    }

    private void Close()
    {
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void BuildPanel()
    {
        Image back = Box("Panel", canvas.transform, PanelColor);
        HudBuilder.Pin(back.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(784f, 436f));
        panel = back.gameObject;
        back.raycastTarget = true;   // a click on the screen itself goes no further (to whatever menu is under it)

        MakeLabel(panel.transform, "CHEAT MODE     <size=70%>F3 closes it</size>", 12f, Gold, 10f, 6f, 400f, 16f);

        // General, down the left.
        float y = 28f;
        const float x = 10f, w = 168f, h = 17f, step = 20f;
        TMP_Text godText = null, strongText = null;
        MakeButton(panel.transform, "", x, y, w, h, () => god = !god, out godText); y += step;
        MakeButton(panel.transform, "", x, y, w, h, () =>
        {
            strong = !strong;
            if (!strong && strongOn != null) { strongOn.damageBonus -= 9f; strongOn = null; }
        }, out strongText); y += step;
        relabel.Add(() =>
        {
            godText.text = "God mode: " + (god ? "ON" : "off");
            Tint(godText, god);
            strongText.text = "Damage x10: " + (strong ? "ON" : "off");
            Tint(strongText, strong);
        });
        MakeButton(panel.transform, "Level up", x, y, w, h, LevelUp); y += step;
        MakeButton(panel.transform, "Full health", x, y, w, h, () => { PlayerHealth p = Health(); if (p != null) p.Heal(p.maxHp); }); y += step;
        MakeButton(panel.transform, "Kill every enemy", x, y, w, h, KillAll); y += step;
        MakeButton(panel.transform, "Every item", x, y, w, h, AllItems); y += step;
        MakeButton(panel.transform, "Clear the pollution", x, y, w, h, ClearPollution); y += step;
        MakeButton(panel.transform, "Win this level", x, y, w, h, () => { if (LevelManager.Instance != null) LevelManager.Instance.CheatWin(); }); y += step;
        MakeButton(panel.transform, "Level 1: to the manhole", x, y, w, h, SurviveAlmostOver); y += step;
        MakeButton(panel.transform, "Play the ending", x, y, w, h, PlayEnding); y += step + 6f;

        // A meter pushed up at a click (to bring its boss on without waiting): what the keys 1-4 used to do.
        MakeLabel(panel.transform, "POLLUTION +" + Mathf.RoundToInt(PollutionStep), 8f, Gold, x, y, w, 12f); y += 14f;
        var types = (PollutionType[])System.Enum.GetValues(typeof(PollutionType));
        float each = (w - 3f * (types.Length - 1)) / types.Length;
        for (int i = 0; i < types.Length; i++)
        {
            PollutionType type = types[i];
            TMP_Text meterText;
            MakeButton(panel.transform, type.ToString(), x + i * (each + 3f), y, each, h,
                       () => { if (PollutionManager.Instance != null) PollutionManager.Instance.Add(type, PollutionStep); }, out meterText);
            meterText.color = Color.Lerp(PollutionPalette.ColorOf(type), Color.white, 0.35f);
        }
        y += step + 6f;

        MakeLabel(panel.transform, "GO TO", 8f, Gold, x, y, w, 12f); y += 14f;
        string[] scenes = { "Stage1-City", "Stage2-Sewer", "Stage3-Forest", "Stage4-Source" };
        for (int i = 0; i < scenes.Length; i++)
        {
            string scene = scenes[i];
            MakeButton(panel.transform, "Level " + (i + 1), x, y, w, h, () => GoTo(scene)); y += step;
        }
        MakeButton(panel.transform, "Main menu", x, y, w, h, () => GoTo(null)); y += step + 6f;

        // Level 4 from one of its later stages (the Inspector's Test Start At Altar / In Void / JIM Defeated).
        MakeLabel(panel.transform, "LEVEL 4 FROM", 8f, Gold, x, y, w, 12f); y += 14f;
        string[] stages = { "Altar", "Void", "JIM down" };
        float third = (w - 3f * (stages.Length - 1)) / stages.Length;
        for (int i = 0; i < stages.Length; i++)
        {
            int from = i + 1;
            MakeButton(panel.transform, stages[i], x + i * (third + 3f), y, third, h, () =>
            {
                if (LoadingScreen.Busy || EndingSequence.Active) return;
                // (the menu JIM broke: his fight opens with the player as he threw them out, as from the menu's one stage)
                if (from == 2) FourthWall.TakeUpAgain();
                WaveDirector.CheatStart = from;
                GoTo("Stage4-Source");
            });
        }

        // The skills, on the right: built again every time (another level, another character, what is maxed by now).
        var area = new GameObject("Skills", typeof(RectTransform));
        area.transform.SetParent(panel.transform, false);
        skillArea = (RectTransform)area.transform;
        HudBuilder.Pin(skillArea, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190f, -28f), new Vector2(584f, 400f));
    }

    private void Refresh()
    {
        foreach (System.Action each in relabel) each();
        if (skillArea == null) return;
        foreach (Transform old in skillArea) Destroy(old.gameObject);

        SkillUpgradeUI ui = FindObjectOfType<SkillUpgradeUI>(true);
        SkillUpgradeUI.SkillOption[] skills = ui != null ? ui.AllSkills : null;
        if (skills == null)
        {
            MakeLabel(skillArea, "No level is loaded: the skills are listed once you are in one.", 9f, Color.white, 0f, 0f, 560f, 14f);
            return;
        }

        // Skills without branches: four to a row.
        MakeLabel(skillArea, "SKILLS  -  a click takes it straight to Lv 5", 8f, Gold, 0f, 0f, 560f, 12f);
        float y = 14f;
        int column = 0;
        foreach (SkillUpgradeUI.SkillOption skill in skills)
        {
            if (skill.available != null && !skill.available()) continue;
            if (skill.branches != null && skill.branches.Length > 0) continue;
            SkillUpgradeUI.SkillOption one = skill;
            TMP_Text text;
            Button b = MakeButton(skillArea, skill.skillName + (skill.IsMaxed ? "  (Lv 5)" : skill.level > 0 ? "  (Lv " + skill.level + ")" : ""),
                              column * 146f, y, 142f, 17f, () => ui.CheatGive(one, null), out text);
            Dress(b, text, skill.IsMaxed, !skill.IsMaxed);
            column++;
            if (column == 4) { column = 0; y += 20f; }
        }
        if (column != 0) y += 20f;

        // Skills with branches: the skill, then its three branches.
        y += 8f;
        MakeLabel(skillArea, "WITH A BRANCH  -  the name: Lv 5 alone     a branch: Lv 5 and that branch", 8f, Gold, 0f, y, 584f, 12f);
        y += 14f;
        foreach (SkillUpgradeUI.SkillOption skill in skills)
        {
            if (skill.available != null && !skill.available()) continue;
            if (skill.branches == null || skill.branches.Length == 0) continue;
            SkillUpgradeUI.SkillOption one = skill;
            TMP_Text text;
            Button b = MakeButton(skillArea, skill.skillName + (skill.IsMaxed ? "  (Lv 5)" : skill.level > 0 ? "  (Lv " + skill.level + ")" : ""),
                              0f, y, 128f, 17f, () => ui.CheatGive(one, null), out text);
            Dress(b, text, skill.IsMaxed, !skill.IsMaxed);
            float width = (584f - 132f - 4f * (skill.branches.Length - 1)) / skill.branches.Length;
            for (int i = 0; i < skill.branches.Length; i++)
            {
                SkillUpgradeUI.SkillBranch branch = skill.branches[i];
                bool chosen = skill.chosenBranch == branch;
                Button bb = MakeButton(skillArea, branch.branchName, 132f + i * (width + 4f), y, width, 17f, () => ui.CheatGive(one, branch), out text);
                Dress(bb, text, chosen, skill.chosenBranch == null);   // (one branch a skill, for the run)
            }
            y += 20f;
        }

        // Enemies on request: the map's own spawning stopped, and any one of them put in front of the player.
        y += 8f;
        MakeLabel(skillArea, "ENEMIES  -  put one 8 m in front of the player", 8f, Gold, 0f, y, 584f, 12f);
        y += 14f;
        EnemySpawner spawner = FindObjectOfType<EnemySpawner>();
        bool held = spawner != null && spawner.cheatHold;
        TMP_Text holdText;
        Button hold = MakeButton(skillArea, held ? "Spawning: STOPPED" : "Spawning: on", 0f, y, 128f, 17f,
                                 () => { EnemySpawner s = FindObjectOfType<EnemySpawner>(); if (s != null) s.cheatHold = !s.cheatHold; }, out holdText);
        Dress(hold, holdText, held, true);
        MakeButton(skillArea, "Altars: 5 s to repair", 132f, y, 148f, 17f, () => { foreach (Altar altar in Altar.All) if (altar != null) altar.repairSeconds = 5f; });
        // The player's weapon and skills held (so that what is summoned isn't shot down before it has been looked at).
        bool disarmed = silenced != null;
        TMP_Text armsText;
        Button arms = MakeButton(skillArea, disarmed ? "Weapon and skills: HELD" : "Weapon and skills: on", 284f, y, 160f, 17f, ToggleArms, out armsText);
        Dress(arms, armsText, disarmed, true);
        y += 20f;
        string[] kinds = { "Enemy", "Elite", "Boss" };
        var families = (PollutionType[])System.Enum.GetValues(typeof(PollutionType));
        for (int k = 0; k < kinds.Length; k++)
        {
            MakeLabel(skillArea, kinds[k], 8f, Color.white, 0f, y + 3f, 60f, 12f);
            float each = (584f - 64f - 4f * (families.Length - 1)) / families.Length;
            for (int i = 0; i < families.Length; i++)
            {
                PollutionType family = families[i];
                int kind = k;
                TMP_Text text;
                MakeButton(skillArea, family.ToString(), 64f + i * (each + 4f), y, each, 17f, () => Summon(family, kind), out text);
                text.color = Color.Lerp(PollutionPalette.ColorOf(family), Color.white, 0.35f);
            }
            y += 20f;
        }
    }

    private List<MonoBehaviour> silenced;   // the player's weapon and skills switched off by the cheat screen (null: not held)

    /// The player's weapon and every skill stop (and what is in the air goes) - or start again. A skill gained
    /// while they are held works at once: hold them again to stop it too. A new level starts with them on.
    private void ToggleArms()
    {
        if (silenced == null) { silenced = EndingSequence.SilencePlayer(); return; }
        foreach (MonoBehaviour part in silenced)
            if (part != null) part.enabled = true;
        silenced = null;
    }

    /// One enemy of 'family' in front of the player: 0 the usual kind, 1 its elite, 2 its boss (with its arena,
    /// except in the level of waves, where bosses come without one).
    private static void Summon(PollutionType family, int kind)
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        PlayerMove move = p.GetComponent<PlayerMove>();
        Vector3 ahead = move != null && move.model != null ? move.model.forward : p.transform.forward;
        ahead.y = 0f;
        if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.forward;
        Vector3 at = p.transform.position + ahead.normalized * (kind == 2 ? 14f : 8f);

        if (kind == 2)
        {
            PollutionManager pollution = PollutionManager.Instance;
            if (pollution == null || !pollution.SummonBoss(family, WaveDirector.Instance == null)) return;
            if (pollution.ActiveBoss != null) pollution.ActiveBoss.PlaceAt(at);
            return;
        }
        EnemySpawner spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.CheatSpawn(family, at, kind == 1);
    }

    // ---------- what the buttons do ----------

    private static PlayerHealth Health()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.GetComponent<PlayerHealth>() : null;
    }

    private static PlayerStats Stats()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        return p != null ? p.GetComponent<PlayerStats>() : null;
    }

    private static void LevelUp()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerXP xp = p != null ? p.GetComponent<PlayerXP>() : null;
        if (xp == null) return;
        xp.AddXp((xp.XpToNextLevel - xp.xp) / Mathf.Max(0.01f, xp.xpGainMultiplier) + 0.01f);
    }

    private static void KillAll()
    {
        // (the pollution sources are a level's goal, not its enemies: 'Win this level' is for those)
        var all = new List<GameObject>(EnemyChase.Tagged());
        foreach (GameObject go in all)
        {
            if (go == null || go.GetComponent<PollutionSource>() != null) continue;
            EnemyChase chase = go.GetComponent<EnemyChase>();
            if (chase != null && !chase.IsDead) chase.TakeDamage(chase.maxHp * 100f, false);
        }
    }

    private static void AllItems()
    {
        ItemSystem items = ItemSystem.Instance;
        if (items == null || items.AllItems == null) return;
        foreach (ItemSystem.Item item in items.AllItems) items.Grant(item);
    }

    private static void ClearPollution()
    {
        PollutionManager pollution = PollutionManager.Instance;
        if (pollution == null) return;
        foreach (PollutionType type in System.Enum.GetValues(typeof(PollutionType)))
            pollution.Add(type, -pollution.Get(type));
    }

    /// A level to survive (Level 1): its clock jumps to two seconds before the end, so the way out - the manhole -
    /// is about to appear and can be walked to. (What Test Survive Almost Over does in the Inspector.)
    private static void SurviveAlmostOver()
    {
        LevelSettings settings = FindObjectOfType<LevelSettings>();
        EnemySpawner spawner = FindObjectOfType<EnemySpawner>();
        if (settings == null || spawner == null || settings.surviveSeconds <= 0f) return;
        spawner.SkipTo(settings.surviveSeconds - 2f);
    }

    private void PlayEnding()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null || EndingSequence.Active) return;
        Close();
        Time.timeScale = 1f;
        EndingSequence.Begin(p.transform.position);
    }

    private void GoTo(string scene)
    {
        if (LoadingScreen.Busy || EndingSequence.Active) return;
        Close();
        Time.timeScale = 1f;
        if (scene == null) MainMenu.Load();
        else LoadingScreen.Load(scene);
    }

    // ---------- pieces ----------

    private static Image Box(string name, Transform parent, Color color)
    {
        Image image = HudBuilder.CreateImage(name, parent, color);
        image.sprite = FlatCardArt.Panel;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 4f;
        return image;
    }

    /// A line of text, its top left corner (x, y) from the top left corner of 'parent'.
    private static TMP_Text MakeLabel(Transform parent, string words, float size, Color color, float x, float y, float w, float h)
    {
        TMP_Text text = HudBuilder.CreateText("Label", parent, size, TextAlignmentOptions.Left, color);
        text.text = words;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        HudBuilder.Pin(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
        return text;
    }

    private Button MakeButton(Transform parent, string words, float x, float y, float w, float h, System.Action clicked)
    {
        TMP_Text text;
        return MakeButton(parent, words, x, y, w, h, clicked, out text);
    }

    private Button MakeButton(Transform parent, string words, float x, float y, float w, float h, System.Action clicked, out TMP_Text text)
    {
        Image back = Box("Button", parent, ButtonColor);
        HudBuilder.Pin(back.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
        back.raycastTarget = true;   // (HudBuilder's pictures let clicks through unless told otherwise)
        Button button = back.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        text = HudBuilder.CreateText("Text", back.transform, 8f, TextAlignmentOptions.Center, Color.white);
        text.text = words;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        HudBuilder.Stretch(text.rectTransform, 3f, 0f, 3f, 0f);
        button.onClick.AddListener(() =>
        {
            AudioManager.Click();
            clicked();
            // (left selected, Space or Enter in the game would press it again)
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Refresh();
        });
        return button;
    }

    /// A skill's (or a branch's) button: green when it is had, dark and dead when it can't be taken any more.
    private static void Dress(Button button, TMP_Text text, bool had, bool canTake)
    {
        var back = (Image)button.targetGraphic;
        back.color = had ? OnColor : canTake ? ButtonColor : OffColor;
        button.interactable = canTake;
        text.color = had || canTake ? Color.white : new Color(1f, 1f, 1f, 0.35f);
    }

    private static void Tint(TMP_Text text, bool on)
    {
        var back = text.transform.parent.GetComponent<Image>();
        if (back != null) back.color = on ? OnColor : ButtonColor;
    }
}
