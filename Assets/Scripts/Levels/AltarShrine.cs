using UnityEngine;

/// The life of an altar made of stone pillars, a ring and a ball (they
/// stand in the Altar prefab, under Shrine; this script only needs to be
/// shown the ring and the ball). Altar tells it how the repair is going.
///
///  - Not repaired: the ring slowly rises and sinks as if breathing; the
///    ball hangs still where it was placed.
///  - Being repaired: the ring starts to turn, faster the further the
///    repair has got, and a faint light grows in it.
///  - Repaired: the ball circles the ring - round the ring's upright
///    axis, starting from where it was placed and keeping that distance
///    and height - and its stone glows; the ring turns steadily with a
///    faint glow of its own. A burst of light rings runs out along the
///    ground, motes rise, and a soft light stays on.
///
/// Where the ring and the ball are placed in the prefab is where they
/// live: move them there to change the look.
public class AltarShrine : MonoBehaviour
{
    public Transform ring;
    public Transform ball;

    [Header("Not repaired")]
    [Tooltip("How far the ring rises and sinks (metres), and how many seconds one breath takes.")]
    public float bobHeight = 0.5f;
    public float bobSeconds = 4.5f;
    [Tooltip("Degrees a second the ring turns while it is being repaired (at the end of the repair).")]
    public float repairSpin = 70f;

    [Header("Repaired")]
    public float ringSpin = 40f;
    [Tooltip("Seconds the ball takes for one turn round the ring.")]
    public float orbitSeconds = 4f;
    [Tooltip("How much the ball rises and falls on its way round (metres).")]
    public float orbitWave = 0.4f;
    [ColorUsage(false, true)] public Color glow = new Color(0.45f, 1f, 0.72f);
    [Tooltip("How strongly the ring's stone glows once repaired (faint), and the ball's (stronger). Kept low so the stone's own texture still shows: at 1 and above the glow starts to cover it.")]
    public float ringGlow = 0.04f;
    public float ballGlow = 0.1f;
    [Header("The line of light along their edges")]
    [Tooltip("A thin rim of light drawn over the ring and the ball once repaired (the RimGlow material): only their outline is lit, the stone itself stays as it is. Empty: Resources/RimGlow.")]
    public Material rimMaterial;
    [Tooltip("How thin the line is (higher = thinner), and how bright on the ball and on the ring.")]
    public float rimPower = 4.5f;
    [Range(0f, 3f)] public float ballRim = 0.9f;
    [Range(0f, 3f)] public float ringRim = 0.5f;
    [Tooltip("The soft light that follows the ball once the altar is repaired (0 = none).")]
    public float lampStrength = 0.8f;
    [Tooltip("The burst when the repair is done: rings of light along the ground, and motes that keep rising after.")]
    public bool groundRings = true;
    public bool risingMotes = true;
    public float pulseReach = 16f;
    public float pulseSeconds = 1.5f;
    [Tooltip("A ring of light goes out again every this many seconds (0 = only the burst).")]
    public float pulseEvery = 5f;

    private Vector3 ringHome, ballHome;        // where they were placed, in their parent's space
    private Quaternion ringTurn, ballTurn;     // and how they were turned
    private float orbitRadius, orbitHeight, orbitAngle, ringAngle, ballSpin, phase, groundY, ringSize = 4f;
    private float progress, repairedFor = -1f;
    private bool repairing, ready;
    private Material[] ringMaterials, ballMaterials;
    private Light lamp;
    private LineRenderer[] pulses;
    private float[] pulseAge;
    private float nextPulse;
    private Material lineMaterial;
    private Material ballRimMaterial, ringRimMaterial;

    /// The ring and the ball are in place and this can run.
    public bool Ready { get { return ring != null && ball != null; } }

    private void Awake()
    {
        if (!Ready) return;
        ready = true;
        phase = Random.Range(0f, 10f);
        groundY = transform.position.y;
        ringHome = ring.localPosition; ringTurn = ring.localRotation;
        ballHome = ball.localPosition; ballTurn = ball.localRotation;

        // The ball's round: about the ring's upright axis, at the distance and height it was placed at.
        Vector3 off = ballHome - ringHome;
        orbitRadius = new Vector2(off.x, off.z).magnitude;
        orbitHeight = off.y;
        orbitAngle = Mathf.Atan2(off.z, off.x);

        ringMaterials = Own(ring);
        ballMaterials = Own(ball);
        foreach (var r in ring.GetComponentsInChildren<Renderer>())
            ringSize = Mathf.Max(r.bounds.extents.x, r.bounds.extents.z);

        BuildVeil();

        lamp = new GameObject("Glow").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.type = LightType.Point;
        lamp.color = glow;
        lamp.range = Mathf.Max(10f, ringSize * 3f);
        lamp.intensity = 0f;
        lamp.shadows = LightShadows.None;
    }

    /// The ring and the ball are each drawn a second time in the rim light, over their stone.
    private void BuildVeil()
    {
        Material source = rimMaterial != null ? rimMaterial : Resources.Load<Material>("RimGlow");
        if (source == null) return;
        ballRimMaterial = Wear(ball, source);
        ringRimMaterial = Wear(ring, source);
    }

    private Material Wear(Transform t, Material source)
    {
        var rim = new Material(source);
        rim.SetFloat("_Power", rimPower);
        rim.SetFloat("_Strength", 0f);
        rim.SetColor("_Color", glow);
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            Material[] own = r.sharedMaterials;
            var both = new Material[own.Length + 1];
            for (int i = 0; i < own.Length; i++) both[i] = own[i];
            both[own.Length] = rim;
            r.sharedMaterials = both;
        }
        return rim;
    }

    /// The object's materials as copies of its own, so their glow can be changed.
    private static Material[] Own(Transform t)
    {
        var all = new System.Collections.Generic.List<Material>();
        foreach (var r in t.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                all.Add(m);
            }
        return all.ToArray();
    }

    private void OnDestroy()
    {
        if (ringMaterials != null) foreach (var m in ringMaterials) if (m != null) Destroy(m);
        if (ballMaterials != null) foreach (var m in ballMaterials) if (m != null) Destroy(m);
        if (lineMaterial != null) Destroy(lineMaterial);
        if (ballRimMaterial != null) Destroy(ballRimMaterial);
        if (ringRimMaterial != null) Destroy(ringRimMaterial);
    }

    /// How the repair stands (0-1), and whether it is going on right now.
    public void SetRepair(float amount, bool going)
    {
        progress = amount;
        repairing = going;
    }

    private float drained;

    /// Its power is being taken (0 = all there, 1 = all gone): the glow, the edge light and the lamp fade with it.
    public void Drain(float amount)
    {
        drained = Mathf.Clamp01(amount);
    }

    /// The repair is done: the burst, and the altar comes alive.
    public void Celebrate()
    {
        if (!ready || repairedFor >= 0f) return;
        repairedFor = 0f;
        if (risingMotes) BuildMotes();
        if (groundRings)
        {
            BuildPulses();
            for (int i = 0; i < pulses.Length; i++) pulseAge[i] = -0.28f * i;   // three, one after another
            nextPulse = pulseEvery;
        }
        CameraFollow.Shake(0.35f, 0.4f);
    }

    private void Update()
    {
        if (!ready) return;
        float dt = Time.deltaTime, t = Time.time + phase;
        bool done = repairedFor >= 0f;
        if (done) repairedFor += dt;
        float alive = done ? Mathf.SmoothStep(0f, 1f, repairedFor / 1.6f) : 0f;

        // Metres in the world -> units of the space the ring and ball stand in (the Shrine may be scaled).
        float unit = ring.parent != null ? 1f / Mathf.Max(0.0001f, ring.parent.lossyScale.y) : 1f;

        // The ring: breathing up and down; turning once the repair is under way.
        float breath = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.5f, bobSeconds));
        float lift = breath * bobHeight * unit * (done ? 0.5f : 1f);
        float spin = done ? ringSpin : repairing ? repairSpin * Mathf.Lerp(0.2f, 1f, progress) : 0f;
        ringAngle += spin * dt;
        float sway = done ? 0f : 3f;   // a slight sway while it sleeps, level once it is whole
        ring.localPosition = ringHome + Vector3.up * lift;
        ring.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * sway, ringAngle, Mathf.Cos(t * 0.55f) * sway) * ringTurn;

        // The ball: still where it was placed, then round the ring from there.
        if (done)
        {
            orbitAngle += Mathf.PI * 2f / Mathf.Max(0.3f, orbitSeconds) * dt * alive;
            ballSpin += 60f * dt * alive;
            ball.localPosition = ringHome + new Vector3(Mathf.Cos(orbitAngle) * orbitRadius,
                                                        orbitHeight + lift + Mathf.Sin(orbitAngle * 2f) * orbitWave * unit * alive,
                                                        Mathf.Sin(orbitAngle) * orbitRadius);
            ball.localRotation = Quaternion.Euler(ballSpin * 0.4f, ballSpin, 0f) * ballTurn;
        }

        // The glow: the ring's faint, the ball's bright; a little of both shows while the repair runs.
        float ringLevel = done ? ringGlow * alive : progress * ringGlow * (repairing ? 0.8f + 0.2f * Mathf.Sin(t * 9f) : 0.5f);
        float ballLevel = done ? ballGlow * alive * (1f + 0.12f * Mathf.Sin(t * 2.4f)) : progress * ballGlow * 0.12f;
        float left = 1f - drained;
        ringLevel *= left;
        ballLevel *= left;
        Shine(ringMaterials, ringLevel);
        Shine(ballMaterials, ballLevel);

        // The line of light along their edges.
        float edge = (done ? alive : progress * 0.25f) * left;
        if (ballRimMaterial != null) ballRimMaterial.SetFloat("_Strength", edge * ballRim * (done ? 1f + 0.12f * Mathf.Sin(t * 2.4f) : 1f));
        if (ringRimMaterial != null) ringRimMaterial.SetFloat("_Strength", edge * ringRim);

        if (lamp != null)
        {
            float level = (done ? alive : progress * 0.4f) * left;
            lamp.enabled = level > 0.01f && lampStrength > 0f;
            lamp.intensity = lampStrength * level;
            lamp.transform.position = ball.position;
        }

        if (done && pulses != null) UpdatePulses(dt);
    }

    private void Shine(Material[] materials, float level)
    {
        if (materials == null) return;
        Color c = glow * Mathf.Max(0f, level);
        foreach (var m in materials)
            if (m != null) m.SetColor("_EmissionColor", c);
    }

    // ---------- the burst ----------

    private Material Line()
    {
        if (lineMaterial != null) return lineMaterial;
        Material source = Resources.Load<Material>("ShardTrail");
        if (source == null) return null;
        lineMaterial = new Material(source);
        lineMaterial.SetColor("_Color", glow * 1.6f);
        return lineMaterial;
    }

    /// Motes of light rising round the altar.
    private void BuildMotes()
    {
        var go = new GameObject("Motes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(transform.position.x, groundY + 0.2f, transform.position.z);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // the circle they start on lies flat on the ground
        var motes = go.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = motes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, glow);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 220;
        ParticleSystem.EmissionModule emission = motes.emission;
        emission.rateOverTime = 22f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });   // a shower as it comes alive
        ParticleSystem.ShapeModule shape = motes.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(2f, ringSize * 1.2f);
        shape.radiusThickness = 1f;
        // Up they go (whatever way the circle sends them at first).
        ParticleSystem.VelocityOverLifetimeModule rise = motes.velocityOverLifetime;
        rise.enabled = true;
        rise.space = ParticleSystemSimulationSpace.World;
        rise.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        rise.y = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        rise.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        ParticleSystem.SizeOverLifetimeModule size = motes.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
        ParticleSystem.ColorOverLifetimeModule fade = motes.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        motes.Play();
    }

    private const int PulseSegments = 64;

    /// The rings of light that run out along the ground.
    private void BuildPulses()
    {
        pulses = new LineRenderer[3];
        pulseAge = new float[3];
        Material look = Line();
        for (int i = 0; i < pulses.Length; i++)
        {
            var line = new GameObject("Pulse").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = PulseSegments;
            line.sharedMaterial = look;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.TransformZ;
            line.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // its width lies flat on the ground
            line.enabled = false;
            pulses[i] = line;
            pulseAge[i] = 999f;
        }
    }

    private void UpdatePulses(float dt)
    {
        // One more ring every pulseEvery seconds, on whichever is free.
        if (pulseEvery > 0f)
        {
            nextPulse -= dt;
            if (nextPulse <= 0f)
            {
                nextPulse = pulseEvery;
                for (int i = 0; i < pulses.Length; i++)
                    if (pulseAge[i] > pulseSeconds) { pulseAge[i] = 0f; break; }
            }
        }

        Vector3 centre = new Vector3(transform.position.x, groundY + 0.08f, transform.position.z);
        for (int i = 0; i < pulses.Length; i++)
        {
            pulseAge[i] += dt;
            float k = pulseAge[i] / Mathf.Max(0.1f, pulseSeconds);
            bool on = k >= 0f && k <= 1f;
            if (pulses[i].enabled != on) pulses[i].enabled = on;
            if (!on) continue;

            // Fast at first, slowing as it spreads; thinning and fading as it goes.
            float radius = Mathf.Lerp(ringSize * 0.6f, pulseReach, 1f - (1f - k) * (1f - k));
            for (int s = 0; s < PulseSegments; s++)
            {
                float a = s * Mathf.PI * 2f / PulseSegments;
                pulses[i].SetPosition(s, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
            pulses[i].widthMultiplier = Mathf.Lerp(0.55f, 0.12f, k);
            var c = new Color(1f, 1f, 1f, 1f - k);
            pulses[i].startColor = pulses[i].endColor = c;
        }
    }
}
