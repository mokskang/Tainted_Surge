using System.Collections.Generic;
using UnityEngine;

/// One-off sprays of small lights (sparks off a hit, drops of a splash) without making and throwing away an
/// object for each: a few particle systems that stay for the whole game and are asked for particles when a
/// spray is wanted. There is one system for every weight-and-drag the sprays use.
public static class SparkPool
{
    private static readonly Dictionary<int, ParticleSystem> systems = new Dictionary<int, ParticleSystem>();
    private static Material material;

    /// 'count' particles from 'at', within 'spread' degrees of 'dir'; speeds, sizes and lifetimes between the two
    /// numbers given; colours between 'a' and 'b'. 'gravity' pulls them down (0 = they float), 'drag' slows them.
    public static void Burst(Vector3 at, Vector3 dir, float spread, int count, Vector2 speed, Vector2 size, Vector2 life,
                             Color a, Color b, float gravity, float drag = 0f, float radius = 0.08f)
    {
        if (count <= 0) return;
        ParticleSystem ps = SystemFor(gravity, drag);
        if (ps == null) return;

        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up;
        float wide = Mathf.Tan(Mathf.Clamp(spread, 0f, 85f) * Mathf.Deg2Rad);
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            // Somewhere inside the cone: the way it points, pushed off sideways by up to its width.
            Vector3 side = Random.insideUnitSphere;
            side -= dir * Vector3.Dot(side, dir);
            Vector3 way = (dir + side * wide).normalized;
            p.position = at + Random.insideUnitSphere * radius;
            p.velocity = way * Random.Range(speed.x, speed.y);
            p.startSize = Random.Range(size.x, size.y);
            p.startLifetime = Random.Range(life.x, life.y);
            p.startColor = Color.Lerp(a, b, Random.value);
            ps.Emit(p, 1);
        }
    }

    private static ParticleSystem SystemFor(float gravity, float drag)
    {
        int key = Mathf.RoundToInt(gravity * 10f) * 1000 + Mathf.RoundToInt(drag * 10f);
        ParticleSystem ps;
        if (systems.TryGetValue(key, out ps) && ps != null) return ps;

        var go = new GameObject("SparkPool " + gravity + " / " + drag);
        Object.DontDestroyOnLoad(go);
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = 800;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        if (drag > 0f)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = drag;
            slow.limit = 1000f;
            slow.dampen = 0f;
        }
        ParticleSystem.SizeOverLifetimeModule shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f)));
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (material == null) material = Resources.Load<Material>("PurifySparkle");
        if (material != null) rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        systems[key] = ps;
        return ps;
    }
}
