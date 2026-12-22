using System.Collections.Generic;
using UnityEngine;

/// Purifying Vortex - the fusion of Corrosive Cloud's Carbon Capture and Land Mine's Purifying Mine, which it
/// replaces. One whirlpool of clean light, always there: it drifts after the player (the further they are from it
/// the faster it comes, until it is under their feet), draws the enemies in reach toward its eye, hurts them every
/// tick, and every few seconds bursts - a blast of the mine's damage that stuns them where they stand.
/// Added to the player by SkillUpgradeUI when the fusion is taken.
public class PlayerVortex : MonoBehaviour
{
    [Header("The whirlpool")]
    public float radius = 11f;
    [Tooltip("Metres a second enemies inside are drawn toward its eye.")]
    public float pull = 3.5f;
    public float tickInterval = 0.5f;
    [Tooltip("Used only when the two skills it is made of cannot be found. Otherwise a tick is the Carbon Capture cloud's damage + Mine Share of the Purifying Mine's blast.")]
    public float damagePerTick = 26f;
    [Range(0f, 1f)] public float mineShare = 0.25f;

    [Header("How it follows the player")]
    [Tooltip("Its speed is Follow Base + Follow Per Metre x how far the player is: slow when they are near, fast when they have run off.")]
    public float followBase = 1.2f;
    public float followPerMetre = 0.9f;

    [Header("The burst")]
    public float burstEvery = 3.5f;
    [Tooltip("Used only when Land Mine cannot be found. Otherwise the burst is the Purifying Mine's blast.")]
    public float burstDamage = 56f;
    public float stunSeconds = 2f;
    [Tooltip("Every this-many-th burst: Air -1 and Soil -1 (0 = never).")]
    public int burstsPerRecovery = 3;

    [Header("Its look (Resources/Vortex)")]
    [ColorUsage(false, true)] public Color colour = new Color(0.45f, 1.5f, 0.8f);
    [Tooltip("Twinkles a second, swept round and in.")]
    public float twinkles = 60f;
    public float lift = 0.2f;
    [Tooltip("The whirlpool rises from the ground at its edge to a point this high over its eye (0 = flat).")]
    public float peak = 9f;
    [Tooltip("How sharply it rises near the eye: 1 = a plain cone; higher = a wide low skirt and a thin spire.")]
    public float peakCurve = 2.4f;

    private static Mesh funnel;
    private static float funnelCurve;

    /// A round sheet 1 in radius that rises to 1 high at its middle (uv 0.5 there, the edge at the uv's border).
    private static Mesh Funnel(float curve)
    {
        if (funnel != null && Mathf.Approximately(funnelCurve, curve)) return funnel;
        const int Sides = 64, Rings = 28;
        var points = new Vector3[Sides * Rings + 1];
        var uvs = new Vector2[points.Length];
        var triangles = new int[Sides * 3 + Sides * (Rings - 1) * 6];
        points[0] = Vector3.up;
        uvs[0] = new Vector2(0.5f, 0.5f);
        int t = 0;
        for (int ring = 0; ring < Rings; ring++)
        {
            // (rings crowd toward the middle, where the sheet bends most)
            float r = Mathf.Pow((ring + 1f) / Rings, 1.6f);
            float high = Mathf.Pow(1f - r, curve);
            for (int i = 0; i < Sides; i++)
            {
                float a = Mathf.PI * 2f * i / Sides;
                int at = 1 + ring * Sides + i, next = 1 + ring * Sides + (i + 1) % Sides;
                points[at] = new Vector3(Mathf.Cos(a) * r, high, Mathf.Sin(a) * r);
                uvs[at] = new Vector2(0.5f + Mathf.Cos(a) * r * 0.5f, 0.5f + Mathf.Sin(a) * r * 0.5f);
                if (ring == 0) { triangles[t++] = 0; triangles[t++] = next; triangles[t++] = at; }
                else
                {
                    int below = at - Sides, belowNext = next - Sides;
                    triangles[t++] = below; triangles[t++] = next; triangles[t++] = at;
                    triangles[t++] = below; triangles[t++] = belowNext; triangles[t++] = next;
                }
            }
        }
        if (funnel == null) funnel = new Mesh { name = "VortexFunnel" };
        funnel.Clear();
        funnel.vertices = points; funnel.uv = uvs; funnel.triangles = triangles;
        funnel.RecalculateBounds();
        funnelCurve = curve;
        return funnel;
    }

    /// How high the whirlpool's sheet is, 'off' metres from its eye.
    private float HeightAt(float off, float reach)
    {
        return peak * Mathf.Pow(1f - Mathf.Clamp01(off / Mathf.Max(0.01f, reach)), Mathf.Max(0.2f, peakCurve));
    }

    private PlayerCloud cloud;
    private PlayerMineDropper mines;
    private Transform pool;
    private Material look;
    private float tickTimer, burstTimer, flare, shown, owed;
    private int bursts;

    public float TickDamage
    {
        get
        {
            if (cloud == null) cloud = GetComponent<PlayerCloud>();
            if (mines == null) mines = GetComponent<PlayerMineDropper>();
            if (cloud == null || cloud.level <= 0 || mines == null || mines.level <= 0) return damagePerTick;
            return cloud.Damage + mines.BlastDamage * mineShare;
        }
    }

    public float BurstDamage
    {
        get
        {
            if (mines == null) mines = GetComponent<PlayerMineDropper>();
            return mines != null && mines.level > 0 ? mines.BlastDamage : burstDamage;
        }
    }

    private float Reach => radius * PlayerStats.AreaOf(this);

    private Vector3 Ground => new Vector3(transform.position.x, PlayerMove.FeetY(transform) + lift, transform.position.z);

    private void Build()
    {
        var sheet = new GameObject("PurifyingVortex");
        pool = sheet.transform;
        pool.position = Ground;
        sheet.AddComponent<MeshFilter>().sharedMesh = Funnel(Mathf.Max(0.2f, peakCurve));
        var rend = sheet.AddComponent<MeshRenderer>();
        Material whirl = Resources.Load<Material>("Vortex");
        if (whirl != null)
        {
            look = new Material(whirl);
            look.SetColor("_Color", colour);
            rend.sharedMaterial = look;
        }
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        burstTimer = burstEvery;
    }

    private void Update()
    {
        if (pool == null) Build();
        float reach = Reach;

        // It comes after the player: the further off they are, the faster.
        Vector3 goal = Ground;
        Vector3 to = goal - pool.position;
        to.y = 0f;
        float far = to.magnitude;
        if (far > 0.001f)
        {
            float step = (followBase + followPerMetre * far) * Time.deltaTime;
            pool.position += to / far * Mathf.Min(step, far);
        }
        pool.position = new Vector3(pool.position.x, goal.y, pool.position.z);
        pool.localScale = new Vector3(reach, Mathf.Max(0.001f, peak), reach);

        shown = Mathf.MoveTowards(shown, 1f, Time.deltaTime * 2f);
        flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 2.5f);
        if (look != null) { look.SetFloat("_Alpha", shown); look.SetFloat("_Pulse", flare); }

        Vector3 eye = pool.position;
        List<GameObject> all = EnemyChase.Tagged();

        // Drawn in, every frame.
        float drawn = pull * Time.deltaTime;
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null || e.name.StartsWith("Boss")) continue;   // (a boss is not moved)
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead || chase.moveSpeed <= 0f) continue;
            Vector3 d = eye - e.transform.position;
            d.y = 0f;
            float off = d.magnitude;
            if (off > reach || off < 0.6f) continue;
            e.transform.position += d / off * Mathf.Min(drawn, off);
        }

        Sweep(eye, reach);

        burstTimer -= Time.deltaTime;
        bool burst = burstTimer <= 0f;
        tickTimer -= Time.deltaTime;
        bool tick = tickTimer <= 0f;
        if (!burst && !tick) return;
        if (tick) tickTimer = tickInterval;
        if (burst) burstTimer = PlayerStats.NextCooldown(this, burstEvery * PlayerStats.CooldownOf(this));

        float damage = (tick ? TickDamage : 0f) + (burst ? BurstDamage : 0f);
        bool any = false;
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            Vector3 d = e.transform.position - eye;
            d.y = 0f;
            if (d.magnitude > reach + chase.bodyRadius) continue;
            any = true;
            chase.TakeDamage(damage, false);
            if (burst && !chase.IsDead) chase.Stun(stunSeconds);
        }

        if (!burst) return;
        // The burst is seen and heard whether or not it caught anything; it only cleans the air when it did.
        flare = 1f;
        AirPulseWave.Spawn(new Vector3(eye.x, eye.y - lift, eye.z), reach, colour, 0.35f, 1.2f, 30, 0.9f);
        AudioManager.Play("EnergyBurst", 0.6f, 0.1f);
        for (int i = 0; i < 40; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Twinkles.Emit(eye + dir * Random.Range(0.5f, reach * 0.4f) + Vector3.up * Random.Range(0.3f, 1.5f),
                          dir * Random.Range(4f, 12f) + Vector3.up * Random.Range(1f, 4f),
                          Random.Range(0.5f, 1.2f), Random.Range(0.5f, 1f), Color.Lerp(colour, Color.white, Random.value * 0.6f));
        }
        if (!any) return;
        bursts++;
        if (burstsPerRecovery > 0 && bursts % burstsPerRecovery == 0 && PollutionManager.Instance != null)
        {
            PollutionManager.Instance.Add(PollutionType.Air, -1f);
            PollutionManager.Instance.Add(PollutionType.Soil, -1f);
        }
    }

    /// Points of light swept round the whirlpool and in toward its eye.
    private void Sweep(Vector3 eye, float reach)
    {
        owed += twinkles * Time.deltaTime;
        Color pale = Color.Lerp(colour, Color.white, 0.5f);
        while (owed >= 1f)
        {
            owed -= 1f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            float r = reach * Random.Range(0.12f, 1f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var round = new Vector3(-dir.z, 0f, dir.x);                 // the way the whirlpool turns
            // On the sheet, swept round and in - and up, faster the nearer the eye (where the sheet climbs).
            float climb = 1f - r / Mathf.Max(0.01f, reach);
            Twinkles.Emit(eye + dir * r + Vector3.up * (HeightAt(r, reach) + Random.Range(0.1f, 0.8f)),
                          round * Random.Range(3f, 7f) - dir * Random.Range(2f, 5f) + Vector3.up * (Random.Range(0.3f, 1.5f) + climb * 6f),
                          Random.Range(0.3f, 0.75f), Random.Range(0.5f, 1f), Color.Lerp(colour, pale, Random.value));
        }
    }

    private void OnDestroy()
    {
        if (pool != null) Destroy(pool.gameObject);
        if (look != null) Destroy(look);
    }
}
