using UnityEngine;

/// A trail kept as its own object so it isn't cut off when what it follows
/// (a bullet, a drone) is destroyed: it follows it - a bullet facing the
/// way it flies, anything else turned as it is - and once it is gone it
/// stops emitting, lets what is already drawn
/// fade (the Trail Renderer's Time, the particles' lifetime) and removes
/// itself. Works with Trail Renderers and/or Particle Systems in the prefab.
public class TrailFollow : MonoBehaviour
{
    public Bullet bullet;
    public Transform target;

    private bool released;
    private float linger;

    public static TrailFollow Attach(GameObject prefab, Bullet bullet)
    {
        if (prefab == null || bullet == null) return null;
        Vector3 v = bullet.velocity;
        Quaternion facing = v.sqrMagnitude > 0f ? Quaternion.LookRotation(v.normalized, Vector3.up) : Quaternion.identity;
        GameObject go = Instantiate(prefab, bullet.transform.position, facing);
        var follow = go.AddComponent<TrailFollow>();
        follow.bullet = bullet;
        return follow;
    }

    /// A trail that follows 'followed' (position and rotation).
    public static TrailFollow Attach(GameObject prefab, Transform followed)
    {
        if (prefab == null || followed == null) return null;
        GameObject go = Instantiate(prefab, followed.position, followed.rotation);
        var follow = go.AddComponent<TrailFollow>();
        follow.target = followed;
        return follow;
    }

    private void LateUpdate()
    {
        if (!released)
        {
            if (bullet == null && target != null)
            {
                transform.SetPositionAndRotation(target.position, target.rotation);
                return;
            }
            if (bullet != null)
            {
                transform.position = bullet.transform.position;
                if (bullet.velocity.sqrMagnitude > 0f)
                    transform.rotation = Quaternion.LookRotation(bullet.velocity.normalized, Vector3.up);
                return;
            }
            Release();
        }

        linger -= Time.deltaTime;
        if (linger <= 0f) Destroy(gameObject);
    }

    private void Release()
    {
        released = true;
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
