using System.Collections.Generic;
using UnityEngine;

/// Haze for a boss's attacks: soft drifting puffs (the FogHaze look -
/// Resources/BossHaze) instead of solid shapes.
///
///  - HazeField: one particle system for a whole pattern of fog on the
///    ground (the air boss's spiral). Each spot added is kept filled with
///    slow, see-through puffs for as long as it lasts, so a hundred spots
///    cost one system, not a hundred.
///  - HazeBall: a thick knot of haze carried by something that flies (the
///    air boss's toxic shots); it leaves a short wisp behind it.
public static class BossHaze
{
    private static Material material;

    public static Material Material
    {
        get
        {
            if (material == null) material = Resources.Load<Material>("BossHaze");
            return material;
        }
    }

    /// A particle system set up for puffs of haze; nothing is emitted by itself.
    public static ParticleSystem Make(Transform parent, string name, int maxParticles)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = 0f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        // Each puff swells a little as it goes, turns slowly, and fades in and out.
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.25f));
        var turn = ps.rotationOverLifetime;
        turn.enabled = true;
        turn.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (Material != null) rend.sharedMaterial = Material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.sortMode = ParticleSystemSortMode.OldestInFront;
        ps.Play();
        return ps;
    }
}

/// Fog lying on many spots of the ground at once (see BossHaze).
public class HazeField : MonoBehaviour
{
    [Tooltip("Puffs kept over each spot at any moment.")]
    public float puffsPerSpot = 3f;
    public Vector2 puffSeconds = new Vector2(1.6f, 2.6f);
    [Tooltip("A puff's size, x the spot's radius (smallest, biggest).")]
    public Vector2 puffSize = new Vector2(2.2f, 3.2f);
    [Tooltip("How high over the ground the puffs hang, in metres (lowest, highest).")]
    public Vector2 height = new Vector2(0.5f, 1.6f);
    public Color colorA = new Color(0.7f, 0.85f, 0.25f, 0.3f);
    public Color colorB = new Color(0.8f, 0.75f, 0.35f, 0.22f);

    private struct Spot
    {
        public Vector3 at;
        public float radius, until;
    }

    private readonly List<Spot> spots = new List<Spot>();
    private ParticleSystem puffs;
    private float owed;

    public static HazeField Create(string name, Color a, Color b)
    {
        var field = new GameObject(name).AddComponent<HazeField>();
        field.colorA = a;
        field.colorB = b;
        field.puffs = BossHaze.Make(field.transform, "Puffs", 1500);
        return field;
    }

    /// Fog over the spot 'at' (on the ground), 'radius' wide, for 'seconds'.
    public void Add(Vector3 at, float radius, float seconds)
    {
        spots.Add(new Spot { at = at, radius = radius, until = Time.time + seconds });
        // It is there at once, not after its first puff happens to come.
        Puff(spots[spots.Count - 1]);
        Puff(spots[spots.Count - 1]);
    }

    private void Puff(Spot spot)
    {
        if (puffs == null) return;
        Vector2 off = Random.insideUnitCircle * spot.radius * 0.6f;
        var p = new ParticleSystem.EmitParams();
        p.position = spot.at + new Vector3(off.x, Random.Range(height.x, height.y), off.y);
        p.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.05f, 0.3f), Random.Range(-0.3f, 0.3f));
        // (its last puffs are over when the spot is)
        p.startLifetime = Mathf.Min(Random.Range(puffSeconds.x, puffSeconds.y), Mathf.Max(0.4f, spot.until - Time.time + 0.4f));
        p.startSize = spot.radius * Random.Range(puffSize.x, puffSize.y);
        p.startColor = Color.Lerp(colorA, colorB, Random.value);
        puffs.Emit(p, 1);
    }

    private void Update()
    {
        float now = Time.time;
        for (int i = spots.Count - 1; i >= 0; i--)
            if (spots[i].until <= now) spots.RemoveAt(i);

        if (spots.Count == 0)
        {
            // Nothing left to keep filled: gone once the last puffs have faded.
            if (puffs != null && puffs.particleCount == 0) Destroy(gameObject);
            return;
        }

        float life = (puffSeconds.x + puffSeconds.y) * 0.5f;
        owed += spots.Count * puffsPerSpot / life * Time.deltaTime;
        int count = Mathf.Min(120, Mathf.FloorToInt(owed));
        owed -= Mathf.FloorToInt(owed);
        for (int i = 0; i < count; i++) Puff(spots[Random.Range(0, spots.Count)]);
    }
}

/// A thick knot of haze on something that flies (see BossHaze). Put on the flying object.
public class HazeBall : MonoBehaviour
{
    public float radius = 0.5f;
    public Color colorA = new Color(0.6f, 1f, 0.1f, 0.9f);
    public Color colorB = new Color(0.95f, 0.9f, 0.2f, 0.8f);
    [Tooltip("Puffs a second: these stay where they appear, so the ball leaves a wisp behind it.")]
    public float perSecond = 26f;

    private ParticleSystem puffs;
    private float owed;

    public static HazeBall Attach(GameObject carrier, float radius, Color a, Color b)
    {
        // The carrier's own solid look gives way to the haze.
        foreach (Renderer r in carrier.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var ball = carrier.AddComponent<HazeBall>();
        ball.radius = radius;
        ball.colorA = a;
        ball.colorB = b;
        // Its own object, not the carrier's child: the wisp outlives the shot by a moment instead of vanishing with it.
        ball.puffs = BossHaze.Make(null, "HazeBallPuffs", 200);
        return ball;
    }

    private void Update()
    {
        if (puffs == null) return;
        owed += perSecond * Time.deltaTime;
        int count = Mathf.FloorToInt(owed);
        owed -= count;
        for (int i = 0; i < count; i++)
        {
            var p = new ParticleSystem.EmitParams();
            p.position = transform.position + Random.insideUnitSphere * radius * 0.5f;
            p.velocity = Random.insideUnitSphere * 0.4f;
            p.startLifetime = Random.Range(0.35f, 0.7f);
            p.startSize = radius * Random.Range(2.6f, 3.8f);
            p.startColor = Color.Lerp(colorA, colorB, Random.value);
            puffs.Emit(p, 1);
        }
    }

    private void OnDestroy()
    {
        if (puffs != null) Destroy(puffs.gameObject, 1f);
    }
}
