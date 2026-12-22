using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Shows the Guardian Drone's state on the screen, once the skill is picked: a ring that fills as the next drone
/// is built (green when the store is full), the skill's own icon inside it, and stored / max ("2/4") beside it.
///
/// It makes its own picture, on a canvas of its own over the level's screens, and keeps it just under the mission
/// panel on the left (in the middle of the left edge when there is no such panel).
///
/// The one that does the showing is made by the skill itself (PlayerDrones -> Ensure), on an object of its own:
/// the one put on a canvas in the scenes by hand cannot be counted on (that canvas is switched off in three of
/// the four levels), so it only gives its colours and keeps the picture laid out with it ('display') put away.
public class DroneHUD : MonoBehaviour
{
    [Tooltip("Optional: found on the Player when the skill is picked if left empty.")]
    public PlayerDrones drones;
    [Tooltip("The drone UI laid out in the scene before this made its own: kept switched off.")]
    public GameObject display;
    [Tooltip("(Of the old UI. Its sprite is not used.)")]
    public Image progressRing;
    [Tooltip("(Of the old UI.)")]
    public TMP_Text countText;
    [Tooltip("Ring colour while building, and once the store is full.")]
    public Color buildingColor = Color.white;
    public Color fullColor = new Color(0.4f, 1f, 0.6f);

    private const string SkillName = "Guardian Drone";

    private static DroneHUD made;
    private bool mine;   // the one made by Ensure: it shows; one left in a scene does not

    /// Called by the skill while it is owned: makes the HUD if this level has none yet.
    public static void Ensure(PlayerDrones owner)
    {
        if (made != null) return;
        var go = new GameObject("DroneHUD");
        made = go.AddComponent<DroneHUD>();
        made.mine = true;
        made.drones = owner;
        // (the colours set on the one in the scene, wherever it is - on an object switched off, too)
        foreach (DroneHUD old in FindObjectsOfType<DroneHUD>(true))
            if (old != made) { made.buildingColor = old.buildingColor; made.fullColor = old.fullColor; break; }
    }

    private const float Size = 52f, Inner = 40f, IconSize = 30f, Gap = 8f;

    private RectTransform root;
    private Image ring, icon;
    private TMP_Text count;
    private LevelHUD hud;
    private SkillUpgradeUI skills;
    private int shownStored = -1;
    private int shownMax = -1;

    private void Build()
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "DroneCanvas", 7);   // (over the level's own screens: 6)
        Vector2 mid = new Vector2(0.5f, 0.5f);

        root = new GameObject("Drone", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        HudBuilder.Pin(root, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(20f, Size * 0.5f), new Vector2(Size, Size));

        Image track = HudBuilder.CreateImage("Track", root, new Color(0f, 0f, 0f, 0.6f));
        track.sprite = FlatCardArt.Disc;
        HudBuilder.Stretch(track.rectTransform, 0f, 0f, 0f, 0f);

        ring = HudBuilder.CreateImage("Ring", root, buildingColor);
        ring.sprite = FlatCardArt.Disc;
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = true;
        ring.fillAmount = 0f;
        HudBuilder.Stretch(ring.rectTransform, 0f, 0f, 0f, 0f);

        Image inner = HudBuilder.CreateImage("Inner", root, new Color(0.06f, 0.08f, 0.09f, 1f));
        inner.sprite = FlatCardArt.Disc;
        HudBuilder.Pin(inner.rectTransform, mid, mid, Vector2.zero, new Vector2(Inner, Inner));

        icon = HudBuilder.CreateImage("Icon", root, Color.white);
        icon.preserveAspect = true;
        HudBuilder.Pin(icon.rectTransform, mid, mid, Vector2.zero, new Vector2(IconSize, IconSize));
        icon.enabled = false;

        count = HudBuilder.CreateText("Count", root, 13f, TextAlignmentOptions.Left, Color.white);
        count.fontStyle = FontStyles.Bold;
        count.enableWordWrapping = false;
        HudBuilder.Pin(count.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(60f, 20f));
    }

    private void Update()
    {
        if (display != null && display.activeSelf) display.SetActive(false);   // (the old one)
        if (!mine) return;

        if (drones == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) drones = player.GetComponent<PlayerDrones>();
        }

        // (a fusion that takes the drones into another skill switches them off: nothing is built any more)
        bool active = drones != null && drones.level > 0 && drones.enabled;
        if (!active)
        {
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            return;
        }
        if (root == null) Build();
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

        // The skill's own icon, as on its card.
        if (!icon.enabled)
        {
            if (skills == null) skills = FindObjectOfType<SkillUpgradeUI>();
            Sprite logo = skills != null ? skills.IconFor(SkillName) : null;
            if (logo != null) { icon.sprite = logo; icon.enabled = true; }
        }

        // Just under the mission panel, at its left edge.
        if (hud == null) hud = FindObjectOfType<LevelHUD>();
        RectTransform tracker = hud != null ? hud.Tracker : null;
        if (tracker != null && tracker.gameObject.activeInHierarchy)
        {
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(tracker.anchoredPosition.x, tracker.anchoredPosition.y - tracker.sizeDelta.y - Gap);
        }
        else
        {
            root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
            root.anchoredPosition = new Vector2(20f, Size * 0.5f);
        }

        bool full = drones.Stored >= drones.MaxStored;
        ring.fillAmount = full ? 1f : drones.BuildProgress;
        ring.color = full ? fullColor : buildingColor;

        // Only rebuild the text when the numbers change.
        if (drones.Stored != shownStored || drones.MaxStored != shownMax)
        {
            shownStored = drones.Stored;
            shownMax = drones.MaxStored;
            count.text = shownStored + "/" + shownMax;
        }
    }
}
