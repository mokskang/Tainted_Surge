using System.Collections.Generic;
using UnityEngine;

/// What the water boss's attacks are made of (in place of plain coloured
/// shapes): materials of moving water (the BossWater shader, kept in
/// Resources/BossWater), splashes, puddles that dry up, and the rings of
/// ripples that warn where a bubble is coming.
public static class WaterFx
{
    private static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();

    /// A water material, made once for each 'key' and shared by everything that asks for it.
    public static Material Water(string key, Color body, float solid, Color light, Vector2 flow, float scale,
                                 float rim, float wobble = 0f, float sideFade = 0f, float endFade = 0f)
    {
        Material m;
        if (made.TryGetValue(key, out m) && m != null) return m;
        Material source = Resources.Load<Material>("BossWater");
        if (source == null) return null;
        m = new Material(source);
        m.name = "BossWater_" + key;
        body.a = solid;
        m.SetColor("_Color", body);
        m.SetColor("_Light", light);
        m.SetVector("_Flow", new Vector4(flow.x, flow.y, 0f, 0f));
        m.SetFloat("_Scale", scale);
        m.SetFloat("_Rim", rim);
        m.SetFloat("_Wobble", wobble);
        m.SetFloat("_SideFade", sideFade);
        m.SetFloat("_EndFade", endFade);
        made[key] = m;
        return m;
    }

    /// Dresses 'go' in a water material (its own colour stays when there is none).
    public static void Wear(GameObject go, Material water)
    {
        var rend = go != null ? go.GetComponent<Renderer>() : null;
        if (rend == null || water == null) return;
        rend.sharedMaterial = water;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
    }

    /// How see-through one object is, without touching the shared material.
    public static void Opacity(Renderer rend, float opacity)
    {
        if (rend == null) return;
        var block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetFloat("_Opacity", Mathf.Clamp01(opacity));
        rend.SetPropertyBlock(block);
    }

    /// Drops of water thrown out from 'at': 'up' 0 = flat along the ground all round, 1 = a fountain.
    public static void Splash(Vector3 at, Color color, int count, float speed, float up, float size = 0.35f)
    {
        // (wide and flat, or narrow and high; out of the shared pool of sparks)
        SparkPool.Burst(at, Vector3.up, Mathf.Lerp(82f, 14f, Mathf.Clamp01(up)), count, new Vector2(speed * 0.5f, speed),
                        new Vector2(size * 0.5f, size), new Vector2(0.45f, 0.95f), color, Color.Lerp(color, Color.white, 0.6f), 2.2f, 0f, 0.3f);
    }
}

/// A puddle left on the ground: it spreads a little, lies there, then dries up (shrinks and fades).
public class WaterPuddle : MonoBehaviour
{
    private float life, age, radius;
    private Renderer rend;

    public static void Create(Vector3 at, float radius, float life, Material water)
    {
        if (water == null) return;
        GameObject go = BossFx.Disc(at, radius, Color.white, "WaterPuddle", 0.03f);
        WaterFx.Wear(go, water);
        var p = go.AddComponent<WaterPuddle>();
        p.life = life; p.radius = radius; p.rend = go.GetComponent<Renderer>();
        p.Shape();
    }

    private void Shape()
    {
        float grow = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, age / 0.3f));
        float left = Mathf.Clamp01((life - age) / (life * 0.6f));
        float r = radius * grow * Mathf.Lerp(0.5f, 1f, left);
        transform.localScale = new Vector3(r * 2f, transform.localScale.y, r * 2f);
        WaterFx.Opacity(rend, left);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        Shape();
    }
}

/// Rings of ripples running out from a spot on the ground, again and again - where a bubble is about to
/// burst. They come faster as 'urgency' rises from 0 to 1.
public class WaterRipples : MonoBehaviour
{
    public float radius = 2f;
    public Color color = Color.white;
    [Range(0f, 1f)] public float urgency;

    private const int Rings = 3, Points = 48;
    private readonly LineRenderer[] rings = new LineRenderer[Rings];
    private float clock;

    public static WaterRipples Create(Vector3 at, float radius, Color color)
    {
        var go = new GameObject("WaterRipples");
        go.transform.position = at + Vector3.up * 0.06f;
        var r = go.AddComponent<WaterRipples>();
        r.radius = radius;
        r.color = color;
        Material line = Resources.Load<Material>("ShardTrail");
        for (int i = 0; i < Rings; i++)
        {
            var ring = new GameObject("Ring").AddComponent<LineRenderer>();
            ring.transform.SetParent(go.transform, false);
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = Points;
            if (line != null) ring.sharedMaterial = line;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.rings[i] = ring;
        }
        r.Draw();
        return r;
    }

    private void Update()
    {
        clock += Time.deltaTime * Mathf.Lerp(0.9f, 2.4f, urgency);
        Draw();
    }

    private void Draw()
    {
        for (int i = 0; i < Rings; i++)
        {
            // Each ring runs from the middle to the edge, fading as it goes; the three follow one another.
            float k = (clock + i / (float)Rings) % 1f;
            float r = radius * Mathf.Lerp(0.15f, 1f, k);
            Color c = color;
            c.a = (1f - k) * Mathf.Lerp(0.55f, 1f, urgency);
            rings[i].startColor = rings[i].endColor = c;
            rings[i].startWidth = rings[i].endWidth = Mathf.Lerp(0.22f, 0.08f, k);
            for (int p = 0; p < Points; p++)
            {
                float a = p * Mathf.PI * 2f / Points;
                rings[i].SetPosition(p, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
        }
    }
}
