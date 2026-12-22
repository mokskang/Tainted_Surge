using UnityEngine;

/// Colours a white crystal model, makes it glow a little, and keeps its
/// colour drifting: it slides to a neighbouring hue and back, round and
/// round (purple between blue-violet and magenta, yellow-green between
/// yellow and green). It never brightens toward white - only the hue
/// moves. Every crystal runs on its own time.
///
/// In the Editor (not playing) the colour is only previewed on the model;
/// in Play each crystal gets its own copy of the material, so it can glow
/// (emission) and still fade when it stands between the camera and the
/// player.
[ExecuteAlways]
public class CrystalGlow : MonoBehaviour
{
    public Color color = new Color(0.62f, 0.3f, 1f);
    [Tooltip("How strongly it glows in its own colour (0 = not at all). Keep it low or the crystal washes out toward white.")]
    [Range(0f, 2f)] public float glow = 0.35f;

    [Header("Colour drift")]
    [Tooltip("How far the hue swings either side of the colour (0.05 = a neighbouring colour, 0.5 = the opposite one).")]
    [Range(0f, 0.5f)] public float hueSwing = 0.05f;
    [Tooltip("Seconds for one full swing there and back (each crystal picks its own between the two).")]
    public Vector2 cycleSeconds = new Vector2(3f, 6f);

    private Renderer[] renderers;
    private Material[] materials;       // Play: this crystal's own copies
    private MaterialPropertyBlock preview;
    private float period = 4f;
    private float offset;

    private void OnEnable()
    {
        renderers = GetComponentsInChildren<Renderer>(true);

        if (!Application.isPlaying)
        {
            Preview();
            return;
        }

        // Play: no preview block (it would stop the model fading), own materials instead.
        var list = new System.Collections.Generic.List<Material>();
        foreach (Renderer r in renderers)
        {
            r.SetPropertyBlock(null);
            foreach (Material m in r.materials)
            {
                m.EnableKeyword("_EMISSION");
                list.Add(m);
            }
        }
        materials = list.ToArray();
        period = Mathf.Max(0.2f, Random.Range(Mathf.Min(cycleSeconds.x, cycleSeconds.y), Mathf.Max(cycleSeconds.x, cycleSeconds.y)));
        offset = Random.value * period;
        Apply(color);
    }

    private void OnDisable()
    {
        if (materials == null) return;
        foreach (Material m in materials)
            if (m != null) Destroy(m);
        materials = null;
    }

    private void OnValidate()
    {
        if (!Application.isPlaying && isActiveAndEnabled)
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            Preview();
        }
    }

    /// Editor only: the colour on the model, without touching the material.
    private void Preview()
    {
        if (renderers == null) return;
        if (preview == null) preview = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(preview);
            preview.SetColor("_BaseColor", color);
            r.SetPropertyBlock(preview);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying || materials == null) return;

        // The hue swings smoothly either side of the colour; brightness and
        // saturation stay as they are.
        float swing = Mathf.Sin((Time.time + offset) / period * Mathf.PI * 2f);
        float h, s, v;
        Color.RGBToHSV(color, out h, out s, out v);
        h = Mathf.Repeat(h + swing * hueSwing, 1f);
        Color now = Color.HSVToRGB(h, s, v);
        now.a = color.a;
        Apply(now);
    }

    private void Apply(Color c)
    {
        if (materials == null) return;
        foreach (Material m in materials)
        {
            if (m == null) continue;
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c * glow);
        }
    }
}
