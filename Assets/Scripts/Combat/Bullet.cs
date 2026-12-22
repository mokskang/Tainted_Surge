using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    public Vector3 velocity;
    public float life = 3f;
    public float damage = 10f;
    public int chainsRemaining;
    public float chainRadius = 6f;
    public Material zapMaterial;
    public GameObject chainVfxPrefab;
    public GameObject impactVfxPrefab;
    public int pierceRemaining;

    // Splash (Acid Spikes): every hit also deals this share of the bullet's
    // damage to the other enemies within explosionRadius (0 = off).
    public float explosionFraction;
    public float explosionRadius = 2f;
    public GameObject explosionVfxPrefab;

    // Piercing Rounds Lv 5: each enemy already pierced adds this share of
    // damage to the next hit, up to maxPierceBonus (0 = off).
    public float damagePerPierce;
    public float maxPierceBonus = 0.5f;

    // Scrap Scatter Lv 5: on its first hit the bullet bursts into this many
    // fragments (0 = off), each with fragmentDamageFraction of its damage.
    public int splitInto;
    public float fragmentDamageFraction = 0.4f;

    // The bullet's look (set by UseModel); fragments take a smaller copy.
    private GameObject modelPrefab;
    private float modelScale = 1f;

    /// Called with the enemy's position when this bullet's direct hit kills
    /// it (not its splash). Vine Spirit's Healing Bloom listens for this.
    public System.Action<Vector3> killed;
    /// Called at every hit: where it struck, and the way back along its flight (level with the ground).
    public System.Action<Vector3, Vector3> struckAt;

    private const float FragmentSpread = 45f; // degrees either side of straight on
    private const float FragmentLife = 0.6f;
    private const float FragmentSize = 0.18f;
    private const float FragmentModelShare = 0.6f; // a fragment's model, next to the bullet's

    private readonly HashSet<GameObject> hitSet = new HashSet<GameObject>();
    private int enemiesPierced;

    /// A plain bullet: a small trigger sphere flying at 'velocity' (moved by
    /// hand in Update) for 'life' seconds. Set its extras on what this returns.
    public static Bullet Spawn(Vector3 position, Vector3 velocity, float damage, float life, float size)
    {
        GameObject go = Primitives.Create(PrimitiveType.Sphere);
        go.name = "Bullet";
        go.transform.position = position;
        go.transform.localScale = Vector3.one * size;
        go.GetComponent<Collider>().isTrigger = true;

        // Trigger callbacks need a Rigidbody on at least one side of the
        // collision; the bullet is moved by hand, not physics, so
        // gravity/forces stay off.
        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        var b = go.AddComponent<Bullet>();
        b.velocity = velocity;
        b.damage = damage;
        b.life = life;
        return b;
    }

    /// Shows 'prefab' instead of the plain sphere, at the prefab's own size
    /// times 'scale' and turned so its forward (Z) points the way the bullet
    /// flies. The model's colliders are switched off: the bullet's own
    /// trigger sphere still does the hitting.
    public void UseModel(GameObject prefab, float scale = 1f)
    {
        if (prefab == null) return;
        modelPrefab = prefab;
        modelScale = scale;

        var rend = GetComponent<Renderer>();
        if (rend != null) rend.enabled = false;

        GameObject model = Instantiate(prefab, transform);
        model.name = "Model";
        foreach (var col in model.GetComponentsInChildren<Collider>()) col.enabled = false;
        model.transform.localPosition = Vector3.zero;
        float own = Mathf.Max(0.0001f, transform.localScale.x);
        model.transform.localScale = prefab.transform.localScale * (scale / own);
        if (velocity.sqrMagnitude > 0f)
            model.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up) * prefab.transform.localRotation;
    }

    /// Locked on (Vine Spirit's spikes): the bullet turns toward this enemy every frame and cannot miss it.
    /// If the enemy dies first it flies on the way it was going.
    [System.NonSerialized] public GameObject lockedOn;
    /// A bullet flying downward levels out when it comes down to this height (NaN = it never does).
    [System.NonSerialized] public float levelAt = float.NaN;

    private void Update()
    {
        if (lockedOn != null)
        {
            var locked = lockedOn.GetComponent<EnemyChase>();
            if (locked == null || locked.IsDead || hitSet.Contains(lockedOn)) lockedOn = null;
            else
            {
                Vector3 to = EnemyChase.AimPoint(lockedOn) - transform.position;
                float speed = velocity.magnitude, step = speed * Time.deltaTime;
                if (to.magnitude <= step + 0.3f)
                {
                    // There: the hit is counted here, in case the body's collider would have been flown past.
                    GameObject target = lockedOn;
                    lockedOn = null;
                    transform.position += to;
                    HitEnemy(target, true);
                    Destroy(gameObject);
                    return;
                }
                Vector3 turned = to.normalized * speed;
                if (velocity.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.FromToRotation(velocity, turned) * transform.rotation;
                velocity = turned;
            }
        }
        transform.position += velocity * Time.deltaTime;

        // Shot downward from overhead (the Needle Storm): at this height it levels out and flies on along the ground.
        if (!float.IsNaN(levelAt) && velocity.y < 0f && transform.position.y <= levelAt)
        {
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude > 0.0001f)
            {
                Vector3 level = flat.normalized * velocity.magnitude;
                transform.rotation = Quaternion.FromToRotation(velocity, level) * transform.rotation;
                velocity = level;
            }
            transform.position = new Vector3(transform.position.x, levelAt, transform.position.z);
            levelAt = float.NaN;
        }

        life -= Time.deltaTime;
        if (life <= 0f) Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        // What was touched is the enemy itself, or part of one: a boss's collider sits on its model, under the
        // object that is the enemy.
        GameObject enemy = other.gameObject;
        if (!enemy.CompareTag("Enemy"))
        {
            var owner = other.GetComponentInParent<EnemyChase>();
            if (owner == null || !owner.CompareTag("Enemy")) return;
            enemy = owner.gameObject;
        }
        if (hitSet.Contains(enemy)) return;

        HitEnemy(enemy, true);

        if (splitInto > 0)
        {
            Split();
            splitInto = 0; // only the first hit splits
        }

        // Pierce lets the bullet keep flying and hit something further
        // along its path, distinct from chaining (an instant jump to a
        // nearby target regardless of travel direction).
        if (pierceRemaining > 0) { pierceRemaining--; enemiesPierced++; return; }
        Destroy(gameObject);
    }

    /// 'struck' is true when the bullet itself touched the enemy (false for
    /// a chain jump): the impact effect then goes where it touched - on the
    /// enemy's surface, where it can be seen even on a big enemy - facing
    /// back the way the bullet came.
    private void HitEnemy(GameObject enemyObj, bool struck = false)
    {
        hitSet.Add(enemyObj);

        float hitDamage = damage * (1f + Mathf.Min(maxPierceBonus, damagePerPierce * enemiesPierced));
        var chase = enemyObj.GetComponent<EnemyChase>();
        if (chase != null)
        {
            bool wasAlive = !chase.IsDead;
            chase.TakeDamage(hitDamage);
            if (wasAlive && chase.IsDead) killed?.Invoke(enemyObj.transform.position);
        }

        Vector3 back = -velocity;
        back.y = 0f;
        if (struck && back.sqrMagnitude > 0.0001f)
            VfxSpawner.Spawn(impactVfxPrefab, transform.position, Quaternion.LookRotation(back, Vector3.up));
        else
            VfxSpawner.Spawn(impactVfxPrefab, EnemyChase.AimPoint(enemyObj), Quaternion.identity);
        if (struckAt != null)
            struckAt(struck ? transform.position : EnemyChase.AimPoint(enemyObj), back.sqrMagnitude > 0.0001f ? back.normalized : Vector3.up);
        if (explosionFraction > 0f) Explode(enemyObj, hitDamage);

        if (chainsRemaining <= 0) return;

        GameObject next = FindNearestUnhitEnemy(enemyObj.transform.position);
        if (next == null) return;

        ZapEffect.Spawn(EnemyChase.AimPoint(enemyObj), EnemyChase.AimPoint(next), zapMaterial);
        VfxSpawner.Spawn(chainVfxPrefab, EnemyChase.AimPoint(next), Quaternion.identity);

        chainsRemaining--;
        HitEnemy(next);
    }

    /// Splash around the enemy just hit: the others within explosionRadius
    /// (measured along the ground) take explosionFraction of the damage,
    /// without being knocked back.
    private void Explode(GameObject center, float hitDamage)
    {
        Vector3 at = center.transform.position;
        VfxSpawner.Spawn(explosionVfxPrefab, EnemyChase.AimPoint(center), Quaternion.identity);

        foreach (var e in EnemyChase.Tagged())
        {
            if (e == center) continue;

            Vector3 offset = e.transform.position - at;
            offset.y = 0f;
            if (offset.magnitude > explosionRadius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(hitDamage * explosionFraction, false);
        }
    }

    /// Fragments fan out forward from the hit (straight on and up to
    /// FragmentSpread degrees to either side). They skip the enemies this
    /// bullet has already hit, and don't pierce, explode or split.
    private void Split()
    {
        float speed = velocity.magnitude;
        if (speed <= 0f) return;
        Vector3 forward = velocity / speed;

        for (int i = 0; i < splitInto; i++)
        {
            float angle = splitInto == 1 ? 0f : Mathf.Lerp(-FragmentSpread, FragmentSpread, i / (float)(splitInto - 1));
            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * forward;

            Bullet fragment = Spawn(transform.position, dir * speed, damage * fragmentDamageFraction, FragmentLife, FragmentSize);
            fragment.impactVfxPrefab = impactVfxPrefab;
            fragment.UseModel(modelPrefab, modelScale * FragmentModelShare);
            fragment.hitSet.UnionWith(hitSet);
        }
    }

    private GameObject FindNearestUnhitEnemy(Vector3 from)
    {
        var enemies = EnemyChase.Tagged();
        GameObject nearest = null;
        float nearestDist = chainRadius;

        foreach (var e in enemies)
        {
            if (hitSet.Contains(e)) continue;

            float d = Vector3.Distance(from, e.transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = e;
            }
        }
        return nearest;
    }
}
