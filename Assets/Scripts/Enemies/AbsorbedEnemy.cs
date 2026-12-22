using UnityEngine;

/// Put on an enemy that a pollution boss has swallowed. The enemy is taken
/// out of the fight at once (can't be targeted or hit, stops chasing, stops
/// hurting the player) and then streams into the boss, shrinking as it goes.
/// Its health has already been added to the boss by then - see
/// EnemySpawner.SpawnBoss.
public class AbsorbedEnemy : MonoBehaviour
{
    private const float Duration = 0.7f;

    private Transform boss;
    private Vector3 startPosition;
    private Vector3 startScale;
    private float elapsed;

    public static void Begin(EnemyChase enemy, Transform boss)
    {
        if (enemy == null) return;
        GameObject go = enemy.gameObject;

        // Every skill finds its targets by the "Enemy" tag, so dropping the
        // tag is what makes it untargetable; the collider covers bullets
        // already in flight.
        go.tag = "Untagged";
        enemy.enabled = false;
        var col = go.GetComponent<Collider>();
        if (col != null) col.enabled = false;

        var absorbed = go.AddComponent<AbsorbedEnemy>();
        absorbed.boss = boss;
        absorbed.startPosition = go.transform.position;
        absorbed.startScale = go.transform.localScale;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Duration);
        float pull = t * t; // starts slow, snaps into the boss at the end

        Vector3 target = boss != null ? boss.position : startPosition;
        transform.position = Vector3.Lerp(startPosition, target, pull);
        transform.localScale = startScale * (1f - pull);

        if (t >= 1f) Destroy(gameObject);
    }
}
