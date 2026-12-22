using TMPro;
using UnityEngine;

/// JIM, the final boss: the giant hand, fought in the void at the end of Level 4. It takes hits like any
/// enemy (it carries an EnemyChase that never walks or bites) and works
/// through four attacks in order, round and round:
///
///   1. Grab   - rushes at the player and closes on them. Caught, the
///               player is held and hurt again and again until they mash
///               the break key (SPACE) enough times or the hold runs out.
///   2. Slam   - slaps the ground: full damage in the middle, 66% in the
///               outer ring, and everyone hit is slowed.
///   3. Swipe  - sweeps the ground in front of it: damage and a knockback.
///   4. Orbs   - raises its index finger, gathers an orb of energy on the
///               tip, points at the player and fires. It alternates
///               between straight volleys and patches marked on the
///               ground round the player.
///
/// It is the only enemy of its level: regular spawning is stopped.
///
/// Before each attack it slides up to the player ('approach'); after each
/// it pants for 'restTime' without moving or turning - the opening for
/// the player (GAGA above all) to hit back.
///
/// Set up: on the hand model's root, which has the Animator with the
/// HandBoss controller (triggers Grab / Slam / Swipe / Point). The palm
/// side of the model is its local -Z.
public class HandBoss : EliteMover
{
    public const string BossName = "JIM";
    public static HandBoss Instance { get; private set; }
    /// True once the hand of this scene has been killed.
    public static bool Defeated { get; private set; }
    /// Where the hand was when it fell (the ending's burst of energy starts there).
    public static Vector3 LastPosition { get; private set; }
    /// How it was turned when it fell.
    public static Quaternion LastRotation { get; private set; }

    [Header("Body")]
    public float hp = 20000f;
    [Tooltip("How big it is for the player's hits (metres).")]
    public float bodyRadius = 3.5f;
    [Tooltip("The height shots are aimed at and fly in at, in metres above the ground.")]
    public float aimHeight = 1.5f;
    [Tooltip("The model's palm side faces local -Z: 180 turns that side to the player. Change it if the hand faces the wrong way.")]
    public float faceYaw = 180f;
    [Tooltip("How far in front of the hand's root its palm comes down / closes (metres). Only used when it can't be measured from the model's own animations (the bones 'Wrist' and 'Middle_1' and the clips Hand_Grab / Hand_Slam).")]
    public float reach = 6f;

    [Header("Rhythm")]
    [Tooltip("Seconds of panting after every attack: it neither moves nor turns.")]
    public float restTime = 2f;
    [Tooltip("Seconds before the first attack.")]
    public float firstDelay = 2.5f;
    [Tooltip("Metres a second while sliding up to the player before an attack.")]
    public float moveSpeed = 9f;
    [Tooltip("It gives up sliding and attacks after this long.")]
    public float approachTime = 2.5f;
    public float turnSpeed = 220f;
    [Tooltip("However far off the player is, it is on them within about this many seconds: the further, the faster it comes (never slower than Move Speed).")]
    public float catchUpSeconds = 0.9f;
    [Tooltip("Before a grab or a slam it hangs over the player for this long, following every step. (Its mark on the ground appears after that, as the grab or the slam itself begins.)")]
    public float stalkSeconds = 1.1f;
    [Tooltip("The mark (and the hand) stop following the player this long before the grab closes / the slam lands: the time there is to get out.")]
    public float lockBefore = 0.75f;

    [Header("Second half (below this share of its health)")]
    [Range(0f, 1f)] public float rageBelow = 0.6f;
    [Tooltip("Its rest after an attack, once enraged.")]
    public float rageRestTime = 1f;
    [Tooltip("Orbs: this many times as many volleys / patches, and this many more orbs in a volley.")]
    public float rageOrbMult = 1.5f;
    public int rageMoreOrbs = 2;
    [Tooltip("Enraged, a slam sends a ring out along the ground. It has gaps: stand in one as it passes.")]
    public float waveSpeed = 7.5f;
    public float waveReach = 50f;
    public float waveDamage = 30f;
    public int waveGaps = 4;
    [Tooltip("How wide each gap is, in degrees.")]
    public float waveGapAngle = 45f;
    [Tooltip("The ring stands round the slam for this long before it sets off: time to see where its gaps are.")]
    public float waveHold = 0f;

    [Header("Second half: the barrage")]
    [Tooltip("Enraged, rows of red orbs cross the whole field one after another - from the left, from the top, from the right, from the bottom of the screen - slowly, for as long as it lives. Seconds between one row and the next (0 = none).")]
    public float barrageEvery = 3f;
    [Tooltip("Metres a second.")]
    public float barrageSpeed = 20f;
    [Tooltip("Metres between one orb and the next along a row: the gaps the player goes through. Every other row from the same side is shifted by half of it.")]
    public float barrageSpacing = 10f;
    public float barrageOrbRadius = 0.7f;
    public float barrageDamage = 20f;
    [Tooltip("How much of a row is drawn (it follows the player along its length, so it never ends: this only has to be wider than the screen), and how far from the player a row starts and stops: both well past the edge of the screen.")]
    // (the void's camera, 56 m up and back at 40 degrees, sees about 64 m past the player at the top of the screen,
    //  30 m short of them at the bottom, and up to 86 m to either side at the top corners)
    public float barrageLength = 200f;
    public float barrageFrom = 95f;
    [Tooltip("Below this share of its health every row also sways from side to side as it goes (along its own length), each row in its own time.")]
    [Range(0f, 1f)] public float barrageSwayBelow = 0.4f;
    [Tooltip("How far to each side it sways, in metres (small next to the gap between orbs), and how long one sway there and back takes.")]
    public float barrageSway = 4.5f;
    public float barrageSwaySeconds = 1.6f;
    [Tooltip("Once the rows sway, every orb draws a streak of light behind it for this long (seconds): the wave it makes is what shows the sway. None while the rows go straight. 0 = never.")]
    public float barrageTrail = 0.25f;

    [Header("1 Grab")]
    public float dashSpeed = 26f;
    [Tooltip("It stops following the player this long into the grab (then it is committed).")]
    public float grabTrackUntil = 0.8f;
    [Tooltip("The moment the fingers close (Hand_Grab: 1.05 s).")]
    public float grabCloseAt = 1.05f;
    public float grabRadius = 4.2f;
    public float grabDamage = 12f;
    public float grabTick = 0.7f;
    [Tooltip("Presses of the break key to get free.")]
    public int mashNeeded = 12;
    public KeyCode breakKey = KeyCode.Space;
    [Tooltip("The hand lets go by itself after this long.")]
    public float holdSeconds = 5f;
    [Tooltip("How high the held player is lifted.")]
    public float holdLift = 2.5f;
    public float grabClipSeconds = 2.8f;
    [Tooltip("Held: the view comes in low from one side. Where the camera stands, measured from where the player stood when caught: x = to the hand's right (below 0 = its left), y = above, z = out in front of the palm.")]
    public Vector3 holdViewFrom = new Vector3(-37.6f, 18.75f, 44.8f);
    [Tooltip("... and what it is aimed at, measured from that same spot the same way (0, 0, 0 = straight at it).")]
    public Vector3 holdViewLook = new Vector3(0.9f, 8.7f, -1.1f);
    [Tooltip("For a grab the hand tips forward and down, so that the fingers close at this height above the ground (the player's middle) and not over their head.")]
    public float grabAtHeight = 1f;
    [Tooltip("Moves where the fingers close to the hand's right (metres; below 0 = left), on top of what is measured from the clip - if the fist still closes beside the player.")]
    public float grabRight = 0f;
    [Tooltip("The most it tips, in degrees.")]
    public float grabMaxTilt = 50f;
    [Tooltip("If tipping that far is not enough, the whole hand also comes down - by no more than this (metres), so it does not go into the ground.")]
    public float grabMaxSink = 0.6f;
    [Tooltip("How fast it tips (degrees a second) and sinks (metres a second), and comes back.")]
    public float grabTiltSpeed = 110f;
    public float grabSinkSpeed = 6f;

    [Header("2 Slam")]
    [Tooltip("The moment the palm hits the ground (Hand_Slam: 0.9 s).")]
    public float slamLandsAt = 0.9f;
    public float slamDamage = 50f;
    public float slamInnerRadius = 4.5f;
    public float slamOuterRadius = 9f;
    [Range(0f, 1f)] public float slamOuterShare = 0.66f;
    [Tooltip("Move speed multiplier for those hit.")]
    public float slamSlow = 0.5f;
    public float slamSlowSeconds = 3f;
    public float slamClipSeconds = 2.6f;

    [Header("3 Swipe")]
    [Tooltip("The sweep hurts between these moments (Hand_Swipe: 0.8 - 1.25 s).")]
    public Vector2 swipeWindow = new Vector2(0.8f, 1.25f);
    public float swipeDamage = 50f;
    public float swipeRange = 20f;
    [Tooltip("Half the angle of the sweep in front of the hand, degrees.")]
    public float swipeHalfAngle = 85f;
    public float swipeKnockback = 22f;
    public float swipeKnockbackSeconds = 0.35f;
    public float swipeClipSeconds = 2.6f;

    [Header("4 Orbs")]
    [Tooltip("The orb grows on the fingertip between these moments (Hand_Point: 0.4 - 1.4 s).")]
    public Vector2 gatherWindow = new Vector2(0.4f, 1.4f);
    [Tooltip("It fires between these moments (Hand_Point: 1.7 - 2.6 s).")]
    public Vector2 fireWindow = new Vector2(1.7f, 2.6f);
    public float pointClipSeconds = 3.2f;
    public float orbDamage = 30f;
    [Tooltip("Straight type: volleys, orbs in each, and the fan they spread over (degrees).")]
    public int volleys = 4;
    public int orbsPerVolley = 5;
    public float volleyFan = 50f;
    public float orbSpeed = 15f;
    public float orbRange = 45f;
    [Tooltip("Ground type: patches, how far from the player they may land, their size, warning and life.")]
    public int patches = 9;
    public float patchSpread = 9f;
    public float patchRadius = 2.6f;
    public float patchWarning = 0.9f;
    public float patchLife = 2.5f;
    public float patchDamage = 30f;
    [Tooltip("Straight type: the orbs come out round the hand, this far from it and this high, then fly at the player one after another.")]
    public float orbRing = 7f;
    public float orbHeight = 9f;
    public float orbSize = 1.5f;
    [Tooltip("Seconds an orb takes to reach where the player stood when it set off.")]
    public float orbFlight = 0.45f;
    [Tooltip("Straight type: seconds between one orb setting off and the next. (It goes on pointing until the last has gone.)")]
    public float orbInterval = 0.1f;
    [Tooltip("Straight type: how many orbs.")]
    public int orbCount = 20;
    [Tooltip("They come down anywhere within this far of the player...")]
    public float orbScatter = 7f;
    [Tooltip("... but one in this many (orbs and ground patches alike) goes straight for where the player stands.")]
    public int aimedEvery = 3;
    [Tooltip("How wide an orb bursts where it lands.")]
    public float orbBurst = 2.2f;
    [Tooltip("The bone the orb gathers on (found by name anywhere under the hand).")]
    public string fingertipBone = "Index_Tip";

    public static readonly Color EnergyColor = new Color(0.85f, 0.55f, 1f);
    public static readonly Color EnergyDeep = new Color(0.22f, 0.06f, 0.42f);
    /// Dark energy: the water's own look, in purple.
    public static Material EnergyLook { get { return WaterFx.Water("handorb", EnergyDeep, 0.8f, EnergyColor, new Vector2(0.25f, 0.6f), 5f, 1.8f, 0.06f); } }
    private readonly System.Collections.Generic.List<HandOrb> waiting = new System.Collections.Generic.List<HandOrb>();
    private static readonly Color WarnColor = new Color(1f, 0.35f, 0.35f);

    private enum Phase { Wait, Approach, Stalk, Attack, Rest }

    /// Below half its health: quicker, more orbs, and its slams send out a ring.
    public bool Enraged { get { return chase != null && chase.HpRatio <= rageBelow; } }
    private GameObject swipeMark;
    private float baseY;         // the height it carries itself at
    private float tilt;          // degrees it is tipped forward now
    private Quaternion level = Quaternion.identity;   // how it is turned, without the tip
    private bool levelKept;
    private float grabSide;      // how far to its right of the root the palm closes (measured from the clip)
    private float aimSide;       // the one the attack coming up uses
    private float grabPalmY;     // how far above its root the palm is when the fingers close (measured from the clip)
    private bool grabMeasured;
    private Transform holdSpot;
    private float orbsHeld;      // seconds the pointing clip has been held still for the orbs
    private UnityEngine.UI.Image holdShade;
    private Phase phase = Phase.Wait;
    private int attack;          // 1-4, the one running or coming next
    private float t;             // seconds in the current phase
    private bool didHit;         // the attack's one-off moment has happened

    private EnemyChase chase;
    private Animator animator;
    private Transform player;
    private PlayerMove playerMove;
    private PlayerHealth playerHealth;
    private Transform fingertip;
    private Transform wrist, knuckle;       // the palm lies between them
    private float grabReach, slamReach;     // measured from the clips (or 'reach')
    private float aimReach;                 // the one the attack coming up uses
    private Vector3 pos;

    // grab
    private bool holding;
    private float holdTimer, tickTimer;
    private int mashes;
    private float heldGroundY, heldPlayerY;   // where the ground and the player were when caught
    // slam
    private Vector3 slamAt;
    private GameObject slamInnerMark, slamOuterMark;
    private GameObject grabMark;   // where the fingers will close: whoever stands in it is caught
    private Vector3 grabAt;
    // orbs
    private bool groundType;
    private GameObject orb;
    private int fired;

    // the break-free prompt
    private Canvas promptCanvas;
    private TMP_Text promptText;

    public float HpRatio { get { return chase != null ? chase.HpRatio : 1f; } }
    /// The fight has begun (the hand can be hurt).
    public bool InFight { get { return chase != null; } }

    /// The way the palm faces, along the ground.
    private Vector3 Forward { get { return Quaternion.Euler(0f, transform.eulerAngles.y - faceYaw, 0f) * Vector3.forward; } }
    /// To its right as it faces the player.
    private Vector3 Right { get { return Vector3.Cross(Vector3.up, Forward); } }
    private float GroundY { get { return holding ? heldGroundY : player != null ? PlayerMove.FeetY(player) : transform.position.y; } }
    /// Where the palm comes down in the attack coming up: its reach in front of the root, on the ground.
    private Vector3 PalmPoint { get { Vector3 p = pos + Forward * aimReach + Right * aimSide; p.y = GroundY; return p; } }

    /// Where the palm is right now, on the ground (the model's own bones;
    /// the point above when they can't be found).
    private Vector3 PalmNow
    {
        get
        {
            Vector3 palm;
            if (!HandRig.Palm(wrist, knuckle, out palm)) return PalmPoint;
            palm.y = GroundY;
            return palm;
        }
    }

    private void Awake()
    {
        Instance = this;
        Defeated = false;
    }

    /// Testing: beaten on the spot, as if its health had run out.
    public void Fell()
    {
        if (chase != null && !chase.IsDead) chase.TakeDamage(chase.maxHp * 100f, false);
    }

    private void OnDestroy()
    {
        EndBarrage();
        Release();
        ClearMarks();
        DropOrbs();
        if (holdSpot != null) Destroy(holdSpot.gameObject);
        if (orb != null) Destroy(orb);
        if (promptCanvas != null) Destroy(promptCanvas.gameObject);
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        pos = transform.position;
        animator = GetComponentInChildren<Animator>();
        fingertip = FindDeep(transform, fingertipBone);
        wrist = HandRig.Find(transform, HandRig.WristBone);
        knuckle = HandRig.Find(transform, HandRig.KnuckleBone);

        // Where the palm really ends up in each clip, so the hand lines itself up right.
        grabReach = HandRig.ReachAt(animator, transform, wrist, knuckle, "Hand_Grab", grabCloseAt, Forward, reach);
        slamReach = HandRig.ReachAt(animator, transform, wrist, knuckle, "Hand_Slam", slamLandsAt, Forward, reach);
        aimReach = grabReach;
        baseY = pos.y;
        Vector3 palmFromRoot;
        if (HandRig.PalmOffsetAt(animator, transform, wrist, knuckle, "Hand_Grab", grabCloseAt, out palmFromRoot))
        {
            grabMeasured = true;
            grabPalmY = palmFromRoot.y;
            grabSide = Vector3.Dot(palmFromRoot, Right);   // the fingers don't close dead ahead of the root, but a little to one side
        }

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerMove = p.GetComponent<PlayerMove>();
            playerHealth = p.GetComponent<PlayerHealth>();
        }

        // An enemy that never walks or bites: this is what lets every
        // weapon and skill find the hand and hurt it.
        gameObject.tag = "Enemy";
        chase = gameObject.AddComponent<EnemyChase>();
        chase.maxHp = hp;
        chase.moveSpeed = 0f;
        chase.contactDamage = 0f;
        chase.xpValue = 0f;   // no experience for the last blow: a level-up card would freeze the game over the scene that follows
        chase.bodyRadius = bodyRadius;
        chase.reachableFromAnywhere = true;   // (what shots strike is the wrist, a long way behind the palm that is over the player)
        chase.knockbackForce = 0f;
        chase.knockbackDuration = 0f;
        chase.onKilled += OnKilled;

        // Something for bullets to strike: they hit what they touch (a trigger), and the model has no
        // collider of its own - without this only the skills that measure distance could hurt the hand.
        // A trigger, so it doesn't push the player about; a ball round the wrist, its middle at the height
        // shots are aimed at (weapons aim at the middle of an enemy's collider).
        if (GetComponentInChildren<Collider>() == null)
        {
            float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            var body = gameObject.AddComponent<SphereCollider>();
            body.isTrigger = true;
            body.radius = bodyRadius / scale;
            body.center = new Vector3(0f, aimHeight / scale, 0f);
        }

        // This fight is the level: no other enemy appears, and no
        // pollution boss may cut in.
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.HaltSpawning();
        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            pollution.BeginFinale();
        }
        // Its name card (the camera stays on the player: the hand fills the view as it is).
        BossIntro.Play(transform, BossName, "The Hand Behind It All", EnergyColor, false);

        attack = 1;
        t = 0f;
    }

    /// EnemyChase asks every frame: the hand moves itself (see Update).
    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        return true;
    }

    private void Update()
    {
        // (the tip forward is put on after everything else each frame - see LateUpdate - and taken off again here)
        Untip();
        if (player == null || chase == null || chase.IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (playerHealth != null && playerHealth.IsDead) { Release(); return; }
        TickBarrage(dt);

        // For a grab it tips forward until the fingers close at the player's own height (and comes up again with
        // them in its fist, or empty-handed after).
        float wantTilt = 0f, wantY = baseY;
        if (grabMeasured && attack == 1 && !holding && (phase == Phase.Stalk || (phase == Phase.Attack && t < grabCloseAt + 0.35f)))
        {
            float sink;
            GrabPose(out wantTilt, out sink);
            wantY = baseY - sink;
        }
        tilt = Mathf.MoveTowards(tilt, wantTilt, grabTiltSpeed * dt);
        pos.y = Mathf.MoveTowards(pos.y, wantY, grabSinkSpeed * dt);

        t += dt;
        switch (phase)
        {
            case Phase.Wait:
                Face(dt);
                if (t >= firstDelay) Go(Phase.Approach);
                break;

            case Phase.Approach:
                Face(dt);
                aimReach = attack == 1 ? GrabReach : attack == 2 ? slamReach : reach;
                aimSide = attack == 1 ? grabSide + grabRight : 0f;
                Vector3 want = player.position - Forward * aimReach - Right * aimSide;
                want.y = pos.y;
                // The further off the player is, the faster it comes: there is no running away from it.
                float gap = Flat(want - pos).magnitude;
                pos = Vector3.MoveTowards(pos, want, Mathf.Max(moveSpeed, gap / Mathf.Max(0.1f, catchUpSeconds)) * dt);
                if (t >= approachTime || Flat(want - pos).magnitude < 0.5f)
                {
                    if (attack <= 2 && stalkSeconds > 0f) BeginStalk(); else BeginAttack();
                }
                break;

            case Phase.Stalk:
                // Over the player, its mark under their feet, step for step with them.
                Shadow(dt);
                if (t >= stalkSeconds) BeginAttack();
                break;

            case Phase.Attack:
                if (TickAttack(dt)) EndAttack();
                break;

            case Phase.Rest:
                if (t >= (Enraged ? rageRestTime : restTime))
                {
                    if (animator != null) animator.speed = 1f;
                    // Any of the four next, but never the same one twice running.
                    attack = (attack - 1 + Random.Range(1, 4)) % 4 + 1;
                    Go(Phase.Approach);
                }
                break;
        }
    }

    // Nothing else moves it: not a pull, not the crowd.
    /// How far it has to tip forward (and, past the most it may tip, sink) for the palm to close at grabAtHeight.
    /// The palm closes grabReach in front of the root and grabPalmY above it; tipped by a, it is
    /// grabPalmY cos a - grabReach sin a above.
    private void GrabPose(out float degrees, out float sink)
    {
        float drop = (baseY - GroundY) - grabAtHeight;   // how far below the root's own height the palm has to end up, less grabPalmY
        float far = Mathf.Sqrt(grabReach * grabReach + grabPalmY * grabPalmY);
        float lean = Mathf.Atan2(grabPalmY, grabReach) * Mathf.Rad2Deg;
        degrees = far > 0.01f ? lean + Mathf.Asin(Mathf.Clamp(drop / far, -1f, 1f)) * Mathf.Rad2Deg : 0f;
        degrees = Mathf.Clamp(degrees, 0f, grabMaxTilt);
        float a = degrees * Mathf.Deg2Rad;
        float palmUp = (baseY - GroundY) + grabPalmY * Mathf.Cos(a) - grabReach * Mathf.Sin(a);
        sink = Mathf.Clamp(palmUp - grabAtHeight, 0f, grabMaxSink);
    }

    /// How far in front of the root the palm closes once it has tipped for the grab.
    private float GrabReach
    {
        get
        {
            if (!grabMeasured) return grabReach;
            float degrees, sink;
            GrabPose(out degrees, out sink);
            float a = degrees * Mathf.Deg2Rad;
            return grabReach * Mathf.Cos(a) + grabPalmY * Mathf.Sin(a);
        }
    }

    /// Back to how it is turned without the tip (if the tip is on).
    private void Untip()
    {
        if (!levelKept) return;
        transform.rotation = level;
        levelKept = false;
    }

    private void LateUpdate()
    {
        transform.position = pos;
        // Tipped forward (palm side down) for the grab, on top of the way it is turned.
        Untip();
        if (tilt > 0.01f)
        {
            level = transform.rotation;
            levelKept = true;
            transform.rotation = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, Forward)) * level;
        }
        if (holding && player != null)
        {
            // In the palm itself, wherever the animation carries it.
            Vector3 at = PalmNow;
            Vector3 palm;
            at.y = HandRig.Palm(wrist, knuckle, out palm) ? Mathf.Max(heldPlayerY, palm.y - 0.5f) : heldPlayerY + holdLift;
            PlayerMove.Teleport(player, at);
        }
    }

    private void Go(Phase next)
    {
        phase = next;
        t = 0f;
    }

    private void Face(float dt)
    {
        Vector3 to = Flat(player.position - pos);
        if (to.sqrMagnitude < 0.01f) return;
        // Standing to one side of the player so that its palm (not its wrist) is on them, it faces straight
        // past them, not at them: turning to look at them from there would only swing the palm off again, for ever.
        if (aimSide != 0f && (phase == Phase.Approach || phase == Phase.Stalk || phase == Phase.Attack))
            to = Quaternion.Euler(0f, -Mathf.Atan2(aimSide, Mathf.Max(0.1f, aimReach)) * Mathf.Rad2Deg, 0f) * to;
        Quaternion want = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0f, faceYaw, 0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
    }

    // ---------- the barrage (second half) ----------

    private float barrageTimer;
    private int barrageRows;
    private Transform barrage;
    private static Material barrageLook;

    /// Enraged: every so often a row of red orbs sets off from beyond one edge of the screen and crosses all of
    /// it, in a straight line. Rows come from the four sides in turn and go on coming until it falls, so there
    /// are always a few on the field, crossing one another. An orb that touches the player hurts and is gone.
    /// A row has no ends (BarrageRow): wherever the player goes along it, it is there.
    private void TickBarrage(float dt)
    {
        // Near its end the rows sway (those already on their way too): it comes on over a moment, not at a jump.
        bool sways = chase != null && chase.HpRatio <= barrageSwayBelow;
        BarrageRow.Sway = Mathf.MoveTowards(BarrageRow.Sway, sways ? barrageSway : 0f, 1.5f * dt);
        BarrageRow.SwaySeconds = barrageSwaySeconds;

        if (barrageEvery <= 0f || !Enraged || holding) return;
        barrageTimer -= dt;
        if (barrageTimer > 0f) return;
        barrageTimer = barrageEvery;

        // Along the screen's own sides, whichever way the view is turned.
        Camera cam = Camera.main;
        Vector3 right = cam != null ? Flat(cam.transform.right) : Vector3.right;
        right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
        Vector3 away = Vector3.Cross(right, Vector3.up);   // toward the top of the screen
        int side = barrageRows % 4;
        Vector3 dir = side == 0 ? right : side == 1 ? -away : side == 2 ? -right : away;
        Vector3 along = Vector3.Cross(Vector3.up, dir);
        // (every other row from the same side stands half a gap along: a place that was safe is not safe twice)
        float shift = (barrageRows / 4) % 2 == 1 ? barrageSpacing * 0.5f : 0f;
        barrageRows++;

        if (barrage == null) barrage = new GameObject("JimBarrage").transform;
        if (barrageLook == null)
        {
            Material plain = Resources.Load<Material>("LoadingUnlit");
            if (plain != null)
            {
                barrageLook = new Material(plain) { name = "JimBarrage" };
                barrageLook.SetTexture("_BaseMap", null);
                barrageLook.SetColor("_BaseColor", new Color(1.6f, 0.12f, 0.1f, 1f));
            }
        }

        BarrageRow.Create(barrage, player, dir, along, shift, barrageFrom, barrageSpeed, Mathf.Max(1f, barrageSpacing),
                          barrageLength * 0.5f, barrageOrbRadius, barrageDamage, barrageLook, barrageTrail);
    }

    /// Every orb of the barrage still on its way is gone (it has fallen).
    private void EndBarrage()
    {
        if (barrage != null) Destroy(barrage.gameObject);
        barrage = null;
        BarrageRow.Sway = 0f;
    }

    // ---------- attacks ----------

    /// It starts to shadow the player for the grab / slam coming up. The mark on the ground is not shown yet: it
    /// comes only as the hand starts to close or to fall (BeginAttack) - shown all through the stalk, it gave
    /// twice the warning and the player was long gone.
    private void BeginStalk()
    {
        Go(Phase.Stalk);
    }

    private void MakeMarks()
    {
        if (attack == 1 && grabMark == null)
        {
            grabAt = PalmPoint;
            grabMark = BossFx.Disc(grabAt, grabRadius, WarnColor, "GrabMark", 0.08f);
        }
        if (attack == 2 && slamInnerMark == null)
        {
            slamAt = PalmPoint;
            slamOuterMark = BossFx.Disc(slamAt, slamOuterRadius, new Color(0.55f, 0.2f, 0.2f), "SlamOuterMark", 0.04f);
            slamInnerMark = BossFx.Disc(slamAt, slamInnerRadius, WarnColor, "SlamInnerMark", 0.08f);
        }
    }

    /// Keeps the palm over the player (as fast as it takes) and the marks under it.
    private void Shadow(float dt)
    {
        Face(dt * 2f);
        Vector3 want = player.position - Forward * aimReach - Right * aimSide;
        want.y = pos.y;
        float gap = Flat(want - pos).magnitude;
        pos = Vector3.MoveTowards(pos, want, Mathf.Max(dashSpeed, gap / 0.12f) * dt);
        Vector3 at = PalmPoint;
        if (attack == 1)
        {
            grabAt = at;
            if (grabMark != null) grabMark.transform.position = new Vector3(at.x, grabMark.transform.position.y, at.z);
        }
        else
        {
            slamAt = at;
            if (slamInnerMark != null) slamInnerMark.transform.position = new Vector3(at.x, slamInnerMark.transform.position.y, at.z);
            if (slamOuterMark != null) slamOuterMark.transform.position = new Vector3(at.x, slamOuterMark.transform.position.y, at.z);
        }
    }

    private void BeginAttack()
    {
        Go(Phase.Attack);
        didHit = false;

        switch (attack)
        {
            case 1:
                Play("Grab");
                AudioManager.Play("HandGrab");
                // The warning: a disc on the ground where the fingers will close. It slides with the hand
                // while the hand still follows the player, then stays - and everyone inside it is caught.
                MakeMarks();
                break;
            case 2:
                Play("Slam");
                MakeMarks();
                break;
            case 3:
                Play("Swipe");
                AudioManager.Play("HandSwipe");
                // The warning: the stretch of ground the sweep will cross.
                swipeMark = HandMesh.Fan(pos + Vector3.up * (GroundY - pos.y + 0.06f), Forward, swipeRange, swipeHalfAngle, BossFx.WarningRed);
                break;
            case 4:
                Play("Point");
                fired = 0;
                orbsHeld = 0f;
                break;
        }
    }

    /// One frame of the running attack; true when it is over.
    private bool TickAttack(float dt)
    {
        switch (attack)
        {
            case 1: return TickGrab(dt);
            case 2: return TickSlam();
            case 3: return TickSwipe();
            default: return TickOrbs(dt);
        }
    }

    private void EndAttack()
    {
        ClearMarks();
        if (orb != null) { Destroy(orb); orb = null; }
        DropOrbs();
        Go(Phase.Rest);
        if (animator != null) animator.speed = 1.8f;   // the idle breathing, faster: panting
    }

    // 1 - Grab
    private bool TickGrab(float dt)
    {
        if (holding) return TickHold(dt);

        if (t < grabCloseAt)
        {
            // The rush: follow the player at first, then commit to where they were.
            if (t < grabCloseAt - lockBefore) Shadow(dt);
            return false;
        }

        if (!didHit)
        {
            didHit = true;
            // Caught: anyone in the warning's disc (or, should the fingers have closed a little off it, in their reach).
            bool inMark = Flat(player.position - grabAt).magnitude <= grabRadius;
            bool inPalm = Flat(player.position - PalmNow).magnitude <= grabRadius;
            if (grabMark != null) { Destroy(grabMark); grabMark = null; }
            if (inMark || inPalm) Catch();
        }
        return !holding && t >= grabClipSeconds;
    }

    private void Catch()
    {
        heldGroundY = PlayerMove.FeetY(player);
        heldPlayerY = player.position.y;
        holding = true;
        holdTimer = holdSeconds;
        tickTimer = 0f;
        mashes = 0;
        if (playerMove != null) playerMove.held = true;
        if (animator != null) animator.speed = 0f;   // the fist stays shut
        ShowPrompt(true);
        // The view drops right down in front of the fist: the player in its grip, the hand filling everything behind.
        // (measured from where they stood, not from where the fist then lifts them to)
        if (holdSpot == null) holdSpot = new GameObject("HoldViewSpot").transform;
        holdSpot.position = new Vector3(player.position.x, heldPlayerY, player.position.z);
        CameraFollow.CloseUp(holdSpot, Right * holdViewFrom.x + Vector3.up * holdViewFrom.y + Forward * holdViewFrom.z, 0.3f,
                             Right * holdViewLook.x + Vector3.up * holdViewLook.y + Forward * holdViewLook.z);
    }

    private bool TickHold(float dt)
    {
        holdTimer -= dt;
        tickTimer -= dt;
        if (tickTimer <= 0f)
        {
            tickTimer = grabTick;
            if (playerHealth != null) playerHealth.TakeDamage(grabDamage);
            CameraFollow.Shake(0.3f, 0.25f);   // every squeeze
        }
        // The dark closes in the longer it holds; the words beat.
        if (holdShade != null) holdShade.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.3f, 0.6f, 1f - holdTimer / Mathf.Max(0.1f, holdSeconds)));
        if (promptText != null) promptText.rectTransform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(Time.unscaledTime * 16f));

        if (Input.GetKeyDown(breakKey)) mashes++;
        if (promptText != null) promptText.text = "[" + KeyName() + "]  " + Loc.T("BREAK FREE!") + "   " + mashes + " / " + mashNeeded;

        if (mashes >= mashNeeded || holdTimer <= 0f)
        {
            Release();
            // Thrown clear, in front of the hand.
            if (playerMove != null) playerMove.Push(Forward * 14f, 0.3f);
            if (animator != null) animator.speed = 1f;
            return true;
        }
        return false;
    }

    private void Release()
    {
        if (!holding) return;
        holding = false;
        CameraFollow.EndCloseUp();
        if (playerMove != null) playerMove.held = false;
        if (player != null)
        {
            Vector3 down = player.position;
            down.y = heldPlayerY;
            PlayerMove.Teleport(player, down);
        }
        ShowPrompt(false);
    }

    // 2 - Slam
    private bool TickSlam()
    {
        // It follows until a moment before it lands; from then the marks stay where they are.
        if (!didHit && t < slamLandsAt - lockBefore) Shadow(Time.deltaTime);
        if (!didHit && t >= slamLandsAt)
        {
            didHit = true;
            ClearMarks();
            CameraFollow.Shake(0.35f, 0.3f);
            if (Enraged) HandWave.Create(slamAt, slamOuterRadius, waveReach, waveSpeed, waveDamage, waveGaps, waveGapAngle, EnergyColor, waveHold);
            AudioManager.Play("HandSlam");

            float d = Flat(player.position - slamAt).magnitude;
            if (d <= slamOuterRadius)
            {
                float damage = d <= slamInnerRadius ? slamDamage : slamDamage * slamOuterShare;
                if (playerHealth != null) playerHealth.TakeDamage(damage);
                if (playerMove != null) playerMove.ApplySlow(slamSlow, slamSlowSeconds);
            }

            // The shock: a ring that fades at once.
            GameObject puff = BossFx.Disc(slamAt, slamOuterRadius, Color.white, "SlamShock", 0.05f);
            puff.AddComponent<BossPuff>();
        }
        return t >= slamClipSeconds;
    }

    // 3 - Swipe
    private bool TickSwipe()
    {
        if (!didHit && t >= swipeWindow.x && t <= swipeWindow.y)
        {
            Vector3 to = Flat(player.position - pos);
            if (to.magnitude <= swipeRange && Vector3.Angle(Forward, to) <= swipeHalfAngle)
            {
                didHit = true;
                if (playerHealth != null) playerHealth.TakeDamage(swipeDamage);
                if (playerMove != null)
                {
                    Vector3 away = to.sqrMagnitude > 0.01f ? to.normalized : Forward;
                    playerMove.Push(away * swipeKnockback, swipeKnockbackSeconds);
                }
            }
        }
        if (swipeMark != null && t > swipeWindow.y) { Destroy(swipeMark); swipeMark = null; }
        return t >= swipeClipSeconds;
    }

    // 4 - Orbs
    private bool TickOrbs(float dt)
    {
        if (t < fireWindow.x) Face(dt);   // the finger comes down on the player

        Vector3 tip = fingertip != null ? fingertip.position : pos + Vector3.up * 8f;

        // The orb grows on the fingertip.
        bool volleying = !groundType && t >= fireWindow.x && waiting.Count > 0;
        if (t >= gatherWindow.x && (t < fireWindow.y || volleying))
        {
            if (orb == null) { orb = BossFx.Ball(tip, 0.1f, EnergyColor, "EnergyOrb"); WaterFx.Wear(orb, EnergyLook); }
            float grown = Mathf.Clamp01((t - gatherWindow.x) / Mathf.Max(0.01f, gatherWindow.y - gatherWindow.x));
            orb.transform.position = tip;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 2.2f, grown);
        }
        else if (orb != null) { Destroy(orb); orb = null; }

        // Straight type: its orbs come out one by one in a ring round the hand while it gathers, and hang there.
        int count = Mathf.Max(1, orbCount);
        if (Enraged) count = Mathf.CeilToInt(count * rageOrbMult);
        if (!groundType && t >= gatherWindow.x && t < fireWindow.x)
        {
            float grown = Mathf.Clamp01((t - gatherWindow.x) / Mathf.Max(0.01f, gatherWindow.y - gatherWindow.x));
            int out_ = Mathf.Min(count, 1 + Mathf.FloorToInt(grown * count));
            while (waiting.Count < out_)
                waiting.Add(HandOrb.Create(this, 360f * waiting.Count / count, orbRing, orbHeight, orbSize));
        }

        // Firing: the shots are shared out evenly over the fire window.
        if (t >= fireWindow.x)
        {
            int total = groundType ? patches : count;
            if (groundType && Enraged) total = Mathf.CeilToInt(total * rageOrbMult);
            float span = Mathf.Max(0.01f, fireWindow.y - fireWindow.x);
            // (the patches are shared out over the clip's firing; the orbs go at their own pace, however long that takes)
            int due = groundType ? Mathf.Min(total, 1 + Mathf.FloorToInt((t - fireWindow.x) / span * total))
                                 : Mathf.Min(total, 1 + Mathf.FloorToInt((t - fireWindow.x) / Mathf.Max(0.02f, orbInterval)));
            while (fired < due)
            {
                if (groundType) FirePatch(); else FireVolley(tip);
                fired++;
            }
        }

        // While orbs are still waiting it holds the pose it fires in; the rest of the clip plays once the last has gone.
        if (!groundType && animator != null)
        {
            bool hold = waiting.Count > 0 && t >= fireWindow.y - 0.1f;
            if (hold) { animator.speed = 0f; orbsHeld += dt; }
            else if (animator.speed == 0f) animator.speed = 1f;
        }
        if (t < pointClipSeconds + orbsHeld) return false;
        groundType = !groundType;   // the other kind next time
        return true;
    }

    private void FireVolley(Vector3 tip)
    {
        AudioManager.Play("HandOrb", 0.8f);
        // The next of the orbs hanging round it goes for where the player stands now.
        if (waiting.Count > 0)
        {
            HandOrb next = waiting[0];
            waiting.RemoveAt(0);
            Vector3 to = Near(orbScatter);
            if (next != null) next.Launch(to, orbFlight, orbBurst, orbDamage + (Enraged ? 2f : 0f));
            return;
        }
        Vector3 from = tip;
        from.y = GroundY + 0.8f;
        Vector3 aim = Flat(player.position - from);
        if (aim.sqrMagnitude < 0.01f) aim = Forward;
        aim.Normalize();

        int n = Mathf.Max(1, orbsPerVolley + (Enraged ? rageMoreOrbs : 0));
        for (int i = 0; i < n; i++)
        {
            float off = n > 1 ? Mathf.Lerp(-volleyFan * 0.5f, volleyFan * 0.5f, i / (n - 1f)) : 0f;
            Vector3 dir = Quaternion.Euler(0f, off, 0f) * aim;
            BossShot.Fire(from, dir, orbSpeed, 0.5f, orbDamage, orbRange, EnergyColor, 1.5f, "EnergyOrbShot");
        }
    }

    private void FirePatch()
    {
        Vector3 at = Near(patchSpread);
        HandPatch.Create(at, patchRadius, patchWarning, patchLife, patchDamage, WarnColor, EnergyColor);
    }

    // ---------- helpers ----------

    /// A spot on the ground for the shot being fired now: somewhere within 'scatter' of the player - but every
    /// 'aimedEvery'-th one right where they stand, so standing still is never safe.
    private Vector3 Near(float scatter)
    {
        Vector3 at = player.position;
        if (aimedEvery <= 0 || fired % aimedEvery != 0)
        {
            Vector2 off = Random.insideUnitCircle * scatter;
            at += new Vector3(off.x, 0f, off.y);
        }
        at.y = GroundY;
        return at;
    }

    /// Dark energy going off on the ground at 'at': a ball of it flaring and gone, a ring thrown out flat, drops flung up.
    public static void Burst(Vector3 at, float radius)
    {
        GameObject flare = BossFx.Ball(at + Vector3.up * (radius * 0.25f), radius * 0.85f, EnergyColor, "DarkBurst");
        WaterFx.Wear(flare, EnergyLook);
        flare.AddComponent<BossPuff>().life = 0.3f;
        GameObject ring = BossFx.Disc(at, radius * 1.15f, Color.Lerp(EnergyColor, Color.white, 0.35f), "DarkBurstRing", 0.05f);
        ring.AddComponent<BossPuff>().life = 0.22f;
        WaterFx.Splash(at + Vector3.up * 0.2f, EnergyColor, 20, 9f, 0.7f, 0.32f);
        WaterFx.Splash(at + Vector3.up * 0.2f, EnergyDeep, 10, 6f, 0.15f, 0.45f);
        CameraFollow.Shake(0.1f, 0.12f);
    }

    private void Play(string trigger)
    {
        if (animator == null) return;
        animator.speed = 1f;
        animator.SetTrigger(trigger);
    }

    /// Orbs that never set off go out.
    private void DropOrbs()
    {
        foreach (HandOrb o in waiting) if (o != null) Destroy(o.gameObject);
        waiting.Clear();
    }

    /// The middle of the ring its orbs hang in.
    public Vector3 OrbCentre { get { Vector3 c = pos; c.y = GroundY; return c; } }

    private void ClearMarks()
    {
        if (slamInnerMark != null) Destroy(slamInnerMark);
        if (slamOuterMark != null) Destroy(slamOuterMark);
        slamInnerMark = slamOuterMark = null;
        if (grabMark != null) Destroy(grabMark);
        grabMark = null;
        if (swipeMark != null) Destroy(swipeMark);
        swipeMark = null;
    }

    private void OnKilled()
    {
        EndBarrage();
        Defeated = true;
        FourthWall.Mend();
        AudioManager.Play("HandDie", 1f, 0f);
        AudioManager.StopMusic();   // silence while it shakes and goes down; the story brings its last words' music in as the white comes
        LastPosition = transform.position;
        LastRotation = transform.rotation;
        Release();
        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.Announce(BossName + " HAS FALLEN", new Color(0.55f, 1f, 0.75f));
    }

    private string KeyName()
    {
        return breakKey == KeyCode.Space ? "SPACE" : breakKey.ToString().ToUpper();
    }

    private void ShowPrompt(bool show)
    {
        if (show && promptCanvas == null)
        {
            promptCanvas = HudBuilder.CreateCanvas(null, "HandGrabPrompt", 20);
            var shade = new GameObject("Shade", typeof(RectTransform));
            shade.transform.SetParent(promptCanvas.transform, false);
            holdShade = shade.AddComponent<UnityEngine.UI.Image>();
            holdShade.color = new Color(0f, 0f, 0f, 0.3f);
            holdShade.raycastTarget = false;
            HudBuilder.StretchFraction(holdShade.rectTransform, 0f, 0f, 1f, 1f);
            promptText = HudBuilder.CreateText("Text", promptCanvas.transform, 36f, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f));
            HudBuilder.StretchFraction(promptText.rectTransform, 0.2f, 0.28f, 0.8f, 0.38f);
            promptText.enableWordWrapping = false;
        }
        if (promptCanvas != null) promptCanvas.gameObject.SetActive(show);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static Transform FindDeep(Transform root, string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            if (tr.name == name) return tr;
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 fwd = Quaternion.Euler(0f, transform.eulerAngles.y - faceYaw, 0f) * Vector3.forward;
        Vector3 palm = transform.position + fwd * (Application.isPlaying ? aimReach : reach);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(palm, slamInnerRadius);
        Gizmos.color = new Color(1f, 0.5f, 0.2f);
        Gizmos.DrawWireSphere(palm, slamOuterRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(palm, grabRadius);
    }
}

/// A patch of the hand's ground-type orbs: a warning mark for 'warning'
/// seconds, then it burns for 'life' seconds, hurting the player in it.
public class HandPatch : MonoBehaviour
{
    private float warning, life, damage, radius;
    private Color burnColor;

    public static void Create(Vector3 at, float radius, float warning, float life, float damage, Color warnColor, Color burnColor)
    {
        GameObject mark = BossFx.Disc(at, radius, warnColor, "OrbPatchMark", 0.04f);
        var p = mark.AddComponent<HandPatch>();
        p.warning = warning; p.life = life; p.damage = damage; p.radius = radius; p.burnColor = burnColor;
    }

    private void Update()
    {
        warning -= Time.deltaTime;
        if (warning > 0f) return;

        Vector3 at = transform.position;
        at.y -= 0.04f;
        HandBoss.Burst(at, radius);   // it comes up out of the ground with the same burst
        BossZone.Create(at, radius, life, burnColor, damage, 1f, "OrbPatch", 0.1f);
        Destroy(gameObject);
    }
}

/// Flat warning shapes on the ground, built as meshes.
public static class HandMesh
{
    /// A fan lying on the ground at 'at', opening 'halfAngle' degrees either side of 'forward', 'range' long.
    public static GameObject Fan(Vector3 at, Vector3 forward, float range, float halfAngle, Color color)
    {
        const int steps = 24;
        var verts = new Vector3[steps + 2];
        verts[0] = Vector3.zero;
        for (int i = 0; i <= steps; i++)
            verts[i + 1] = Quaternion.Euler(0f, Mathf.Lerp(-halfAngle, halfAngle, i / (float)steps), 0f) * Vector3.forward * range;
        var tris = new int[steps * 3];
        var normals = new Vector3[verts.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        for (int i = 0; i < steps; i++)
        {
            // (facing up: lit like the discs of the other warnings, so it is the same red)
            tris[i * 3] = 0; tris[i * 3 + 1] = i + 1; tris[i * 3 + 2] = i + 2;
        }
        GameObject go = Flat("SwipeMark", color, out Mesh mesh);
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        forward.y = 0f;
        go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward.sqrMagnitude > 0.001f ? forward : Vector3.forward, Vector3.up));
        return go;
    }

    /// An object with an empty mesh of its own, painted 'color', no collider, no shadow.
    public static GameObject Flat(string name, Color color, out Mesh mesh)
    {
        GameObject go = Primitives.Create(PrimitiveType.Quad);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        mesh = new Mesh();
        go.GetComponent<MeshFilter>().mesh = mesh;
        var rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        BossFx.Paint(go, color);
        return go;
    }
}

/// The ring an enraged slam sends out along the ground: it grows from 'from' to 'reach' at 'speed' and hurts the
/// player it passes over - except through its gaps, which are plain to see: stand in one as it goes by.
public class HandWave : MonoBehaviour
{
    // How far the hurt reaches behind the ring's front and ahead of it: the band EnergyWave draws (its trail and its lead, set in Create).
    private const float Behind = 1.6f, Ahead = 0.8f;

    private float radius, reach, speed, damage, gapAngle;
    private float[] gaps;
    private Transform player;
    private bool hit;
    private float hold;

    private EnergyWave look;
    private static Material red;

    public static void Create(Vector3 at, float from, float reach, float speed, float damage, int gapCount, float gapAngle, Color color, float hold = 0f)
    {
        // The purifying wave's own ring of light - a low front with a short trail - in red, with the gaps left out.
        EnergyWave wave = EnergyWave.Create(at + Vector3.up * 0.07f);
        wave.gameObject.name = "SlamWave";
        wave.trail = 1.6f;
        wave.lead = 0.8f;
        wave.height = 3f;
        wave.segments = 120;
        wave.motesPerSecond = 0f;
        if (red == null)
        {
            Material source = Resources.Load<Material>("EndingWave");
            if (source != null) { red = new Material(source); red.SetColor("_Color", new Color(2.4f, 0.22f, 0.12f, 1f)); }
        }
        if (red != null) wave.GetComponent<MeshRenderer>().sharedMaterial = red;

        var w = wave.gameObject.AddComponent<HandWave>();
        w.look = wave;
        w.radius = from; w.reach = reach; w.speed = speed; w.damage = damage; w.gapAngle = gapAngle; w.hold = hold;
        float first = Random.Range(0f, 360f);
        w.gaps = new float[Mathf.Max(0, gapCount)];
        for (int i = 0; i < w.gaps.Length; i++) w.gaps[i] = first + 360f * i / w.gaps.Length;
        // (the ring counts its angles from +X toward +Z; the gaps are kept from +Z toward +X)
        wave.skip = a => w.InGap(90f - a);
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) w.player = p.transform;
        w.Draw();
    }

    private bool InGap(float degrees)
    {
        foreach (float g in gaps)
            if (Mathf.Abs(Mathf.DeltaAngle(degrees, g)) <= gapAngle * 0.5f) return true;
        return false;
    }

    private void Update()
    {
        if (hold > 0f) { hold -= Time.deltaTime; return; }
        float before = radius;
        radius += speed * Time.deltaTime;
        if (radius >= reach) { Destroy(gameObject); return; }
        Draw();

        if (hit || player == null) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        float far = d.magnitude;
        // It is over where they stand: anywhere in the band of light that is drawn, from the tail it trails to
        // the front it pushes ahead (before, only the thin front counted, and the light could be seen to wash over
        // the player and do nothing).
        if (far < before - Behind || far > radius + Ahead) return;
        if (InGap(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) return;
        var health = player.GetComponent<PlayerHealth>();
        // (still untouchable from the slam that sent it: it is not used up on them - it hurts as soon as that is over, if it is still on them)
        if (health != null && health.Invincible) return;
        hit = true;
        if (health != null) health.TakeDamage(damage);
    }

    private void Draw()
    {
        if (look != null) look.radius = radius;
    }
}

/// One of the hand's orbs of dark energy: it comes out in the ring round the hand and hangs there, turning slowly
/// with the others; sent off, it flies straight at a spot on the ground (marked while it flies) and bursts there.
public class HandOrb : MonoBehaviour
{
    private HandBoss hand;
    private float angle, ring, height, size, age;
    private bool flying;
    private Vector3 from, to;
    private float flight, burst, damage, flown;
    private GameObject mark;

    public static HandOrb Create(HandBoss hand, float angle, float ring, float height, float size)
    {
        GameObject go = BossFx.Ball(hand.OrbCentre, 0.05f, HandBoss.EnergyColor, "DarkOrb");
        WaterFx.Wear(go, HandBoss.EnergyLook);
        var o = go.AddComponent<HandOrb>();
        o.hand = hand; o.angle = angle; o.ring = ring; o.height = height; o.size = size;
        o.Hang();
        return o;
    }

    public void Launch(Vector3 at, float seconds, float radius, float hurt)
    {
        flying = true;
        from = transform.position;
        to = at;
        flight = Mathf.Max(0.05f, seconds); burst = radius; damage = hurt; flown = 0f;
        transform.localScale = Vector3.one * size;
        mark = BossFx.Disc(to, burst, BossFx.WarningRed, "OrbMark", 0.04f);
        // a streak behind it
        var tail = gameObject.AddComponent<TrailRenderer>();
        tail.time = 0.18f;
        tail.startWidth = size * 0.7f;
        tail.endWidth = 0f;
        tail.startColor = new Color(HandBoss.EnergyColor.r, HandBoss.EnergyColor.g, HandBoss.EnergyColor.b, 0.8f);
        tail.endColor = new Color(HandBoss.EnergyDeep.r, HandBoss.EnergyDeep.g, HandBoss.EnergyDeep.b, 0f);
        tail.sharedMaterial = Resources.Load<Material>("ShardTrail");
        tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Hang()
    {
        if (hand == null) return;
        Vector3 at = hand.OrbCentre + Quaternion.Euler(0f, angle + age * 25f, 0f) * Vector3.forward * ring;
        at.y += height + Mathf.Sin(age * 2.2f + angle) * 0.35f;
        transform.position = at;
        // it swells out of nothing as it comes
        transform.localScale = Vector3.one * size * Mathf.SmoothStep(0f, 1f, age / 0.3f);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (!flying)
        {
            if (hand == null) { Destroy(gameObject); return; }
            Hang();
            return;
        }

        flown += Time.deltaTime / flight;
        float k = Mathf.Clamp01(flown);
        transform.position = Vector3.Lerp(from, to, k * k);   // gathering speed all the way down
        if (k < 1f) return;

        if (mark != null) Destroy(mark);
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) BossFx.HurtPlayerWithin(p.transform, to, burst, damage);
        HandBoss.Burst(to, burst);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (mark != null) Destroy(mark);
    }
}

/// One row of JIM's barrage: orbs in a straight line, a set distance apart, crossing the field side on. The row
/// has no ends: its orbs stand at fixed places along a line through the whole void, and only the stretch round
/// the player is drawn (the same few orbs, put wherever the nearest places are) - so however far the player runs
/// along it, the row is there, and the orbs do not slide with them. It starts 'from' metres short of the player
/// and is gone once it is that far past them. An orb that touches the player hurts and is gone for good.
public class BarrageRow : MonoBehaviour
{
    private Transform player;
    private Vector3 origin, dir, along;
    private float travelled, from, speed, spacing, shift, radius, damage;
    private Transform[] orbs;
    private TrailRenderer[] trails;
    private int[] places;   // which place along the line each orb stood at last frame
    private readonly System.Collections.Generic.HashSet<int> spent = new System.Collections.Generic.HashSet<int>();

    /// How far every row sways to each side of its line just now, in metres (0 = straight), and how long a sway takes. Set by the hand.
    public static float Sway, SwaySeconds = 1.6f;
    private float swayStart;   // each row is somewhere else in its sway

    public static BarrageRow Create(Transform parent, Transform player, Vector3 dir, Vector3 along, float shift, float from, float speed,
                                    float spacing, float half, float radius, float damage, Material look, float trail = 0f)
    {
        var row = new GameObject("BarrageRow").AddComponent<BarrageRow>();
        row.transform.SetParent(parent, false);
        row.player = player;
        row.origin = new Vector3(player.position.x, 0f, player.position.z);
        row.dir = dir; row.along = along; row.shift = shift; row.from = from; row.speed = speed; row.spacing = spacing; row.radius = radius; row.damage = damage;
        row.travelled = -from;
        row.swayStart = Random.Range(0f, Mathf.PI * 2f);

        int count = Mathf.Max(3, Mathf.CeilToInt(half * 2f / spacing) + 1);
        row.orbs = new Transform[count];
        row.trails = new TrailRenderer[count];
        row.places = new int[count];
        Material streak = trail > 0f ? Resources.Load<Material>("ShardTrail") : null;
        for (int i = 0; i < count; i++)
        {
            GameObject orb = BossFx.Ball(row.origin, radius, BossFx.WarningRed, "BarrageOrb");
            orb.transform.SetParent(row.transform, true);
            var rend = orb.GetComponent<Renderer>();
            if (rend != null)
            {
                if (look != null) rend.sharedMaterial = look;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            row.orbs[i] = orb.transform;
            if (streak == null) continue;
            // The streak behind it: it is what shows the row swaying.
            var tail = orb.AddComponent<TrailRenderer>();
            tail.time = trail;
            tail.minVertexDistance = 0.25f;
            tail.startWidth = radius * 1.3f;
            tail.endWidth = 0f;
            tail.startColor = new Color(1f, 0.25f, 0.2f, 0.85f);
            tail.endColor = new Color(1f, 0.1f, 0.08f, 0f);
            tail.sharedMaterial = streak;
            tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tail.receiveShadows = false;
            tail.emitting = false;   // (only while the row sways: see Place)
            row.trails[i] = tail;
        }
        row.Place(false);
        // (no streak from where they were made to where they start)
        foreach (TrailRenderer tail in row.trails) if (tail != null) tail.Clear();
        return row;
    }

    private void Update()
    {
        if (player == null) { Destroy(gameObject); return; }
        travelled += speed * Time.deltaTime;
        // Past the player by as far as it started short of them: off the screen, and done.
        if (travelled - Vector3.Dot(player.position - origin, dir) > from) { Destroy(gameObject); return; }
        Place(true);
    }

    /// The orbs at the places nearest the player along the row; with 'hurts', one that touches them hits and is spent.
    private void Place(bool hurts)
    {
        Vector3 rel = player.position - origin;
        float y = PlayerMove.FeetY(player) + 1f;
        float sway = Sway > 0.001f ? Sway * Mathf.Sin(swayStart + Time.time * Mathf.PI * 2f / Mathf.Max(0.2f, SwaySeconds)) : 0f;
        int middle = Mathf.RoundToInt((Vector3.Dot(rel, along) - shift - sway) / spacing);
        for (int i = 0; i < orbs.Length; i++)
        {
            int place = middle + i - orbs.Length / 2;
            bool there = !spent.Contains(place);
            // (an orb put at another place along the line, or back on show, has no streak from where it was)
            bool moved = place != places[i] || (there && !orbs[i].gameObject.activeSelf);
            places[i] = place;
            if (orbs[i].gameObject.activeSelf != there) orbs[i].gameObject.SetActive(there);
            if (!there) continue;

            Vector3 at = origin + dir * travelled + along * (place * spacing + shift + sway);
            at.y = y;
            orbs[i].position = at;
            if (trails[i] != null)
            {
                // No streak on a straight row: it begins as the sway does.
                bool streaks = Sway > 0.05f;
                if (trails[i].emitting != streaks) trails[i].emitting = streaks;
                if (moved) trails[i].Clear();
            }
            if (hurts && BossFx.HurtPlayerWithin(player, at, radius + 0.5f, damage)) { spent.Add(place); orbs[i].gameObject.SetActive(false); }
        }
    }
}
