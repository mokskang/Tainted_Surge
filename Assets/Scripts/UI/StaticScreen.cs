using UnityEngine;
using UnityEngine.UI;

/// A patch of television snow on a UI Image (the TVStatic material): how
/// big its specks are, how fast they change and how strong it is. Runs on
/// real time. 'flicker' makes it come and go by itself - mostly faint,
/// with sudden bursts.
public class StaticScreen : MonoBehaviour
{
    [Tooltip("Specks from the top of the picture to the bottom (more = finer snow).")]
    public float cells = 180f;
    [Tooltip("How many times a second the snow reshuffles.")]
    public float speed = 24f;
    [Range(0f, 1f)] public float strength = 1f;
    [Tooltip("Comes and goes by itself: faint most of the time (the first number), bursting up to the second every few seconds.")]
    public bool flicker;
    public Vector2 flickerStrength = new Vector2(0.07f, 0.75f);
    public Vector2 burstEvery = new Vector2(1.2f, 4.5f);

    private Image image;
    private Material material;
    private float offset, nextBurst, burstLeft, burstPeak;

    /// Snow over the whole of 'parent' (which never takes clicks).
    public static StaticScreen Cover(Transform parent, float cells, float speed)
    {
        Image image = HudBuilder.CreateImage("Snow", parent, Color.white);
        HudBuilder.Stretch(image.rectTransform, 0f, 0f, 0f, 0f);
        return On(image, cells, speed);
    }

    /// Turns 'image' into snow.
    public static StaticScreen On(Image image, float cells, float speed)
    {
        var snow = image.gameObject.AddComponent<StaticScreen>();
        snow.cells = cells;
        snow.speed = speed;
        snow.Setup(image);
        return snow;
    }

    private void Setup(Image target)
    {
        image = target;
        image.sprite = null;
        Material source = Resources.Load<Material>("TVStatic");
        if (source != null)
        {
            material = new Material(source);
            image.material = material;
        }
        offset = Random.Range(0f, 50f);   // no two patches show the same snow
        nextBurst = Random.Range(0.3f, burstEvery.x);
        Apply();
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    private void Update()
    {
        if (flicker)
        {
            float dt = Time.unscaledDeltaTime;
            if (burstLeft > 0f)
            {
                burstLeft -= dt;
                // A burst stutters rather than glows.
                strength = Random.value < 0.25f ? flickerStrength.x : burstPeak * Random.Range(0.6f, 1f);
                if (burstLeft <= 0f) strength = flickerStrength.x;
            }
            else
            {
                strength = flickerStrength.x;
                nextBurst -= dt;
                if (nextBurst <= 0f)
                {
                    nextBurst = Random.Range(burstEvery.x, burstEvery.y);
                    burstLeft = Random.Range(0.08f, 0.4f);
                    burstPeak = Random.Range(flickerStrength.y * 0.5f, flickerStrength.y);
                    AudioManager.Play("Glitch", 0.35f, 0.2f);
                }
            }
        }
        Apply();
    }

    private void Apply()
    {
        if (image == null) return;
        Color c = image.color;
        c.a = strength;
        image.color = c;
        if (material == null) return;
        Rect r = image.rectTransform.rect;
        material.SetFloat("_Cells", cells);
        material.SetFloat("_Speed", speed);
        material.SetFloat("_Aspect", r.height > 0f ? r.width / r.height : 1.78f);
        material.SetFloat("_Clock", Time.unscaledTime % 1000f + offset);
    }
}
