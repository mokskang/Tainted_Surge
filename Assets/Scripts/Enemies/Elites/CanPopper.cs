using UnityEngine;

/// Can Popper (Waste elite): small and very fast. Five come out at once,
/// each from its own side, and each runs its own straight line right across
/// the map (EnemySpawner sends them through near the player), vanishing once
/// far out the other side. Hits don't knock it back. Killed, it bursts: the
/// player within blastRadius is hurt.
public class CanPopper : EliteMover
{
    [Tooltip("The way it runs, set when it is sent out.")]
    public Vector3 direction = Vector3.forward;
    [Tooltip("Once this far from the player, heading away, it has left the map and goes.")]
    public float leaveDistance = 40f;
    public float blastRadius = 2f;
    [Tooltip("The burst's damage to the player, times its touch damage.")]
    public float blastDamageMult = 1f;

    private EnemyChase chase;

    private void Start()
    {
        chase = GetComponent<EnemyChase>();
        if (chase != null) chase.onKilled += Burst;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        self.Step(direction, self.moveSpeed);
        // Heading away (the player behind it) and far enough: off the map.
        if (distance > leaveDistance && Vector3.Dot(toPlayer, direction) < 0f) Destroy(gameObject);
        return true;
    }

    private void Burst()
    {
        var player = chase != null ? chase.Target : null;
        if (player == null) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude > blastRadius) return;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(chase.contactDamage * blastDamageMult);
    }
}
