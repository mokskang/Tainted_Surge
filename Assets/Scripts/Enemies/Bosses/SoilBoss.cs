using UnityEngine;

/// Soil boss.
///  1. Burrow: sinks into the ground (nothing can hit it there), follows
///     the player from below, and bursts out under their feet - marked a
///     moment before. It leaves a pit that slows for 3 s.
///  2. Triple charge: three quick charges at the player, one after another.
public class SoilBoss : BossBehaviour
{
    [Header("1. Burrow")]
    public float sinkSeconds = 0.5f;
    [Tooltip("Seconds under the ground before it comes up.")]
    public float underSeconds = 1.6f;
    [Tooltip("Seconds before coming up that the spot is fixed and marked.")]
    public float warnSeconds = 0.7f;
    public float eruptRadius = 4f;
    public float eruptDamageMult = 1.5f;
    public float pitRadius = 3.2f;
    public float pitSeconds = 3f;
    [Tooltip("Move speed multiplier in the pit.")]
    public float pitSlow = 0.5f;

    [Header("2. Triple charge")]
    public int charges = 3;
    public float chargeWindUp = 0.55f;
    [Tooltip("For this long at the end of the wind-up its line is fixed: the warning stops following the player.")]
    public float chargeAimLock = 0.25f;
    [Tooltip("How wide the warning strip along its path is.")]
    public float chargeWarnWidth = 3f;
    public float chargeSpeedMult = 7.5f;
    public float chargeDistance = 24f;
    public float chargeRest = 0.3f;
    public float chargeDamageMult = 1.5f;

    public bool Underground { get; private set; }

    private Vector3 spot;
    private bool marked;
    private GameObject mark;
    private Vector3 baseScale;
    private float baseDamage;

    private int done;
    private int stage;          // 0 winding up, 1 charging, 2 resting
    private float stageTime, travelled;
    private Vector3 chargeDir;

    protected override void Begin(int act)
    {
        baseScale = transform.localScale;
        baseDamage = self.contactDamage;
        if (act == 1) { marked = false; return; }
        done = 0; stage = 0; stageTime = 0f;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        return act == 1 ? Burrow() : Charge(toPlayer);
    }

    private bool Burrow()
    {
        if (t < sinkSeconds)
        {
            transform.localScale = baseScale * Mathf.Lerp(1f, 0.15f, t / sinkSeconds);
            return false;
        }
        if (!Underground) GoUnder(true);

        float up = sinkSeconds + underSeconds;
        if (!marked && t >= up - warnSeconds && player != null)
        {
            marked = true;
            spot = OnGround(player.position);
            mark = BossFx.Disc(spot, eruptRadius, BossFx.WarningRed, "BurrowWarning");
            markFull = mark.transform.localScale;
        }
        // The warning grows from a spot to its full size as the moment comes: it is coming up, right there.
        if (mark != null)
        {
            // (full size a good moment before it comes up: the last stretch is the whole circle, waiting)
            float grown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(up - warnSeconds, up - warnSeconds * 0.4f, t));
            float wide = Mathf.Lerp(0.12f, 1f, grown);
            mark.transform.localScale = new Vector3(markFull.x * wide, markFull.y, markFull.z * wide);
        }
        if (t < up) return false;

        // out it comes
        if (!marked) spot = player != null ? OnGround(player.position) : OnGround(transform.position);
        if (mark != null) Destroy(mark);
        self.PlaceAt(spot, true);   // (on the ground the player stands on: up on a bridge, if that is where they are)
        GoUnder(false);
        // It bursts out: small at first, swelling to its size (a touch past it, then settling), with earth thrown up round it.
        transform.localScale = baseScale * 0.15f;
        BurstOut.Begin(transform, baseScale, 0.45f);
        Erupt(spot);
        CameraFollow.Shake(0.45f, 0.35f);
        HurtPlayerWithin(spot, eruptRadius, baseDamage * eruptDamageMult);
        BossZone.Create(spot, pitRadius, pitSeconds, Color.Lerp(color, Color.black, 0.6f), 0f, pitSlow, "SoilPit");
        return true;
    }

    /// Earth thrown up where it breaks the ground: lumps of rock flung high and falling back, and a low ring of dust.
    private void Erupt(Vector3 at)
    {
        // Lumps: small pieces wearing the boss's own rock.
        Material rock = null;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null) { rock = r.sharedMaterial; break; }

        var go = new GameObject("BurrowLumps");
        go.transform.position = at + Vector3.up * 0.3f;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // the cone opens upward
        var lumps = go.AddComponent<ParticleSystem>();
        lumps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = lumps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 16f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 2.6f;
        main.maxParticles = 60;
        var emission = lumps.emission;
        emission.enabled = false;
        var shape = lumps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = eruptRadius * 0.6f;
        var spin = lumps.rotationOverLifetime;
        spin.enabled = true;
        spin.separateAxes = true;
        spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        var shrink = lumps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
        var rend = go.GetComponent<ParticleSystemRenderer>();
        GameObject cube = Primitives.Create(PrimitiveType.Cube);
        rend.renderMode = ParticleSystemRenderMode.Mesh;
        rend.mesh = cube.GetComponent<MeshFilter>().sharedMesh;
        Destroy(cube);
        if (rock != null) rend.sharedMaterial = rock;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lumps.Emit(48);
        lumps.Play();
        Destroy(go, 2f);

        // Dust: soft puffs rolling out low from where it came up.
        ParticleSystem dust = BossHaze.Make(null, "BurrowDust", 60);
        Color earth = Color.Lerp(color, new Color(0.45f, 0.36f, 0.26f), 0.6f);
        for (int i = 0; i < 26; i++)
        {
            float a = i / 26f * Mathf.PI * 2f + Random.Range(-0.1f, 0.1f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var p = new ParticleSystem.EmitParams();
            p.position = at + dir * (eruptRadius * Random.Range(0.3f, 0.7f)) + Vector3.up * Random.Range(0.3f, 1f);
            p.velocity = dir * Random.Range(2.5f, 5.5f) + Vector3.up * Random.Range(0.3f, 1.2f);
            p.startLifetime = Random.Range(0.9f, 1.6f);
            p.startSize = Random.Range(2.2f, 4f);
            p.startColor = new Color(earth.r, earth.g, earth.b, Random.Range(0.45f, 0.7f));
            dust.Emit(p, 1);
        }
        Destroy(dust.gameObject, 2.2f);
    }

    /// Under the ground it can't be seen, hit or touched.
    private void GoUnder(bool under)
    {
        Underground = under;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = !under;
        gameObject.tag = under ? "Untagged" : "Enemy";
        self.contactDamage = under ? 0f : baseDamage;
    }

    private Vector3 markFull;

    /// It is charging right now: BossGait rolls the body like a boulder.
    public bool Rolling { get; private set; }

    private bool Charge(Vector3 toPlayer)
    {
        stageTime += Time.deltaTime;
        if (stage == 0)
        {
            // It takes aim, then its line is fixed for the last moment: the red strip shows where it will go.
            if (stageTime < chargeWindUp - chargeAimLock || stageTime <= Time.deltaTime)
                chargeDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Flat(transform.forward).normalized;
            self.TurnToward(chargeDir);
            float k = Mathf.Clamp01(stageTime / chargeWindUp);
            transform.localScale = baseScale * Mathf.Lerp(1f, 1.2f, k);
            if (done == 0) ShowLane(Mathf.Clamp01(stageTime / Mathf.Max(0.05f, chargeWindUp - chargeAimLock)));
            if (stageTime < chargeWindUp) return false;
            if (lane != null) Destroy(lane);
            travelled = 0f;
            self.contactDamage = baseDamage * chargeDamageMult;
            stage = 1;
            Rolling = true;
            return false;
        }
        if (stage == 1)
        {
            Vector3 before = transform.position;
            self.Step(chargeDir, self.moveSpeed * chargeSpeedMult);
            Vector3 moved = Flat(transform.position - before);
            travelled += moved.magnitude;
            bool atFence = Vector3.Distance(Flat(transform.position), Flat(ArenaCenter)) > ArenaRadius - 1f
                           && Vector3.Dot(Flat(transform.position - ArenaCenter), chargeDir) > 0f;
            if (travelled < chargeDistance && moved.sqrMagnitude > 0f && !atFence) return false;
            self.contactDamage = baseDamage;
            transform.localScale = baseScale;
            Rolling = false;
            stage = 2; stageTime = 0f;
            return false;
        }
        if (stageTime < chargeRest) return false;
        done++;
        stage = 0; stageTime = 0f;
        return done >= charges;
    }

    private GameObject lane;

    /// The red strip along the charge's path, from the boss as far as it will go (or the fence), growing out to its length.
    private void ShowLane(float grown)
    {
        if (lane == null)
        {
            lane = Primitives.Create(PrimitiveType.Cube);
            lane.name = "ChargeWarning";
            var col = lane.GetComponent<Collider>();
            if (col != null) Destroy(col);
            BossFx.Paint(lane, BossFx.WarningRed);
        }
        Vector3 from = OnGround(transform.position);
        // how far along this line the fence is
        Vector3 rel = Flat(from - ArenaCenter);
        float along = Vector3.Dot(rel, chargeDir);
        float reach = -along + Mathf.Sqrt(Mathf.Max(0f, along * along - rel.sqrMagnitude + ArenaRadius * ArenaRadius));
        float length = Mathf.Min(chargeDistance, reach) * Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, grown));
        lane.transform.position = from + chargeDir * (length * 0.5f) + Vector3.up * 0.04f;
        lane.transform.rotation = Quaternion.LookRotation(chargeDir, Vector3.up);
        lane.transform.localScale = new Vector3(chargeWarnWidth, 0.04f, length);
    }

    protected override void End(int act)
    {
        if (lane != null) Destroy(lane);
        Rolling = false;
        transform.localScale = baseScale;
        self.contactDamage = baseDamage;
    }

    private void OnDestroy()
    {
        if (mark != null) Destroy(mark);
        if (lane != null) Destroy(lane);
    }
}

/// Something bursting out of the ground: from the small size it has now to 'full', a touch past it and back.
public class BurstOut : MonoBehaviour
{
    private Vector3 from, full;
    private float seconds, age;

    public static void Begin(Transform what, Vector3 full, float seconds)
    {
        var pop = what.GetComponent<BurstOut>();
        if (pop == null) pop = what.gameObject.AddComponent<BurstOut>();
        pop.from = what.localScale;
        pop.full = full;
        pop.seconds = Mathf.Max(0.05f, seconds);
        pop.age = 0f;
        pop.enabled = true;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / seconds);
        // Fast out to 115%, then easing back to 100%.
        float size = k < 0.6f ? Mathf.SmoothStep(0f, 1.15f, k / 0.6f) : Mathf.Lerp(1.15f, 1f, Mathf.SmoothStep(0f, 1f, (k - 0.6f) / 0.4f));
        transform.localScale = Vector3.LerpUnclamped(from, full, size);
        if (k >= 1f)
        {
            transform.localScale = full;
            enabled = false;
        }
    }
}
