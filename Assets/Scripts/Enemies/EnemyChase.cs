using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyChase : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float maxHp = 30f;
    public float contactDamage = 10f;
    public float contactRange = 1.2f;
    public float xpValue = 10f;

    // How much room this body needs from other enemies' bodies, and how
    // hard it pushes back once something overlaps that space.
    public float bodyRadius = 0.6f;
    public float separationStrength = 3f;

    // Hit feedback: a brief punch-back away from the player, and a white
    // flash, both timed independently of normal movement/HP logic.
    public float knockbackForce = 6f;
    public float knockbackDuration = 0.15f;
    public float flashDuration = 0.1f;

    // Turns to face the player, in degrees per second. The model's front
    // should point along its blue (Z) arrow in the prefab.
    public float turnSpeed = 360f;

    // Played in the middle of the body when it dies (EnemySpawner fills
    // these from the enemy's family), scaled by deathVfxScale.
    public GameObject deathVfx;
    public float deathVfxScale = 1f;

    // Pathfinding: a walker goes straight at the player while they are in
    // plain sight, follows the trail of crumbs they left when they are not
    // (PlayerBreadcrumbs), and otherwise follows a route round buildings on
    // the baked NavMesh (straight at the player when there is none); fliers
    // go straight over everything.
    public bool flying;
    public float repathInterval = 0.3f;

    // Unsticking (set by EnemySpawner): a walker that has moved less than stuckDistance in stuckSeconds, while it
    // was trying to get to the player, goes straight at them for ghostSeconds - through walls and off the walkable
    // ground - and finds its way again from wherever that took it. stuckSeconds 0 = never.
    public float stuckSeconds = 3f;
    public float stuckDistance = 3f;
    public float ghostSeconds = 2f;

    /// Called once when this enemy's HP runs out (before it is destroyed).
    /// The pollution boss uses it to trigger its "defeated" payoff.
    public System.Action onKilled;
    /// Set by what is about to hurt this enemy, for that one hit: if it dies of it, it leaves a husk that is
    /// eaten away (DissolveHusk) and not its usual death effect.
    [System.NonSerialized] public bool dissolves;

    /// Raised for every enemy that is killed (not for ones a boss absorbs),
    /// so the level can count kills without each enemy knowing about it.
    public static event System.Action<EnemyChase> Killed;

    /// Every hit an enemy takes comes from one of the player's skills, so
    /// this scales the damage of all of them at once (Blessed Rain: 1.1).
    public static float playerDamageMultiplier = 1f;
    private float unshownDamage, nextNumberAt;
    private bool unshownCritical;   // one of the hits in the number waiting to be shown was critical

    /// The pollution meter this enemy's family grows out of (set by EnemySpawner).
    public PollutionType family;
    public bool HasFamily;

    /// Set for something so big that its middle is far off while it looms right over the player (the hand):
    /// a weapon with a reach of its own aims at it all the same.
    [HideInInspector] public bool reachableFromAnywhere;

    /// Set by EnemySpawner for the enemies it makes: they keep to the ground. A walker goes up and down with the
    /// walkable ground under it (up a bridge and down the other side); a flier - and a walker on its way through a
    /// wall - keeps level with the player's feet. groundOffset is how far its own position is above the ground it
    /// stands on (a model: 0, its feet; a ball: half its size).
    [HideInInspector] public bool followsGround;
    [HideInInspector] public float groundOffset;

    // The player's stats: damage bonuses against this enemy, and Glue Trap's slow.
    private PlayerStats playerStats;

    private float hp;
    private bool started;
    private bool dead;
    private Transform target;
    private float hitCooldown;

    private Renderer rend;
    private Color baseColor;
    private float flashTimer;

    // A model (EnemySpawner prefab) has its renderers on child objects and a
    // texture that tinting white wouldn't change, so it flashes by making
    // its materials glow white instead.
    private Material[] modelMaterials;
    private Color[] modelEmission;
    private bool modelFlashing;

    private Vector3 knockback;
    private float knockbackTimer;

    // An elite's own way of moving (EliteMover: charging, crossing the
    // map, standing off to spit); it can hand back to the usual chase.
    private EliteMover mover;

    private float slowMultiplier = 1f;
    private float slowTimer;
    private float stunTimer;

    private const float CornerReached = 0.4f; // metres from a route corner that count as near it
    private const float CornerTouched = 0.05f; // ... and as on it
    private const float SlideStep = 0.12f;    // metres a frame it is carried along an edge it ran into (less than half the gap a bake leaves across the thinnest wall)
    private const float HeightSpeed = 12f;    // metres a second it rises or sinks to the ground's height
    private const float GhostRecheck = 0.3f;  // seconds between looks at whether a ghost can walk on from where it is
    private const float NavSearch = 2f;       // how far off the NavMesh a point may be and still count
    private NavMeshPath path;
    private readonly Vector3[] corners = new Vector3[32];
    private int cornerCount;
    private int cornerIndex;
    private float repathTimer = -1f;
    private Vector3 frameStart;               // where it stood when this frame began
    private bool headingForCorner;            // its waypoint this frame is a corner of its route with more to come
    private Vector3 groundPoint, groundPointFor; // the walkable ground under it after its last move, and where it stood then
    private bool groundPointKnown;
    private static int playerFeetFrame = -1;  // the height of the player's feet, worked out once a frame for all of them
    private static float playerFeetY;

    private const float StuckWatchFrom = 2f;  // metres beyond its reach of the player: nearer than that it isn't stuck, it is there
    private Vector3 stuckWalked;              // its own steps added up over this spell of watching (a knockback isn't one)
    private float stuckTime, stuckCouldWalk;  // how long that spell has run, and how far its speed would have taken it
    private float ghostTimer;

    /// Going straight through whatever is in the way just now (it was stuck).
    public bool Ghosting => ghostTimer > 0f;

    /// 0-1 health fraction (reads full until Start has run, so a freshly
    /// spawned boss doesn't flash an empty bar for a frame).
    public float HpRatio
    {
        get { return started && maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 1f; }
    }

    /// Health right now (full health for an enemy spawned this very frame,
    /// whose Start hasn't run yet). A boss adds a share of this when it
    /// absorbs the enemy.
    public float CurrentHp
    {
        get { return started ? Mathf.Max(0f, hp) : maxHp; }
    }

    /// True once HP has run out, even if Destroy hasn't taken effect yet.
    public bool IsDead { get { return dead; } }

    /// The player this enemy goes after (null until Start).
    public Transform Target => target;

    /// How much slows hold it back right now (1 = not slowed).
    public float SlowMultiplier => slowMultiplier;

    /// Where to aim at an enemy and show hits on it: the middle of its
    /// collider. A model's own position is at its feet - or, for a flying
    /// one, on the ground below it.
    public static Vector3 AimPoint(GameObject enemy)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : enemy.transform.position;
    }

    private void Start()
    {
        hp = maxHp;
        started = true;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) { target = player.transform; playerStats = player.GetComponent<PlayerStats>(); }

        rend = GetComponent<Renderer>();
        if (rend != null) baseColor = rend.material.color;
        else FindModelMaterials();

        mover = GetComponent<EliteMover>();
    }

    // Every enemy there is at the moment (each puts itself on and takes itself off).
    private static readonly System.Collections.Generic.List<EnemyChase> alive = new System.Collections.Generic.List<EnemyChase>();
    private static readonly System.Collections.Generic.List<GameObject> tagged = new System.Collections.Generic.List<GameObject>();
    private static int taggedFrame = -1;

    /// How many enemies there are right now.
    public static int AliveCount { get { return alive.Count; } }

    /// Every enemy that can be found and hit this frame (what a search for the tag "Enemy" used to give): worked out
    /// once a frame from the enemies' own list and shared by everything that asks. Don't change it; one that appears
    /// in the middle of a frame is on it from the next.
    public static System.Collections.Generic.List<GameObject> Tagged()
    {
        if (taggedFrame == Time.frameCount) return tagged;
        taggedFrame = Time.frameCount;
        tagged.Clear();
        for (int i = 0; i < alive.Count; i++)
        {
            EnemyChase e = alive[i];
            if (e != null && e.CompareTag("Enemy")) tagged.Add(e.gameObject);
        }
        return tagged;
    }

    // Where every enemy stood when this frame's first one asked, and whether it can be touched.
    private static float[] crowdX = new float[128], crowdZ = new float[128];
    private static bool[] crowdSolid = new bool[128];
    private static EnemyChase[] crowdWho = new EnemyChase[128];
    private static int crowdCount, crowdFrame = -1;

    private static void Crowd()
    {
        if (crowdFrame == Time.frameCount) return;
        crowdFrame = Time.frameCount;
        crowdCount = alive.Count;
        if (crowdX.Length < crowdCount)
        {
            int room = Mathf.NextPowerOfTwo(crowdCount);
            crowdX = new float[room]; crowdZ = new float[room]; crowdSolid = new bool[room]; crowdWho = new EnemyChase[room];
        }
        for (int i = 0; i < crowdCount; i++)
        {
            EnemyChase e = alive[i];
            bool solid = e != null && e.CompareTag("Enemy");
            crowdSolid[i] = solid;
            crowdWho[i] = e;
            if (!solid) continue;
            Vector3 at = e.transform.position;
            crowdX[i] = at.x; crowdZ[i] = at.z;
        }
    }

    private void OnEnable() { alive.Add(this); }
    private void OnDisable() { alive.Remove(this); }

    private void OnDestroy()
    {
        // .materials below made copies just for this enemy - free them.
        if (modelMaterials == null) return;
        foreach (Material m in modelMaterials) Destroy(m);
    }

    /// This enemy's own copies of its model's materials (the ones that can
    /// glow), with emission switched on but black so nothing changes yet.
    private void FindModelMaterials()
    {
        var found = new List<Material>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            foreach (Material m in r.materials)
                if (m.HasProperty("_EmissionColor")) found.Add(m);

        modelMaterials = found.ToArray();
        modelEmission = new Color[modelMaterials.Length];
        for (int i = 0; i < modelMaterials.Length; i++)
        {
            modelEmission[i] = modelMaterials[i].GetColor("_EmissionColor");
            modelMaterials[i].EnableKeyword("_EMISSION");
        }
    }

    private void SetModelFlash(bool on)
    {
        modelFlashing = on;
        for (int i = 0; i < modelMaterials.Length; i++)
            modelMaterials[i].SetColor("_EmissionColor", on ? Color.white : modelEmission[i]);
    }

    // Nothing that moved it this frame leaves it inside something solid (see EnemyBarrier).
    private void LateUpdate()
    {
        if (EnemyBarrier.All.Count == 0 || moveSpeed <= 0f) return;
        Vector3 now = transform.position;
        Vector3 kept = EnemyBarrier.KeepOut(now, target != null ? target.position : now);
        if (kept.x != now.x || kept.z != now.z) transform.position = kept;
    }

    private void Update()
    {
        frameStart = transform.position;
        hitCooldown -= Time.deltaTime;
        flashTimer -= Time.deltaTime;
        if (rend != null) rend.material.color = flashTimer > 0f ? Color.white : baseColor;
        else if (modelMaterials != null && modelFlashing != flashTimer > 0f) SetModelFlash(flashTimer > 0f);

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) slowMultiplier = 1f;
        }
        if (hitSlowTimer > 0f) hitSlowTimer -= Time.deltaTime;

        if (ghostTimer > 0f)
        {
            ghostTimer -= Time.deltaTime;
            if (ghostTimer <= 0f)
            {
                // Back to finding its way - but only from somewhere it can walk on from: not inside a wall, and not
                // on a patch of ground cut off from the player. Until then it keeps going straight.
                if (CanWalkOnFromHere()) repathTimer = 0f;
                else ghostTimer = GhostRecheck;
            }
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.deltaTime;
            transform.position += knockback * Time.deltaTime;
            StayOnNavMesh();
            return;
        }

        // Stunned: no moving, no attacking.
        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            return;
        }

        if (target == null) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;

        // An elite moving its own way this frame: it still hurts on touch.
        if (mover != null && mover.isActiveAndEnabled && mover.Move(this, toTarget, dist))
        {
            StayOnNavMesh();
            TryContactHit(dist);
            return;
        }

        if (dist > 0.01f)
        {
            Quaternion facing = Quaternion.LookRotation(toTarget, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
        }

        // Stop closing in once at contactRange instead of always chasing
        // straight to the target, so the enemy settles at the player's
        // edge rather than walking through their body. On the way it
        // heads for the next corner of its route round the buildings.
        Vector3 moveDir = Vector3.zero;
        float step = moveSpeed * slowMultiplier * GlueSlow * Time.deltaTime;
        headingForCorner = false;
        if (dist > contactRange)
        {
            Vector3 toWaypoint = NextWaypoint() - transform.position;
            toWaypoint.y = 0f;
            moveDir = toWaypoint.sqrMagnitude > 0.0001f ? toWaypoint.normalized : toTarget.normalized;
            Vector3 push = ComputeSeparation();
            // Nothing pushing it: it steps onto a corner of its route, not past it.
            if (headingForCorner && push == Vector3.zero) step = Mathf.Min(step, toWaypoint.magnitude);
            moveDir += push;
        }
        else moveDir += ComputeSeparation();

        Vector3 before = transform.position;
        if (moveDir.sqrMagnitude > 0.0001f)
            transform.position += moveDir.normalized * step;
        StayOnNavMesh();
        WatchForStuck(dist, transform.position - before);

        TryContactHit(dist);
    }

    /// Touching the player: a hit, at most once a second.
    private void TryContactHit(float dist)
    {
        if (dist >= contactRange || hitCooldown > 0f) return;
        var health = target.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(contactDamage);
        hitCooldown = 1f;
    }

    /// Turns toward 'direction' (along the ground) at turnSpeed.
    public void TurnToward(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction, Vector3.up), turnSpeed * Time.deltaTime);
    }

    /// Steps along 'direction' at 'speed' (held back by slows), for elites
    /// that move their own way.
    public void Step(Vector3 direction, float speed)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.position += direction.normalized * speed * slowMultiplier * GlueSlow * Time.deltaTime;
    }

    private float hitSlow, hitSlowTimer;   // Stray Hair, Wig: how much slower a hit has left it, and for how long yet

    /// Glue Trap: every enemy moves a little slower (Soap: a little faster). Stray Hair, Wig: slower still for a while after a hit.
    private float GlueSlow => playerStats != null ? Mathf.Clamp(1f - playerStats.enemySlow - (hitSlowTimer > 0f ? hitSlow : 0f), 0.2f, 2f) : 1f;

    /// Where to walk next: the next corner of the route to the player
    /// (worked out again every repathInterval), or the player themselves
    /// for fliers, with no NavMesh, or with no route.
    private Vector3 NextWaypoint()
    {
        PlayerBreadcrumbs.Follow(target, PlayerFeetY());   // (the player's trail is laid as they go)
        if (flying || ghostTimer > 0f) return target.position;

        repathTimer -= Time.deltaTime;
        // (only so many routes are worked out in one frame, over all enemies: the rest wait for the next)
        if (repathTimer <= 0f && RouteAllowed())
        {
            // The first one is staggered so a wave doesn't all plan on the same frame. After that, the further
            // away the player is the longer a route stays good (they can't have gone far, next to the way there):
            // an enemy 100 m off plans again five times less often than one within 20 m. A route across the whole
            // map is the costly one to work out, and a level can have a hundred enemies on their way.
            if (cornerCount == 0 && path == null) repathTimer = repathInterval * Random.Range(0.2f, 1f);
            else repathTimer = repathInterval * Mathf.Clamp(FlatDistance(transform.position, target.position) / RouteNear, 1f, RouteSlowest)
                               * Random.Range(0.85f, 1.15f);
            FindRoute();
        }

        if (cornerCount < 2) return target.position;
        while (cornerIndex < cornerCount - 1)
        {
            float d = FlatDistance(transform.position, corners[cornerIndex]);
            if (d >= CornerReached) break;
            // Near a corner. Turning for the next one before this one is rounded would run it into the very thing the
            // corner goes round, so it turns only once it is on the corner or the way to the next one is clear.
            if (d > CornerTouched && GroundUnder(transform.position, out Vector3 here) &&
                NavMesh.Raycast(here, corners[cornerIndex + 1], out NavMeshHit wall, NavMesh.AllAreas)) break;
            cornerIndex++;
        }
        headingForCorner = cornerIndex < cornerCount - 1;
        return corners[cornerIndex];
    }

    /// The player's feet: the ground the fight is on.
    private float PlayerFeetY()
    {
        if (playerFeetFrame != Time.frameCount && target != null)
        {
            playerFeetFrame = Time.frameCount;
            playerFeetY = PlayerMove.FeetY(target);
        }
        return playerFeetY;
    }

    /// 'at' (a position of this enemy) brought down to its feet.
    private Vector3 Feet(Vector3 at)
    {
        if (followsGround) at.y -= groundOffset;
        return at;
    }

    /// The walkable ground under it when it stands at 'at' (remembered from its last move while it hasn't been moved since).
    private bool GroundUnder(Vector3 at, out Vector3 ground)
    {
        if (groundPointKnown && at == groundPointFor) { ground = groundPoint; return true; }
        if (NavMesh.SamplePosition(Feet(at), out NavMeshHit hit, NavSearch, NavMesh.AllAreas)) { ground = hit.position; return true; }
        ground = at;
        return false;
    }

    /// Is it standing on walkable ground that leads all the way to the player? (A ghost stops being one only there.)
    private bool CanWalkOnFromHere()
    {
        if (target == null) return true;
        if (!NavMesh.SamplePosition(Feet(transform.position), out NavMeshHit from, 0.5f, NavMesh.AllAreas)) return false;
        Vector3 feet = target.position;
        feet.y = PlayerFeetY();
        if (!NavMesh.SamplePosition(feet, out NavMeshHit to, NavSearch + 1f, NavMesh.AllAreas)) return true;
        if (path == null) path = new NavMeshPath();
        return NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    /// Puts it at 'spot' (sideways), on the walkable ground there if there is any near. 'heightKnown': the spot's
    /// own height is the ground's (the player's feet, say); otherwise the ground is looked for from the height it has.
    public void PlaceAt(Vector3 spot, bool heightKnown = false)
    {
        Vector3 p = transform.position;
        p.x = spot.x;
        p.z = spot.z;
        if (followsGround)
        {
            if (heightKnown) p.y = spot.y + groundOffset;
            if (!flying && NavMesh.SamplePosition(Feet(p), out NavMeshHit hit, 6f, NavMesh.AllAreas)) p.y = hit.position.y + groundOffset;
        }
        transform.position = p;
        groundPointKnown = false;
        // Put there, not walked there: this frame's check that nothing carried it across an edge of the walkable
        // ground must not see the jump as a step (a wall between where it was and where it is now would send it
        // straight back - a boss coming up out of the ground stayed where it went under).
        frameStart = p;
    }

    /// Has it got anywhere lately? Counted only while it is walking after the player and still some way off:
    /// its own steps are added up, and every stuckSeconds of that the sum is looked at. Steps that came to
    /// almost nothing (it is pinned on an edge of the walkable ground, or a route it cannot follow sends it
    /// back and forth) let it through everything for ghostSeconds. Being knocked back doesn't count against
    /// it, and a slowed one is judged by what its speed allowed: being slow isn't being stuck.
    private void WatchForStuck(float distanceToPlayer, Vector3 step)
    {
        if (flying || stuckSeconds <= 0f || moveSpeed <= 0f || ghostTimer > 0f) return;
        if (distanceToPlayer <= contactRange + StuckWatchFrom) { stuckTime = 0f; return; }

        if (stuckTime <= 0f) { stuckWalked = Vector3.zero; stuckCouldWalk = 0f; }
        step.y = 0f;
        stuckWalked += step;
        stuckTime += Time.deltaTime;
        stuckCouldWalk += moveSpeed * slowMultiplier * GlueSlow * Time.deltaTime;
        if (stuckTime < stuckSeconds) return;

        if (stuckWalked.magnitude < Mathf.Min(stuckDistance, stuckCouldWalk * 0.5f))
            ghostTimer = ghostSeconds;
        stuckTime = 0f;
    }

    private const float RouteNear = 20f;      // metres: within this, a route is worked out every repathInterval
    private const float RouteSlowest = 8f;    // ...and never less often than every repathInterval x this
    private const int RoutesAFrame = 6;
    private static int routesFrame = -1, routesDone;

    private static bool RouteAllowed()
    {
        if (routesFrame != Time.frameCount) { routesFrame = Time.frameCount; routesDone = 0; }
        if (routesDone >= RoutesAFrame) return false;
        routesDone++;
        return true;
    }

    private void FindRoute()
    {
        if (path == null) path = new NavMeshPath();
        cornerCount = 0;
        Vector3 feet = target.position;
        feet.y = PlayerFeetY();   // (the ground they stand on, not their middle: under a bridge and on it are different places)
        if (!GroundUnder(transform.position, out Vector3 from) ||
            !NavMesh.SamplePosition(feet, out NavMeshHit to, NavSearch + 1f, NavMesh.AllAreas)) return;

        // The player in plain sight, or their trail: no route to work out.
        if (PlayerBreadcrumbs.Route(from, to.position, corners, out cornerCount))
        {
            cornerIndex = 1; // corner 0 is where it stands
            return;
        }
        // Neither: a route round whatever is in the way, on the NavMesh.
        cornerCount = 0;
        if (NavMesh.CalculatePath(from, to.position, NavMesh.AllAreas, path) &&
            path.status != NavMeshPathStatus.PathInvalid)
        {
            cornerCount = path.GetCornersNonAlloc(corners);
            cornerIndex = 1;
        }
    }

    /// Keeps a walker on the walkable ground: sideways (it can't be carried across an edge of it - through a wall or
    /// a fence - by its own steps, the crowd, a knockback or a pull; pushed off it, it is put back on the nearest
    /// edge) and in height (it goes up and down with the ground). A flier, and a walker going through a wall,
    /// keeps level with the player's feet instead.
    private void StayOnNavMesh()
    {
        if (flying || ghostTimer > 0f)
        {
            groundPointKnown = false;
            if (followsGround && target != null)
            {
                Vector3 f = transform.position;
                f.y = Mathf.MoveTowards(f.y, PlayerFeetY() + groundOffset, HeightSpeed * Time.deltaTime);
                transform.position = f;
            }
            return;
        }

        Vector3 now = transform.position;
        bool moved = FlatDistance(frameStart, now) > 0.0005f;
        if (!moved && groundPointKnown && now == groundPointFor) return;   // stood still on ground it knows

        // Whatever moved it this frame may not carry it across an edge of the walkable ground. It doesn't stop dead
        // at the edge either (heading even slightly into a wall, it would stay pinned to it): a little of what was
        // left of the step carries it along the edge, to the nearest walkable spot - which, that near, is always on
        // its own side of the wall.
        Vector3 want = now;
        float search = NavSearch;
        bool blocked = false;
        Vector3 stop = now;
        if (moved && GroundUnder(frameStart, out Vector3 start))
        {
            Vector3 goal = new Vector3(now.x, start.y, now.z);
            if (NavMesh.Raycast(start, goal, out NavMeshHit edge, NavMesh.AllAreas))
            {
                blocked = true;
                stop = edge.position;
                Vector3 rest = goal - stop;
                rest.y = 0f;
                want = stop + Vector3.ClampMagnitude(rest, SlideStep);
                search = 0.5f;
            }
        }

        Vector3 probe = new Vector3(want.x, Feet(now).y, want.z);
        if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, search, NavMesh.AllAreas))
        {
            groundPointKnown = false;
            if (blocked) { now.x = stop.x; now.z = stop.z; transform.position = now; }
            return;   // (no walkable ground near: it stays as it is)
        }

        Vector3 p = now;
        if (blocked || FlatDistance(p, hit.position) >= 0.01f) { p.x = hit.position.x; p.z = hit.position.z; }
        if (followsGround) p.y = Mathf.MoveTowards(p.y, hit.position.y + groundOffset, HeightSpeed * Time.deltaTime);
        transform.position = p;
        groundPoint = hit.position;
        groundPointFor = p;
        groundPointKnown = true;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// Pushes away from overlapping enemies so a crowd doesn't visually
    /// stack into one point; same idea as the 2D project's ComputeSeparation.
    private Vector3 ComputeSeparation()
    {
        // Every other enemy alive, from the list they keep themselves on (asking the scene for all of them, for
        // every one of them, every frame, was the dearest thing in a crowded fight).
        // Where they all stand is read once a frame and shared (see Crowd): with a hundred enemies, each asking each
        // of the others for its position was ten thousand calls into the engine a frame.
        Crowd();
        Vector3 push = Vector3.zero;
        Vector3 here = transform.position;
        float minDist = bodyRadius * 2f, minSqr = minDist * minDist;
        for (int i = 0; i < crowdCount; i++)
        {
            if (!crowdSolid[i]) continue;   // (gone, or one that can't be touched just now: a boss under the ground)
            if (ReferenceEquals(crowdWho[i], this)) continue;
            float dx = here.x - crowdX[i], dz = here.z - crowdZ[i];
            float sqr = dx * dx + dz * dz;
            if (sqr >= minSqr || sqr <= 0.00000001f) continue;
            float d = Mathf.Sqrt(sqr);
            push += new Vector3(dx / d, 0f, dz / d) * (minDist - d) * separationStrength;
        }
        return push;
    }

    /// Stops the enemy (no moving or attacking) for 'seconds', or longer if
    /// it is already stunned for longer.
    public void Stun(float seconds)
    {
        stunTimer = Mathf.Max(stunTimer, seconds);
    }

    /// Refreshes the slow's duration and keeps the stronger of the current
    /// and incoming multiplier, so re-entering a slow zone every tick
    /// doesn't let the effect lapse between ticks.
    public void ApplySlow(float multiplier, float duration)
    {
        if (slowTimer <= 0f || multiplier < slowMultiplier) slowMultiplier = multiplier;
        slowTimer = Mathf.Max(slowTimer, duration);
    }

    // applyKnockback defaults on for one-off hits (bullets, melee, mines...)
    // but rapid-tick sources like the beam should pass false - constant
    // punch-back on every tick reads as the enemy spasming in place.
    /// Throws the enemy back from 'from', 'strength' times as hard as an
    /// ordinary hit does and for 'seconds' (Air Pulse). An enemy that
    /// ordinary hits don't move (knockbackForce 0) stays put.
    public void Knockback(Vector3 from, float strength, float seconds)
    {
        if (dead || knockbackForce <= 0f) return;
        Vector3 dir = transform.position - from;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        knockback = dir.normalized * (knockbackForce * strength);
        knockbackTimer = seconds;
    }

    public void TakeDamage(float amount, bool applyKnockback = true)
    {
        // Destroy() only takes effect at the end of the frame, so several
        // hits landing on the same frame (piercing bullets, a mine plus a
        // bullet...) could otherwise pay out XP / onKilled more than once.
        if (dead) return;

        // (the player's stats may have been made after this enemy came: an item or skill adds them when first needed)
        if (playerStats == null && target != null) playerStats = target.GetComponent<PlayerStats>();
        if (playerStats != null && amount > 0f) amount = Mathf.Max(0.5f, amount + playerStats.flatDamage);   // (items can take from a hit too, never all of it)
        float dealt = amount * playerDamageMultiplier * (playerStats != null ? playerStats.DamageMultiplierAgainst(this) : 1f);
        if (playerStats != null && playerStats.critChance > 0f && Random.value < playerStats.Crit)
        {
            dealt *= playerStats.CritTimes;
            unshownCritical = true;
        }
        hp -= dealt;
        flashTimer = flashDuration;
        // Stray Hair, Wig: a hit leaves it a little slower for a while.
        if (playerStats != null && playerStats.hitSlow > 0f && dealt > 0f)
        {
            hitSlow = playerStats.hitSlow;
            hitSlowTimer = Mathf.Max(hitSlowTimer, playerStats.hitSlowSeconds);
        }

        // The number that pops out: hits landing close together (a flame, rain) are added up into one.
        unshownDamage += dealt;
        if (Time.time >= nextNumberAt || hp <= 0f || unshownCritical)
        {
            DamageNumbers.Show(transform.position + Vector3.up * (bodyRadius * 2f + 0.5f), unshownDamage, unshownCritical);
            unshownDamage = 0f;
            unshownCritical = false;
            nextNumberAt = Time.time + 0.22f;
        }
        AudioManager.Play("EnemyHit", 0.5f, 0.12f);

        if (applyKnockback && target != null)
        {
            Vector3 dir = transform.position - target.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                knockback = dir.normalized * knockbackForce;
                knockbackTimer = knockbackDuration;
            }
        }

        if (hp <= 0f)
        {
            dead = true;
            AudioManager.Play("EnemyDie", 0.7f, 0.12f);
            if (target != null)
            {
                var xp = target.GetComponent<PlayerXP>();
                if (xp != null) xp.AddXp(xpValue);
            }
            if (onKilled != null) onKilled();
            if (Killed != null) Killed(this);
            // Killed by the Black Zone (it says so just before it hurts): the body is eaten away where it stands.
            if (!(dissolves && moveSpeed > 0f && DissolveHusk.Leave(gameObject))) PlayDeathVfx();
            Destroy(gameObject);
        }
    }

    private void PlayDeathVfx()
    {
        // Keeps the effect's own rotation: a new Particle System is turned
        // to point up, and that is the way it should burst.
        GameObject vfx = VfxSpawner.Spawn(deathVfx, AimPoint(gameObject), deathVfx != null ? deathVfx.transform.rotation : Quaternion.identity);
        if (vfx == null) return;

        vfx.transform.localScale *= deathVfxScale;
        // Every layer of the effect (child particle systems too) follows
        // that size, not only the top one.
        foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
    }
}
