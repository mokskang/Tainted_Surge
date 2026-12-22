using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The stage page of the main menu, as a screen of its own: it covers the
/// menu and shows one card per stage side by side - a cover picture, the
/// stage's number, name and a line about it. A card swells a little under
/// the mouse; clicking it starts the stage. A stage whose scene is not in
/// Build Settings is shown locked.
///
/// The cards are built by this script from the Stages list. A cover is
/// the picture set on the stage, or else an image file named after the
/// stage's scene in a Resources/Covers folder (e.g.
/// Assets/Resources/Covers/Stage1-City.png - any ordinary image, no
/// import settings needed). Without either the card shows its colour and
/// a big number.
public class StageSelect : MonoBehaviour
{
    [System.Serializable]
    public class Stage
    {
        public string title;
        [Tooltip("The scene this card loads (it must be in Build Settings).")]
        public string sceneName;
        [TextArea] public string blurb;
        [Tooltip("The cover picture. Empty: Resources/Covers/<scene name>.")]
        public Texture cover;
        [Tooltip("The card's colour: its frame under the mouse, and the cover's stand-in.")]
        public Color tint = new Color(0.3f, 0.6f, 0.5f);
    }

    public Stage[] stages;
    public string heading = "SELECT STAGE";
    [Tooltip("What covers the menu behind the cards.")]
    public Color backdrop = new Color(0.03f, 0.05f, 0.05f, 0.93f);
    [Tooltip("Where the row of cards sits on the screen (0-1 from the left / bottom).")]
    public Vector2 rowMin = new Vector2(0.05f, 0.2f), rowMax = new Vector2(0.95f, 0.8f);
    public float spacing = 12f;
    [Tooltip("How much a card swells under the mouse.")]
    public float hoverScale = 1.05f;
    [Tooltip("Objects of the old stage page that this screen replaces; they are hidden.")]
    public string[] hideChildren = { "ButtonColumn" };

    private bool built;
    private TMP_Text playingAs;
    private MainMenu menu;

    private void OnEnable()
    {
        if (!built) Build();
        if (playingAs != null && menu != null)
        {
            string who = menu.characterSelect != null && menu.characterSelect.characters != null && menu.Character < menu.characterSelect.characters.Length
                ? menu.characterSelect.characters[menu.Character].name
                : (menu.characters != null && menu.Character < menu.characters.Length ? menu.characters[menu.Character] : "");
            Loc.Set(playingAs, who != "" ? "Playing as  <b>" + who + "</b>" : "");
        }
    }

    private void Build()
    {
        built = true;
        menu = FindObjectOfType<MainMenu>();
        MenuBuilder.Style style = MenuBuilder.DefaultStyle;

        foreach (string hide in hideChildren)
        {
            Transform old = transform.Find(hide);
            if (old != null) old.gameObject.SetActive(false);
        }

        MenuBuilder.Backdrop(transform, backdrop).transform.SetAsFirstSibling();

        TMP_Text title = HudBuilder.CreateText("Heading", transform, 26f, TextAlignmentOptions.Center, style.accent);
        Loc.Set(title, heading);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 8f;
        HudBuilder.StretchFraction(title.rectTransform, 0.1f, rowMax.y + 0.07f, 0.9f, rowMax.y + 0.16f);

        playingAs = HudBuilder.CreateText("PlayingAs", transform, 12f, TextAlignmentOptions.Center, new Color(0.8f, 0.85f, 0.83f));
        HudBuilder.StretchFraction(playingAs.rectTransform, 0.1f, rowMax.y + 0.015f, 0.9f, rowMax.y + 0.07f);

        // The row of cards: all the same size, sharing the width.
        var row = new GameObject("Cards", typeof(RectTransform));
        row.transform.SetParent(transform, false);
        HudBuilder.StretchFraction((RectTransform)row.transform, rowMin.x, rowMin.y, rowMax.x, rowMax.y);
        // JIM broke the menu: there is nothing left to choose - one stage, his, in the middle (and nothing here holds still).
        bool brokenMenu = FourthWall.MenuBroken && stages != null && stages.Length > 0;
        if (brokenMenu)
        {
            float mid = (rowMin.x + rowMax.x) * 0.5f, half = (rowMax.x - rowMin.x) / Mathf.Max(1, stages.Length) * 0.5f;
            HudBuilder.StretchFraction((RectTransform)row.transform, mid - half, rowMin.y, mid + half, rowMax.y);
            title.gameObject.AddComponent<GlitchText>().junk = 0.2f;
        }
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = true; layout.childControlHeight = true;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;

        for (int i = 0; stages != null && i < stages.Length; i++)
            if (!brokenMenu || i == stages.Length - 1) Card(row.transform, stages[i], i + 1, style);

        Button back = MenuBuilder.Button(transform, "Back", () => { if (menu != null) menu.BackFromStages(); }, new Vector2(150f, 34f), style);
        var backRect = (RectTransform)back.transform;
        HudBuilder.Pin(backRect, new Vector2(0.5f, rowMin.y * 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 34f));
    }

    private void Card(Transform row, Stage stage, int number, MenuBuilder.Style style)
    {
        bool ready = Application.CanStreamedLevelBeLoaded(stage.sceneName);

        // The frame: what swells and lights up, and what is clicked.
        Image frame = HudBuilder.CreateImage(stage.sceneName + "Card", row, new Color(0.09f, 0.12f, 0.11f, 0.98f));
        frame.raycastTarget = true;
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = frame;
        button.transition = Selectable.Transition.None;
        button.interactable = ready;
        button.onClick.AddListener(AudioManager.Click);
        string scene = stage.sceneName;
        button.onClick.AddListener(() => { if (menu != null) menu.StartStage(scene); });

        // The cover: the picture cut to fill its box, or the card's colour and a big number.
        Texture picture = stage.cover != null ? stage.cover : Resources.Load<Texture>("Covers/" + stage.sceneName);
        var coverBox = new GameObject("Cover", typeof(RectTransform));
        coverBox.transform.SetParent(frame.transform, false);
        var coverRect = (RectTransform)coverBox.transform;
        HudBuilder.StretchFraction(coverRect, 0.035f, 0.36f, 0.965f, 0.975f);
        if (FourthWall.MenuBroken)
        {
            // JIM broke the menu: every cover is snow - coarser and slower than the snow over the menu, and no two alike.
            var broken = coverBox.AddComponent<Image>();
            broken.raycastTarget = false;
            StaticScreen.On(broken, Random.Range(46f, 70f), Random.Range(9f, 14f));
        }
        else if (picture != null)
        {
            var raw = coverBox.AddComponent<RawImage>();
            raw.texture = picture;
            raw.raycastTarget = false;
            coverBox.AddComponent<CoverFit>();
        }
        else
        {
            var flat = coverBox.AddComponent<Image>();
            flat.color = Color.Lerp(stage.tint, Color.black, 0.45f);
            flat.raycastTarget = false;
            TMP_Text big = HudBuilder.CreateText("Number", coverBox.transform, 90f, TextAlignmentOptions.Center, Color.Lerp(stage.tint, Color.white, 0.35f));
            big.text = number.ToString();
            big.fontStyle = FontStyles.Bold;
            big.enableAutoSizing = true; big.fontSizeMin = 20f; big.fontSizeMax = 140f;
            HudBuilder.Stretch(big.rectTransform, 6f, 6f, 6f, 6f);
        }

        TMP_Text label = Line(frame.transform, "Label", "STAGE " + number, 10f, Color.Lerp(stage.tint, Color.white, 0.4f), 0.25f, 0.33f);
        label.characterSpacing = 6f;
        TMP_Text name = Line(frame.transform, "Title", stage.title, 16f, Color.white, 0.15f, 0.26f);
        name.fontStyle = FontStyles.Bold;
        TMP_Text blurb = Line(frame.transform, "Blurb", stage.blurb, 9f, new Color(0.72f, 0.76f, 0.74f), 0.025f, 0.15f);
        blurb.enableWordWrapping = true;
        blurb.alignment = TextAlignmentOptions.TopLeft;
        if (FourthWall.MenuBroken)
        {
            // Its name jumps about and breaks up; so, less wildly, do the lines round it.
            name.enableAutoSizing = false;
            name.overflowMode = TextOverflowModes.Overflow;
            name.gameObject.AddComponent<GlitchText>();
            var small = label.gameObject.AddComponent<GlitchText>();
            small.jump = 2f; small.junk = 0.5f;
            Loc.Set(blurb, "");
        }

        if (!ready)
        {
            Image dim = HudBuilder.CreateImage("Locked", frame.transform, new Color(0f, 0f, 0f, 0.7f));
            HudBuilder.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);
            TMP_Text locked = HudBuilder.CreateText("LockedText", dim.transform, 14f, TextAlignmentOptions.Center, new Color(0.8f, 0.8f, 0.8f));
            Loc.Set(locked, "LOCKED");
            locked.characterSpacing = 8f;
            HudBuilder.Stretch(locked.rectTransform, 0f, 0f, 0f, 0f);
            return;
        }

        var hover = frame.gameObject.AddComponent<CardHover>();
        hover.frame = frame;
        hover.rest = frame.color;
        hover.lit = Color.Lerp(frame.color, stage.tint, 0.55f);
        hover.scale = hoverScale;
    }

    private static TMP_Text Line(Transform card, string name, string text, float size, Color color, float yMin, float yMax)
    {
        TMP_Text t = HudBuilder.CreateText(name, card, size, TextAlignmentOptions.Left, color);
        Loc.Set(t, text);
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Ellipsis;
        // Cards get narrow on a small window: the words shrink before they are cut.
        t.enableAutoSizing = true; t.fontSizeMin = 5f; t.fontSizeMax = size;
        HudBuilder.StretchFraction(t.rectTransform, 0.06f, yMin, 0.94f, yMax);
        return t;
    }
}

/// A stage card under the mouse: a little bigger, its frame in its colour.
public class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image frame;
    public Color rest, lit;
    public float scale = 1.05f;

    private bool over;
    private float k;

    public void OnPointerEnter(PointerEventData e) { over = true; }
    public void OnPointerExit(PointerEventData e) { over = false; }
    private void OnDisable() { over = false; k = 0f; Show(); }

    private void Update()
    {
        float to = over ? 1f : 0f;
        if (Mathf.Approximately(k, to)) return;
        k = Mathf.MoveTowards(k, to, Time.unscaledDeltaTime * 8f);
        Show();
    }

    private void Show()
    {
        float eased = k * k * (3f - 2f * k);
        transform.localScale = Vector3.one * Mathf.Lerp(1f, scale, eased);
        if (frame != null) frame.color = Color.Lerp(rest, lit, eased);
    }
}

/// Shows a picture so that it fills its box without being squashed: what
/// doesn't fit (the sides of a wide picture, the top and bottom of a tall
/// one) is cut off evenly.
[RequireComponent(typeof(RawImage))]
public class CoverFit : MonoBehaviour
{
    private RawImage image;
    private Vector2 fitted;

    private void LateUpdate()
    {
        if (image == null) image = GetComponent<RawImage>();
        if (image.texture == null) return;
        Vector2 box = ((RectTransform)transform).rect.size;
        if (box == fitted || box.x <= 0f || box.y <= 0f) return;
        fitted = box;

        float want = box.x / box.y, have = (float)image.texture.width / image.texture.height;
        if (have > want) { float w = want / have; image.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f); }
        else { float h = have / want; image.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h); }
    }
}
