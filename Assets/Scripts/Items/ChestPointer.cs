using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Where the nearest chest stands: while it is off the screen, a pale gold arrow at the screen's edge on the side
/// it lies on, with how far off it is - a chest appears a long way from the player, and this is how it is found.
/// (Nearer in than the mission's own arrow - ObjectivePointer - and paler, so the two are not taken for each other.)
public class ChestPointer : MonoBehaviour
{
    public Color color = new Color(1f, 0.93f, 0.62f);
    [Tooltip("The arrow's length, and how far in from the screen's edge it stays, in the HUD's units (the screen is 800 of them wide).")]
    public float size = 30f;
    public float margin = 96f;

    private static ChestPointer instance;
    private Canvas canvas;
    private RectTransform arrow;
    private Image image;
    private TMP_Text label;
    private Transform player;
    private int shownMetres = -1;

    public static void EnsureExists()
    {
        if (instance != null) return;
        instance = new GameObject("ChestPointer").AddComponent<ChestPointer>();
    }

    private void Update()
    {
        Camera cam = Camera.main;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        // The nearest chest still standing.
        ItemChest goal = null;
        float best = float.MaxValue;
        var story = StoryDirector.Instance;
        if (cam != null && player != null && Time.timeScale > 0f && !EndingSequence.Active && !(story != null && story.InCutscene))
            foreach (ItemChest chest in ItemChest.All)
            {
                if (chest == null) continue;
                float d = (chest.transform.position - player.position).sqrMagnitude;
                if (d < best) { best = d; goal = chest; }
            }

        Vector2 way = Vector2.right;
        if (goal != null)
        {
            Vector3 v = cam.WorldToViewportPoint(goal.transform.position);
            way = new Vector2((v.x - 0.5f) * cam.pixelWidth, (v.y - 0.5f) * cam.pixelHeight);
            if (v.z < 0f) way = -way;   // (behind the camera the picture is mirrored)
            bool inSight = v.z > 0f && v.x > 0.06f && v.x < 0.94f && v.y > 0.08f && v.y < 0.92f;
            if (inSight || way.sqrMagnitude < 1f) goal = null;   // (seen: its beam shows the rest of the way)
        }

        if (goal == null)
        {
            if (canvas != null && canvas.enabled) canvas.enabled = false;
            return;
        }
        if (canvas == null)
        {
            canvas = HudBuilder.CreateCanvas(transform, "ChestEdgeArrow", 4);   // under the game's own screens
            image = HudBuilder.CreateImage("Arrow", canvas.transform, color);
            image.sprite = UiSprites.Get.objectiveArrow;
            arrow = image.rectTransform;
            arrow.anchorMin = arrow.anchorMax = arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = new Vector2(size, size);
            label = HudBuilder.CreateText("Far", canvas.transform, 9f, TextAlignmentOptions.Center, color);
            HudBuilder.Pin(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 14f));
            label.characterSpacing = 3f;
            label.fontStyle = FontStyles.Bold;
        }
        canvas.enabled = true;

        // On the line from the middle of the screen toward the chest, where it meets the screen's edge (less the margin).
        Vector2 screen = ((RectTransform)canvas.transform).rect.size;
        Vector2 dir = way.normalized;
        float halfX = Mathf.Max(10f, screen.x * 0.5f - margin), halfY = Mathf.Max(10f, screen.y * 0.5f - margin);
        float reach = Mathf.Min(Mathf.Abs(dir.x) > 0.0001f ? halfX / Mathf.Abs(dir.x) : float.MaxValue,
                                Mathf.Abs(dir.y) > 0.0001f ? halfY / Mathf.Abs(dir.y) : float.MaxValue);
        float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
        arrow.anchoredPosition = dir * (reach - 6f * (1f - breathe));
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        Color c = color;
        c.a = 0.7f + 0.3f * breathe;
        image.color = c;

        // How far off it is, just inside the arrow.
        label.rectTransform.anchoredPosition = dir * (reach - size * 0.5f - 16f);
        int metres = Mathf.RoundToInt(Mathf.Sqrt(best));
        if (metres != shownMetres)
        {
            shownMetres = metres;
            label.text = Loc.T("CHEST  " + metres + " m");
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
