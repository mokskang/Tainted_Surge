using UnityEngine;

/// A Land Mine. After a short arming delay it waits on the ground until an
/// enemy's body comes within triggerRadius, then blows up: every enemy
/// whose body is within explosionRadius takes 'damage'. Distances are
/// measured along the ground from the edge of each enemy's body, so big
/// enemies set it off as soon as they touch it. Lv 5 branches add a stun
/// or a lingering radiation zone.
public class Mine : MonoBehaviour
{
    public float armTime = 0.4f;
    public float triggerRadius = 1.5f;
    public float explosionRadius = 3f;
    public float damage = 20f;
    public GameObject explosionVfxPrefab;
    // The explosion effect is scaled by this (it grows with the blast).
    public float vfxScale = 1f;

    // Purifying Mine: enemies caught in the blast are stunned this long.
    public float stunSeconds;

    // Nuclear Blast: radiation left on the blast area for this long, hurting
    // enemies inside every RadiationTick seconds.
    public float radiationSeconds;
    public float radiationDamagePerTick;
    // Its look (haze, rising signs), built for radiationVfxRadius and scaled to the area.
    public GameObject radiationVfxPrefab;
    public float radiationVfxRadius = 21f;

    private const float RadiationTick = 0.5f;

    private bool armed;

    private void Update()
    {
        if (!armed)
        {
            armTime -= Time.deltaTime;
            if (armTime <= 0f) armed = true;
            return;
        }

        foreach (var e in EnemyChase.Tagged())
        {
            if (DistanceToBody(e) <= triggerRadius)
            {
                Explode();
                return;
            }
        }
    }

    private void Explode()
    {
        AudioManager.Play(radiationSeconds > 0f ? "NuclearExplode" : "MineExplode", radiationSeconds > 0f ? 1f : 0.55f);
        GameObject vfx = VfxSpawner.Spawn(explosionVfxPrefab, transform.position, Quaternion.identity);
        if (vfx != null)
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
            if (chase == null) continue;
            chase.TakeDamage(damage);
            if (stunSeconds > 0f) chase.Stun(stunSeconds);
        }

        if (radiationSeconds > 0f)
        {
            var radiation = CorrosiveCloud.Create(transform.position, explosionRadius, radiationDamagePerTick, RadiationTick,
                                                  radiationSeconds, null, new Color(0.45f, 0.9f, 0.2f, 0.6f), "Radiation");
            if (radiation != null && radiationVfxRadius > 0f)
                radiation.AttachVfx(radiationVfxPrefab, explosionRadius / radiationVfxRadius);
        }

        Destroy(gameObject);
    }

    /// Along the ground, from the mine to the edge of the enemy's body.
    private float DistanceToBody(GameObject enemy)
    {
        Vector3 offset = enemy.transform.position - transform.position;
        offset.y = 0f;
        var chase = enemy.GetComponent<EnemyChase>();
        float body = chase != null ? chase.bodyRadius : 0f;
        return Mathf.Max(0f, offset.magnitude - body);
    }
}
