using UnityEngine;

/// How a pollution boss's model carries itself while it chases (its
/// attacks are BossBehaviour's; this is only the body):
///
///   Hop       squats, jumps, lands, rests - and only travels while in the
///             air. The water boss, at a slower beat than the small slimes.
///   HeavyHop  the same but weighty: a long squat, a low short jump, a hard
///             landing that shakes the view. The soil boss. While it
///             charges (SoilBoss.Rolling) it rolls like a boulder instead.
///   Float     hangs high, bobbing, facing the player. The air boss.
///   Crawl     drags itself along: leans and stretches forward, pulls up,
///             leans back - moving in surges. The waste boss.
///
/// EnemySpawner builds the boss as  root (EnemyChase, turned to face the
/// player)  >  Pivot (at the model's middle; this script moves, squashes
/// and turns it)  >  the model's prefab. The root itself stays on the
/// ground, so everything that measures to the boss still works.
public class BossGait : MonoBehaviour
{
    public enum Style { Hop, HeavyHop, Float, Crawl }

    public Style style;
    [Tooltip("The node this script moves: its origin is the model's middle.")]
    public Transform pivot;
    [Tooltip("The model's middle above the ground when it stands, in metres.")]
    public float middle = 3f;
    [Tooltip("How high above the ground it carries itself all the time (the air boss).")]
    public float hover;

    [Header("Hop / Heavy hop (seconds, metres)")]
    public float squatSeconds = 0.4f;
    public float airSeconds = 0.7f;
    public float landSeconds = 0.25f;
    public float restSeconds = 0.3f;
    public float jumpHeight = 2.6f;
    [Range(0f, 0.6f)] public float squat = 0.22f;
    [Tooltip("Shake of the view when it lands (0 = none).")]
    public float landShake;

    [Header("Float")]
    public float bobHeight = 0.7f;
    public float bobSeconds = 5f;
    [Tooltip("Degrees a second it turns on the spot (0 = it keeps facing the player, like the others).")]
    public float spin = 0f;

    [Header("Crawl")]
    public float crawlSeconds = 1.7f;
    public float crawlLean = 7f;

    private EnemyChase chase;
    private BossBehaviour boss;
    private SoilBoss soil;
    private float baseSpeed = -1f;
    private float clock;
    private bool landed;
    private float rollAngle;
    private Vector3 rollAxis = Vector3.right;
    private Vector3 lastPlace;

    /// The four bosses' own ways of moving.
    public void Set(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Water:
                // Slower than the small slimes (theirs is about 0.8 s a hop).
                style = Style.Hop;
                squatSeconds = 0.45f; airSeconds = 0.75f; landSeconds = 0.25f; restSeconds = 0.35f;
                jumpHeight = 2.8f; squat = 0.24f; landShake = 0.12f;
                break;
            case PollutionType.Soil:
                // Heavy: a long squat, a low hop, a hard landing.
                style = Style.HeavyHop;
                squatSeconds = 1.1f; airSeconds = 0.6f; landSeconds = 0.4f; restSeconds = 0.6f;
                jumpHeight = 1.1f; squat = 0.3f; landShake = 0.35f;
                break;
            case PollutionType.Air:
                style = Style.Float;
                break;
            default:
                style = Style.Crawl;
                break;
        }
    }

    private void Start()
    {
        chase = GetComponent<EnemyChase>();
        boss = GetComponent<BossBehaviour>();
        soil = GetComponent<SoilBoss>();
        if (chase != null) baseSpeed = chase.moveSpeed;
        lastPlace = transform.position;
        clock = Random.value * 0.3f;
    }

    private void LateUpdate()
    {
        if (pivot == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        clock += dt;

        // While one of its attacks runs the body keeps still (and its speed is its own again): the attack moves it.
        bool attacking = boss != null && boss.Act != 0;
        float speed = 1f;
        float height = 0f;
        Vector3 size = Vector3.one;
        Quaternion turn = Quaternion.identity;

        bool rolling = soil != null && soil.Rolling;
        if (rolling)
        {
            // A boulder: turning about the axis across its way, as fast as the ground goes by under it.
            Vector3 moved = transform.position - lastPlace;
            moved.y = 0f;
            if (moved.sqrMagnitude > 1e-6f)
            {
                rollAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, moved.normalized));
                rollAngle += moved.magnitude / Mathf.Max(0.5f, middle) * Mathf.Rad2Deg;
            }
            turn = Quaternion.AngleAxis(rollAngle, rollAxis);
            clock = 0f;
            landed = true;
        }
        else
        {
            // Out of a roll it settles upright again.
            rollAngle = Mathf.MoveTowardsAngle(rollAngle, Mathf.Round(rollAngle / 360f) * 360f, 360f * dt);
            if (Mathf.Abs(Mathf.DeltaAngle(rollAngle, 0f)) > 0.5f) turn = Quaternion.AngleAxis(rollAngle, rollAxis);

            switch (style)
            {
                case Style.Hop:
                case Style.HeavyHop:
                    if (attacking) { clock = 0f; landed = true; break; }
                    Hop(ref speed, ref height, ref size);
                    break;

                case Style.Float:
                    height = Mathf.Sin(clock * Mathf.PI * 2f / Mathf.Max(0.5f, bobSeconds)) * bobHeight;
                    if (spin != 0f) turn = Quaternion.AngleAxis(clock * spin, Vector3.up);
                    break;

                case Style.Crawl:
                    if (attacking) break;
                    Crawl(ref speed, ref size, ref turn);
                    break;
            }
        }
        lastPlace = transform.position;

        // Squashed, it keeps its feet on the ground: its middle comes down by what its height lost.
        float y = hover + middle * size.y + height;
        pivot.localPosition = new Vector3(0f, y, 0f);
        pivot.localScale = size;
        pivot.localRotation = turn;

        if (chase != null && baseSpeed >= 0f) chase.moveSpeed = attacking ? baseSpeed : baseSpeed * speed;
    }

    private void Hop(ref float speed, ref float height, ref Vector3 size)
    {
        float period = squatSeconds + airSeconds + landSeconds + restSeconds;
        float t = clock % period;

        if (t < squatSeconds)
        {
            // Gathering: lower and wider, slowly, then a last quick dip.
            float k = t / squatSeconds;
            float deep = squat * Mathf.SmoothStep(0f, 1f, k);
            size = new Vector3(1f + deep * 0.6f, 1f - deep, 1f + deep * 0.6f);
            speed = 0f;
            landed = false;
        }
        else if (t < squatSeconds + airSeconds)
        {
            // Up and over: all its travelling is done here.
            float k = (t - squatSeconds) / airSeconds;
            height = jumpHeight * 4f * k * (1f - k);
            float stretch = 0.14f * Mathf.Sin(k * Mathf.PI);
            size = new Vector3(1f - stretch * 0.5f, 1f + stretch, 1f - stretch * 0.5f);
            speed = period / airSeconds;
        }
        else if (t < squatSeconds + airSeconds + landSeconds)
        {
            // Down: flattened by its own weight, springing back.
            if (!landed)
            {
                landed = true;
                if (landShake > 0f) CameraFollow.Shake(landShake, 0.25f);
            }
            float k = (t - squatSeconds - airSeconds) / landSeconds;
            float flat = squat * 1.2f * (1f - k) * (1f - k);
            size = new Vector3(1f + flat * 0.7f, 1f - flat, 1f + flat * 0.7f);
            speed = 0f;
        }
        else speed = 0f;
    }

    private void Crawl(ref float speed, ref Vector3 size, ref Quaternion turn)
    {
        float k = clock % crawlSeconds / crawlSeconds;
        if (k < 0.3f)
        {
            // Reaches forward: leans, low and wide.
            float a = Mathf.SmoothStep(0f, 1f, k / 0.3f);
            turn = Quaternion.AngleAxis(crawlLean * a, Vector3.right);
            size = Vector3.Lerp(Vector3.one, new Vector3(1.08f, 0.92f, 1.1f), a);
            speed = 0.4f;
        }
        else if (k < 0.7f)
        {
            // Pulls itself up to where it reached: this is where it gains ground.
            float a = Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.4f);
            turn = Quaternion.AngleAxis(Mathf.Lerp(crawlLean, -crawlLean * 0.6f, a), Vector3.right);
            size = Vector3.Lerp(new Vector3(1.08f, 0.92f, 1.1f), new Vector3(0.96f, 1.06f, 0.95f), a);
            speed = 1.9f;
        }
        else
        {
            // Settles.
            float a = Mathf.SmoothStep(0f, 1f, (k - 0.7f) / 0.3f);
            turn = Quaternion.AngleAxis(Mathf.Lerp(-crawlLean * 0.6f, 0f, a), Vector3.right);
            size = Vector3.Lerp(new Vector3(0.96f, 1.06f, 0.95f), Vector3.one, a);
            speed = 0.4f;
        }
    }
}
