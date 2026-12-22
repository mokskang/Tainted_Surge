using UnityEngine;

/// What the Tainted Bulwark leaves on the ground as it circles: a band of energy burnt along its way
/// (Resources/EnergyTrail) that fades behind it, and six-sided flakes of light drifting up out of the band.
/// The band is a piece of the circle the ball goes round, and goes with the player: always round, however they move.
public class BulwarkTrack : MonoBehaviour
{
    public float seconds = 2.6f;
    [Tooltip("Flakes a second.")]
    public float flakes = 26f;

    private const int Steps = 72;

    private Mesh arc;
    private Vector3[] points;
    private Vector2[] uvs;
    private Color[] colours;
    private float head, shownHead, begun, turning = 1f, radius = 1f;
    private bool any;
    private Material look, flakeLook;
    private ParticleSystem flakeSystem;
    private float width, owed;
    private bool running;
    private Color colour = Color.white;

    private static Texture2D flake;

    public static BulwarkTrack Create(float width)
    {
        var go = new GameObject("BulwarkTrack");
        var track = go.AddComponent<BulwarkTrack>();
        track.width = width;
        track.Build();
        return track;
    }

    /// A six-sided flake: a bright rim, faintly filled in.
    private static Texture2D Flake()
    {
        if (flake != null) return flake;
        const int N = 64;
        flake = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "BulwarkFlake", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / N * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / N * 2f - 1f);
                float d = Mathf.Max(dx * 0.8660254f + dy * 0.5f, dy);     // 1 on the edge of a six-sided shape filling the square's height
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.1f);
                float fill = d < 0.8f ? 0.22f : 0f;
                float a = Mathf.Max(rim, fill);
                px[y * N + x] = new Color(a, a, a, a);
            }
        flake.SetPixels32(px);
        flake.Apply();
        return flake;
    }

    private void Build()
    {
        // The band: a strip along a piece of the circle, made again every frame.
        Material band = Resources.Load<Material>("EnergyTrail");
        if (band != null)
        {
            look = new Material(band);
            points = new Vector3[(Steps + 1) * 2];
            uvs = new Vector2[points.Length];
            colours = new Color[points.Length];
            var triangles = new int[Steps * 6];
            for (int i = 0; i < Steps; i++)
            {
                int at = i * 2, t = i * 6;
                triangles[t] = at; triangles[t + 1] = at + 1; triangles[t + 2] = at + 2;
                triangles[t + 3] = at + 2; triangles[t + 4] = at + 1; triangles[t + 5] = at + 3;
            }
            arc = new Mesh { name = "BulwarkTrack" };
            arc.MarkDynamic();
            arc.vertices = points; arc.uv = uvs; arc.colors = colours; arc.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = arc;
            var rend = gameObject.AddComponent<MeshRenderer>();
            rend.sharedMaterial = look;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        // The flakes.
        Material star = Resources.Load<Material>("PurifySparkle");
        if (star != null)
        {
            flakeLook = new Material(star);
            flakeLook.SetTexture("_BaseMap", Flake());
            var go = new GameObject("Flakes");
            go.transform.SetParent(transform, false);
            flakeSystem = go.AddComponent<ParticleSystem>();
            flakeSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flakeSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = flakeSystem.emission;
            emission.enabled = false;
            var shape = flakeSystem.shape;
            shape.enabled = false;
            var turn = flakeSystem.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var fadeOut = flakeSystem.colorOverLifetime;
            fadeOut.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fadeOut.color = gradient;
            var size = flakeSystem.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.45f));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = flakeLook;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flakeSystem.Play();
        }
    }

    /// The ball is at 'angle' (radians) on its circle of 'ring' metres round 'centre' (on the ground), in this colour.
    public void Run(Vector3 centre, float ring, float angle, Color shieldColour)
    {
        colour = shieldColour;
        radius = ring;
        transform.position = centre;
        if (look != null) look.SetColor("_Color", colour);
        if (!running) { begun = angle; any = true; }   // (a new stretch: not joined to the last)
        else if (Time.deltaTime > 0f) turning = Mathf.Max(0.05f, Mathf.Abs(angle - head) / Time.deltaTime);
        running = true;
        head = angle;
        shownHead = angle;
        Draw();

        Vector3 ground = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring;
        owed += flakes * Time.deltaTime;
        while (owed >= 1f && flakeSystem != null)
        {
            owed -= 1f;
            Vector2 off = Random.insideUnitCircle * width * 0.45f;
            var p = new ParticleSystem.EmitParams();
            p.position = ground + new Vector3(off.x, Random.Range(0.1f, 0.5f), off.y);
            p.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.4f, 3.6f), Random.Range(-0.3f, 0.3f));
            p.startLifetime = Random.Range(1f, 1.9f);
            p.startSize = Random.Range(0.45f, 1.1f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = Color.Lerp(colour, Color.white, Random.Range(0f, 0.4f));
            flakeSystem.Emit(p, 1);
        }
    }

    /// The ball is gone for now: the band already burnt stays round the player and fades away from its far end.
    public void Rest(Vector3 centre)
    {
        transform.position = centre;
        if (!any) return;
        running = false;
        shownHead += turning * Time.deltaTime;   // (time goes on passing for the band, though nothing new is burnt)
        Draw();
    }

    /// The strip from where the band has faded to nothing up to the ball.
    private void Draw()
    {
        if (arc == null) return;
        float span = Mathf.Max(0.01f, turning * seconds);          // how much of the circle a band lasts for
        float from = Mathf.Max(begun, shownHead - span), to = head;
        if (to - from < 0.001f) { from = to; }
        float inner = radius - width * 0.5f, outer = radius + width * 0.5f;
        for (int i = 0; i <= Steps; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / Steps);
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            // (uv.x for the shader's "along": 0 at the ball, 1 at the band's end)
            float old = Mathf.Clamp01((shownHead - a) / span);
            float along = a * radius / Mathf.Max(0.1f, width);       // in widths, so the pattern is not stretched
            float alpha = Mathf.Clamp01(old / 0.06f) * (1f - old);
            // The same side of the strip is always uv.y = 0, and it lies face up.
            points[i * 2] = new Vector3(cos * outer, 0f, sin * outer);
            points[i * 2 + 1] = new Vector3(cos * inner, 0f, sin * inner);
            uvs[i * 2] = new Vector2(along, 0f);
            uvs[i * 2 + 1] = new Vector2(along, 1f);
            colours[i * 2] = colours[i * 2 + 1] = new Color(1f, 1f, 1f, alpha);
        }
        arc.vertices = points; arc.uv = uvs; arc.colors = colours;
        arc.RecalculateBounds();
    }

    private void OnDestroy()
    {
        if (look != null) Destroy(look);
        if (flakeLook != null) Destroy(flakeLook);
    }
}
