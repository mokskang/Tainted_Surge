using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The pause screen as it is shown, built in code over a dimmed game (the
/// screen laid out in each level's scene is left switched off):
///
///   a dark window with a bright edge - the player's numbers in a column on
///   the left; on the right every skill taken as a tile with its icon and
///   its level in pips (gold once maxed), with a box under them that tells
///   what the hovered skill does (and lists the items while nothing is
///   hovered); the buttons along the bottom.
///
/// PauseMenu makes it the first time the game is paused and fills it each time.
public class PauseLook : MonoBehaviour
{
    // The canvas is 800 wide and, on a 16:9 screen, 450 high.
    private const float Width = 744f, Height = 404f, Pad = 16f;
    private const float TileW = 54f, TileH = 62f, TileStep = 57f, TileRows = 64f;
    private const int Columns = 8;

    private static readonly Color Dim = new Color(0.01f, 0.02f, 0.03f, 0.8f);
    private static readonly Color WindowColor = new Color(0.06f, 0.07f, 0.09f, 0.97f);
    private static readonly Color CardColor = new Color(1f, 1f, 1f, 0.045f);
    private static readonly Color Accent = new Color(0.55f, 1f, 0.75f);
    private static readonly Color Gold = new Color(1f, 0.8f, 0.22f);
    private static readonly Color Soft = new Color(0.72f, 0.76f, 0.78f);
    private static readonly Color TileColor = new Color(0.12f, 0.14f, 0.17f, 1f);

    private PauseMenu menu;
    /// The row of the stats' list that parts the player's own numbers from the enemies' and the pollution's (a line is drawn across it).
    public const string WorldHeading = "WORLD";
    private Image worldLine, statsBar;
    private RectTransform statsView, statsContent;
    private float statsScroll, statsHigh;
    // (both columns are given the same line height outright: Chinese characters come from another font, whose own
    //  line is taller, and the names would drift down from their numbers)
    private const string LineHeight = "<line-height=1.32em>";
    private readonly TMP_Text[] talentNames = new TMP_Text[Talents.Count];
    private readonly PauseTile[] talentHovers = new PauseTile[Talents.Count];
    private TMP_Text levelText, talentText, statNames, statValues, skillsHeading, detailTitle, detailText;
    private RectTransform grid;
    private readonly List<Tile> tiles = new List<Tile>();
    private string idleTitle = "", idleText = "";
    private bool showItems;                 // the grid shows the items owned (false: the weapon and the skills)
    private Button skillsTab, itemsTab;

    private class Tile
    {
        public GameObject root;
        public Image icon, edge;
        public Image[] pips;
        public PauseTile hover;
        public TMP_Text halves;   // "1/2" on a pair: which of its two halves is showing
    }

    // Which half of each pair is showing (the second when true); kept from one pause to the next.
    private readonly Dictionary<SkillUpgradeUI.SkillOption, bool> second = new Dictionary<SkillUpgradeUI.SkillOption, bool>();

    public static PauseLook Build(PauseMenu menu)
    {
        Canvas canvas = MenuBuilder.Canvas("PauseScreen", 150);
        var look = canvas.gameObject.AddComponent<PauseLook>();
        look.menu = menu;
        look.Make(canvas.transform);
        canvas.gameObject.SetActive(false);
        return look;
    }

    private void Make(Transform canvas)
    {
        MenuBuilder.Backdrop(canvas, Dim);

        // The window: a shadow, the body, a bright edge.
        RectTransform window = Box("Window", canvas, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, Height));
        Image shadow = Piece("Shadow", window, FlatCardArt.Panel, new Color(0f, 0f, 0f, 0.5f), 1f);
        HudBuilder.Stretch(shadow.rectTransform, -8f, -12f, -8f, -4f);
        Image body = Piece("Body", window, FlatCardArt.Panel, WindowColor, 1f);
        HudBuilder.Stretch(body.rectTransform, 0f, 0f, 0f, 0f);
        Image rim = Piece("Edge", window, FlatCardArt.Outline, new Color(1f, 1f, 1f, 0.22f), 1f);
        HudBuilder.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);

        // Heading.
        TMP_Text title = Text("Title", window, 22f, TextAlignmentOptions.TopLeft, Color.white, true);
        title.text = Loc.T("PAUSED");
        title.characterSpacing = 6f;
        Place(title.rectTransform, Pad + 2f, -12f, 300f, 28f);
        // The talents chosen for this run, beside the heading.
        talentText = Text("Talents", window, 10.5f, TextAlignmentOptions.TopLeft, Soft, false);
        talentText.enableWordWrapping = false;
        talentText.overflowMode = TextOverflowModes.Overflow;
        Place(talentText.rectTransform, Pad + 150f, -21f, 360f, 16f);
        // (each talent's name is a text of its own: under the mouse, the box below says what it does)
        for (int i = 0; i < talentNames.Length; i++)
        {
            TMP_Text name = Text("Talent" + i, window, 10.5f, TextAlignmentOptions.TopLeft, Soft, false);
            name.raycastTarget = true;
            Place(name.rectTransform, Pad + 200f + i * 90f, -21f, 90f, 16f);
            talentNames[i] = name;
            talentHovers[i] = name.gameObject.AddComponent<PauseTile>();
            name.gameObject.SetActive(false);
        }
        levelText = Text("Level", window, 12f, TextAlignmentOptions.TopRight, Soft, true);
        Place(levelText.rectTransform, Width - Pad - 400f, -19f, 400f, 18f);
        Image line = HudBuilder.CreateImage("Line", window, new Color(Accent.r, Accent.g, Accent.b, 0.7f));
        line.raycastTarget = false;
        Place(line.rectTransform, Pad, -44f, Width - Pad * 2f, 1.5f);

        // Left: the numbers.
        RectTransform stats = Card("Stats", window, Pad, -54f, 210f, 286f);
        TMP_Text statsHeading = Text("Heading", stats, 10f, TextAlignmentOptions.TopLeft, Accent, true);
        statsHeading.text = Loc.T("STATS");
        statsHeading.characterSpacing = 8f;
        Place(statsHeading.rectTransform, 10f, -8f, 150f, 14f);
        // The list is in a window of its own: longer than the window (it is, in Chinese), it is turned with the mouse's wheel.
        var view = new GameObject("StatsView", typeof(RectTransform), typeof(RectMask2D));
        view.transform.SetParent(stats, false);
        statsView = (RectTransform)view.transform;
        Place(statsView, 6f, -26f, 198f, 254f);
        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(statsView, false);
        statsContent = (RectTransform)content.transform;
        HudBuilder.Pin(statsContent, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(198f, 254f));
        statsBar = HudBuilder.CreateImage("ScrollBar", stats, new Color(1f, 1f, 1f, 0.45f));
        statsBar.raycastTarget = false;
        stats = statsContent;
        statNames = Text("Names", stats, 9.6f, TextAlignmentOptions.TopLeft, Soft, false);
        Place(statNames.rectTransform, 4f, 0f, 186f, 700f);
        statValues = Text("Values", stats, 9.6f, TextAlignmentOptions.TopRight, Color.white, false);   // (the same weight as the names: a bold face has its own line height and the two columns would drift apart)
        Place(statValues.rectTransform, 4f, 0f, 186f, 700f);
        statNames.lineSpacing = statValues.lineSpacing = 0f;   // (the list is longer now: the enemies' and the pollution's numbers stand under the player's)

        // Right: the skills, and what the hovered one does.
        float left = Pad + 210f + 14f, wide = Width - Pad - left;
        skillsHeading = Text("SkillsHeading", window, 10f, TextAlignmentOptions.TopLeft, Accent, true);
        skillsHeading.characterSpacing = 8f;
        Place(skillsHeading.rectTransform, left + 2f, -56f, wide - 170f, 14f);
        // Two pages for the grid: the skills, the items.
        var tabStyle = new MenuBuilder.Style
        {
            buttonSprite = FlatCardArt.Panel,
            buttonColor = new Color(0.14f, 0.17f, 0.2f, 1f),
            buttonHover = new Color(0.2f, 0.42f, 0.32f, 1f),
            buttonPressed = new Color(0.3f, 0.6f, 0.44f, 1f),
        };
        skillsTab = MenuBuilder.Button(window, "Skills", () => Page(false), new Vector2(78f, 18f), tabStyle);
        itemsTab = MenuBuilder.Button(window, "Items", () => Page(true), new Vector2(78f, 18f), tabStyle);
        Place((RectTransform)skillsTab.transform, left + wide - 162f, -52f, 78f, 18f);
        Place((RectTransform)itemsTab.transform, left + wide - 78f, -52f, 78f, 18f);
        foreach (Button tab in new[] { skillsTab, itemsTab })
        {
            ((Image)tab.targetGraphic).pixelsPerUnitMultiplier = 2.4f;
            var words = tab.GetComponentInChildren<TMP_Text>(true);
            if (words != null) { words.enableAutoSizing = false; words.fontSize = 9.5f; }
        }
        grid = Box("Grid", window, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, -74f), new Vector2(wide, TileRows * 3f));

        RectTransform detail = Card("Detail", window, left, -270f, wide, 70f);
        detailTitle = Text("Title", detail, 11.5f, TextAlignmentOptions.TopLeft, Color.white, true);
        Place(detailTitle.rectTransform, 10f, -5f, wide - 20f, 20f);
        detailText = Text("Text", detail, 9.5f, TextAlignmentOptions.TopLeft, Soft, false);
        detailText.enableWordWrapping = true;
        detailText.overflowMode = TextOverflowModes.Ellipsis;
        // A long description shrinks to fit the box rather than running out of it.
        detailText.enableAutoSizing = true;
        detailText.fontSizeMin = 6.5f;
        detailText.fontSizeMax = 9.5f;
        // (not cut short: a line that is taller than its box - Chinese is, in its own font - would not be drawn at all)
        detailTitle.overflowMode = TextOverflowModes.Overflow;
        Place(detailText.rectTransform, 10f, -24f, wide - 20f, 42f);

        // Bottom: the buttons.
        var style = new MenuBuilder.Style
        {
            buttonSprite = FlatCardArt.Panel,
            buttonColor = new Color(0.14f, 0.17f, 0.2f, 1f),
            buttonHover = new Color(0.2f, 0.42f, 0.32f, 1f),
            buttonPressed = new Color(0.3f, 0.6f, 0.44f, 1f),
        };
        string[] labels = { "Resume", "Restart", "Settings", menu.LeavesToMenu ? "Main Menu" : "Quit" };
        System.Action[] actions = { menu.Resume, menu.Restart, menu.OpenSettings, menu.AskQuit };
        float buttonW = (Width - Pad * 2f - 12f * 3f) / 4f;
        for (int i = 0; i < labels.Length; i++)
        {
            Button b = MenuBuilder.Button(window, labels[i], actions[i], new Vector2(buttonW, 34f), style);
            ((Image)b.targetGraphic).pixelsPerUnitMultiplier = 1.6f;
            Place((RectTransform)b.transform, Pad + i * (buttonW + 12f), -(Height - Pad - 34f), buttonW, 34f);
            // The first is the way back to the game: marked with the accent colour.
            if (i == 0)
            {
                resume = b;
                Image mark = Piece("Mark", b.transform, FlatCardArt.Outline, new Color(Accent.r, Accent.g, Accent.b, 0.75f), 1.6f);
                HudBuilder.Stretch(mark.rectTransform, 0f, 0f, 0f, 0f);
            }
        }
    }

    // ---------- showing ----------

    public void Show(string names, string values, System.Collections.Generic.IList<StatIcons.Mark> marks = null)
    {
        gameObject.SetActive(true);
        // (every name stands the same way in from the edge, with or without an icon before it)
        int worldRow = -1;
        if (marks != null)
        {
            string[] own = names.Replace("\r", "").Split('\n');
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] == WorldHeading) { worldRow = i; own[i] = "<size=45%> </size>"; }   // (a thin row: only the line across it)
                else own[i] = StatIcons.Room + Loc.T(own[i]);
            }
            names = LineHeight + string.Join("\n", own);
        }
        if (marks == null) values = LineHeight + values;
        statNames.text = names;
        // The icons are white; it is the number that tells: cyan where the stat stands better than it began, red where worse.
        if (marks != null)
        {
            string[] rows = values.Replace("\r", "").Split('\n');
            var white = new System.Collections.Generic.List<StatIcons.Mark>();
            for (int i = 0; i < marks.Count; i++)
            {
                white.Add(new StatIcons.Mark(marks[i].stat, Color.white));
                if (i < rows.Length && rows[i].Length > 0 && marks[i].colour != StatIcons.Plain)
                    rows[i] = "<color=#" + ColorUtility.ToHtmlStringRGB(marks[i].colour) + ">" + rows[i] + "</color>";
            }
            if (worldRow >= 0 && worldRow < rows.Length) rows[worldRow] = "<size=45%> </size>";   // (as thin as the names' own row there)
            values = LineHeight + string.Join("\n", rows);
            StatIcons.Place(statNames, white, 0.8f);
        }
        // A line across, over the heading of what is not the player's own.
        if (worldLine == null)
        {
            worldLine = HudBuilder.CreateImage("WorldLine", statNames.transform, new Color(1f, 1f, 1f, 0.7f));
            worldLine.raycastTarget = false;
        }
        worldLine.gameObject.SetActive(worldRow >= 0);
        if (worldRow >= 0)
        {
            statNames.ForceMeshUpdate();
            TMP_TextInfo info = statNames.textInfo;
            RectTransform rt = worldLine.rectTransform, of = statNames.rectTransform;
            rt.anchorMin = rt.anchorMax = of.pivot;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(of.rect.width, 1f);
            float y = worldRow < info.lineCount ? (info.lineInfo[worldRow].ascender + info.lineInfo[worldRow].descender) * 0.5f : 0f;
            rt.anchoredPosition = new Vector2(-of.pivot.x * of.rect.width, y);
        }
        statValues.text = values;
        var level = LevelManager.Instance;
        levelText.text = level != null && level.Level != null ? level.Level.name.ToUpper() : "";
        ShowTalents();
        FillGrid();
        statsHigh = statNames.preferredHeight + 6f;
        ScrollStats(0f);
    }

    /// Turns the stats' list by 'by' (canvas units; 0 = only puts it and its bar where they belong).
    private void ScrollStats(float by)
    {
        if (statsView == null) return;
        float window = statsView.rect.height, most = Mathf.Max(0f, statsHigh - window);
        statsScroll = Mathf.Clamp(statsScroll + by, 0f, most);
        statsContent.anchoredPosition = new Vector2(0f, statsScroll);
        statsBar.gameObject.SetActive(most > 0.5f);
        if (most <= 0.5f) return;
        float bar = window * window / statsHigh;
        Place(statsBar.rectTransform, 206f, -26f - (window - bar) * (statsScroll / most), 2f, bar);
    }

    private void LateUpdate()
    {
        if (statsView == null) return;
        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) > 0.01f && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)statsView.parent, Input.mousePosition, null)) ScrollStats(-wheel * 26f);
    }

    /// The other page of the grid.
    private void Page(bool items)
    {
        if (showItems == items) return;
        showItems = items;
        FillGrid();
    }

    /// The grid: the weapon and the skills taken, or (the Items page) the items owned.
    private void FillGrid()
    {

        var ui = FindObjectOfType<SkillUpgradeUI>();
        var taken = new List<SkillUpgradeUI.SkillOption>();
        if (ui != null && ui.AllSkills != null)
            foreach (var s in ui.AllSkills)
                if (s.level > 0 && !(PauseMenu.IsPair(s) && s.pair.sustainable == s)) taken.Add(s);   // a pair once, under its Fast half

        // The character's own weapon always has the first tile; the skills taken follow it.
        string weaponName, weaponLine, weaponNote;
        Color weaponColor;
        bool weapon = WeaponIntroCard.Describe(FindObjectOfType<PlayerCharacter>(), out weaponName, out weaponLine, out weaponNote, out weaponColor);
        int first = weapon ? 1 : 0;

        var items = ItemSystem.Instance;
        int itemCount = items != null ? items.Owned.Count : 0;
        // (the page that is open is the tab that is lit)
        LightTab(skillsTab, !showItems);
        LightTab(itemsTab, showItems);

        if (showItems)
        {
            skillsHeading.text = Loc.T("ITEMS") + "  <color=#B8C2C7>" + itemCount + "</color>";
            while (tiles.Count < itemCount) tiles.Add(MakeTile(tiles.Count));
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].root.SetActive(i < itemCount);
                if (i < itemCount) FillItem(tiles[i], items.Owned[i], items);
            }
            idleTitle = Loc.T(itemCount > 0 ? "Point at an item to see what it does" : "No items yet");
            idleText = itemCount > 0 ? "" : Loc.T("Enemies with a golden mark carry one, and chests hold one.");
        }
        else
        {
            skillsHeading.text = Loc.T("SKILLS") + "  <color=#B8C2C7>" + taken.Count + "</color>";
            while (tiles.Count < taken.Count + first) tiles.Add(MakeTile(tiles.Count));
            if (weapon) FillWeapon(tiles[0], ui, weaponName, weaponLine, weaponNote, weaponColor);
            for (int i = first; i < tiles.Count; i++)
            {
                bool used = i - first < taken.Count;
                tiles[i].root.SetActive(used);
                if (used) Fill(tiles[i], taken[i - first], ui);
            }
            idleTitle = Loc.T(taken.Count > 0 ? "Point at a skill to see what it does" : weapon ? "No skills yet - point at your weapon to read about it" : "No skills yet");
            idleText = itemCount > 0 ? Loc.T(itemCount + (itemCount == 1 ? " item" : " items") + " owned - see the Items page.") : "";
        }
        Idle();
    }

    /// A tab, lit when its page is the one open.
    private static void LightTab(Button tab, bool on)
    {
        if (tab == null) return;
        var words = tab.GetComponentInChildren<TMP_Text>(true);
        if (words != null) words.color = on ? Accent : Soft;
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private Button resume;

    /// What the first button says: "Resume", or "Back" when the screen was opened over the cards.
    public void ResumeLabel(string label)
    {
        MenuBuilder.SetLabel(resume, label);
    }

    /// The talents chosen for this run, in a row beside the heading. The mouse on one: what it gives and costs, in the box.
    private void ShowTalents()
    {
        int chosen = Mathf.Min(Talents.Chosen.Count, talentNames.Length);
        talentText.text = chosen > 0 ? "<color=#" + ColorUtility.ToHtmlStringRGB(Accent) + ">" + Loc.T("TALENTS:") + "</color>" : "";
        talentText.ForceMeshUpdate();
        float x = Pad + 150f + talentText.preferredWidth + 8f;
        for (int i = 0; i < talentNames.Length; i++)
        {
            TMP_Text name = talentNames[i];
            name.gameObject.SetActive(i < chosen);
            if (i >= chosen) continue;
            Talents.Talent talent = Talents.Chosen[i];
            name.text = (i > 0 ? "<color=#5A666B>|</color>  " : "") + Loc.T(talent.name);
            name.color = Soft;
            name.ForceMeshUpdate();
            float wide = name.preferredWidth + 10f;
            Place(name.rectTransform, x, -21f, wide, 16f);
            x += wide;

            string heading = Loc.T(talent.name) + "   <color=#8FA0A6>" + Loc.T("TALENT") + "</color>";
            var lines = new System.Text.StringBuilder();
            foreach (string g in talent.gains) lines.Append(lines.Length > 0 ? "\n" : "").Append("<color=").Append(ItemSystem.Item.GainColour).Append('>').Append(Loc.T(g)).Append("</color>");
            foreach (string l in talent.losses) lines.Append(lines.Length > 0 ? "\n" : "").Append("<color=").Append(ItemSystem.Item.LossColour).Append('>').Append(Loc.T(l)).Append("</color>");
            string text = lines.ToString();
            talentHovers[i].enter = () =>
            {
                detailTitle.text = heading;
                detailTitle.color = Accent;
                detailText.text = text;
                name.color = Color.white;
            };
            talentHovers[i].exit = () =>
            {
                name.color = Soft;
                Idle();
            };
        }
    }

    private void Idle()
    {
        detailTitle.text = idleTitle;
        detailTitle.color = Soft;
        detailText.text = idleText;
    }

    private Tile MakeTile(int index)
    {
        var tile = new Tile();
        RectTransform box = Box("Skill", grid, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2((index % Columns) * TileStep + TileW * 0.5f, -(index / Columns) * TileRows - TileH * 0.5f), new Vector2(TileW, TileH));
        tile.root = box.gameObject;

        Image back = Piece("Back", box, FlatCardArt.Panel, TileColor, 1.8f);
        back.raycastTarget = true;   // what the mouse points at
        HudBuilder.Stretch(back.rectTransform, 0f, 0f, 0f, 0f);
        // (a little light along its top, a little dark along its bottom)
        Image shine = Piece("Shine", box, FlatCardArt.Panel, new Color(1f, 1f, 1f, 0.06f), 1.8f);
        HudBuilder.StretchFraction(shine.rectTransform, 0f, 0.5f, 1f, 1f);
        tile.edge = Piece("Edge", box, FlatCardArt.Outline, Color.white, 1.8f);
        HudBuilder.Stretch(tile.edge.rectTransform, 0f, 0f, 0f, 0f);

        tile.icon = HudBuilder.CreateImage("Icon", box, Color.white);
        tile.icon.raycastTarget = false;
        tile.icon.preserveAspect = true;
        HudBuilder.Pin(tile.icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(40f, 40f));

        tile.pips = new Image[SkillUpgradeUI.MaxLevel];
        for (int i = 0; i < tile.pips.Length; i++)
        {
            tile.pips[i] = HudBuilder.CreateImage("Pip" + (i + 1), box, Color.white);
            tile.pips[i].sprite = FlatCardArt.Disc;
            tile.pips[i].raycastTarget = false;
            HudBuilder.Pin(tile.pips[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2((i - (tile.pips.Length - 1) * 0.5f) * 8f, 8f), new Vector2(5.5f, 5.5f));
        }

        tile.halves = Text("Halves", box, 7f, TextAlignmentOptions.TopRight, Soft, true);
        HudBuilder.Stretch(tile.halves.rectTransform, 0f, 0f, 4f, 2f);

        tile.hover = back.gameObject.AddComponent<PauseTile>();
        tile.hover.grows = box;
        return tile;
    }

    /// An item's tile: its picture, ringed in gold, with no levels.
    private void FillItem(Tile tile, ItemSystem.Item item, ItemSystem items)
    {
        Sprite icon = items.PictureOf(item.name);
        tile.icon.sprite = icon;
        tile.icon.enabled = icon != null;
        Color rank = ItemSystem.ColourOf(item.tier, 1.3f);   // (the developer's: one of its colours)
        Color ring = new Color(rank.r, rank.g, rank.b, 0.6f);
        tile.edge.color = ring;
        // The developer's: its ring turns through every colour, as its card does.
        tile.hover.rainbow = item.tier == ItemSystem.Tier.Developer ? tile.edge : null;
        foreach (Image pip in tile.pips) pip.color = Color.clear;
        int have = items.Count(item);
        tile.halves.text = have > 1 ? "x" + have : "";

        string heading = Loc.T(item.name) + (have > 1 ? "  x" + have : "") + "   <color=#8FA0A6>" + Loc.T("ITEM") + "</color>";
        string text = item.Lines + (item.HasCost ? "\n<i>" + item.pollutionText + "</i>" : "");
        tile.hover.enter = () =>
        {
            detailTitle.text = heading;
            detailTitle.color = rank;
            detailText.text = text;
            tile.edge.color = rank;
        };
        tile.hover.exit = () =>
        {
            tile.edge.color = ring;
            Idle();
        };
        tile.hover.click = null;
    }

    /// The first tile: the weapon the character was born with - its picture, ringed in its colour, with no levels of its own.
    private void FillWeapon(Tile tile, SkillUpgradeUI ui, string weaponName, string line, string note, Color color)
    {
        tile.root.SetActive(true);
        Sprite icon = ui != null ? ui.IconFor(weaponName) : null;
        tile.icon.sprite = icon;
        tile.icon.enabled = icon != null;
        Color ring = new Color(color.r, color.g, color.b, 0.8f);
        tile.edge.color = ring;
        foreach (Image pip in tile.pips) pip.color = Color.clear;
        tile.halves.text = "";

        string heading = Loc.T(weaponName) + "   <color=#8FA0A6>" + Loc.T("COMPANION WEAPON") + "</color>";
        string text = Loc.T(line) + "   <i>" + Loc.T(note) + "</i>";
        tile.hover.enter = () =>
        {
            detailTitle.text = heading;
            detailTitle.color = color;
            detailText.text = text;
            tile.edge.color = color;
        };
        tile.hover.exit = () =>
        {
            tile.edge.color = ring;
            Idle();
        };
        tile.hover.rainbow = null;
        tile.hover.click = null;
    }

    private void Fill(Tile tile, SkillUpgradeUI.SkillOption s, SkillUpgradeUI ui)
    {
        // A pair shows one of its two halves at a time (both would not fit, and read as one muddle):
        // clicking the tile switches to the other.
        bool pair = PauseMenu.IsPair(s);
        bool other = false;
        if (pair) second.TryGetValue(s, out other);
        SkillUpgradeUI.SkillOption shown = pair ? (other ? s.pair.sustainable : s.pair.fast) : s;

        // Its icon: the branch's once one was taken, its diamond at Lv 5, otherwise its own.
        Sprite icon = shown.chosenBranch != null ? ui.IconFor(shown.chosenBranch.branchName) : null;
        if (icon == null) icon = ui.IconFor(ui.IconNameAt(shown, shown.level));
        if (icon == null) icon = ui.IconFor(shown.skillName);
        if (icon == null && pair) icon = ui.IconFor((other ? s.pair.fast : s.pair.sustainable).skillName);
        tile.icon.sprite = icon;
        tile.icon.enabled = icon != null;

        bool maxed = s.IsMaxed;
        Color lit = maxed ? Gold : Accent;
        tile.edge.color = maxed ? new Color(Gold.r, Gold.g, Gold.b, 0.85f) : new Color(1f, 1f, 1f, 0.16f);
        for (int i = 0; i < tile.pips.Length; i++)
            tile.pips[i].color = i < s.level ? lit : new Color(1f, 1f, 1f, 0.14f);
        tile.halves.text = pair ? (other ? "2/2" : "1/2") : "";

        string heading = Loc.T(shown.skillName) + "   " + (maxed ? Loc.T("MAX") : "Lv " + s.level)
                       + (shown.chosenBranch != null ? "   >  " + Loc.T(shown.chosenBranch.branchName) : "")
                       + (pair ? "      <color=#8FA0A6>" + Loc.T("click for ") + Loc.T((other ? s.pair.fast : s.pair.sustainable).skillName) + "</color>" : "");
        string text;
        if (pair)
        {
            // This half only: what it does, and what it adds at the top level.
            text = Loc.T(shown.description);
            if (maxed && shown.chosenBranch != null) text += "   <b>" + Loc.T(shown.chosenBranch.branchName) + ":</b> " + Loc.T(shown.chosenBranch.description);
            else if (maxed && !string.IsNullOrEmpty(shown.maxBonus)) text += "   <b>" + Loc.T("MAX") + ":</b> " + Loc.T(shown.maxBonus);
        }
        else text = PauseMenu.Describe(s).Replace("\n\n", "   ").Replace("\n", "   ");

        Color normal = tile.edge.color;
        tile.hover.enter = () =>
        {
            detailTitle.text = heading;
            detailTitle.color = maxed ? Gold : Color.white;
            detailText.text = text;
            tile.edge.color = maxed ? Gold : new Color(1f, 1f, 1f, 0.7f);
        };
        tile.hover.exit = () =>
        {
            tile.edge.color = normal;
            Idle();
        };
        tile.hover.rainbow = null;
        tile.hover.click = null;
        if (pair)
            tile.hover.click = () =>
            {
                second[s] = !other;
                AudioManager.Click();
                Fill(tile, s, ui);            // the other half, on the same tile...
                tile.hover.enter();           // ... and in the box, since the mouse is on it
            };
    }

    // ---------- pieces ----------

    private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        HudBuilder.Pin(rt, anchor, pivot, position, size);
        return rt;
    }

    /// A box 'x' from the window's left edge and 'y' (negative) down from its top.
    private static void Place(RectTransform rt, float x, float y, float width, float height)
    {
        HudBuilder.Pin(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
    }

    private static RectTransform Card(string name, Transform parent, float x, float y, float width, float height)
    {
        Image card = Piece(name, parent, FlatCardArt.Panel, CardColor, 1.6f);
        Place(card.rectTransform, x, y, width, height);
        Image rim = Piece("Edge", card.transform, FlatCardArt.Outline, new Color(1f, 1f, 1f, 0.08f), 1.6f);
        HudBuilder.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);
        return card.rectTransform;
    }

    private static Image Piece(string name, Transform parent, Sprite sprite, Color color, float corners)
    {
        Image img = HudBuilder.CreateImage(name, parent, color);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = corners;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Text(string name, Transform parent, float size, TextAlignmentOptions align, Color color, bool bold)
    {
        TMP_Text t = HudBuilder.CreateText(name, parent, size, align, color);
        if (bold) t.fontStyle = FontStyles.Bold;
        t.enableWordWrapping = false;
        t.richText = true;
        return t;
    }
}

/// A skill tile of the pause screen under the mouse: tells PauseLook, and swells a little.
public class PauseTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public System.Action enter, exit, click;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (click != null) click();
    }

    public RectTransform grows;
    /// A ring to turn through every colour (a developer's item), or none.
    public Image rainbow;
    private bool over;

    public void OnPointerEnter(PointerEventData eventData)
    {
        over = true;
        if (enter != null) enter();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        over = false;
        if (exit != null) exit();
    }

    private void OnDisable()
    {
        over = false;
        if (grows != null) grows.localScale = Vector3.one;
    }

    private void Update()
    {
        if (rainbow != null)
        {
            Color c = ItemSystem.ColourOf(ItemSystem.Tier.Developer, Time.unscaledTime);
            c.a = over ? 1f : 0.75f;
            rainbow.color = c;
        }
        if (grows == null) return;
        float want = over ? 1.1f : 1f;
        grows.localScale = Vector3.one * Mathf.MoveTowards(grows.localScale.x, want, Time.unscaledDeltaTime * 1.2f);
    }
}
