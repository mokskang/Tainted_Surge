using UnityEngine;

/// Moves the player with WASD, relative to the camera: W walks up the
/// screen, D right, however far the view has been turned (Q / E,
/// CameraFollow). The model faces where the player walks, and turns with
/// the view when it is turned, so it keeps facing the same way on screen.
/// With a Character Controller on the player (recommended) walls and
/// buildings block the player, who slides along them and steps up kerbs;
/// without one the player simply moves through everything.
public class PlayerMove : MonoBehaviour
{
    public float moveSpeed = 5f;

    [Tooltip("How fast the player falls back down after stepping off a kerb.")]
    public float gravity = 20f;

    [Tooltip("The character's model (a child object), turned to face where the player walks. Its front should point along its blue (Z) arrow. Leave empty to turn nothing.")]
    public Transform model;

    [Tooltip("How fast the model turns, in degrees per second.")]
    public float turnSpeed = 720f;

    [Tooltip("When the view is turned (Q / E) the model turns with it, so it keeps facing the same way on the screen. Off: it keeps facing the same way in the world.")]
    public bool turnWithView = true;

    private CharacterController controller;
    private float fallSpeed;
    // The player never sinks below the height they started at, so parts of
    // the level without a collider under them (e.g. the roads) still work
    // as ground.
    private float floorY;
    private float lastViewYaw = float.NaN;
    private float slowMultiplier = 1f;
    private float slowTimer;

    // A short speed-up from a skill (Air Pulse's Tailwind): bonus, seconds left.
    private float boostBonus;
    private float boostTimer;

    /// +'bonus' move speed (0.1 = +10%) for 'seconds'. A new boost replaces
    /// a weaker one and refreshes the time; boosts don't stack.
    public void SpeedBoost(float bonus, float seconds)
    {
        if (boostTimer <= 0f || bonus >= boostBonus) boostBonus = bonus;
        boostTimer = Mathf.Max(boostTimer, seconds);
    }

    public bool Boosted => boostTimer > 0f;

    [Header("Light Step Lv 5")]
    [Tooltip("Every this many seconds a burst of speed (0 = off).")]
    public float burstEvery;
    public float burstBonus = 0.5f;
    public float burstSeconds = 2f;
    private float burstTimer;

    /// A Light Step burst is on right now.
    public bool Bursting => burstEvery > 0f && burstTimer < burstSeconds;

    /// How much slows hold the player back right now (1 = not slowed).
    public float SlowMultiplier => slowMultiplier;

    /// Slows the player to 'multiplier' of their speed for 'seconds' (the
    /// stronger slow and the longer time win), e.g. mud left by Soil enemies.
    public void ApplySlow(float multiplier, float seconds)
    {
        if (slowTimer <= 0f || multiplier < slowMultiplier) slowMultiplier = multiplier;
        slowTimer = Mathf.Max(slowTimer, seconds);
    }

    /// Held in place by something (the hand boss's grab): no walking, no
    /// falling - whoever holds the player moves them.
    [System.NonSerialized] public bool held;

    private Vector3 pushVelocity;
    private float pushTimer;

    /// Shoves the player along the ground at 'velocity' for 'seconds' (a
    /// knockback); they can still steer a little against it.
    public void Push(Vector3 velocity, float seconds)
    {
        velocity.y = 0f;
        pushVelocity = velocity;
        pushTimer = seconds;
    }

    private Animator bodyAnimator;
    private Transform animatedModel;
    private bool hasMoving, wasMoving;
    private static readonly int MovingId = Animator.StringToHash("Moving");

    private void SetMoving(bool moving)
    {
        if (model != animatedModel)
        {
            // (looked up again when the character changes)
            animatedModel = model;
            bodyAnimator = model != null ? model.GetComponentInChildren<Animator>() : null;
            hasMoving = false;
            if (bodyAnimator != null && bodyAnimator.runtimeAnimatorController != null)
                foreach (AnimatorControllerParameter p in bodyAnimator.parameters)
                    if (p.nameHash == MovingId && p.type == AnimatorControllerParameterType.Bool) hasMoving = true;
            wasMoving = !moving;
        }
        if (!hasMoving || bodyAnimator == null || moving == wasMoving) return;
        wasMoving = moving;
        bodyAnimator.SetBool(MovingId, moving);
    }

    /// The move speed the player began the level with (before any skill or item changed it).
    public float StartSpeed { get; private set; }
    /// How much faster than that they are now (0.14 = 14% faster; below 0 = slower).
    public float SpeedGain => StartSpeed > 0f ? moveSpeed / StartSpeed - 1f : 0f;

    private void Awake()
    {
        StartSpeed = moveSpeed;
        controller = GetComponent<CharacterController>();
        floorY = transform.position.y;
    }

    private void Update()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        if (burstEvery > 0f)
        {
            burstTimer += Time.deltaTime;
            if (burstTimer >= burstEvery) burstTimer -= burstEvery; // the burst opens each cycle
        }

        if (boostTimer > 0f) boostTimer -= Time.deltaTime;

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) slowMultiplier = 1f;
        }

        // The body's own animation: hopping while walking, breathing while standing (a model whose
        // Animator has a bool called Moving).
        SetMoving(!held && (h != 0f || v != 0f));

        if (held) { pushTimer = 0f; fallSpeed = 0f; return; }

        // "Up" and "right" on the screen, laid flat on the ground. They
        // follow the camera, which can be turned with Q / E (CameraFollow),
        // so W always walks toward the top of the screen.
        Camera cam = Camera.main;
        Vector3 right = cam != null ? Flat(cam.transform.right) : Vector3.right;
        Vector3 forward = cam != null ? Flat(cam.transform.forward) : Vector3.forward;

        TurnWithView(forward, cam != null);

        Vector3 move = (right * h + forward * v).normalized * moveSpeed * slowMultiplier * (Bursting ? 1f + burstBonus : 1f) * (Boosted ? 1f + boostBonus : 1f);
        FaceMoveDirection(move);

        if (pushTimer > 0f)
        {
            pushTimer -= Time.deltaTime;
            move += pushVelocity;
        }

        if (controller == null || !controller.enabled)
        {
            transform.position += move * Time.deltaTime;
            return;
        }

        // Gentle downward push while grounded keeps the controller on the
        // ground; off a kerb it falls with gravity.
        fallSpeed = controller.isGrounded ? -1f : fallSpeed - gravity * Time.deltaTime;
        controller.Move((move + Vector3.up * fallSpeed) * Time.deltaTime);

        if (transform.position.y < floorY)
        {
            fallSpeed = 0f;
            Teleport(transform, new Vector3(transform.position.x, floorY, transform.position.z));
        }
    }

    /// The view turned since last frame: turn the model by as much.
    private void TurnWithView(Vector3 viewForward, bool haveView)
    {
        if (!haveView || viewForward.sqrMagnitude < 0.0001f) return;
        float yaw = Mathf.Atan2(viewForward.x, viewForward.z) * Mathf.Rad2Deg;
        if (turnWithView && model != null && !float.IsNaN(lastViewYaw))
        {
            float turned = Mathf.DeltaAngle(lastViewYaw, yaw);
            if (Mathf.Abs(turned) > 0.0001f) model.rotation = Quaternion.AngleAxis(turned, Vector3.up) * model.rotation;
        }
        lastViewYaw = yaw;
    }

    /// Turns the model, not the whole player, toward where they walk; it
    /// keeps facing that way when they stop.
    private void FaceMoveDirection(Vector3 move)
    {
        if (model == null || move.sqrMagnitude < 0.01f) return;

        Quaternion facing = Quaternion.LookRotation(move, Vector3.up);
        model.rotation = Quaternion.RotateTowards(model.rotation, facing, turnSpeed * Time.deltaTime);
    }

    /// Where the mouse pointer meets the flat ground at height 'groundY',
    /// or null when it points at the sky.
    public static Vector3? MouseOnGround(Camera cam, float groundY)
    {
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        if (Mathf.Abs(ray.direction.y) < 0.0001f) return null;
        float t = (groundY - ray.origin.y) / ray.direction.y;
        if (t <= 0f) return null;
        return ray.origin + ray.direction * t;
    }

    /// Height of the player's feet - the ground the fight happens on: the
    /// bottom of their collider (the Character Controller), or 1 below their
    /// middle while it is switched off.
    public static float FeetY(Transform player)
    {
        var col = player.GetComponent<Collider>();
        return col != null && col.enabled ? col.bounds.min.y : player.position.y - 1f;
    }

    /// Moves the player straight to 'position'. A Character Controller
    /// ignores ordinary position changes, so it is switched off for the jump.
    public static void Teleport(Transform player, Vector3 position)
    {
        var controller = player.GetComponent<CharacterController>();
        if (controller != null && controller.enabled)
        {
            controller.enabled = false;
            player.position = position;
            controller.enabled = true;
        }
        else
        {
            player.position = position;
        }
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }
}
