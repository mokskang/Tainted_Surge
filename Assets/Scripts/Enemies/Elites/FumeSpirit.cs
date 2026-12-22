using UnityEngine;

/// Fume Spirit (Air elite): chases like any Air enemy (straight over
/// buildings); when it dies, fumeDelay seconds later a cloud of fumes
/// spreads where it fell and hurts the player inside for fumeDuration.
public class FumeSpirit : MonoBehaviour
{
    public float fumeDelay = 1f;
    public float fumeDuration = 3f;
    public float fumeRadius = 2.5f;
    [Tooltip("The fumes' damage a second, times its touch damage.")]
    public float fumeDpsMult = 0.5f;
    [Tooltip("The fumes' look, built for fumeVfxRadius.")]
    public GameObject fumeVfxPrefab;
    public float fumeVfxRadius = 2.5f;

    private EnemyChase chase;

    private void Start()
    {
        chase = GetComponent<EnemyChase>();
        if (chase != null) chase.onKilled += LeaveFumes;
    }

    private void LeaveFumes()
    {
        Vector3 at = transform.position;
        if (chase != null && chase.Target != null) at.y = PlayerMove.FeetY(chase.Target);
        FumeCloud.Create(at, fumeDelay, fumeDuration, fumeRadius, chase != null ? chase.contactDamage * fumeDpsMult : 5f,
                         fumeVfxPrefab, fumeVfxRadius);
    }
}
