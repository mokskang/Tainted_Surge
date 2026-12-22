using UnityEngine;

/// The circle Rainfall draws on the ground: a thin bright line at the edge
/// of the rain with a soft glow fading inward from it, so the player can
/// see how far the rain reaches. PlayerRain makes one for each rain, keeps
/// it under the player and tells it to leave when the rain stops.
public class RainRing : MonoBehaviour
{
    private const int Segments = 72;
    private const float FadeIn = 0.4f, FadeOut = 0.5f;

    private Material material;
    private Color color;
    private float brightness, shown, age;
    private bool leaving;

    public static RainRing Create(float radius, float width, Color color, float brightness)
    {
        var go = new GameObject("RainRing");
        var ring = go.AddComponent<RainRing>();
        ring.color = color;
        ring.brightness = brightness;

        go.AddComponent<MeshFilter>().sharedMesh = Build(radius, Mathf.Max(0.02f, width));
        var rend = go.AddComponent<MeshRenderer>();
        Material source = Resources.Load<Material>("ShardTrail");   // the additive glow the other code-drawn effects use
        if (source != null)
        {
            ring.material = new Material(source);
            rend.sharedMaterial = ring.material;
        }
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ring.Show(0f);
        return ring;
    }

    /// The rain has stopped: fade out and go.
    public void Leave()
    {
        leaving = true;
    }

    private void Update()
    {
        age += Time.deltaTime;
        shown = Mathf.MoveTowards(shown, leaving ? 0f : 1f, Time.deltaTime / (leaving ? FadeOut : FadeIn));
        if (leaving && shown <= 0f) { Destroy(gameObject); return; }
        // A slow, slight pulse so it reads as alive without drawing the eye.
        Show(shown * (0.88f + 0.12f * Mathf.Sin(age * 2.4f)));
    }

    private void Show(float amount)
    {
        if (material == null) return;
        Color c = color * (brightness * amount);
        c.a = 1f;
        material.SetColor("_Color", c);
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
        var filter = GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
    }

    /// A flat ring lying on the ground: the line itself (full strength)
    /// and, inside it, a band a few line-widths deep fading to nothing.
    private static Mesh Build(float radius, float width)
    {
        float glow = Mathf.Min(radius * 0.5f, width * 9f);
        float[] radii = { radius, radius - width, radius - width - glow };
        float[] alphas = { 1f, 1f, 0f };
        // The glow band starts well below the line's strength (the shader squares the alpha).
        float bandStart = 0.45f;

        var vertices = new Vector3[(Segments + 1) * 4];
        var colors = new Color[vertices.Length];
        var triangles = new int[Segments * 12];
        for (int i = 0; i <= Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            int v = i * 4;
            vertices[v] = dir * radii[0];     colors[v] = new Color(1f, 1f, 1f, alphas[0]);
            vertices[v + 1] = dir * radii[1]; colors[v + 1] = new Color(1f, 1f, 1f, alphas[1]);
            vertices[v + 2] = dir * radii[1]; colors[v + 2] = new Color(1f, 1f, 1f, bandStart);
            vertices[v + 3] = dir * radii[2]; colors[v + 3] = new Color(1f, 1f, 1f, alphas[2]);
            if (i == Segments) break;
            int t = i * 12;
            // the line
            triangles[t] = v; triangles[t + 1] = v + 4; triangles[t + 2] = v + 1;
            triangles[t + 3] = v + 1; triangles[t + 4] = v + 4; triangles[t + 5] = v + 5;
            // the glow inside it
            triangles[t + 6] = v + 2; triangles[t + 7] = v + 6; triangles[t + 8] = v + 3;
            triangles[t + 9] = v + 3; triangles[t + 10] = v + 6; triangles[t + 11] = v + 7;
        }

        var mesh = new Mesh { name = "RainRing" };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
