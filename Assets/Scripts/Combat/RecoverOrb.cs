using UnityEngine;

/// Closed-Loop Recycling's look: a glowing orb (with its trail) that flies
/// in an arc from where a drone blew up back to the carrier, then lets its
/// trail fade and removes itself. Only for show - the recovery itself has
/// already counted.
public class RecoverOrb : MonoBehaviour
{
    public Transform target;
    public float flightTime = 0.7f;
    [Tooltip("How high the arc rises above the straight line, in metres.")]
    public float arcHeight = 2f;

    private Vector3 start;
    private Vector3 lastTarget;
    private float t;
    private bool arrived;
    private float linger;

    public static RecoverOrb Launch(GameObject prefab, Vector3 from, Transform to)
    {
        if (prefab == null || to == null) return null;
        GameObject go = Instantiate(prefab, from, Quaternion.identity);
        var orb = go.AddComponent<RecoverOrb>();
        orb.target = to;
        orb.start = from;
        orb.lastTarget = to.position;
        return orb;
    }

    private void Update()
    {
        if (arrived)
        {
            linger -= Time.deltaTime;
            if (linger <= 0f) Destroy(gameObject);
            return;
        }

        if (target != null) lastTarget = target.position;
        t += Time.deltaTime / Mathf.Max(0.01f, flightTime);
        float k = Mathf.Clamp01(t);
        float ease = k * k * (3f - 2f * k);
        Vector3 p = Vector3.Lerp(start, lastTarget, ease);
        p.y += Mathf.Sin(k * Mathf.PI) * arcHeight;
        transform.position = p;

        if (k >= 1f) Arrive();
    }

    /// Stops the orb glowing and its trail growing; what is drawn fades.
    private void Arrive()
    {
        arrived = true;
        linger = 0.05f;
        foreach (var trail in GetComponentsInChildren<TrailRenderer>())
        {
            trail.emitting = false;
            linger = Mathf.Max(linger, trail.time);
        }
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
        }
    }
}
