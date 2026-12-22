using UnityEngine;

/// DUDU, the guide: a small glowing ball that floats beside the player,
/// bobbing, with a ribbon of light and a trail of sparks behind it when it moves. Built in
/// code (a sphere, a light, a particle trail); its two materials are
/// Resources/GuideOrb and Resources/GuideSpark.
public class GuideSpirit : MonoBehaviour
{
    [Tooltip("Where it floats, from the player: x to their right (of the screen), y up.")]
    public Vector2 offset = new Vector2(1.6f, 2.3f);
    [Tooltip("How fast it catches up with the player (higher = tighter).")]
    public float follow = 4f;
    public float bobHeight = 0.25f;
    public float bobSpeed = 2.2f;
    public float size = 0.65f;
    // The size the story's scenes were made for: where it swells there (taking the altars' power, bursting), it
    // grows from this, so it ends as big as it always did however big it is made beside the player.
    private const float StorySize = 0.45f;
    public Color glow = new Color(0.55f, 0.95f, 1f);

    private Transform player;
    private Transform ball;
    private Light lamp;
    private bool free;          // flying to a point of its own instead of following
    private Vector3 freeTarget;
    private float freeSpeed;
    private float swell = 1f;

    public static GuideSpirit Create(Transform player)
    {
        var go = new GameObject("DUDU");
        var g = go.AddComponent<GuideSpirit>();
        g.player = player;
        go.transform.position = g.Home();
        g.Build();
        return g;
    }

    private void Build()
    {
        GameObject sphere = Primitives.Create(PrimitiveType.Sphere);
        sphere.name = "Orb";
        var col = sphere.GetComponent<Collider>();
        if (col != null) Destroy(col);
        ball = sphere.transform;
        ball.SetParent(transform, false);
        ball.localScale = Vector3.one * size;
        var rend = sphere.GetComponent<Renderer>();
        Material orb = Resources.Load<Material>("GuideOrb");
        if (orb != null) rend.sharedMaterial = orb;
        else rend.material.color = glow;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        lamp = gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = glow;
        lamp.range = 7f;
        lamp.intensity = 2.5f;
        lamp.shadows = LightShadows.None;

        // Sparks left behind as it moves (and a few while it hovers).
        var sparks = new GameObject("Sparks");
        sparks.transform.SetParent(transform, false);
        var ps = sparks.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
        main.startColor = new ParticleSystem.MinMaxGradient(glow, Color.white);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.03f;
        main.maxParticles = 200;
        main.useUnscaledTime = false;

        var emission = ps.emission;
        emission.rateOverTime = 5f;
        emission.rateOverDistance = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * 0.4f;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var psRend = sparks.GetComponent<ParticleSystemRenderer>();
        Material spark = Resources.Load<Material>("GuideSpark");
        if (spark != null) psRend.sharedMaterial = spark;
        psRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
        sparkles = ps;

        // A ribbon of light behind it as it moves, thinning to nothing.
        tail = sphere.AddComponent<TrailRenderer>();
        tail.time = 0.6f;
        tail.minVertexDistance = 0.08f;
        tail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        tail.widthMultiplier = size * 0.85f;
        tail.numCapVertices = 4;
        tail.sharedMaterial = spark != null ? spark : Resources.Load<Material>("ShardTrail");
        tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        TailColour(glow);
    }

    private TrailRenderer tail;
    private ParticleSystem sparkles;

    private void TailColour(Color color)
    {
        if (tail == null) return;
        tail.startColor = new Color(color.r, color.g, color.b, 0.85f);
        tail.endColor = new Color(color.r, color.g, color.b, 0f);
    }

    /// Its place beside the player (to the right of the screen).
    private Vector3 Home()
    {
        if (player == null) return transform.position;
        Camera cam = Camera.main;
        Vector3 right = cam != null ? cam.transform.right : Vector3.right;
        right.y = 0f;
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        return player.position + right.normalized * offset.x + Vector3.up * offset.y;
    }

    private void Update()
    {
        // The story also plays while the game is frozen.
        float dt = Time.unscaledDeltaTime;

        if (free) transform.position = Vector3.MoveTowards(transform.position, freeTarget, freeSpeed * dt);
        else if (player != null) transform.position = Vector3.Lerp(transform.position, Home(), 1f - Mathf.Exp(-follow * dt));

        if (ball != null)
        {
            ball.localPosition = Vector3.up * (Mathf.Sin(Time.unscaledTime * bobSpeed) * bobHeight);
            ball.localScale = Vector3.one * Across();
        }
    }

    /// Leaves the player and flies to 'point'.
    public void FlyTo(Vector3 point, float speed)
    {
        free = true;
        freeTarget = point;
        freeSpeed = speed;
    }

    /// How wide the ball is now.
    private float Across()
    {
        return Mathf.Max(size * Mathf.Min(swell, 1f), StorySize * swell);
    }

    /// Out of sight (its light stays) while its likeness flies over the screen (GuideTour), and back.
    public void Show(bool on)
    {
        if (ball != null) { var rend = ball.GetComponent<Renderer>(); if (rend != null) rend.enabled = on; }
        if (tail != null) { tail.emitting = on; if (on) tail.Clear(); }
        if (sparkles != null) { var emission = sparkles.emission; emission.enabled = on; }
    }

    /// Grows (1 = its usual size) and shines brighter with it.
    public void Swell(float scale)
    {
        swell = scale;
        if (tail != null) tail.widthMultiplier = Across() * 0.85f;
        if (lamp != null)
        {
            lamp.intensity = 2.5f * scale;
            lamp.range = 7f + scale * 2f;
        }
    }

    /// Its light and its body turn 'color' (the guide showing what it is).
    public void Tint(Color color)
    {
        if (lamp != null) lamp.color = color;
        TailColour(color);
        if (ball == null) return;
        var rend = ball.GetComponent<Renderer>();
        if (rend == null) return;
        Material m = rend.material;   // its own copy from here on
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 2f);
    }

    /// Is at 'point' at once and stays there.
    public void Place(Vector3 point)
    {
        free = true;
        freeTarget = point;
        transform.position = point;
        if (tail != null) tail.Clear();   // (no streak across the jump)
    }

    public void Vanish()
    {
        Destroy(gameObject);
    }
}
