using UnityEngine;

/// The fumes a Fume Spirit leaves: after 'delay' seconds they spread for
/// 'duration' seconds, hurting the player inside 'radius' every tick.
public class FumeCloud : MonoBehaviour
{
    public float delay = 1f;
    public float duration = 3f;
    public float radius = 2.5f;
    public float damagePerSecond = 5f;
    public float tickInterval = 0.5f;
    public GameObject vfxPrefab;
    public float vfxRadius = 2.5f;

    private float age;
    private float tickTimer;
    private GameObject vfx;
    private bool active;

    public bool Active => active;

    public static FumeCloud Create(Vector3 at, float delay, float duration, float radius, float dps, GameObject vfxPrefab, float vfxRadius)
    {
        var go = new GameObject("FumeCloud");
        go.transform.position = at;
        var f = go.AddComponent<FumeCloud>();
        f.delay = delay; f.duration = duration; f.radius = radius; f.damagePerSecond = dps;
        f.vfxPrefab = vfxPrefab; f.vfxRadius = vfxRadius;
        return f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (!active)
        {
            if (age < delay) return;
            active = true;
            tickTimer = 0f;
            if (vfxPrefab != null)
            {
                vfx = Instantiate(vfxPrefab, transform.position, Quaternion.identity, transform);
                if (vfxRadius > 0f) vfx.transform.localScale *= radius / vfxRadius;
            }
        }

        if (age >= delay + duration) { Finish(); return; }

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer += tickInterval;

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        Vector3 d = player.transform.position - transform.position;
        d.y = 0f;
        if (d.magnitude > radius) return;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(damagePerSecond * tickInterval);
    }

    /// Stops the fumes; what is already drawn drifts off before it goes.
    private void Finish()
    {
        float linger = 0f;
        if (vfx != null)
        {
            foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
            }
            vfx.transform.SetParent(null, true);
            Destroy(vfx, linger);
        }
        Destroy(gameObject);
    }
}
