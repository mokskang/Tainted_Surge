using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// DUDU pointing something on the screen out: the guide leaves the player's side, drifts over the screen to a
/// piece of the HUD (the line it is saying, the mission list, the pollution meters, the skill cards), waits
/// beside it for a while - never quite still - then drifts on to the next, and at the end goes back to the
/// player. That is how a new player learns that the white light beside them is the one talking.
///
/// The guide itself is a ball in the level, behind every panel; what flies over the screen is its likeness - a
/// dot of light with a fading tail on a canvas of its own, above the rest - while the ball is out of sight.
/// It runs on real time, so it also moves while the skill cards hold the game still.
public class GuideTour : MonoBehaviour
{
    private const int Ghosts = 12;

    private GuideSpirit guide;
    private Image core, halo;
    private readonly Image[] ghosts = new Image[Ghosts];
    private readonly List<Vector2> past = new List<Vector2>();
    private Vector2 at, speed, beside;
    private float unit, leaving = -1f;
    private bool placed;

    /// The guide's likeness comes out of the guide, ready to be sent somewhere with Go.
    public static GuideTour Begin(GuideSpirit guide)
    {
        if (guide == null) return null;
        Canvas canvas = HudBuilder.CreateCanvas(null, "GuideTour", 400);
        var tour = canvas.gameObject.AddComponent<GuideTour>();
        tour.guide = guide;
        tour.unit = Screen.width / HudBuilder.ReferenceResolution.x;   // one canvas unit, in pixels
        Color colour = Color.white;   // (as the ball is: white, though the light it casts is blue)
        for (int i = Ghosts - 1; i >= 0; i--)
        {
            float k = 1f - i / (float)Ghosts;
            tour.ghosts[i] = Dot(canvas.transform, Mathf.Lerp(6f, 20f, k), new Color(colour.r, colour.g, colour.b, 0.45f * k * k));
        }
        tour.halo = Dot(canvas.transform, 46f, new Color(colour.r, colour.g, colour.b, 0.55f));
        tour.core = Dot(canvas.transform, 20f, Color.white);
        tour.at = tour.beside = OnScreen(guide);
        guide.Show(false);
        return tour;
    }

    /// Drifts over to 'targets' (one box drawn round all of them) and waits beside it. False if none is on the screen.
    public bool Go(params RectTransform[] targets)
    {
        Rect box;
        if (!Box(targets, out box)) return false;
        float gap = 26f * unit;
        float off = (Screen.width * 0.5f - box.center.x) / Screen.width;
        if (Mathf.Abs(off) > 0.2f)
            // A panel at the side of the screen: beside it, on the side the middle of the screen is.
            beside = new Vector2(off > 0f ? box.xMax + gap : box.xMin - gap, box.center.y);
        else
        {
            // One in the middle: over it (under it, if it is at the top); by a long bar's left end, where its words begin.
            float x = box.width > Screen.width * 0.6f && box.height < Screen.height * 0.25f ? box.xMin + box.width * 0.2f : box.center.x;
            bool low = box.center.y < Screen.height * 0.6f;
            beside = new Vector2(x, low ? box.yMax + gap : box.yMin - gap);
        }
        beside.x = Mathf.Clamp(beside.x, gap, Screen.width - gap);
        beside.y = Mathf.Clamp(beside.y, gap, Screen.height - gap);
        placed = true;
        return true;
    }

    /// Goes back to the guide and is gone.
    public void End()
    {
        if (leaving < 0f) leaving = 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (guide == null) { Destroy(gameObject); return; }

        Vector2 want;
        if (leaving >= 0f)
        {
            leaving += dt;
            want = OnScreen(guide);
            if (leaving > 1.6f || Vector2.Distance(at, want) < 10f * unit) { Destroy(gameObject); return; }
        }
        else
        {
            // Never quite still: a slow wander about its place.
            float t = Time.unscaledTime;
            Vector2 wander = placed ? new Vector2(Mathf.Sin(t * 1.3f) * 9f + Mathf.Sin(t * 2.9f) * 3f, Mathf.Sin(t * 1.9f + 1f) * 7f) * unit : Vector2.zero;
            want = (placed ? beside : OnScreen(guide)) + wander;
        }
        at = Vector2.SmoothDamp(at, want, ref speed, leaving >= 0f ? 0.22f : 0.4f, Mathf.Infinity, dt);

        past.Insert(0, at);
        if (past.Count > Ghosts * 2 + 2) past.RemoveAt(past.Count - 1);
        Put(core, at, 1f);
        Put(halo, at, 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f));
        for (int i = 0; i < Ghosts; i++) Put(ghosts[i], past[Mathf.Min(past.Count - 1, (i + 1) * 2)], 1f);
    }

    private void OnDestroy()
    {
        if (guide != null) guide.Show(true);
    }

    private void Put(Image image, Vector2 pixels, float scale)
    {
        image.rectTransform.anchoredPosition = pixels / unit;
        image.rectTransform.localScale = Vector3.one * scale;
    }

    private static Image Dot(Transform canvas, float size, Color colour)
    {
        Image image = HudBuilder.CreateImage("Dot", canvas, colour);
        image.sprite = UiSprites.Get.guideGlow;
        image.raycastTarget = false;
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return image;
    }

    /// Where the guide's ball is on the screen (the middle of the right half if it is behind the camera).
    private static Vector2 OnScreen(GuideSpirit guide)
    {
        Camera cam = Camera.main;
        if (cam != null && guide != null)
        {
            Vector3 p = cam.WorldToScreenPoint(guide.transform.position);
            if (p.z > 0f) return new Vector2(Mathf.Clamp(p.x, 0f, Screen.width), Mathf.Clamp(p.y, 0f, Screen.height));
        }
        return new Vector2(Screen.width * 0.6f, Screen.height * 0.55f);
    }

    /// The box round every one of 'targets' that is on the screen, in pixels.
    private static bool Box(RectTransform[] targets, out Rect box)
    {
        box = new Rect();
        bool any = false;
        var corners = new Vector3[4];
        if (targets == null) return false;
        foreach (RectTransform target in targets)
        {
            if (target == null || !target.gameObject.activeInHierarchy) continue;
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            target.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corner);
                if (!any) { box = new Rect(p, Vector2.zero); any = true; }
                else
                {
                    box.xMin = Mathf.Min(box.xMin, p.x); box.xMax = Mathf.Max(box.xMax, p.x);
                    box.yMin = Mathf.Min(box.yMin, p.y); box.yMax = Mathf.Max(box.yMax, p.y);
                }
            }
        }
        return any && box.width > 1f && box.height > 1f;
    }
}
