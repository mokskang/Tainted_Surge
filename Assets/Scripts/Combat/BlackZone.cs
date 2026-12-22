using System.Collections.Generic;
using UnityEngine;

/// The Black Zone (the fusion of Nuclear Blast and Corrosion Fog): a black circle on the ground with a black
/// pillar standing in it up into the sky, black cloud and radiation signs streaming up through it.
/// Every enemy inside is hurt each tick and irradiated (Irradiated): for a while after, wherever it goes, it
/// goes on being hurt and hurts the enemies near it.
public class BlackZone : MonoBehaviour
{
    public float radius = 12f;
    public float damagePerTick = 45f;
    public float tickInterval = 0.5f;
    public float duration = 6f;

    public float radiationSeconds = 4f;
    public float radiationDamage = 20f;
    public float radiationRadius = 3f;

    public float pillarHeight = 45f;
    [Range(0f, 1f)] public float pillarOpacity = 0.45f;
    public float fadeTime = 0.6f;

    private static readonly Color Black = new Color(0.02f, 0.01f, 0.03f, 1f);
    private static readonly Color Violet = new Color(0.34f, 0.1f, 0.5f, 1f);

    private float age, tickTimer;
    private bool closing;
    private float closed;
    private Material discLook, pillarLook;
    private Transform pillar;
    private ParticleSystem smoke, signs;
    private float smokeOwed, signsOwed;

    public bool IsGone => closing;

    public static BlackZone Create(Vector3 at, float radius)
    {
        var go = new GameObject("BlackZone");
        go.transform.position = at;
        var zone = go.AddComponent<BlackZone>();
        zone.radius = radius;
        zone.Build();
        return zone;
    }

    // ---------- looks ----------

    private static Texture2D blob, sign, beam;

    /// A soft round puff: white, see-through toward the edge.
    private static Texture2D Blob()
    {
        if (blob != null) return blob;
        const int N = 64;
        blob = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "BlackZoneBlob", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * N + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
        blob.SetPixels32(px);
        blob.Apply();
        return blob;
    }

    /// The radiation sign: a black dot and three black blades, with a thin sickly-yellow line round them so the
    /// black shows against the black cloud.
    private static Texture2D Sign()
    {
        if (sign != null) return sign;
        const int N = 128;
        sign = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "BlackZoneSign", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        Color line = new Color(0.85f, 0.9f, 0.25f, 1f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float body = SignShape(dx, dy, 0f), rim = SignShape(dx, dy, 0.07f);
                Color c = body > 0f ? Black : line;
                c.a = Mathf.Max(body, rim);
                px[y * N + x] = c;
            }
        sign.SetPixels32(px);
        sign.Apply();
        return sign;
    }

    /// 1 inside the sign grown by 'grow', 0 outside.
    private static float SignShape(float x, float y, float grow)
    {
        float r = Mathf.Sqrt(x * x + y * y);
        if (r <= 0.15f + grow) return 1f;
        if (r < 0.26f - grow || r > 0.84f + grow) return 0f;
        float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;                       // blades point to 90, 210 and 330 degrees
        float off = Mathf.Abs(Mathf.DeltaAngle(angle, 90f));
        off = Mathf.Min(off, Mathf.Abs(Mathf.DeltaAngle(angle, 210f)));
        off = Mathf.Min(off, Mathf.Abs(Mathf.DeltaAngle(angle, 330f)));
        float half = 30f + grow * 57.3f / Mathf.Max(0.2f, r);                  // (the line keeps its width along the blade)
        return off <= half ? 1f : 0f;
    }

    /// The pillar's picture: along it (x) solid at the foot and gone at the top, across it (y) soft at the sides.
    private static Texture2D Beam()
    {
        if (beam != null) return beam;
        const int W = 64, H = 32;
        beam = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "BlackZoneBeam", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float along = (x + 0.5f) / W, across = Mathf.Abs((y + 0.5f) / H * 2f - 1f);
                float side = Mathf.Clamp01(1f - across);
                side = side * side * (3f - 2f * side);
                float up = 1f - Mathf.Clamp01((along - 0.35f) / 0.65f);
                px[y * W + x] = new Color(1f, 1f, 1f, side * up);
            }
        beam.SetPixels32(px);
        beam.Apply();
        return beam;
    }

    /// A see-through, unlit look in 'picture' (Resources/BossHaze is that kind of material).
    private static Material Look(Texture picture, string name)
    {
        Material haze = BossHaze.Material;
        if (haze == null) return null;
        var look = new Material(haze) { name = name };
        look.SetTexture("_BaseMap", picture);
        look.SetColor("_BaseColor", Color.white);
        return look;
    }

    private void Build()
    {
        // The circle on the ground: black, a violet line at its edge.
        const int Points = 64;
        var points = new Vector3[Points * 3 + 1];
        var colours = new Color[points.Length];
        var uvs = new Vector2[points.Length];
        var triangles = new int[Points * 3 + Points * 12];
        points[0] = Vector3.zero;
        colours[0] = new Color(Black.r, Black.g, Black.b, 0.92f);
        uvs[0] = new Vector2(0.5f, 0.5f);
        int t = 0;
        for (int i = 0; i < Points; i++)
        {
            float a = Mathf.PI * 2f * i / Points;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            points[1 + i] = dir * (radius * 0.9f);              colours[1 + i] = new Color(Black.r, Black.g, Black.b, 0.9f);
            points[1 + Points + i] = dir * radius;              colours[1 + Points + i] = new Color(Violet.r, Violet.g, Violet.b, 0.95f);
            points[1 + Points * 2 + i] = dir * (radius * 1.08f); colours[1 + Points * 2 + i] = new Color(Violet.r, Violet.g, Violet.b, 0f);
            // (the floor's shader reads where on the disc it is from these: 0.5 the middle, the outer edge at the uv's border)
            uvs[1 + i] = new Vector2(0.5f + dir.x * 0.5f * 0.9f / 1.08f, 0.5f + dir.z * 0.5f * 0.9f / 1.08f);
            uvs[1 + Points + i] = new Vector2(0.5f + dir.x * 0.5f / 1.08f, 0.5f + dir.z * 0.5f / 1.08f);
            uvs[1 + Points * 2 + i] = new Vector2(0.5f + dir.x * 0.5f, 0.5f + dir.z * 0.5f);
            int n = (i + 1) % Points;
            triangles[t++] = 0; triangles[t++] = 1 + n; triangles[t++] = 1 + i;
            for (int ring = 0; ring < 2; ring++)
            {
                int inner = 1 + Points * ring, outer = 1 + Points * (ring + 1);
                triangles[t++] = inner + i; triangles[t++] = inner + n; triangles[t++] = outer + i;
                triangles[t++] = inner + n; triangles[t++] = outer + n; triangles[t++] = outer + i;
            }
        }
        var mesh = new Mesh { name = "BlackZoneDisc" };
        mesh.vertices = points; mesh.colors = colours; mesh.uv = uvs; mesh.triangles = triangles;
        mesh.RecalculateBounds();

        var disc = new GameObject("Disc");
        disc.transform.SetParent(transform, false);
        disc.transform.localPosition = Vector3.up * 0.07f;
        disc.AddComponent<MeshFilter>().sharedMesh = mesh;
        var discRenderer = disc.AddComponent<MeshRenderer>();
        discRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        discRenderer.receiveShadows = false;
        Material floor = Resources.Load<Material>("BlackGround");
        discLook = floor != null ? new Material(floor) : Look(Texture2D.whiteTexture, "BlackZoneDisc");
        discRenderer.sharedMaterial = discLook;

        // The pillar: one wall of streaming dark cloud standing round the zone up into the sky, see-through enough
        // to fight inside (Resources/BlackPillar - the shader moves it).
        Material wall = Resources.Load<Material>("BlackPillar");
        if (wall != null)
        {
            pillarLook = new Material(wall);
            pillar = Wall("Pillar", radius * 0.92f, pillarLook);
        }

        smoke = Stream("Smoke", Look(Blob(), "BlackZoneSmoke"), 500, true);
        signs = Stream("Signs", Look(Sign(), "BlackZoneSign"), 80, false);
        Show(0f);
    }

    private static Mesh tube;

    /// An open tube 1 wide and 1 high, standing on the ground: its uv goes once round and foot to top.
    private static Mesh Tube()
    {
        if (tube != null) return tube;
        const int Sides = 48;
        var points = new Vector3[(Sides + 1) * 2];
        var uvs = new Vector2[points.Length];
        var triangles = new int[Sides * 6];
        for (int i = 0; i <= Sides; i++)
        {
            float a = Mathf.PI * 2f * i / Sides;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            points[i * 2] = dir;                    uvs[i * 2] = new Vector2((float)i / Sides, 0f);
            points[i * 2 + 1] = dir + Vector3.up;   uvs[i * 2 + 1] = new Vector2((float)i / Sides, 1f);
            if (i == Sides) break;
            int t = i * 6, here = i * 2, next = here + 2;
            triangles[t] = here; triangles[t + 1] = here + 1; triangles[t + 2] = next;
            triangles[t + 3] = next; triangles[t + 4] = here + 1; triangles[t + 5] = next + 1;
        }
        tube = new Mesh { name = "BlackZoneTube" };
        tube.vertices = points; tube.uv = uvs; tube.triangles = triangles;
        tube.RecalculateBounds();
        return tube;
    }

    private Transform Wall(string name, float wide, Material look)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(wide, pillarHeight, wide);
        go.AddComponent<MeshFilter>().sharedMesh = Tube();
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return go.transform;
    }

    /// A particle system that only makes what it is told to (Emit).
    private ParticleSystem Stream(string name, Material look, int most, bool turns)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        if (turns)
        {
            var turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
        }
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (look != null) rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    /// 0 = nothing to see, 1 = all there. (The pillar shoots up as it comes and sinks as it goes.)
    private void Show(float k)
    {
        if (discLook != null)
        {
            if (discLook.HasProperty("_Alpha")) discLook.SetFloat("_Alpha", k);
            else discLook.SetColor("_BaseColor", new Color(1f, 1f, 1f, k));
        }
        float tall = pillarHeight * Mathf.Lerp(0.05f, 1f, k * k * (3f - 2f * k));
        if (pillar != null) { Vector3 size = pillar.localScale; size.y = tall; pillar.localScale = size; }
        if (pillarLook != null) pillarLook.SetFloat("_Alpha", k * pillarOpacity);
    }

    private void Streams()
    {
        float area = radius * radius / 144f;   // (as thick for a zone of any size as for one 12 m wide)
        smokeOwed += 28f * area * Time.deltaTime;
        while (smokeOwed >= 1f && smoke != null)
        {
            smokeOwed -= 1f;
            Vector2 off = Random.insideUnitCircle * radius * 0.85f;
            var p = new ParticleSystem.EmitParams();
            p.position = transform.position + new Vector3(off.x, Random.Range(0.2f, 1.5f), off.y);
            p.velocity = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(6f, 11f), Random.Range(-0.6f, 0.6f));
            p.startLifetime = Random.Range(2.2f, 3.4f);
            p.startSize = Random.Range(2.5f, 5.5f);
            p.rotation = Random.Range(0f, 360f);
            Color c = Random.value < 0.8f ? Black : Color.Lerp(Black, Violet, 0.6f);
            c.a = Random.Range(0.3f, 0.5f);
            p.startColor = c;
            smoke.Emit(p, 1);
        }
        signsOwed += 5f * area * Time.deltaTime;
        while (signsOwed >= 1f && signs != null)
        {
            signsOwed -= 1f;
            Vector2 off = Random.insideUnitCircle * radius * 0.7f;
            var p = new ParticleSystem.EmitParams();
            p.position = transform.position + new Vector3(off.x, Random.Range(0.5f, 2f), off.y);
            p.velocity = new Vector3(0f, Random.Range(7f, 12f), 0f);
            p.startLifetime = Random.Range(2.2f, 3.2f);
            p.startSize = Random.Range(1.8f, 3.2f);
            p.startColor = Color.white;
            signs.Emit(p, 1);
        }
    }

    // ---------- what it does ----------

    private void Update()
    {
        if (closing)
        {
            closed += Time.deltaTime;
            Show(1f - Mathf.Clamp01(closed / fadeTime));
            if (closed >= fadeTime + 3.5f) Destroy(gameObject);   // (the last of the cloud has gone up by then)
            return;
        }

        age += Time.deltaTime;
        Show(Mathf.Clamp01(age / fadeTime));
        Streams();
        if (age >= duration) { closing = true; return; }

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        Vector3 here = transform.position;
        float reach = radius * radius;
        List<GameObject> all = EnemyChase.Tagged();
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null) continue;
            Vector3 d = e.transform.position - here;
            d.y = 0f;
            if (d.sqrMagnitude > reach) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            chase.dissolves = true;
            chase.TakeDamage(damagePerTick, applyKnockback: false);
            chase.dissolves = false;
            if (radiationSeconds > 0f && !chase.IsDead) Irradiated.On(e, radiationSeconds, radiationDamage, radiationRadius, tickInterval);
        }
    }

    private void OnDestroy()
    {
        if (discLook != null) Destroy(discLook);
        if (pillarLook != null) Destroy(pillarLook);
    }
}

/// An enemy carrying the Black Zone's radiation: every tick it is hurt, and so is every enemy near it (they do not
/// catch it from that - only the zone gives it).
public class Irradiated : MonoBehaviour
{
    private float left, damage, reach, interval, timer;
    private EnemyChase self;

    public static void On(GameObject enemy, float seconds, float damage, float reach, float interval)
    {
        var r = enemy.GetComponent<Irradiated>();
        if (r == null) r = enemy.AddComponent<Irradiated>();
        r.left = Mathf.Max(r.left, seconds);
        r.damage = damage;
        r.reach = reach;
        r.interval = Mathf.Max(0.1f, interval);
    }

    private void Update()
    {
        if (self == null) self = GetComponent<EnemyChase>();
        left -= Time.deltaTime;
        if (left <= 0f || self == null || self.IsDead) { Destroy(this); return; }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;

        Vector3 here = transform.position;
        List<GameObject> all = EnemyChase.Tagged();
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null || e == gameObject) continue;
            Vector3 d = e.transform.position - here;
            d.y = 0f;
            if (d.sqrMagnitude > reach * reach) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase != null && !chase.IsDead) { chase.dissolves = true; chase.TakeDamage(damage, applyKnockback: false); chase.dissolves = false; }
        }
        self.dissolves = true;
        self.TakeDamage(damage, applyKnockback: false);
        self.dissolves = false;
    }
}
