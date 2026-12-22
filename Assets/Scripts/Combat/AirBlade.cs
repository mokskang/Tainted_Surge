using System.Collections.Generic;
using UnityEngine;

/// One blade of Air Pulse's Compressed Air Blades: flies straight out,
/// cutting every enemy it passes (each once, no knockback), and fades once
/// it has gone 'range'. Its look (e.g. a trail) is left behind to fade out.
///
/// Without a look prefab it is drawn in code as a blade of air running
/// along the ground: a crescent of light standing on the ground, bowed
/// forwards and tallest in the middle; a bright sweep on the ground just
/// behind its foot; the line it has cut in the ground, fading behind it;
/// and sparks kicked up where it touches.
public class AirBlade : MonoBehaviour
{
    private Vector3 dir;
    private float range, speed, halfWidth, damage, travelled;
    private readonly HashSet<EnemyChase> hit = new HashSet<EnemyChase>();
    private GameObject look;

    // The look drawn in code.
    private static Mesh crescentMesh;
    private Material glow, scarGlow;
    private LineRenderer scar;
    private ParticleSystem sparks;
    private Color color;
    private Vector3 start;
    private float age, ending = -1f;
    private const float FadeOut = 0.22f;
    private const float ScarLength = 7f;

    public static AirBlade Launch(Vector3 from, Vector3 dir, float range, float speed, float width, float damage, GameObject vfxPrefab)
    {
        return Launch(from, dir, range, speed, width, damage, vfxPrefab, new Color(0.75f, 1.25f, 1.5f), 1.8f, 1.6f);
    }

    /// 'color', 'height' and 'lookWidth' (x the cutting width) shape the
    /// blade drawn in code; they are not used with a look prefab. For that
    /// blade 'from' should be on the ground.
    public static AirBlade Launch(Vector3 from, Vector3 dir, float range, float speed, float width, float damage, GameObject vfxPrefab,
                                  Color color, float height, float lookWidth)
    {
        dir.y = 0f;
        dir.Normalize();
        var go = new GameObject("AirBlade");
        go.transform.position = from;
        go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var b = go.AddComponent<AirBlade>();
        b.dir = dir; b.range = range; b.speed = Mathf.Max(0.1f, speed); b.halfWidth = width * 0.5f; b.damage = damage;

        if (vfxPrefab != null)
        {
            b.look = Instantiate(vfxPrefab, go.transform);
            b.look.transform.localPosition = Vector3.zero;
        }
        else b.Draw(color, width * lookWidth, height);
        return b;
    }

    /// Builds the blade of light (see the top of this file).
    private void Draw(Color tint, float wide, float height)
    {
        Material look0 = Resources.Load<Material>("ShardTrail");
        if (look0 == null) return;
        color = tint;
        start = transform.position;
        glow = new Material(look0);
        scarGlow = new Material(look0);

        if (crescentMesh == null) crescentMesh = Crescent();
        var blade = new GameObject("Crescent");
        blade.transform.SetParent(transform, false);
        blade.transform.localPosition = Vector3.up * 0.05f;
        blade.transform.localScale = new Vector3(wide, height, wide);
        blade.AddComponent<MeshFilter>().sharedMesh = crescentMesh;
        var r = blade.AddComponent<MeshRenderer>();
        r.sharedMaterial = glow;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        // The cut left in the ground: a flat line from where it has been to where it is.
        var line = new GameObject("Scar");
        line.transform.SetParent(transform, false);
        line.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        scar = line.AddComponent<LineRenderer>();
        scar.useWorldSpace = true;
        scar.alignment = LineAlignment.TransformZ;
        scar.positionCount = 2;
        scar.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
        scar.widthMultiplier = Mathf.Max(0.12f, wide * 0.12f);
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) });
        scar.colorGradient = fade;
        scar.sharedMaterial = scarGlow;
        scar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        scar.receiveShadows = false;

        // Sparks kicked up off the ground along the foot of the blade.
        var dust = new GameObject("Sparks");
        dust.transform.SetParent(transform, false);
        dust.transform.localPosition = Vector3.up * 0.1f;
        sparks = dust.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = sparks.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(tint.r, tint.g, tint.b, 1f) / Mathf.Max(1f, tint.maxColorComponent));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.6f;
        main.maxParticles = 120;
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 5f;
        ParticleSystem.ShapeModule shape = sparks.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = wide * 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);     // opening upwards
        ParticleSystem.ColorOverLifetimeModule over = sparks.colorOverLifetime;
        over.enabled = true;
        var gone = new Gradient();
        gone.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        over.color = gone;
        var pr = dust.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sparks.Play();

        Glow();
    }

    /// Brightness for this moment: in at once, out once it has gone its way.
    private void Glow()
    {
        if (glow == null) return;
        float k = Mathf.Clamp01(age / 0.06f);
        if (ending >= 0f) k *= 1f - Mathf.Clamp01(ending / FadeOut);
        glow.SetColor("_Color", color * k);
        scarGlow.SetColor("_Color", color * (0.55f * k));

        // The cut reaches back a fixed length at most, never past where the blade set off.
        Vector3 head = transform.position + Vector3.up * 0.04f;
        float back = Mathf.Min(ScarLength, Vector3.Distance(start, transform.position));
        scar.SetPosition(0, head);
        scar.SetPosition(1, head - dir * back);
    }

    /// The crescent, 1 m wide and 1 m high (sized by its object's scale),
    /// in two sheets sharing the foot of the blade: one standing up,
    /// tallest in the middle and fading out towards its top; one lying on
    /// the ground behind it, fading out backwards. Seen from above it is
    /// bowed forwards: the middle leads, the tips trail.
    private static Mesh Crescent()
    {
        const int steps = 28;
        const float bow = 0.38f, sweep = 0.4f;
        var points = new Vector3[(steps + 1) * 5];
        var colors = new Color[points.Length];
        var triangles = new int[steps * 4 * 6];
        int t = 0;
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps * 2f - 1f;                       // -1 .. 1 across the blade
            float a = u * 80f * Mathf.Deg2Rad;
            float x = Mathf.Sin(a) * 0.5f / Mathf.Sin(80f * Mathf.Deg2Rad);
            float z = -bow * (1f - Mathf.Cos(a));
            float tall = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.7f);  // 1 in the middle, 0 at the tips
            float edge = Mathf.Clamp01(tall * 1.6f);                     // the tips fade out

            int p = i * 5;
            points[p] = new Vector3(x, 0f, z);                 colors[p] = new Color(1f, 1f, 1f, edge);
            points[p + 1] = new Vector3(x, tall * 0.45f, z - 0.04f * tall); colors[p + 1] = new Color(1f, 1f, 1f, 0.6f * edge);
            points[p + 2] = new Vector3(x, tall, z - 0.12f * tall);         colors[p + 2] = new Color(1f, 1f, 1f, 0f);
            points[p + 3] = new Vector3(x, 0f, z - sweep * 0.4f * tall);    colors[p + 3] = new Color(1f, 1f, 1f, 0.5f * edge);
            points[p + 4] = new Vector3(x, 0f, z - sweep * tall);           colors[p + 4] = new Color(1f, 1f, 1f, 0f);
            if (i == steps) break;

            int n = p + 5;
            // standing: foot - middle - top
            triangles[t++] = p; triangles[t++] = p + 1; triangles[t++] = n;
            triangles[t++] = n; triangles[t++] = p + 1; triangles[t++] = n + 1;
            triangles[t++] = p + 1; triangles[t++] = p + 2; triangles[t++] = n + 1;
            triangles[t++] = n + 1; triangles[t++] = p + 2; triangles[t++] = n + 2;
            // lying: foot - behind - further behind
            triangles[t++] = p; triangles[t++] = n; triangles[t++] = p + 3;
            triangles[t++] = p + 3; triangles[t++] = n; triangles[t++] = n + 3;
            triangles[t++] = p + 3; triangles[t++] = n + 3; triangles[t++] = p + 4;
            triangles[t++] = p + 4; triangles[t++] = n + 3; triangles[t++] = n + 4;
        }
        var mesh = new Mesh { name = "AirBladeCrescent" };
        mesh.vertices = points; mesh.colors = colors; mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (ending >= 0f)
        {
            // Spent: it glides on a little, fading, then goes.
            ending += Time.deltaTime;
            transform.position += dir * (speed * 0.25f * Time.deltaTime);
            Glow();
            if (ending >= FadeOut) Destroy(gameObject);
            return;
        }

        float step = Mathf.Min(speed * Time.deltaTime, range - travelled);
        Vector3 a = transform.position;
        Vector3 b = a + dir * step;
        transform.position = b;
        travelled += step;
        Cut(a, b);
        Glow();

        if (travelled >= range - 0.0001f) End();
    }

    /// Every enemy whose body is within halfWidth of the stretch just flown.
    private void Cut(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        Vector3 ab = b - a;
        float len2 = ab.sqrMagnitude;
        foreach (var e in EnemyChase.Tagged())
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || hit.Contains(chase)) continue;
            Vector3 p = e.transform.position; p.y = 0f;
            float t = len2 > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
            float d = (p - (a + ab * t)).magnitude;
            if (d > halfWidth + chase.bodyRadius) continue;
            hit.Add(chase);
            chase.TakeDamage(damage, false);
        }
    }

    private void End()
    {
        if (glow != null)
        {
            ending = 0f;
            if (sparks != null) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        if (look != null)
        {
            // Let the trail and wisps fade where they are.
            look.transform.SetParent(null, true);
            foreach (var tr in look.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(look, 1f);
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (glow != null) Destroy(glow);
        if (scarGlow != null) Destroy(scarGlow);
    }
}
