using UnityEngine;

/// A blob of sludge (Sludge Spitter) flying in an arc to where the player
/// stood. On landing it splashes: the player within splashRadius is hurt.
public class SludgeBlob : MonoBehaviour
{
    public Vector3 from, to;
    public float flightTime = 0.9f;
    public float arcHeight = 3f;
    public float splashRadius = 1.6f;
    public float damage = 10f;
    public GameObject splashVfxPrefab;
    [Tooltip("The splash radius the splash effect was built for (0: shown at its own size).")]
    public float splashVfxRadius;

    /// Called where it lands, after the splash (e.g. to leave something there).
    public System.Action<Vector3> onLand;

    private float t;
    private GameObject trail;

    public static SludgeBlob Launch(Vector3 from, Vector3 to, float flightTime, float arcHeight, float splashRadius,
                                    float damage, GameObject prefab, Color color, GameObject splashVfx, GameObject trailVfx = null,
                                    float splashVfxRadius = 0f)
    {
        GameObject go;
        if (prefab != null) go = Instantiate(prefab, from, Quaternion.identity);
        else
        {
            go = Primitives.Create(PrimitiveType.Sphere);
            go.transform.localScale = Vector3.one * 0.6f;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = color;
        }
        go.name = "SludgeBlob";
        go.transform.position = from;
        var blob = go.AddComponent<SludgeBlob>();
        blob.from = from; blob.to = to;
        blob.flightTime = Mathf.Max(0.05f, flightTime);
        blob.arcHeight = arcHeight;
        blob.splashRadius = splashRadius;
        blob.damage = damage;
        blob.splashVfxPrefab = splashVfx;
        blob.splashVfxRadius = splashVfxRadius;
        if (trailVfx != null)
        {
            // The trail stays behind when the blob lands, letting its last drops fall.
            blob.trail = Instantiate(trailVfx, from, Quaternion.identity, go.transform);
        }
        return blob;
    }

    private void Update()
    {
        t += Time.deltaTime / flightTime;
        float k = Mathf.Clamp01(t);
        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += arcHeight * 4f * k * (1f - k);
        transform.position = p;
        if (k >= 1f) Land();
    }

    private void Land()
    {
        GameObject fx = VfxSpawner.Spawn(splashVfxPrefab, to, Quaternion.identity);
        if (fx != null && splashVfxRadius > 0f) fx.transform.localScale *= splashRadius / splashVfxRadius;
        if (trail != null)
        {
            float linger = 0f;
            foreach (var ps in trail.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
            }
            trail.transform.SetParent(null, true);
            Destroy(trail, linger);
        }
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Vector3 d = player.transform.position - to;
            d.y = 0f;
            if (d.magnitude <= splashRadius)
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(damage);
            }
        }
        if (onLand != null) onLand(to);
        Destroy(gameObject);
    }
}
