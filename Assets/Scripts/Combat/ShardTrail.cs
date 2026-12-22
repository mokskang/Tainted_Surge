using UnityEngine;

/// The streak behind a Floating Shard. It is not left behind in the world
/// like an ordinary trail: it is drawn afresh every frame as a piece of
/// the shard's own circle round the player, so it stays a clean arc
/// however the player moves. A plain shard has one white streak; a Lv 5
/// branch adds a wider coloured glow round it and sparks flying off.
/// Behind the streak a much longer, very faint one lingers - the
/// afterimage of where the shard has been.
public class ShardTrail : MonoBehaviour
{
    private const int Points = 30;

    private LineRenderer core, glow, ghost;
    private ParticleSystem sparks;
    private readonly Vector3[] arcPoints = new Vector3[Points];

    public static ShardTrail Create(Transform shard)
    {
        var go = new GameObject("ShardTrail");
        go.transform.SetParent(shard, false);
        return go.AddComponent<ShardTrail>();
    }

    /// 'headAngle' is where the shard is on its circle (radians) and
    /// 'arc' how far back the streak reaches (radians; its sign is the
    /// way the shard has come from). 'glowColor' black = no glow.
    public void Draw(Vector3 centre, float radius, float headAngle, float arc, float width,
                     Color coreColor, Color glowColor, float glowWidth, float sparkRate, float sparkSize,
                     float ghostArc, Color ghostColor)
    {
        // The afterimage first (it uses the same list of points).
        bool lingering = ghostColor.maxColorComponent > 0.001f && Mathf.Abs(ghostArc) > Mathf.Abs(arc);
        if (lingering && ghost == null) ghost = MakeLine("Afterimage", -1);
        if (ghost != null)
        {
            ghost.enabled = lingering;
            if (lingering)
            {
                Arc(centre, radius, headAngle, ghostArc);
                Show(ghost, width * 1.15f, ghostColor);
            }
        }

        Arc(centre, radius, headAngle, arc);

        if (core == null) core = MakeLine("Core", 1);
        Show(core, width, coreColor);

        bool glowing = glowColor.maxColorComponent > 0.001f && glowWidth > 0f;
        if (glowing && glow == null) glow = MakeLine("Glow", 0);
        if (glow != null)
        {
            glow.enabled = glowing;
            if (glowing) Show(glow, glowWidth, glowColor);
        }

        if (sparkRate > 0f && sparks == null) sparks = MakeSparks();
        if (sparks != null)
        {
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = sparkRate;
            ParticleSystem.MainModule main = sparks.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, glowing ? Bright(glowColor) : coreColor);
            main.startSize = new ParticleSystem.MinMaxCurve(sparkSize * 0.4f, sparkSize);
            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.radius = sparkSize * 2.5f;
            sparks.transform.position = arcPoints[0];
        }
    }

    private void Arc(Vector3 centre, float radius, float headAngle, float arc)
    {
        for (int i = 0; i < Points; i++)
        {
            float a = headAngle - arc * i / (Points - 1);
            arcPoints[i] = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
        }
    }

    private void Show(LineRenderer line, float width, Color color)
    {
        line.widthMultiplier = width;
        line.SetPositions(arcPoints);
        line.material.SetColor("_Color", color);
    }

    /// The colour at full strength (a glow colour can be very bright or dim).
    private static Color Bright(Color c)
    {
        float m = Mathf.Max(0.001f, c.maxColorComponent);
        return new Color(c.r / m, c.g / m, c.b / m, 1f);
    }

    private LineRenderer MakeLine(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = Points;
        line.numCapVertices = 4;
        line.numCornerVertices = 2;
        line.alignment = LineAlignment.View;
        line.textureMode = LineTextureMode.Stretch;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = order;
        // Full width and strength at the shard, thinning and fading to nothing.
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.25f, 0.8f), new Keyframe(1f, 0f));
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.3f), new GradientAlphaKey(0f, 1f) });
        line.colorGradient = fade;
        line.sharedMaterial = Resources.Load<Material>("ShardTrail");
        return line;
    }

    /// Sparks thrown off the shard and left behind in the world.
    private ParticleSystem MakeSparks()
    {
        var go = new GameObject("Sparks");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 2.4f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.gravityModifier = -0.15f;
        main.maxParticles = 400;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Play();
        return ps;
    }

    private void OnDestroy()
    {
        // Each line has its own copy of the material (for its colour).
        if (core != null && core.material != null) Destroy(core.material);
        if (glow != null && glow.material != null) Destroy(glow.material);
        if (ghost != null && ghost.material != null) Destroy(ghost.material);
    }
}
