using UnityEngine;

/// One patch of mud a Soil enemy left (MudTrail): for 'life' seconds the
/// player within 'radius' of it is slowed to 'slow' of their speed.
public class MudPatch : MonoBehaviour
{
    public float life = 3f;
    public float radius = 1.2f;
    public float slow = 0.6f;

    /// How wide (radius) the mud effect is as it comes out of its prefab.
    private const float VfxRadius = 1.3f;
    /// The share of its life it lies at full size; after that it draws in to nothing.
    private const float HoldUntil = 0.75f;
    /// How far above the enemy's feet the mud is drawn: over a road lying a little above the ground it walks on.
    private const float Lift = 0.12f;

    private float age;
    private Transform player;
    private PlayerMove move;

    public static MudPatch Create(Vector3 at, float life, float radius, float slow, GameObject vfxPrefab)
    {
        var go = new GameObject("MudPatch");
        go.transform.position = at;
        var p = go.AddComponent<MudPatch>();
        p.life = life; p.radius = radius; p.slow = slow;
        if (vfxPrefab != null)
        {
            // The mud is drawn as wide as it slows, and for as long: the effect is built VfxRadius wide and a few
            // seconds long, shrinking all the while - here it holds its size and only draws in at the end, as the slow does.
            GameObject look = Instantiate(vfxPrefab, at + Vector3.up * Lift, Quaternion.identity, go.transform);
            look.transform.localScale *= radius / VfxRadius;
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                float lasts = main.startLifetime.constantMax;
                if (lasts > 0.05f) main.simulationSpeed = lasts / Mathf.Max(0.1f, life);
                var size = ps.sizeOverLifetime;
                if (size.enabled) size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.6f), new Keyframe(0.06f, 1f), new Keyframe(HoldUntil, 1f), new Keyframe(1f, 0f)));
            }
        }
        return p;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
            move = p.GetComponent<PlayerMove>();
        }
        if (move == null) return;

        Vector3 d = player.position - transform.position;
        d.y = 0f;
        // (it slows as far as it is drawn: full size, then drawing in)
        float reach = radius * Mathf.Clamp01((1f - age / life) / (1f - HoldUntil));
        if (d.magnitude <= reach) move.ApplySlow(slow, 0.2f); // wears off soon after stepping out
    }
}
