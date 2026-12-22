using System.Collections.Generic;
using UnityEngine;

/// The wave of energy that sweeps over a level in the ending: a ring of
/// light on the ground, 'radius' out from where this object stands, with
/// a soft trail behind it and a curtain of light standing on its front.
/// Whoever owns it sets 'radius' every frame; the ring is rebuilt to match
/// (its width stays the same however big it gets).
///
/// The material is Resources/EndingWave (the GlowAdditive shader).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class EnergyWave : MonoBehaviour
{
    public float radius;
    [Tooltip("How far the glow trails behind the front, in metres.")]
    public float trail = 26f;
    [Tooltip("How far the glow reaches ahead of the front, in metres.")]
    public float lead = 2.5f;
    [Tooltip("Height of the curtain of light on the front.")]
    public float height = 16f;
    [Tooltip("How bright the glow lying on the ground is, next to the curtain (1 = as bright; lower lets what the wave changes underneath - the water turning clean - be seen).")]
    [Range(0f, 1f)] public float groundGlow = 1f;
    public int segments = 96;
    /// Stretches of the ring left out: asked for the middle of every piece (degrees, 0 = +X, turning toward +Z); true = not drawn.
    public System.Func<float, bool> skip;

    [Header("Motes carried along by the front")]
    [Tooltip("Blue motes a second along the stretch of the front the camera sees (0 = none).")]
    public float motesPerSecond = 260f;
    [Tooltip("How wide a stretch of the front gets motes, in metres (round the point nearest the camera).")]
    public float motesStretch = 170f;
    [Tooltip("They appear up to this high above the ground.")]
    public float motesHeight = 7f;
    [Tooltip("Their size, in metres (smallest, biggest).")]
    public Vector2 moteSize = new Vector2(0.35f, 1.2f);
    [Tooltip("How much of the front's speed they keep (1 = they ride with it, 0 = left where they appear).")]
    [Range(0f, 1.2f)] public float motesFollow = 0.75f;
    public Color moteColorA = new Color(0.3f, 0.7f, 1f);
    public Color moteColorB = new Color(0.75f, 0.95f, 1f);

    private ParticleSystem motes;
    private float lastRadius = -1f;
    private float owed;

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    public static EnergyWave Create(Vector3 at)
    {
        var go = new GameObject("EnergyWave");
        go.transform.position = at;
        var wave = go.AddComponent<EnergyWave>();
        var rend = go.GetComponent<MeshRenderer>();
        rend.sharedMaterial = Resources.Load<Material>("EndingWave");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (rend.sharedMaterial == null) Debug.LogWarning("EnergyWave: no material 'EndingWave' in a Resources folder.");
        return wave;
    }

    private void Awake()
    {
        mesh = new Mesh();
        mesh.name = "EnergyWave";
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void LateUpdate()
    {
        Build();
        Motes();
    }

    private void BuildMotes()
    {
        var go = new GameObject("WaveMotes");
        go.transform.SetParent(transform, false);
        motes = go.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = motes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(moteSize.x, moteSize.y);
        main.startColor = new ParticleSystem.MinMaxGradient(moteColorA, moteColorB);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;
        main.maxParticles = 1200;

        var emission = motes.emission;
        emission.enabled = false;   // placed by hand, along the front
        var shape = motes.shape;
        shape.enabled = false;

        var fade = motes.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        // They slow down as they go, falling behind the front.
        var drag = motes.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 1.2f;
        drag.limit = 1000f;
        drag.dampen = 0f;

        var size = motes.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.1f), new Keyframe(0.18f, 1f), new Keyframe(0.42f, 0.5f), new Keyframe(0.66f, 0.95f), new Keyframe(1f, 0f)));

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        motes.Play();
    }

    /// New motes on the stretch of the front nearest the camera, moving outward with it.
    private void Motes()
    {
        float dt = Time.deltaTime;
        float speed = lastRadius >= 0f && dt > 0f ? Mathf.Clamp((radius - lastRadius) / dt, 0f, 200f) : 0f;
        lastRadius = radius;
        if (motesPerSecond <= 0f || radius < 1f || dt <= 0f) return;
        if (motes == null) BuildMotes();

        Camera cam = Camera.main;
        Vector3 toView = cam != null ? cam.transform.position + cam.transform.forward * 40f - transform.position : Vector3.forward;
        float middle = Mathf.Atan2(toView.z, toView.x);
        float half = Mathf.Min(Mathf.PI, motesStretch * 0.5f / radius);

        owed += motesPerSecond * dt;
        int count = Mathf.Min(60, Mathf.FloorToInt(owed));
        owed -= Mathf.FloorToInt(owed);
        for (int i = 0; i < count; i++)
        {
            float a = middle + Random.Range(-half, half);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var mote = new ParticleSystem.EmitParams();
            mote.position = transform.position + dir * (radius + Random.Range(-3f, 1.5f)) + Vector3.up * Random.Range(0.2f, motesHeight);
            mote.velocity = dir * (speed * motesFollow * Random.Range(0.7f, 1.1f)) + Vector3.up * Random.Range(0.5f, 3f)
                          + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f));
            motes.Emit(mote, 1);
        }
    }

    private void Build()
    {
        int n = Mathf.Max(12, segments);
        float front = Mathf.Max(0.1f, radius);
        float back = Mathf.Max(0f, front - trail);
        float ahead = front + lead;

        vertices.Clear(); colors.Clear(); triangles.Clear();
        Color gone = new Color(1f, 1f, 1f, 0f), full = new Color(1f, 1f, 1f, Mathf.Clamp01(groundGlow)), curtain = new Color(1f, 1f, 1f, 0.85f);

        // Five rings of corners: trail's end, front, just ahead (all on the ground), and the curtain's foot and top.
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices.Add(dir * back);  colors.Add(gone);
            vertices.Add(dir * front); colors.Add(full);
            vertices.Add(dir * ahead); colors.Add(gone);
            vertices.Add(dir * front); colors.Add(curtain);
            vertices.Add(dir * front + Vector3.up * height); colors.Add(gone);
        }
        for (int i = 0; i < n; i++)
        {
            if (skip != null && skip((i + 0.5f) * 360f / n)) continue;
            int p = i * 5, q = (i + 1) * 5;
            Quad(p, p + 1, q + 1, q);           // the trail
            Quad(p + 1, p + 2, q + 2, q + 1);   // the leading edge
            Quad(p + 3, p + 4, q + 4, q + 3);   // the curtain
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        // Always drawn: the ring is far bigger than the screen.
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(ahead * 2f + 10f, height * 2f + 10f, ahead * 2f + 10f));
    }

    private void Quad(int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(a); triangles.Add(c); triangles.Add(d);
    }
}
