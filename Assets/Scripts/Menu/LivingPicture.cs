using UnityEngine;
using UnityEngine.UI;

/// Gives a still picture (the menu's cover) a little life: the parts
/// listed here - characters, weapons, monsters - breathe or drift, each
/// in its own time, while the rest of the picture stays still. It goes on
/// the Image showing the picture. See the LivingPicture shader for how.
///
/// A part is an oval drawn round the thing, in pixels of the picture
/// (measured from its top left, as an image editor shows them; Picture
/// Size says how big the picture was when they were measured). Tick Show
/// Ovals to see them over the picture while placing them.
[RequireComponent(typeof(Graphic))]
public class LivingPicture : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public string name;
        [Tooltip("The middle of the oval, in pixels from the picture's top left.")]
        public Vector2 centre;
        [Tooltip("Half the oval's width and height, in pixels. A little bigger than the thing itself.")]
        public Vector2 halfSize;
        [Tooltip("How much it swells as it breathes (0.02 = 2%). It swells upwards from the bottom of its oval.")]
        public float breathe = 0.02f;
        [Tooltip("How far it drifts up and down, in pixels (for things that float, like the weapons).")]
        public float drift;
        [Tooltip("Seconds for one breath.")]
        public float seconds = 3f;
        [Tooltip("Where in its breath it starts (0-1), so the parts are not all in step.")]
        [Range(0f, 1f)] public float start;
    }

    [Tooltip("The size of the picture the parts were measured on.")]
    public Vector2 pictureSize = new Vector2(1672f, 941f);
    [Tooltip("Everything at once: 0 = still, 1 = as set on each part.")]
    public float strength = 1f;
    public Part[] parts;

    private const int Most = 24;
    private Material look;
    private readonly Vector4[] ovals = new Vector4[Most], feet = new Vector4[Most], beats = new Vector4[Most];

    private void OnEnable()
    {
        var graphic = GetComponent<Graphic>();
        Material made = Resources.Load<Material>("LivingPicture");
        if (made == null) { enabled = false; return; }
        look = new Material(made);
        graphic.material = look;
    }

    private void OnDisable()
    {
        var graphic = GetComponent<Graphic>();
        if (graphic != null) graphic.material = null;
        if (look != null) Destroy(look);
    }

    private void Update()
    {
        if (look == null) return;
        int n = parts != null ? Mathf.Min(parts.Length, Most) : 0;
        float w = Mathf.Max(1f, pictureSize.x), h = Mathf.Max(1f, pictureSize.y);
        for (int i = 0; i < n; i++)
        {
            Part p = parts[i];
            // Pixels from the top left -> 0-1 from the bottom left.
            float cx = p.centre.x / w, cy = 1f - p.centre.y / h, rx = Mathf.Max(0.001f, p.halfSize.x / w), ry = Mathf.Max(0.001f, p.halfSize.y / h);
            ovals[i] = new Vector4(cx, cy, rx, ry);
            feet[i] = new Vector4(cx, cy - ry * 0.9f, p.breathe * strength, p.drift / h * strength);
            beats[i] = new Vector4(Mathf.PI * 2f / Mathf.Max(0.2f, p.seconds), p.start * Mathf.PI * 2f, 0.25f, 0f);
        }
        look.SetInt("_Parts", n);
        look.SetVectorArray("_Ovals", ovals);
        look.SetVectorArray("_Feet", feet);
        look.SetVectorArray("_Beats", beats);
        look.SetFloat("_Clock", Time.unscaledTime);
    }
}
