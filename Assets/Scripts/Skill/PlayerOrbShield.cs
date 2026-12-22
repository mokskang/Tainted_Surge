using System.Collections.Generic;
using UnityEngine;

/// Floating Shards: shards circle the player and hurt the enemies they
/// touch (each enemy at most once every hitCooldown). One shard per level.
/// The Lv 5 branches (set by SkillUpgradeUI) merge them into one big shard,
/// add more and spin them faster, or split them into two rings turning
/// opposite ways.
///
/// Every shard draws a streak behind it (ShardTrail): white at first,
/// wider, brighter, coloured and throwing sparks once a branch is taken,
/// with a faint afterimage further back. Each shard also has a line round
/// it in the colour of the character carrying it.
/// Shards and streaks are placed after everything has moved for the frame,
/// so they stay on a true circle round the player however it moves.
[DefaultExecutionOrder(-50)]
public class PlayerOrbShield : MonoBehaviour
{
    private float nextHitSound;

    [Tooltip("Crystal Aegis (the fusion with Purifying Shield): while a shield is up, shards hit this many times as hard (1 = off).")]
    public float aegisMultiplier = 1f;
    private PlayerShield aegisShield;

    private float AegisBonus()
    {
        if (aegisMultiplier <= 1f) return 1f;
        if (aegisShield == null) aegisShield = GetComponent<PlayerShield>();
        return aegisShield != null && aegisShield.Shields > 0 ? aegisMultiplier : 1f;
    }
    public int level;
    [Tooltip("Distance from the player to the shards' circle, in metres.")]
    public float orbitDistance = 3.5f;
    [Tooltip("How fast the shards circle, in radians a second.")]
    public float rotSpeed = 2f;
    public float damage = 20f;
    public float hitCooldown = 0.3f;
    [Tooltip("How close a shard has to get to an enemy's body to hit it, in metres.")]
    public float hitRadius = 0.5f;
    [Tooltip("Scale of each shard (on top of the model's own scale).")]
    public float shardSize = 0.35f;
    [Tooltip("The shard model. Hits are worked out by distance, so it needs no collider.")]
    public GameObject shardModelPrefab;
    [Tooltip("Turns the model to stand the right way up (Meshy models often lie down).")]
    public Vector3 modelRotationOffset;
    [Tooltip("How fast each shard spins on itself, in degrees a second.")]
    public float spinSpeed = 180f;
    public GameObject vfxPrefab; // attached as a child of each orb, not a one-shot burst

    [Header("Streak behind each shard")]
    [Tooltip("How long a streak is: the way a shard covers in this many seconds.")]
    public float trailSeconds = 0.17f;
    [Tooltip("Width of the streak at the shard, in metres.")]
    public float trailWidth = 0.5f;
    [Tooltip("Colour and brightness of the plain streak (above 1 it blooms).")]
    [ColorUsage(false, true)] public Color trailColor = new Color(0.85f, 0.85f, 0.85f);

    [Tooltip("With many shards, a streak is never longer than this share of the gap to the next shard (so they stay separate streaks, not a ring).")]
    [Range(0.1f, 1f)] public float trailGapShare = 0.4f;

    [Header("Streak once a Lv 5 branch is taken")]
    [Tooltip("The streak gets this much longer.")]
    public float branchTrailLength = 1.35f;
    [Tooltip("The coloured glow round the white streak is this many times its width.")]
    public float branchGlowWidth = 2f;
    [Tooltip("Sparks thrown off each shard, a second.")]
    public float branchSparks = 40f;
    public float sparkSize = 0.18f;
    [ColorUsage(false, true)] public Color taintedColor = new Color(1.1f, 0.3f, 1.5f);
    [ColorUsage(false, true)] public Color collectorColor = new Color(1.5f, 1f, 0.3f);
    [ColorUsage(false, true)] public Color pureColor = new Color(0.35f, 1.5f, 0.7f);

    [Header("Afterimage (a faint streak left where the shard has been)")]
    [Tooltip("How many times the streak's length the afterimage reaches back (1 or less = none).")]
    public float afterimageLength = 3.5f;
    [Tooltip("How visible it is next to the streak itself (keep it low).")]
    [Range(0f, 1f)] public float afterimageStrength = 0.14f;

    [Header("Line round each shard, in the character's colour")]
    [Tooltip("One colour per character, in the order of the PlayerCharacter list.")]
    [ColorUsage(false, true)] public Color[] outlineColors = { new Color(0.3f, 0.65f, 1f), new Color(0.72f, 0.38f, 1f), new Color(1f, 0.93f, 0.55f) };
    [Tooltip("Thickness of the line, as a share of the screen's height (0 = no line).")]
    public float outlineWidth = 0.003f;
    public float outlineBrightness = 1.3f;

    [Tooltip("With many shards, the afterimage never reaches further back than this share of the gap to the next shard.")]
    [Range(0.1f, 1f)] public float afterimageGapShare = 0.7f;
    [Tooltip("Pure Shards: its streak is this many times as long as the other branches', and its afterimage this strong next to theirs.")]
    public float pureTrailLength = 0.6f;
    [Range(0f, 1f)] public float pureAfterimage = 0.45f;

    [Header("Lv 5 looks (optional)")]
    [Tooltip("No longer used: the streaks above took the trail prefabs' place.")]
    public GameObject pureTrailPrefab;
    [Tooltip("No longer used: the streaks above took the trail prefabs' place.")]
    public GameObject taintedTrailPrefab;
    [Tooltip("Tainted Core: halo kept round the big shard.")]
    public GameObject taintedAuraPrefab;

    [Header("Lv 5 branch (set by the skill)")]
    // Tainted Core: one big shard (MergedSize times the size and reach).
    public bool merged;
    public float damageMultiplier = 1f;
    // Shard Collector: +2. Pure Shards: -1.
    public int extraShards;
    public float speedMultiplier = 1f;
    // Pure Shards: half the shards on an inner circle turning one way, half
    // on an outer circle (OuterRing times further) turning the other.
    public bool twoRings;

    [Header("Tainted Bulwark (the fusion of Tainted Core with Purifying Shield's Energy Frame)")]
    [Tooltip("On: the player has no shields of their own. The core becomes a giant shield circling them, hitting for Bulwark Damage times the Tainted Core's damage. A hit starts one of its charges burning; when all are spent it breaks and comes back after the shield's recharge time / Bulwark Recharge Cut.")]
    public bool bulwark;
    public PlayerShield bulwarkShield;
    public float bulwarkDamage = 3f;
    [Tooltip("Its size, x the Tainted Core's.")]
    public float bulwarkSize = 1.7f;
    [Tooltip("Seconds one charge lasts once a hit has started it.")]
    public float bulwarkChargeSeconds = 2f;
    public float bulwarkRechargeCut = 8f;
    [Tooltip("The ball of shield energy: how wide it is, in metres (Resources/EnergyShield draws it). Enemies it touches are hit.")]
    public float bulwarkWidth = 18f;
    [Tooltip("How fast it circles the player, x the shards' own speed.")]
    public float bulwarkOrbit = 0.4f;
    [Tooltip("How high its middle stands above where the shards circle.")]
    public float bulwarkLift = 1.5f;
    [Tooltip("Its colour by charges left: element 0 = 1 charge, 1 = 2, 2 = 3. Empty: the Purifying Shield's own colours.")]
    public Color[] bulwarkColors;
    [Tooltip("The colours above are made this much brighter.")]
    public float bulwarkBrightness = 1.5f;
    private Color bulwarkShownColor;

    private int bulwarkCharges = -1;
    private float bulwarkBurning, bulwarkBack, bulwarkHit, bulwarkShown;
    private bool bulwarkBroken, builtBulwark;
    private Material bulwarkLook;

    /// The colour for the charges left now: blue with all three, green with two, yellow-green on the last.
    private Color BulwarkColorNow()
    {
        Color[] colours = bulwarkColors != null && bulwarkColors.Length > 0 ? bulwarkColors
                        : bulwarkShield != null ? bulwarkShield.shieldColors : null;
        Color c = colours == null || colours.Length == 0 ? new Color(0.35f, 0.8f, 1f)
                : colours[Mathf.Clamp(Mathf.Max(1, BulwarkCharges) - 1, 0, colours.Length - 1)];
        c *= bulwarkBrightness;
        c.a = 1f;
        return c;
    }

    /// The ball of shield energy, on 'orb'.
    private void BuildBulwark(GameObject orb)
    {
        Material shield = Resources.Load<Material>("EnergyShield");
        if (shield == null) return;
        if (bulwarkLook != null) Destroy(bulwarkLook);
        bulwarkLook = new Material(shield);
        bulwarkShownColor = BulwarkColorNow();

        GameObject ball = Primitives.Create(PrimitiveType.Sphere);   // (1 m across)
        ball.name = "Bulwark";
        Destroy(ball.GetComponent<Collider>());
        ball.transform.SetParent(orb.transform, false);
        float root = Mathf.Max(0.0001f, orb.transform.localScale.x);
        ball.transform.localPosition = Vector3.up * (bulwarkLift / root);
        ball.transform.localScale = Vector3.one * (bulwarkWidth / root);
        var rend = ball.GetComponent<Renderer>();
        rend.sharedMaterial = bulwarkLook;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        bulwarkShown = bulwarkArrives ? 1f : 0f;
        if (bulwarkArrives) bulwarkHit = 1f;
        bulwarkArrives = false;
        TintBulwark();
    }

    [Tooltip("The band of energy it burns along the ground: how wide, in metres.")]
    public float bulwarkTrackWidth = 7f;
    [Tooltip("How far above the player's feet the band lies, in metres (too low and the ground shows through it in patches).")]
    public float bulwarkTrackLift = 0.25f;
    private BulwarkTrack bulwarkTrack;
    private BulwarkShatter bulwarkGather;
    private bool bulwarkGathered, bulwarkArrives;

    /// The middle of the circle the ball goes round, on the ground.
    private Vector3 BulwarkGround()
    {
        return new Vector3(transform.position.x, PlayerMove.FeetY(transform) + bulwarkTrackLift, transform.position.z);
    }

    /// Where the middle of the ball is (or will be, while it is broken).
    private Vector3 BulwarkCentre()
    {
        float distance = orbitDistance * PlayerStats.AreaOf(this);
        return transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance + Vector3.up * bulwarkLift;
    }

    /// Charges the bulwark holds: as many as the shield had layers.
    public int BulwarkMax => bulwarkShield != null ? Mathf.Max(1, bulwarkShield.MaxShields) : 3;
    public int BulwarkCharges => Mathf.Max(0, bulwarkCharges);
    public bool BulwarkBroken => bulwarkBroken;

    private void Bulwark()
    {
        if (bulwarkCharges < 0) bulwarkCharges = BulwarkMax;

        if (bulwarkBroken)
        {
            if (bulwarkTrack != null) bulwarkTrack.Rest(BulwarkGround());
            bulwarkBack -= Time.deltaTime;
            // Coming back: its pieces fly in and close up where it will be (the breaking, run backwards).
            if (bulwarkGather == null && !bulwarkGathered && bulwarkBack <= BulwarkShatter.GatherSeconds)
            {
                bulwarkGathered = true;
                bulwarkCharges = BulwarkMax;   // (so it gathers in the colour it will have)
                bulwarkGather = BulwarkShatter.Gather(BulwarkCentre(), bulwarkWidth * 0.5f, BulwarkColorNow());
            }
            if (bulwarkGather != null) bulwarkGather.transform.position = BulwarkCentre();
            if (bulwarkBack <= 0f)
            {
                bulwarkBroken = false; bulwarkCharges = BulwarkMax; bulwarkBurning = 0f; bulwarkGathered = false;
                if (bulwarkGather != null) Destroy(bulwarkGather.gameObject);
                bulwarkGather = null;
                bulwarkArrives = true;   // (it is simply there, alight - not faded in)
                AudioManager.Play("EnergyBurst", 0.5f, 0.1f);
            }
            return;
        }

        // The band it burns along the ground, under it.
        if (orbs.Count > 0 && orbs[0] != null)
        {
            if (bulwarkTrack == null) bulwarkTrack = BulwarkTrack.Create(bulwarkTrackWidth);
            bulwarkTrack.Run(BulwarkGround(), orbitDistance * PlayerStats.AreaOf(this), angle, bulwarkShownColor);
        }

        if (bulwarkBurning <= 0f) return;
        bulwarkBurning -= Time.deltaTime;
        if (bulwarkBurning > 0f) return;

        // A charge is spent.
        bulwarkCharges--;
        AudioManager.Play("ShieldBlock", 0.6f, 0.1f);
        if (bulwarkCharges > 0) return;
        bulwarkBroken = true;
        // It breaks: the ball flies apart where it is.
        if (orbs.Count > 0 && orbs[0] != null)
            BulwarkShatter.Spawn(orbs[0].transform.position + Vector3.up * bulwarkLift, bulwarkWidth * 0.5f, bulwarkShownColor);
        float whole = bulwarkShield != null ? bulwarkShield.RechargeTime : 20f;
        bulwarkBack = whole / Mathf.Max(0.1f, bulwarkRechargeCut);
    }

    /// The shield shows its charges on its rim, the one burning now draining away, and flares when it hits.
    private void TintBulwark()
    {
        if (bulwarkLook == null) return;
        bulwarkShown = Mathf.MoveTowards(bulwarkShown, 1f, Time.deltaTime * 4f);
        bulwarkHit = Mathf.MoveTowards(bulwarkHit, 0f, Time.deltaTime * 5f);
        bulwarkShownColor = Color.Lerp(bulwarkShownColor, BulwarkColorNow(), 1f - Mathf.Exp(-6f * Time.deltaTime));
        bulwarkLook.SetColor("_Color", bulwarkShownColor);
        bulwarkLook.SetFloat("_Max", BulwarkMax);
        bulwarkLook.SetFloat("_Charges", BulwarkCharges);
        bulwarkLook.SetFloat("_Burn", bulwarkBurning > 0f ? Mathf.Clamp01(bulwarkBurning / Mathf.Max(0.01f, bulwarkChargeSeconds)) : 1f);
        bulwarkLook.SetFloat("_Hit", bulwarkHit);
        bulwarkLook.SetFloat("_Alpha", bulwarkShown);
    }

    private const float MergedSize = 2.5f;
    private const float OuterRing = 1.6f;

    private readonly List<GameObject> orbs = new List<GameObject>();
    private readonly List<ShardTrail> trails = new List<ShardTrail>();
    private readonly Dictionary<GameObject, float> lastHitAt = new Dictionary<GameObject, float>();
    private float angle;
    private float spin;
    private bool builtMerged;
    private bool builtTwoRings;
    private bool warnedNoModel;

    public int ShardCount
    {
        get
        {
            if (level <= 0) return 0;
            if (bulwark) return bulwarkBroken ? 0 : 1;
            return merged ? 1 : Mathf.Max(1, level + extraShards);
        }
    }

    private float SizeFactor => bulwark ? MergedSize * bulwarkSize : merged ? MergedSize : 1f;

    private void Update()
    {
        // A merge changes every shard's size, and a branch its look: build them again.
        if (bulwark) { Bulwark(); TintBulwark(); }
        if (builtMerged != merged || builtTwoRings != twoRings || builtBulwark != bulwark)
        {
            builtBulwark = bulwark;
            foreach (var orb in orbs) if (orb != null) Destroy(orb);
            orbs.Clear();
            trails.Clear();
            builtMerged = merged;
            builtTwoRings = twoRings;
        }

        while (orbs.Count < ShardCount)
            SpawnOrb();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // orbs orbiting forever.
        while (orbs.Count > ShardCount)
        {
            int last = orbs.Count - 1;
            if (orbs[last] != null) Destroy(orbs[last]);
            orbs.RemoveAt(last);
            trails.RemoveAt(last);
        }

        if (orbs.Count == 0) return;

        angle += rotSpeed * speedMultiplier * (bulwark ? bulwarkOrbit : 1f) * Time.deltaTime;
        spin += spinSpeed * Time.deltaTime;
        PlaceOrbs();
        CheckHits();
    }

    /// Once more after the player (and anything pushing it) has moved this
    /// frame, so the shards are never a step behind.
    private void LateUpdate()
    {
        if (orbs.Count > 0) PlaceOrbs();
    }

    /// The colour of the branch taken, or black while there is none.
    private Color BranchColor
    {
        get
        {
            if (merged) return taintedColor;
            if (twoRings) return pureColor;
            if (extraShards > 0) return collectorColor;
            return Color.black;
        }
    }

    private void PlaceOrbs()
    {
        int inner = twoRings ? (orbs.Count + 1) / 2 : orbs.Count;
        int outer = orbs.Count - inner;
        Color branchColor = BranchColor;
        bool branch = branchColor.maxColorComponent > 0.001f;

        for (int i = 0; i < orbs.Count; i++)
        {
            bool onOuter = i >= inner;
            int slot = onOuter ? i - inner : i;
            int count = onOuter ? outer : inner;

            float a = (onOuter ? -angle : angle) + slot * (Mathf.PI * 2f / count);
            float distance = orbitDistance * (onOuter ? OuterRing : 1f) * PlayerStats.AreaOf(this);
            orbs[i].transform.position = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * distance;
            // The shards turn on themselves; the bulwark turns slowly.
            orbs[i].transform.rotation = bulwark ? Quaternion.Euler(0f, spin * 0.25f, 0f) : Quaternion.Euler(0f, spin, 0f);
            if (bulwark) continue;   // (no streak behind the bulwark)

            // The streak: a piece of this same circle, behind the shard.
            float turn = rotSpeed * speedMultiplier * (onOuter ? -1f : 1f);
            // Never so long that the streaks of neighbouring shards join up
            // into a ring: each keeps to a share of the gap to the next shard.
            float gap = Mathf.PI * 2f / Mathf.Max(1, count);
            float length = Mathf.Abs(turn) * trailSeconds * (branch ? branchTrailLength : 1f) * (twoRings ? pureTrailLength : 1f);
            float arc = Mathf.Min(length, gap * trailGapShare) * Mathf.Sign(turn);
            float after = Mathf.Min(Mathf.Abs(arc) * afterimageLength, gap * afterimageGapShare) * Mathf.Sign(turn);
            float width = trailWidth * SizeFactor;
            Color lingering = (branch ? branchColor : trailColor) * afterimageStrength * (twoRings ? pureAfterimage : 1f);
            trails[i].Draw(transform.position, distance, a, arc, width, trailColor,
                           branchColor, branch ? width * branchGlowWidth : 0f,
                           branch ? branchSparks * (merged ? 2f : 1f) : 0f, sparkSize * SizeFactor,
                           after, lingering);
        }
    }

    private void SpawnOrb()
    {
        // The root spins and is sized; the model inside keeps its own
        // scale and is only turned upright.
        var orb = new GameObject("OrbShard");
        orb.transform.position = transform.position;
        orb.transform.localScale = Vector3.one * (shardSize * SizeFactor);

        // The Tainted Bulwark is a shield of energy and nothing else: no shard inside it.
        if (bulwark)
        {
            BuildBulwark(orb);
            orbs.Add(orb);
            trails.Add(ShardTrail.Create(orb.transform));
            return;
        }

        if (shardModelPrefab != null)
        {
            GameObject model = Instantiate(shardModelPrefab, orb.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(modelRotationOffset);
        }
        else if (!warnedNoModel)
        {
            warnedNoModel = true;
            Debug.LogWarning("Floating Shards has no Shard Model Prefab: the shards are invisible.");
        }

        // Parented, not spawned via VfxSpawner - it should live and die
        // with the orb rather than being a timed one-shot burst.
        if (vfxPrefab != null)
            Object.Instantiate(vfxPrefab, orb.transform.position, Quaternion.identity, orb.transform);

        // Lv 5 looks follow the shard as their own objects, so they fade
        // out instead of being cut off when it is rebuilt.
        // A line round the shard in the colour of whoever carries it.
        if (outlineColors != null && outlineColors.Length > 0)
        {
            var who = GetComponent<PlayerCharacter>();
            int c = Mathf.Clamp(who != null ? who.current : 0, 0, outlineColors.Length - 1);
            OutlineHull.Add(orb, outlineColors[c] * outlineBrightness, outlineWidth);
        }

        if (merged) TrailFollow.Attach(taintedAuraPrefab, orb.transform);

        orbs.Add(orb);
        trails.Add(ShardTrail.Create(orb.transform));
    }

    /// Distances are along the ground, to the edge of each enemy's body,
    /// so big and flying enemies are hit too.
    private void CheckHits()
    {
        float reach = bulwark ? bulwarkWidth * 0.5f : hitRadius * SizeFactor;
        var enemies = EnemyChase.Tagged();
        foreach (var orb in orbs)
        {
            foreach (var e in enemies)
            {
                var chase = e.GetComponent<EnemyChase>();
                if (chase == null) continue;

                Vector3 offset = e.transform.position - orb.transform.position;
                offset.y = 0f;
                if (offset.magnitude - chase.bodyRadius > reach) continue;

                float last = lastHitAt.TryGetValue(e, out float t) ? t : -999f;
                if (Time.time - last < hitCooldown) continue;

                chase.TakeDamage(damage * damageMultiplier * AegisBonus() * (bulwark ? bulwarkDamage : 1f));
                if (bulwark)
                {
                    bulwarkHit = 1f;
                    if (bulwarkBurning <= 0f) bulwarkBurning = bulwarkChargeSeconds;   // a hit starts a charge burning
                }
                // The knock of a shard landing (not more than about a dozen a second, however many land).
                if (Time.time >= nextHitSound)
                {
                    nextHitSound = Time.time + 0.08f;
                    AudioManager.Play("ShardHit", 0.5f, 0.12f);
                }
                lastHitAt[e] = Time.time;
            }
        }
    }
}
