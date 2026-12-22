using UnityEngine;

/// Twinkling points of light (the star of Resources/PurifySparkle): each one flares, dims, flares again and goes
/// out. One particle system for the whole level, asked for a point whenever one is wanted.
public static class Twinkles
{
    private static ParticleSystem system;

    public static void Emit(Vector3 at, Vector3 velocity, float size, float seconds, Color colour)
    {
        if (system == null) Build();
        if (system == null) return;
        var p = new ParticleSystem.EmitParams();
        p.position = at;
        p.velocity = velocity;
        p.startSize = size;
        p.startLifetime = seconds;
        p.startColor = colour;
        p.rotation = Random.Range(0f, 360f);
        system.Emit(p, 1);
    }

    private static void Build()
    {
        Material star = Resources.Load<Material>("PurifySparkle");
        if (star == null) return;
        var go = new GameObject("Twinkles");
        system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 3000;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;

        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        // The twinkle: big, small, big again, gone.
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.1f), new Keyframe(0.18f, 1f), new Keyframe(0.42f, 0.45f), new Keyframe(0.66f, 0.95f), new Keyframe(1f, 0f)));

        var drag = system.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 1.2f;
        drag.limit = 1000f;
        drag.dampen = 0f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = star;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        system.Play();
    }
}
