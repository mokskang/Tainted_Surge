using UnityEngine;

/// A flat expanding ring, laid on the ground plane rather than facing the
/// camera - the camera here is at a fixed angle, not a straight top-down
/// orthographic view, so a shape meant to read as "on the floor" has to
/// actually lie flat (rotated 90 on X) instead of standing upright.
public class ShockwaveEffect : MonoBehaviour
{
    public static void Spawn(Vector3 pos, float maxRadius, float duration, Material material)
    {
        GameObject go = Primitives.Create(PrimitiveType.Quad);
        go.name = "Shockwave";
        Destroy(go.GetComponent<Collider>());

        go.transform.position = pos + Vector3.up * 0.05f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * 0.01f;

        var rend = go.GetComponent<Renderer>();
        if (material != null) rend.material = material;

        var runner = go.AddComponent<ShockwaveEffect>();
        runner.maxRadius = maxRadius;
        runner.duration = duration;
    }

    private float maxRadius;
    private float duration;
    private float t;
    private Renderer rend;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
    }

    private void Update()
    {
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / duration);

        float scale = Mathf.Lerp(0.01f, maxRadius * 2f, p);
        transform.localScale = new Vector3(scale, scale, 1f);

        // Drives the shader's _Fade property, not the legacy .color/_Color
        // shortcut - a Shader Graph's Alpha output only reacts to whatever
        // it's actually wired to in the graph, not to Material.color.
        if (rend != null) rend.material.SetFloat("_Fade", 1f - p);

        if (t >= duration) Destroy(gameObject);
    }
}
