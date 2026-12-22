using UnityEngine;

/// The ball of the pollution source (level 4): it hangs over its base,
/// drifting slowly up and down and turning, and glows a sick yellow-green
/// of its own - its surface shines (emission), breathing brighter and
/// dimmer, and it lights what stands round it.
public class SourceBall : MonoBehaviour
{
    [Header("Floating")]
    [Tooltip("How far it drifts above and below where it was placed, in metres.")]
    public float bobHeight = 0.9f;
    [Tooltip("Seconds for one drift up and down.")]
    public float bobSeconds = 4f;
    [Tooltip("Degrees a second it turns (0 = it doesn't).")]
    public float spin = 12f;

    [Header("Glow")]
    [ColorUsage(false, true)] public Color glow = new Color(0.75f, 1f, 0.15f);
    [Tooltip("How strongly its surface shines (0 = not at all; above 1 the model's own texture starts to wash out).")]
    public float glowStrength = 0.35f;
    [Tooltip("It breathes: brighter and dimmer by this share, this many seconds a breath.")]
    [Range(0f, 0.9f)] public float pulse = 0.3f;
    public float pulseSeconds = 2.6f;
    [Tooltip("The light it throws on what is round it (0 = none), and how far that reaches.")]
    public float lightStrength = 1.1f;
    public float lightRange = 16f;

    private Vector3 home;
    private Material[] materials;
    private Light lamp;
    private float phase;

    private void Start()
    {
        home = transform.position;
        phase = Random.value * 10f;

        // Its own copies of the materials, with emission switched on.
        var list = new System.Collections.Generic.List<Material>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            foreach (Material m in r.materials)
            {
                if (m == null || !m.HasProperty("_EmissionColor")) continue;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                list.Add(m);
            }
        }
        materials = list.ToArray();

        if (lightStrength > 0f)
        {
            var go = new GameObject("SourceBallLight");
            go.transform.SetParent(transform, false);
            lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(glow.r, glow.g, glow.b);
            lamp.range = lightRange;
            lamp.shadows = LightShadows.None;
        }
    }

    private void Update()
    {
        float t = Time.time + phase;
        transform.position = home + Vector3.up * (Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.3f, bobSeconds)) * bobHeight);
        if (spin != 0f) transform.Rotate(Vector3.up, spin * Time.deltaTime, Space.World);

        float breath = 1f + pulse * Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.3f, pulseSeconds));
        Color shine = glow * (glowStrength * breath);
        if (materials != null)
            foreach (Material m in materials)
                if (m != null) m.SetColor("_EmissionColor", shine);
        if (lamp != null) lamp.intensity = lightStrength * breath;
    }

    private void OnDestroy()
    {
        if (materials == null) return;
        foreach (Material m in materials)
            if (m != null) Destroy(m);
    }
}
