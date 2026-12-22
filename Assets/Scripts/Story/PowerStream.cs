using UnityEngine;

/// Motes of light drawn out of one place and into something that may be
/// moving (the altar's power into the guide): they drift off the source,
/// then are pulled faster and faster to the target and vanish into it,
/// turning from one colour to another on the way.
///
/// The material is Resources/GuideSpark.
public class PowerStream : MonoBehaviour
{
    public Transform target;
    public Vector3 source;
    [Tooltip("How far round the source they appear, in metres.")]
    public float spread = 2.5f;
    public float perSecond = 55f;
    public Color from = new Color(0.15f, 1f, 0.3f);
    public Color to = new Color(0.85f, 0.55f, 1f);
    [Tooltip("Their size, in metres (smallest, biggest).")]
    public Vector2 size = new Vector2(0.25f, 0.6f);

    private ParticleSystem motes;
    private ParticleSystem.Particle[] buffer;
    private bool flowing = true;
    private float owed;

    public static PowerStream Create(Vector3 source, Transform target, Color from, Color to)
    {
        var go = new GameObject("PowerStream");
        var stream = go.AddComponent<PowerStream>();
        stream.source = source;
        stream.target = target;
        stream.from = from;
        stream.to = to;
        stream.Build();
        return stream;
    }

    /// Everything let go at once: a great many motes thrown out in all directions from 'at' (fast ones
    /// that streak away, slower ones that hang and rise), turning from one colour to the other.
    public static void Burst(Vector3 at, Color from, Color to)
    {
        Throw(at, from, to, 700, 14f, 60f, new Vector2(1.2f, 3f), new Vector2(0.3f, 1.3f), 1.4f);
        Throw(at, to, Color.white, 320, 2f, 12f, new Vector2(2.2f, 4.5f), new Vector2(0.5f, 2f), 0.4f);
    }

    private static void Throw(Vector3 at, Color from, Color to, int count, float slow, float fast, Vector2 life, Vector2 size, float drag)
    {
        var go = new GameObject("PowerBurst");
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(slow, fast);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(from, to);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.03f;
        main.maxParticles = count + 10;
        main.useUnscaledTime = true;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.6f;

        var slowDown = ps.limitVelocityOverLifetime;
        slowDown.enabled = true;
        slowDown.drag = drag;
        slowDown.limit = 1000f;
        slowDown.dampen = 0f;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        Material spark = Resources.Load<Material>("GuideSpark");
        if (spark != null) rend.sharedMaterial = spark;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(count);
        ps.Play();
        Destroy(go, life.y + 1f);
    }

    private void Build()
    {
        motes = gameObject.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = motes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = 4f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = from;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;

        var emission = motes.emission;
        emission.enabled = false;   // placed by hand, round the source
        var shape = motes.shape;
        shape.enabled = false;

        var rend = GetComponent<ParticleSystemRenderer>();
        Material spark = Resources.Load<Material>("GuideSpark");
        if (spark != null) rend.sharedMaterial = spark;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        buffer = new ParticleSystem.Particle[500];
        motes.Play();
    }

    /// No new motes; the ones on their way still arrive, then the stream is gone.
    public void Stop()
    {
        flowing = false;
        Destroy(gameObject, 3f);
    }

    private void LateUpdate()
    {
        if (motes == null) return;
        float dt = Time.deltaTime;

        if (flowing)
        {
            owed += perSecond * dt;
            int count = Mathf.Min(40, Mathf.FloorToInt(owed));
            owed -= Mathf.FloorToInt(owed);
            for (int i = 0; i < count; i++)
            {
                var mote = new ParticleSystem.EmitParams();
                Vector3 off = Random.insideUnitSphere * spread;
                mote.position = source + off;
                mote.velocity = off.normalized * Random.Range(0.5f, 2f) + Vector3.up * Random.Range(0.3f, 1.5f);
                motes.Emit(mote, 1);
            }
        }

        if (target == null) return;
        Vector3 goal = target.position;
        int n = motes.GetParticles(buffer);
        for (int i = 0; i < n; i++)
        {
            float age = 1f - buffer[i].remainingLifetime / Mathf.Max(0.01f, buffer[i].startLifetime);
            Vector3 way = goal - buffer[i].position;
            float distance = way.magnitude;
            if (distance < 0.5f) { buffer[i].remainingLifetime = 0f; continue; }
            // Loose at first, then pulled in harder and harder.
            float pull = Mathf.Clamp01(age * 5f);
            Vector3 wanted = way / distance * (5f + age * 60f);
            buffer[i].velocity = Vector3.Lerp(buffer[i].velocity, wanted, Mathf.Clamp01(dt * (1.5f + pull * 8f)));
            buffer[i].startColor = Color.Lerp(from, to, Mathf.Clamp01(1f - distance / 3f));   // its own colour until it is nearly there
        }
        motes.SetParticles(buffer, n);
    }
}
