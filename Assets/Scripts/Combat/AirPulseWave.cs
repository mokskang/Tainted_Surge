using UnityEngine;

/// Air Pulse's blast, drawn entirely in code in the same clean glowing
/// style as the game's other new effects (no textures):
///
///  - a ring of light racing out over the ground to the edge of the
///    blast, bright at its front and trailing off behind;
///  - a low wall of light standing on that front, so the wave has height;
///  - a fainter second ring a moment behind the first;
///  - a flash at the middle as it goes off;
///  - streaks of air thrown outwards with it.
///
/// Everything fades as it reaches the blast's edge and then removes itself.
public class AirPulseWave : MonoBehaviour
{
    private const int Sides = 96;

    private static Mesh ringMesh, wallMesh, flashMesh;

    private float radius, seconds, wallHeight, age;
    private Color color;
    private Transform ring, wall, echo, flash;
    private Material ringLook, wallLook, echoLook, flashLook;

    private const float EchoDelay = 0.11f;

    /// 'ground' is the middle of the blast, on the ground. 'strength'
    /// scales the brightness (the follow-up blast is weaker).
    public static AirPulseWave Spawn(Vector3 ground, float radius, Color color, float seconds, float wallHeight, int streaks, float strength = 1f)
    {
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow == null) return null;

        var go = new GameObject("AirPulseWave");
        go.transform.position = ground + Vector3.up * 0.08f;
        var wave = go.AddComponent<AirPulseWave>();
        wave.radius = radius;
        wave.seconds = Mathf.Max(0.1f, seconds);
        wave.wallHeight = wallHeight;
        wave.color = color * strength;

        if (ringMesh == null || wallMesh == null || flashMesh == null) Build();
        wave.ring = wave.Part("Ring", ringMesh, glow, out wave.ringLook);
        wave.echo = wave.Part("Echo", ringMesh, glow, out wave.echoLook);
        wave.flash = wave.Part("Flash", flashMesh, glow, out wave.flashLook);
        if (wallHeight > 0f) wave.wall = wave.Part("Wall", wallMesh, glow, out wave.wallLook);

        if (streaks > 0) wave.Streaks(streaks);
        wave.Show();
        return wave;
    }

    private Transform Part(string name, Mesh mesh, Material glow, out Material look)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        look = new Material(glow);
        r.sharedMaterial = look;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age > seconds + EchoDelay + 0.05f) { Destroy(gameObject); return; }
        Show();
    }

    private void Show()
    {
        Ring(ring, ringLook, age, 1f);
        Ring(echo, echoLook, age - EchoDelay, 0.45f);

        if (wall != null)
        {
            float u = Mathf.Clamp01(age / seconds);
            float size = Mathf.Max(0.001f, Out(u) * radius);
            // Tallest early on, sinking as the wave spreads and thins.
            wall.localScale = new Vector3(size, wallHeight * (1f - 0.6f * u), size);
            wallLook.SetColor("_Color", color * (0.7f * Fade(u)));
        }

        // The flash: over in the first third.
        float f = Mathf.Clamp01(age / (seconds * 0.35f));
        float flashSize = Mathf.Max(0.001f, radius * Mathf.Lerp(0.08f, 0.3f, Out(f)));
        flash.localScale = new Vector3(flashSize, 1f, flashSize);
        flashLook.SetColor("_Color", color * (1.6f * (1f - f) * (1f - f)));
    }

    private void Ring(Transform part, Material look, float time, float strength)
    {
        float u = Mathf.Clamp01(time / seconds);
        float size = Mathf.Max(0.001f, Out(u) * radius);
        part.localScale = new Vector3(size, 1f, size);
        look.SetColor("_Color", time < 0f ? Color.black : color * (strength * Fade(u)));
    }

    /// Fast at first, slowing as it reaches the edge.
    private static float Out(float u) { float k = 1f - u; return 1f - k * k * k; }

    /// In at once, at full strength most of the way, gone at the edge.
    private static float Fade(float u) { return Mathf.Clamp01(u * 12f) * (1f - u * u * u); }

    /// Short bright streaks of air flung outwards along the ground.
    private void Streaks(int count)
    {
        var go = new GameObject("Streaks");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * 0.25f;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);    // the circle lies on the ground
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(seconds * 0.55f, seconds * 0.95f);
        float speed = radius / seconds;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed * 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(color.r, color.g, color.b, 1f) / Mathf.Max(1f, color.maxColorComponent));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(0.3f, radius * 0.06f);
        shape.radiusThickness = 0f;

        // They slow down as the wave does, and thin away.
        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.dampen = 0.12f;
        drag.limit = speed * 0.25f;

        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.035f;
        rend.lengthScale = 1.5f;
        rend.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(count);
        ps.Play();
    }

    private void OnDestroy()
    {
        if (ringLook != null) Destroy(ringLook);
        if (echoLook != null) Destroy(echoLook);
        if (flashLook != null) Destroy(flashLook);
        if (wallLook != null) Destroy(wallLook);
    }

    // ---- the shapes, made once (1 m across, sized by each part's scale) ----

    private static void Build()
    {
        // The ring: nothing at its inner edge, rising to a bright front
        // just inside the rim, nothing beyond.
        ringMesh = Bands("PulseRing", new[] { 0.62f, 0.82f, 0.93f, 0.975f, 1f }, new[] { 0f, 0.3f, 0.62f, 1f, 0f }, null);
        // The wall: standing on the front, fading out upwards.
        wallMesh = Bands("PulseWall", new[] { 0.975f, 0.975f, 0.975f }, new[] { 0.85f, 0.4f, 0f }, new[] { 0f, 0.45f, 1f });
        // The flash: a disc, brightest in the middle.
        flashMesh = Bands("PulseFlash", new[] { 0f, 0.5f, 1f }, new[] { 1f, 0.55f, 0f }, null);
    }

    /// Circles of points joined into bands: circle i has radius radii[i],
    /// brightness strength[i] and (for a wall) height heights[i].
    private static Mesh Bands(string name, float[] radii, float[] strength, float[] heights)
    {
        int rows = radii.Length;
        var points = new Vector3[rows * (Sides + 1)];
        var colors = new Color[points.Length];
        var triangles = new int[(rows - 1) * Sides * 6];
        int t = 0;
        for (int r = 0; r < rows; r++)
        {
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                int p = r * (Sides + 1) + i;
                points[p] = new Vector3(Mathf.Cos(a) * radii[r], heights != null ? heights[r] : 0f, Mathf.Sin(a) * radii[r]);
                colors[p] = new Color(1f, 1f, 1f, strength[r]);
                if (r == 0 || i == Sides) continue;
                int below = p - (Sides + 1);
                triangles[t++] = below; triangles[t++] = below + 1; triangles[t++] = p;
                triangles[t++] = p; triangles[t++] = below + 1; triangles[t++] = p + 1;
            }
        }
        var mesh = new Mesh { name = name };
        mesh.vertices = points; mesh.colors = colors; mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(2f, 2f, 2f));
        return mesh;
    }
}
