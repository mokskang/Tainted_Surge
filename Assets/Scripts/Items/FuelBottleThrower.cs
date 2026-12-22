using UnityEngine;

/// Fuel Bottle (item): every 'interval' seconds the player lobs a bottle of
/// fuel at the nearest enemy within 'range'; where it lands burns for
/// 'burnSeconds', 'damagePerSecond' to every enemy in 'radius' - flames over
/// the ground, ringed by a circle of light that marks how far they reach.
public class FuelBottleThrower : MonoBehaviour
{
    public float interval = 5f;
    public float range = 12f;
    public float flightTime = 0.7f;
    public float arcHeight = 3f;
    [Tooltip("How far the burning patch reaches (a little less than a toxic cloud).")]
    public float radius = 5f;
    public float burnSeconds = 3f;
    public float damagePerSecond = 20f;
    [Tooltip("The burning patch, built for a radius of 2.5.")]
    public GameObject fireVfxPrefab;
    public float fireVfxRadius = 2.5f;
    public GameObject bottlePrefab;
    public float bottleScale = 0.5f;

    private float timer;

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        GameObject target = Nearest();
        if (target == null) { timer = 0.5f; return; } // nothing to throw at: look again soon
        timer = interval;
        FuelBottle.Throw(transform.position + Vector3.up * 1f, target.transform.position, PlayerMove.FeetY(transform), this);
    }

    private GameObject Nearest()
    {
        GameObject best = null;
        float bestD = range;
        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude < bestD) { bestD = d.magnitude; best = e; }
        }
        return best;
    }

    /// Where a bottle lands: a patch that burns the enemies in it.
    public void Burn(Vector3 at)
    {
        const float tick = 0.5f;
        float r = radius * PlayerStats.AreaOf(this);
        var cloud = CorrosiveCloud.Create(at, r, damagePerSecond * tick, tick, burnSeconds, null, new Color(1f, 0.45f, 0.1f), "FuelFire");
        // The circle of light stays, marking the edge; the flames (if given) fill it.
        if (fireVfxPrefab == null || fireVfxRadius <= 0f) return;
        cloud.AttachVfx(fireVfxPrefab, r / fireVfxRadius);
    }
}
