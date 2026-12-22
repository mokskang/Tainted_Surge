using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The pause screen, built in the Editor. The pause key (Esc) freezes the
/// game and shows the player's stats and the skills taken so far (as rows
/// copied from a template, or as plain text), with tabs to switch between
/// pages such as Skills and Items. Scroll Views inside the screen start at
/// the top each time it opens. It only
/// opens during normal play (not over the result screen or after death).
/// Over the level-up cards and the item cards it opens only to look: a small
/// Stats button (or Tab, or the pause key) shows it, and closing it goes back
/// to the cards, which have waited under it. Buttons: Resume, Restart (this level again), Settings
/// (added under the others by itself when the screen has none) and Quit,
/// which asks first and then goes back to the main menu - or closes the
/// game when there is no menu scene.
public class PauseMenu : MonoBehaviour
{
    public KeyCode pauseKey = KeyCode.Escape;
    [Tooltip("The whole pause screen; hidden until the game is paused. Put this script on something that stays active (e.g. the Canvas), not on the panel.")]
    public GameObject panel;
    [Tooltip("On: the pause screen is the one built in code (PauseLook: stats, skill tiles with icons, buttons) and the panel above stays hidden. Off: the panel above is shown, as laid out in the scene.")]
    public bool builtLook = true;

    [Header("Text (all optional)")]
    [Tooltip("Stat names, one a line. If Stat Values is empty, each line here reads \"Name  value\".")]
    public TMP_Text statNames;
    [Tooltip("The values, one a line, lined up with Stat Names (e.g. right-aligned beside it).")]
    public TMP_Text statValues;
    [Tooltip("Plain-text list of the skills taken (used when there is no row template).")]
    public TMP_Text skillsText;

    [Header("Skill list as rows (optional)")]
    [Tooltip("A row inside the list's Content (a Vertical Layout Group). It is copied once per skill taken and itself stays hidden.")]
    public PauseSkillRow skillRowTemplate;
    [Tooltip("Shown instead of the rows while no skill has been taken.")]
    public GameObject noSkillsMessage;

    [Header("Skill tooltip (optional)")]
    [Tooltip("Box shown while a skill row is hovered; hidden otherwise. Keep it last in the panel so it draws on top, with Raycast Target off on everything in it.")]
    public RectTransform tooltip;
    public TMP_Text tooltipTitle;
    public TMP_Text tooltipText;
    [Tooltip("Follow the mouse (kept on screen). Off: it stays where it was placed.")]
    public bool tooltipFollowsMouse = true;
    [Tooltip("Gap between the mouse and the tooltip, in screen pixels.")]
    public Vector2 tooltipOffset = new Vector2(18f, -18f);

    [Header("Items page (optional)")]
    [Tooltip("For now there are no items, so this stays empty.")]
    public TMP_Text itemsText;

    [System.Serializable]
    public class Tab
    {
        public Button button;
        [Tooltip("What this tab shows (e.g. the skills Scroll View); hidden while another tab is open.")]
        public GameObject content;
    }

    [Header("Tabs (optional)")]
    public Tab[] tabs;
    [Tooltip("Colour of the open tab's button, and of the others.")]
    public Color tabSelectedColor = Color.white;
    public Color tabNormalColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("Buttons (all optional)")]
    public Button resumeButton;
    public Button restartButton;
    public Button quitButton;
    [Tooltip("Opens the settings page. Empty: a copy of the Quit button is added above it, labelled Settings.")]
    public Button settingsButton;
    [Tooltip("Scene the Quit button loads. Empty: the main menu if the game has one, otherwise Quit closes the game.")]
    public string quitToScene;

    [Header("Stats while choosing a card")]
    [Tooltip("While the skill cards or the item cards are up, a small Stats button (and the key below, and the pause key) opens this screen to look at the stats, skills and items. Closing it goes back to the cards.")]
    public bool statsFromCards = true;
    public KeyCode statsKey = KeyCode.Tab;

    /// The pause screen is open over the skill cards or the item cards. They wait under it and take no click or key meanwhile.
    public static bool Peeking { get; private set; }

    private Button peekButton;
    private TMP_Text peekLabel;
    private SkillUpgradeUI skillCards;
    private bool lookedForSkillCards;

    private PauseLook look;
    private string lastNames = "", lastValues = "";
    private System.Collections.Generic.List<StatIcons.Mark> lastMarks;

    /// Quit goes back to a menu (and doesn't close the game).
    public bool LeavesToMenu { get { return QuitScene != null; } }

    private Canvas overlay;      // settings page and the "are you sure?" box
    private GameObject dialog;

    public bool IsPaused { get; private set; }
    public int OpenTab { get; private set; }

    private readonly List<PauseSkillRow> rows = new List<PauseSkillRow>();

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        Peeking = false;
        if (panel != null) panel.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        AddSettingsButton();
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (quitButton != null)
        {
            quitButton.onClick.AddListener(AskQuit);
            if (QuitScene != null) SetButtonLabel(quitButton, "Main Menu");
        }
        if (skillRowTemplate != null) skillRowTemplate.gameObject.SetActive(false);
        HideTooltip();
        if (tabs != null)
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                if (tabs[i] != null && tabs[i].button != null) tabs[i].button.onClick.AddListener(() => ShowTab(index));
            }
        ShowTab(0);
    }

    /// The scene Quit goes to: the one named, else the main menu if the
    /// game has it, else null (Quit closes the game).
    private string QuitScene
    {
        get
        {
            if (!string.IsNullOrEmpty(quitToScene)) return quitToScene;
            return MainMenu.Available ? MainMenu.SceneName : null;
        }
    }

    /// A screen without a Settings button gets one: a copy of Quit, placed
    /// just above it (the buttons' layout group makes room).
    private void AddSettingsButton()
    {
        if (settingsButton != null || quitButton == null) return;
        settingsButton = Instantiate(quitButton.gameObject, quitButton.transform.parent).GetComponent<Button>();
        settingsButton.gameObject.name = "Settings";
        settingsButton.transform.SetSiblingIndex(quitButton.transform.GetSiblingIndex());
        SetButtonLabel(settingsButton, "Settings");
    }

    private static void SetButtonLabel(Button button, string label)
    {
        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null) Loc.Set(text, label);
    }

    private Transform Overlay()
    {
        if (overlay == null) overlay = MenuBuilder.Canvas("PauseOverlay", 200);
        return overlay.transform;
    }

    public void OpenSettings()
    {
        if (dialog != null) return;
        dialog = SettingsPanel.Open(Overlay());
    }

    /// Quit asks first: the run is lost.
    public void AskQuit()
    {
        if (dialog != null) return;
        string message = QuitScene != null ? "Abandon this run and return to the main menu?" : "Abandon this run and quit the game?";
        dialog = MenuBuilder.Confirm(Overlay(), message, "Yes", "Cancel", Quit);
    }

    private void CloseDialog()
    {
        if (dialog != null) Destroy(dialog);
        dialog = null;
    }

    /// Opens tab i: shows its content, hides the others, marks its button.
    public void ShowTab(int index)
    {
        if (tabs == null || tabs.Length == 0) return;
        OpenTab = Mathf.Clamp(index, 0, tabs.Length - 1);
        for (int i = 0; i < tabs.Length; i++)
        {
            Tab t = tabs[i];
            if (t == null) continue;
            bool open = i == OpenTab;
            if (t.content != null) t.content.SetActive(open);
            if (t.button != null && t.button.targetGraphic != null)
                t.button.targetGraphic.color = open ? tabSelectedColor : tabNormalColor;
        }
    }

    private void Update()
    {
        ShowPeekButton();
        bool pause = Input.GetKeyDown(pauseKey), stats = statsFromCards && Input.GetKeyDown(statsKey);
        if (!pause && !stats) return;
        if (dialog != null) { if (pause) CloseDialog(); return; }   // Esc closes the settings page / the question first
        if (IsPaused) { if (pause || Peeking) Resume(); }
        else if (pause && CanPause()) Pause();
        else Peek();
    }

    private void OnDestroy()
    {
        Peeking = false;
    }

    /// The skill cards of a level-up, or the item cards, are up.
    private bool CardsUp()
    {
        if (!statsFromCards || EndingSequence.Active || LoadingScreen.Busy) return false;
        if (ItemRewardCard.Showing) return true;
        if (!lookedForSkillCards) { lookedForSkillCards = true; skillCards = FindObjectOfType<SkillUpgradeUI>(); }
        return skillCards != null && skillCards.CardsOpen;
    }

    /// Opens this screen over the cards, to look at the stats, the skills and the items before choosing.
    public void Peek()
    {
        if (IsPaused || dialog != null || !CardsUp()) return;
        Peeking = true;
        Pause();
    }

    /// The Stats button, in the corner while the cards are up (made the first time it is needed).
    private void ShowPeekButton()
    {
        bool show = !IsPaused && dialog == null && CardsUp();
        if (peekButton == null)
        {
            if (!show) return;
            Canvas canvas = MenuBuilder.Canvas("StatsButton", 120);   // over the cards (50 and 70), under this screen (150)
            var style = new MenuBuilder.Style
            {
                buttonSprite = FlatCardArt.Panel,
                buttonColor = new Color(0.14f, 0.17f, 0.2f, 1f),
                buttonHover = new Color(0.2f, 0.42f, 0.32f, 1f),
                buttonPressed = new Color(0.3f, 0.6f, 0.44f, 1f),
            };
            Vector2 size = new Vector2(132f, 28f);
            peekButton = MenuBuilder.Button(canvas.transform, "STATS", Peek, size, style);
            ((Image)peekButton.targetGraphic).pixelsPerUnitMultiplier = 1.6f;
            HudBuilder.Pin((RectTransform)peekButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 12f), size);
            peekLabel = peekButton.GetComponentInChildren<TMP_Text>(true);
            peekButton.gameObject.SetActive(false);
        }
        if (peekButton.gameObject.activeSelf == show) return;
        peekButton.gameObject.SetActive(show);
        // (said again each time it comes up: the language may have been changed since)
        if (show && peekLabel != null) peekLabel.text = Loc.T("STATS") + "  [" + statsKey.ToString().ToUpper() + "]";
    }

    // Nothing else may restart time while paused (e.g. a level-up finishing).
    private void LateUpdate()
    {
        if (IsPaused && Time.timeScale != 0f) Time.timeScale = 0f;
        if (tooltip != null && tooltip.gameObject.activeSelf && tooltipFollowsMouse) PlaceTooltip(Input.mousePosition);
    }

    public void ShowTooltip(string title, string text)
    {
        if (tooltip == null) return;
        if (tooltipTitle != null) tooltipTitle.text = title;
        if (tooltipText != null) tooltipText.text = text;
        tooltip.gameObject.SetActive(true);
        if (tooltipFollowsMouse) PlaceTooltip(Input.mousePosition);
    }

    public void HideTooltip()
    {
        if (tooltip != null) tooltip.gameObject.SetActive(false);
    }

    /// Puts the tooltip's top-left corner by the mouse, flipped to the
    /// other side when it would run off the screen.
    private void PlaceTooltip(Vector3 mouse)
    {
        tooltip.pivot = new Vector2(0f, 1f);
        Vector3 scale = tooltip.lossyScale;
        float w = tooltip.rect.width * scale.x, h = tooltip.rect.height * scale.y;
        float x = mouse.x + tooltipOffset.x, y = mouse.y + tooltipOffset.y;
        if (x + w > Screen.width) x = mouse.x - tooltipOffset.x - w;
        if (y - h < 0f) y = mouse.y - tooltipOffset.y + h;
        tooltip.position = new Vector3(Mathf.Max(0f, x), Mathf.Min(Screen.height, y), 0f);
    }

    /// Only during normal play: the level-up cards and the result screen
    /// already stop time, and a dead player has nothing to pause.
    private bool CanPause()
    {
        if (Time.timeScale <= 0f) return false;
        if (EndingSequence.Active || LoadingScreen.Busy) return false;   // nothing to pause in the ending, or between scenes
        var player = GameObject.FindGameObjectWithTag("Player");
        var health = player != null ? player.GetComponent<PlayerHealth>() : null;
        return health == null || !health.IsDead;
    }

    public void Pause()
    {
        AudioManager.Play("Pause", 0.7f, 0f);
        IsPaused = true;
        Time.timeScale = 0f;
        Refresh();
        ShowTab(OpenTab);
        if (builtLook)
        {
            if (look == null) look = PauseLook.Build(this);
            look.Show(lastNames, lastValues, lastMarks);
            look.ResumeLabel(Peeking ? "Back" : "Resume");   // (over the cards it only goes back to them)
            if (panel != null) panel.SetActive(false);
        }
        else if (panel != null)
        {
            panel.SetActive(true);
            // Lists start at the top every time.
            foreach (var scroll in panel.GetComponentsInChildren<ScrollRect>(true))
                scroll.verticalNormalizedPosition = 1f;
        }
    }

    public void Resume()
    {
        CloseDialog();
        HideTooltip();
        IsPaused = false;
        // (opened over the cards: they are still up, and the game stays still under them)
        Time.timeScale = Peeking && CardsUp() ? 0f : 1f;
        Peeking = false;
        if (panel != null) panel.SetActive(false);
        if (look != null) look.Hide();
    }

    /// The pause screen out of the way for JIM, who answers a restart or a way out during his fight himself.
    private void LeaveToJim()
    {
        CloseDialog();
        HideTooltip();
        IsPaused = false;
        Peeking = false;
        if (panel != null) panel.SetActive(false);
        if (look != null) look.Hide();
    }

    public void Restart()
    {
        if (FourthWall.TakeOverRestart()) { LeaveToJim(); return; }
        IsPaused = false;
        Peeking = false;
        Time.timeScale = 1f;
        LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
    }

    public void Quit()
    {
        if (FourthWall.TakeOverLeave()) { LeaveToJim(); return; }
        IsPaused = false;
        Peeking = false;
        Time.timeScale = 1f;
        string scene = QuitScene;
        if (scene != null) { LoadingScreen.Load(scene); return; }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// Fills the texts with the player's current numbers.
    public void Refresh()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var names = new StringBuilder();
        var values = new StringBuilder();
        var twoNames = new StringBuilder();
        var twoValues = new StringBuilder();
        // (each line's icon, and its colour: cyan where the stat stands better than it began, red where worse)
        var marks = new System.Collections.Generic.List<StatIcons.Mark>();
        var next = new StatIcons.Mark(StatIcons.Stat.None, StatIcons.Plain);
        System.Action<StatIcons.Stat, float> Tag = (stat, better) => { next = new StatIcons.Mark(stat, StatIcons.ColourOf(better)); };
        System.Action<string, string> Line = (name, value) =>
        {
            marks.Add(next);
            next = new StatIcons.Mark(StatIcons.Stat.None, StatIcons.Plain);
            twoNames.AppendLine(name);
            twoValues.AppendLine(value);
            if (statValues != null) { names.AppendLine(name); values.AppendLine(value); }
            else names.AppendLine(name + "  " + value);
        };
        System.Action Gap = () => { marks.Add(new StatIcons.Mark(StatIcons.Stat.None, StatIcons.Plain)); names.AppendLine(); if (statValues != null) values.AppendLine(); twoNames.AppendLine(); twoValues.AppendLine(); };

        if (player != null)
        {
            var xp = player.GetComponent<PlayerXP>();
            var health = player.GetComponent<PlayerHealth>();
            var move = player.GetComponent<PlayerMove>();
            var shoot = player.GetComponent<PlayerShoot>();
            var stats = player.GetComponent<PlayerStats>();

            if (xp != null)
            {
                Tag(StatIcons.Stat.Level, 0f);
                Line("Level", xp.level.ToString());
                Tag(StatIcons.Stat.Xp, 0f);
                Line("XP", Mathf.FloorToInt(xp.xp) + " / " + Mathf.CeilToInt(xp.XpToNextLevel));
            }
            if (health != null)
            {
                Tag(StatIcons.Stat.Hp, health.StartMaxHp > 0f ? health.maxHp - health.StartMaxHp : 0f);
                Line("HP", Mathf.CeilToInt(health.Hp) + " / " + Mathf.CeilToInt(health.maxHp));
                Tag(StatIcons.Stat.Regen, health.regenPerSecond + health.maxHp * health.regenPercentPerSecond);
                Line("HP Regen", N(health.regenPerSecond + health.maxHp * health.regenPercentPerSecond) + " /s");
                if (health.storedHp > 0f) Tag(StatIcons.Stat.Hp, 1f);
                if (health.storedHp > 0f) Line("Stored HP", Mathf.CeilToInt(health.storedHp) + Most(Mathf.CeilToInt(health.maxHp * health.storedHpCap).ToString()));
                Tag(StatIcons.Stat.DamageTaken, health.DamageReduction);
                Line("Damage Taken", Percent(-health.DamageReduction) + Most(Percent(-health.maxDamageReduction)));
            }
            Tag(StatIcons.Stat.Dodge, stats != null ? stats.dodgeChance : 0f);
            Line("Dodge", Percent(stats != null ? stats.Dodge : 0f, false) + Most(Percent(stats != null ? stats.maxDodgeChance : 0.6f, false)));
            if (move != null) Tag(StatIcons.Stat.MoveSpeed, move.SpeedGain);
            if (move != null) Line("Move Speed", Percent(move.SpeedGain));   // (what has been gained over the speed they began with)

            Tag(StatIcons.Stat.Cooldown, stats != null ? 1f - stats.CooldownMultiplier : 0f);
            Line("Skill Cooldown", Percent(stats != null ? stats.CooldownMultiplier - 1f : 0f) + Most(Percent(-(stats != null ? stats.maxCooldownReduction : 0.6f))));
            Tag(StatIcons.Stat.Area, stats != null ? stats.Area - 1f : 0f);
            Line("Skill Area", Percent(stats != null ? stats.Area - 1f : 0f));
            Tag(StatIcons.Stat.Damage, (1f + (stats != null ? stats.damageBonus : 0f)) * EnemyChase.playerDamageMultiplier - 1f);
            Line("Damage", Percent((1f + (stats != null ? stats.damageBonus : 0f)) * EnemyChase.playerDamageMultiplier - 1f));
            Tag(StatIcons.Stat.Attack, stats != null ? stats.flatDamage : 0f);
            Line("Attack", (stats != null && stats.flatDamage < 0f ? "" : "+") + N(stats != null ? stats.flatDamage : 0f));
            Tag(StatIcons.Stat.CritChance, stats != null ? stats.critChance : 0f);
            Line("Crit Chance", Percent(stats != null ? stats.Crit : 0f, false) + (stats != null && stats.critCapLock > 0f ? Most(Percent(stats.critCapLock + stats.critCapBonus, false)) : ""));   // (its limit shows only while Yuu's Fist locks it)
            Tag(StatIcons.Stat.CritDamage, stats != null ? stats.CritTimes - 1.5f : 0f);
            Line("Crit Damage", "x" + N(stats != null ? stats.CritTimes : 1.5f));
            if (xp != null)
            {
                Tag(StatIcons.Stat.XpGain, xp.xpGainMultiplier - 1f);
                Line("XP Gain", Percent(xp.xpGainMultiplier - 1f));
                Tag(StatIcons.Stat.Pickup, xp.pickupRadiusMultiplier - 1f);
                Line("Pickup Range", N(xp.PickupRadius));
            }

            // Below a line of their own: what items have done to the enemies and to the pollution - not the player's own stats.
            Gap();
            Line(PauseLook.WorldHeading, "");
            var spawner = FindObjectOfType<EnemySpawner>();
            float enemies = spawner != null ? spawner.spawnRateMultiplier : 1f, enemyDamage = spawner != null ? spawner.enemyDamageMultiplier : 1f;
            float enemySpeed = 1f - (stats != null ? stats.enemySlow : 0f);
            float rise = PollutionManager.Instance != null ? PollutionManager.Instance.riseRateMultiplier : 1f;
            Tag(StatIcons.Stat.Enemies, 1f - enemies);
            Line("Enemies", Percent(enemies - 1f));
            Tag(StatIcons.Stat.EnemyDamage, 1f - enemyDamage);
            Line("Enemy Damage", Percent(enemyDamage - 1f));
            Tag(StatIcons.Stat.EnemySpeed, 1f - enemySpeed);
            Line("Enemy Speed", Percent(enemySpeed - 1f));
            Tag(StatIcons.Stat.Pollution, 1f - rise);
            Line("Pollution Rate", Percent(rise - 1f));
        }

        lastNames = twoNames.ToString().TrimEnd();
        lastValues = twoValues.ToString().TrimEnd();
        lastMarks = marks;

        // One stat a line in both columns, or the values drift off their names.
        if (statNames != null) statNames.enableWordWrapping = false;
        if (statValues != null) statValues.enableWordWrapping = false;
        if (statNames != null) statNames.text = names.ToString().TrimEnd();
        if (statValues != null) statValues.text = values.ToString().TrimEnd();
        if (skillsText != null) skillsText.text = SkillsTaken();
        FillSkillRows();
        if (itemsText != null) itemsText.text = ItemsOwned();
    }

    /// Each item picked up: its name, then what it does (and its pollution).
    private static string ItemsOwned()
    {
        var items = ItemSystem.Instance;
        if (items == null || items.Owned.Count == 0) return Loc.T("No items yet. Enemies with a golden mark carry one, and chests hold one - an arrow at the edge of the screen shows the way to the nearest.");
        var sb = new System.Text.StringBuilder();
        foreach (var i in items.Owned)
        {
            sb.Append("<b>").Append(i.name).Append(items.Count(i) > 1 ? "  x" + items.Count(i) : "").Append("</b>\n").Append(i.Lines);
            string cost = i.pollutionText;
            if (!string.IsNullOrEmpty(cost)) sb.Append("\n<color=#B0B0B0>").Append(cost).Append("</color>");
            sb.Append("\n\n");
        }
        return sb.ToString().TrimEnd();
    }

    /// One row per skill taken (a pair once), copied from the template.
    private void FillSkillRows()
    {
        if (skillRowTemplate == null) return;
        var ui = FindObjectOfType<SkillUpgradeUI>();
        var taken = new List<SkillUpgradeUI.SkillOption>();
        if (ui != null && ui.AllSkills != null)
            foreach (var s in ui.AllSkills)
                if (s.level > 0 && !(IsPair(s) && s.pair.sustainable == s)) taken.Add(s);

        while (rows.Count < taken.Count)
        {
            GameObject copy = Instantiate(skillRowTemplate.gameObject, skillRowTemplate.transform.parent);
            copy.name = "SkillRow";
            rows.Add(copy.GetComponent<PauseSkillRow>());
        }
        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < taken.Count;
            rows[i].gameObject.SetActive(used);
            if (used) { FillRow(rows[i], taken[i], ui); rows[i].menu = this; }
        }
        if (noSkillsMessage != null) noSkillsMessage.SetActive(taken.Count == 0);
    }

    private static void FillRow(PauseSkillRow row, SkillUpgradeUI.SkillOption s, SkillUpgradeUI ui)
    {
        string name = IsPair(s) ? Loc.T(s.pair.fast.skillName) + " / " + Loc.T(s.pair.sustainable.skillName) : Loc.T(s.skillName);
        if (row.nameText != null) row.nameText.text = name;
        row.title = name + "  " + (s.IsMaxed ? Loc.T("MAX") : "Lv " + s.level);
        row.description = Describe(s);
        if (row.levelText != null) row.levelText.text = s.IsMaxed ? Loc.T("MAX") : "Lv " + s.level;
        if (row.branchText != null)
        {
            row.branchText.gameObject.SetActive(s.chosenBranch != null);
            if (s.chosenBranch != null) row.branchText.text = Loc.T(s.chosenBranch.branchName);
        }
        if (row.icon != null)
        {
            Sprite icon = ui.IconFor(ui.IconNameAt(s, s.level));   // its diamond once it is at Lv 5
            if (icon == null && IsPair(s)) icon = ui.IconFor(s.pair.sustainable.skillName);
            row.icon.sprite = icon;
            row.icon.enabled = icon != null;
        }
    }

    /// "Rapid Fire / Efficient Loader  Lv 3", "Rainfall  MAX > Sulfur Rain"...
    private static string SkillsTaken()
    {
        var ui = FindObjectOfType<SkillUpgradeUI>();
        if (ui == null || ui.AllSkills == null) return "";
        var sb = new StringBuilder();
        foreach (var s in ui.AllSkills)
        {
            if (s.level <= 0) continue;
            if (IsPair(s) && s.pair.sustainable == s) continue; // the pair is listed once, under its Fast half
            string name = IsPair(s) ? Loc.T(s.pair.fast.skillName) + " / " + Loc.T(s.pair.sustainable.skillName) : Loc.T(s.skillName);
            string level = s.IsMaxed ? Loc.T("MAX") : "Lv " + s.level;
            sb.Append(name).Append("  ").Append(level);
            if (s.chosenBranch != null) sb.Append(" > ").Append(Loc.T(s.chosenBranch.branchName));
            sb.AppendLine();
        }
        return sb.Length > 0 ? sb.ToString().TrimEnd() : Loc.T("No skills yet");
    }

    /// What the tooltip says: the skill (both halves of a pair), its max
    /// bonus once maxed, and the branch taken - in the language chosen.
    public static string Describe(SkillUpgradeUI.SkillOption s)
    {
        var sb = new StringBuilder();
        if (IsPair(s))
        {
            sb.Append("<b>").Append(Loc.T(s.pair.fast.skillName)).Append(":</b> ").AppendLine(Loc.T(s.pair.fast.description));
            sb.Append("<b>").Append(Loc.T(s.pair.sustainable.skillName)).Append(":</b> ").Append(Loc.T(s.pair.sustainable.description));
        }
        else sb.Append(Loc.T(s.description));

        if (s.IsMaxed && s.chosenBranch != null)
            sb.Append("\n\n<b>").Append(Loc.T(s.chosenBranch.branchName)).Append(":</b> ").Append(Loc.T(s.chosenBranch.description));
        else if (s.IsMaxed)
        {
            // A pair's bonus comes from the half picked at Lv 5; both are listed.
            string bonus = IsPair(s) ? JoinBonus(s.pair.fast, s.pair.sustainable) : (string.IsNullOrEmpty(s.maxBonus) ? null : Loc.T(s.maxBonus));
            if (!string.IsNullOrEmpty(bonus)) sb.Append("\n\n<b>").Append(Loc.T("MAX")).Append(":</b> ").Append(bonus);
        }
        return sb.ToString();
    }

    /// A real Fast / Sustainable pair: two halves that level together and are listed as one. (The skills
    /// of a weapon's group also carry a 'pair' - whichever two were last drawn onto one card - but each of
    /// those is a skill of its own, with its own level, and is listed by itself.)
    public static bool IsPair(SkillUpgradeUI.SkillOption s)
    {
        return s != null && s.pair != null && s.pair.sharedLevel;
    }

    private static string JoinBonus(SkillUpgradeUI.SkillOption a, SkillUpgradeUI.SkillOption b)
    {
        bool hasA = !string.IsNullOrEmpty(a.maxBonus), hasB = !string.IsNullOrEmpty(b.maxBonus);
        if (hasA && hasB) return Loc.T(a.skillName) + ": " + Loc.T(a.maxBonus) + " / " + Loc.T(b.skillName) + ": " + Loc.T(b.maxBonus);
        return hasA ? Loc.T(a.maxBonus) : hasB ? Loc.T(b.maxBonus) : null;
    }

    private static string N(float v) => v.ToString("0.#", Inv);

    /// +20% / -15%; 'signed' false gives a plain "10%".
    /// " | 60%": the most a stat can come to, after its number (dimmer than the number).
    private static string Most(string limit)
    {
        return " <color=#8FA0A6>| " + limit + "</color>";
    }

    private static string Percent(float fraction, bool signed = true)
    {
        int p = Mathf.RoundToInt(fraction * 100f);
        if (!signed) return p + "%";
        return (p > 0 ? "+" : "") + p + "%";
    }
}
