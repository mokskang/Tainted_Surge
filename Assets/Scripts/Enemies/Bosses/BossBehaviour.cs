using UnityEngine;

/// A pollution boss's attacks, on the same object as its EnemyChase
/// (EnemySpawner adds the one for the boss's pollution). The boss chases
/// the player as usual for 'restTime', then does behaviour 1, chases
/// again, does behaviour 2, and so on round and round.
///
/// A subclass fills in Begin (a behaviour starts) and Tick (every frame of
/// it; true = finished). While a behaviour runs the boss stands still
/// unless Tick says otherwise ('holds' = false hands the frame back to the
/// usual chase).
public abstract class BossBehaviour : EliteMover
{
    [Tooltip("Seconds of plain chasing between two behaviours.")]
    public float restTime = 2.5f;
    [Tooltip("Seconds of chasing before the first behaviour.")]
    public float firstDelay = 2f;

    /// 0 = chasing between behaviours, 1 / 2 = that behaviour is running.
    public int Act { get; private set; }

    protected EnemyChase self;
    protected Transform player;
    protected Color color = Color.white;
    /// Seconds since the running behaviour began.
    protected float t;

    protected int next = 1;
    private float rest;
    private bool ready;

    protected float Damage { get { return self != null ? self.contactDamage : 10f; } }
    protected float GroundY { get { return player != null ? PlayerMove.FeetY(player) : transform.position.y; } }
    protected static float ArenaRadius { get { return PollutionManager.ArenaRadius; } }
    protected Vector3 ArenaCenter
    {
        get { var pm = PollutionManager.Instance; return pm != null && pm.BossActive ? pm.ArenaCenter : transform.position; }
    }

    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        if (!ready)
        {
            ready = true;
            this.self = self;
            player = self.Target;
            if (self.HasFamily) color = PollutionPalette.ColorOf(self.family);
            rest = firstDelay;
        }

        Always();

        if (Act == 0)
        {
            rest -= Time.deltaTime;
            if (rest > 0f) return false;
            Act = next;
            t = 0f;
            Begin(Act);
        }

        t += Time.deltaTime;
        bool holds = true;
        if (Tick(Act, toPlayer, distance, ref holds))
        {
            End(Act);
            next = Act == 1 ? 2 : 1;
            Act = 0;
            rest = restTime;
        }
        return holds;
    }

    protected abstract void Begin(int act);
    protected abstract bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds);
    protected virtual void End(int act) { }
    /// Every frame it is alive, whatever it is doing (what it does as its health goes down, say).
    protected virtual void Always() { }

    protected static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// A point on the ground (the player's feet height).
    protected Vector3 OnGround(Vector3 p) { p.y = GroundY; return p; }

    /// Hurts the player if they stand within 'radius' of 'at'.
    protected bool HurtPlayerWithin(Vector3 at, float radius, float damage)
    {
        return BossFx.HurtPlayerWithin(player, at, radius, damage);
    }

    /// 'dir' turned by 'degrees' about the vertical.
    protected static Vector3 Turn(Vector3 dir, float degrees)
    {
        return Quaternion.Euler(0f, degrees, 0f) * dir;
    }
}
