using UnityEngine;

/// A Guardian Drone in flight. It homes in on its target (or, with no
/// target, flies straight on), and blows up when it touches an enemy or its
/// flight time runs out: every enemy within explosionRadius (to the edge of
/// its body, along the ground) takes 'damage'. PlayerDrones launches it and
/// hears about the blast, to leave or recover scrap.
public class Drone : MonoBehaviour
{
    public Transform target;
    public Vector3 direction = Vector3.forward;
    public float speed = 10f;
    public float turnSpeed = 360f; // degrees a second
    public float lifetime = 3f;
    public float damage = 8f;
    public float explosionRadius = 2f;
    public float touchRadius = 0.3f;
    [Tooltip("Metres a second it climbs or dives to its target's height (or to cruiseY without one).")]
    public float climbSpeed = 4f;
    public float cruiseY = float.NaN;
    public GameObject explosionVfxPrefab;
    [Tooltip("The explosion effect's size, to match the blast.")]
    public float vfxScale = 1f;

    /// Called with the blast position when the drone blows up.
    public System.Action<Vector3> exploded;

    private bool done;

    private void Update()
    {
        lifetime -= Time.deltaTime;
        if (lifetime <= 0f) { Explode(); return; }

        if (target != null)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
                direction = Vector3.RotateTowards(direction, toTarget.normalized, turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        transform.position += direction * (speed * Time.deltaTime);

        // Drones leave the carrier up in the air: settle to the target's
        // middle (or the cruise height) on the way, nose following.
        float wantY = target != null ? EnemyChase.AimPoint(target.gameObject).y : cruiseY;
        Vector3 p = transform.position;
        float climb = 0f;
        if (!float.IsNaN(wantY))
        {
            float newY = Mathf.MoveTowards(p.y, wantY, climbSpeed * Time.deltaTime);
            climb = newY - p.y;
            p.y = newY;
            transform.position = p;
        }
        Vector3 travel = direction * (speed * Time.deltaTime) + Vector3.up * climb;
        if (travel.sqrMagnitude > 1e-8f) transform.rotation = Quaternion.LookRotation(travel.normalized, Vector3.up);

        foreach (var e in EnemyChase.Tagged())
        {
            if (DistanceToBody(e) <= touchRadius) { Explode(); return; }
        }
    }

    private void Explode()
    {
        if (done) return;
        done = true;

        GameObject vfx = VfxSpawner.Spawn(explosionVfxPrefab, transform.position, Quaternion.identity);
        if (vfx != null && !Mathf.Approximately(vfxScale, 1f))
        {
            vfx.transform.localScale *= vfxScale;
            foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }
        foreach (var e in EnemyChase.Tagged())
        {
            if (DistanceToBody(e) > explosionRadius) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damage, false);
        }

        exploded?.Invoke(transform.position);
        Destroy(gameObject);
    }

    private float DistanceToBody(GameObject enemy)
    {
        Vector3 offset = enemy.transform.position - transform.position;
        offset.y = 0f;
        var chase = enemy.GetComponent<EnemyChase>();
        return Mathf.Max(0f, offset.magnitude - (chase != null ? chase.bodyRadius : 0f));
    }
}
