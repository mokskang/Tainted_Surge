using UnityEngine;

/// A fuel bottle in flight (Fuel Bottle item): an arc to where the enemy
/// stood, turning end over end with its wick alight - flames and a ribbon of
/// fire trail from its neck - then it bursts into a burning patch
/// (FuelBottleThrower.Burn).
public class FuelBottle : MonoBehaviour
{
    private Vector3 from, to;
    private float t;
    private FuelBottleThrower owner;
    private Transform spin;

    public static FuelBottle Throw(Vector3 from, Vector3 to, float groundY, FuelBottleThrower owner)
    {
        var go = new GameObject("FuelBottle");
        go.transform.position = from;
        // What turns: the bottle and the wick on it. (The object itself only flies.)
        Transform spin = new GameObject("Spin").transform;
        spin.SetParent(go.transform, false);

        Transform body;
        if (owner.bottlePrefab != null)
        {
            // The model as its prefab has it (stood upright, at its size), made the size wanted in flight.
            GameObject model = Instantiate(owner.bottlePrefab, from, owner.bottlePrefab.transform.rotation, spin);
            model.transform.localScale = owner.bottlePrefab.transform.localScale * Mathf.Max(0.01f, owner.bottleScale);
            foreach (Collider col in model.GetComponentsInChildren<Collider>()) Destroy(col);
            body = model.transform;
        }
        else
        {
            GameObject ball = Primitives.Create(PrimitiveType.Sphere);
            ball.transform.SetParent(spin, false);
            ball.transform.localScale = Vector3.one * 0.35f;
            var col = ball.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = ball.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.5f, 0.15f);
            body = ball.transform;
        }

        // Its middle goes on the point it turns about; its neck is the top of it.
        bool any = false;
        Bounds b = new Bounds(from, Vector3.one * 0.35f);
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.extents.sqrMagnitude <= 0f) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        body.position += from - b.center;
        Transform wick = new GameObject("Wick").transform;
        wick.SetParent(spin, false);
        wick.position = from + Vector3.up * b.extents.y;
        Light(wick, Mathf.Max(0.2f, Mathf.Max(b.size.x, b.size.z) * 0.6f), owner);

        var bottle = go.AddComponent<FuelBottle>();
        bottle.from = from; bottle.to = new Vector3(to.x, groundY, to.z); bottle.owner = owner; bottle.spin = spin;
        return bottle;
    }

    /// The burning wick: flames left behind along the flight, and a ribbon of fire thinning out after them.
    private static void Light(Transform wick, float size, FuelBottleThrower owner)
    {
        var ps = wick.gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.45f), new Color(1f, 0.5f, 0.12f));
        main.gravityModifier = -0.25f;   // flames rise
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 160;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 40f;
        emission.rateOverDistance = 7f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * 0.25f;
        // Bright at the wick, through orange to a dull red as it goes out.
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.35f), new GradientColorKey(new Color(0.75f, 0.14f, 0.04f), 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) });
        colour.color = new ParticleSystem.MinMaxGradient(fade);
        ParticleSystem.SizeOverLifetimeModule shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.15f)));

        // The flames of the burning patch, if its effect has some; otherwise the plain glowing mote.
        Material flame = null;
        if (owner != null && owner.fireVfxPrefab != null)
        {
            Transform flames = owner.fireVfxPrefab.transform.Find("Flames");
            var source = flames != null ? flames.GetComponent<ParticleSystemRenderer>() : owner.fireVfxPrefab.GetComponentInChildren<ParticleSystemRenderer>();
            if (source != null) flame = source.sharedMaterial;
        }
        var pr = wick.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = flame != null ? flame : Resources.Load<Material>("PurifySparkle");
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();

        var tail = wick.gameObject.AddComponent<TrailRenderer>();
        tail.time = 0.32f;
        tail.minVertexDistance = 0.06f;
        tail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        tail.widthMultiplier = size * 1.1f;
        tail.numCapVertices = 3;
        tail.sharedMaterial = Resources.Load<Material>("ShardTrail");
        tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tail.receiveShadows = false;
        tail.startColor = new Color(1f, 0.62f, 0.16f, 0.9f);
        tail.endColor = new Color(1f, 0.2f, 0.04f, 0f);
    }

    private void Update()
    {
        float flight = owner != null ? Mathf.Max(0.05f, owner.flightTime) : 0.7f;
        t += Time.deltaTime / flight;
        float k = Mathf.Clamp01(t);
        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += (owner != null ? owner.arcHeight : 3f) * 4f * k * (1f - k);
        transform.position = p;
        if (spin != null) spin.Rotate(400f * Time.deltaTime, 0f, 0f, Space.Self);
        if (k < 1f) return;
        if (owner != null) owner.Burn(to);
        Destroy(gameObject);
    }
}
