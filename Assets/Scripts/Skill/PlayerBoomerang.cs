using System.Collections.Generic;
using UnityEngine;

/// Sapling Boomerang (GAGA's own weapon): a sapling thrown toward the mouse pointer, spinning, that comes back
/// to the hand in a curve. It goes out straight the way the pointer was when it left and comes home from the
/// side the pointer is on by then, so moving the pointer meanwhile decides the arc it sweeps. Several at once
/// are spread evenly round the player from that first one. Every enemy it passes through is hurt, on
/// the way out and again on the way back.
///
/// It is on from the start for its character and has no level of its own. Turn the component off for a
/// character that doesn't carry it.
public class PlayerBoomerang : MonoBehaviour
{
    [Header("Throw")]
    [Tooltip("Seconds between catching it and throwing it again.")]
    public float throwInterval = 0.5f;
    [Tooltip("Seconds from the throw to the catch.")]
    public float flightSeconds = 1.545f;
    [Tooltip("How far out it goes, in metres.")]
    public float range = 15f;
    [Tooltip("How many are in the air at once: the first toward the pointer, the others spread evenly round from it.")]
    public int count = 1;

    [Header("Hit")]
    public float damage = 30f;
    [Tooltip("How near (metres) it has to pass an enemy's body to hit it.")]
    public float hitRadius = 1.1f;
    [Tooltip("Seconds before the same sapling can hit the same enemy again.")]
    public float rehitSeconds = 0.45f;
    public bool knockback = true;

    [Header("Aim")]
    [Tooltip("How far from the player the pointer pulls the way back, as shares of Range (nearest, farthest).")]
    public Vector2 pullReach = new Vector2(0.5f, 1.3f);
    [Tooltip("How fast the way back follows the pointer (bigger = snappier).")]
    public float pullFollow = 8f;

    [Header("Looks")]
    [Tooltip("The sapling. Empty: a plain one is built.")]
    public GameObject saplingPrefab;
    [Tooltip("The sapling's size, x what it has in its prefab.")]
    public float modelScale = 1f;
    [Tooltip("Turns the sapling from how it stands in its prefab (degrees). (0, 0, 0): upright, spinning on the spot like a top; (90, 0, 0): lying flat.")]
    public Vector3 modelTilt = Vector3.zero;
    [Tooltip("Turns a second.")]
    public float spin = 3f;
    [Tooltip("Height above the player's feet it flies at.")]
    public float flyHeight = 1f;
    [Tooltip("How loud its whirr is while it flies (0 = silent).")]
    [Range(0f, 1f)] public float whirrVolume = 0.3f;
    public Color trailColor = new Color(0.45f, 0.9f, 0.3f, 0.7f);
    public float trailWidth = 0.5f;

    [Header("Skills (set by the skill cards)")]
    public float damageMultiplier = 1f;
    public float rangeMultiplier = 1f;
    public float cooldownMultiplier = 1f;
    public float speedMultiplier = 1f;
    // Thorned Leaves: the wait before the same sapling can hit the same enemy again, x this.
    public float rehitMultiplier = 1f;

    [Header("Lv 5 (set by the skill cards)")]
    // Take Root: at its farthest a sapling stops there, spinning, for this long before it comes back (0 = off).
    public float rootSeconds;
    // Photosynthesis: health given back every time a sapling is caught (0 = off).
    public float healOnCatch;
    // Entangle: an enemy hit moves at this share of its speed (1 = off) for slowSeconds.
    public float slowFactor = 1f;
    public float slowSeconds = 3f;

    public float Range => range * rangeMultiplier * PlayerStats.AreaOf(this);
    public float Cooldown => throwInterval * cooldownMultiplier * PlayerStats.CooldownOf(this);
    public float Damage => damage * damageMultiplier;
    public bool Flying => flying.Count > 0;

    private class Flight
    {
        public Transform body, model;
        public Vector3 from, outDir, pull, last;
        public float t;
        public bool rooted;        // it has taken root this flight already
        public float rootLeft;     // seconds it still stands rooted
        public Vector3 rootAt, rootSlip;   // where it stands; and how far that is from its path, to be made up on the way home
        public readonly Dictionary<EnemyChase, float> hitAt = new Dictionary<EnemyChase, float>();
    }

    private readonly List<Flight> flying = new List<Flight>();
    private float cooldown = 0.4f;

    private bool whirring;

    /// The leaf's whirr goes on for as long as one is in the air.
    private void Whirr(bool on)
    {
        if (whirring == on) return;
        whirring = on;
        if (on) AudioManager.PlayLoop("LeafCopter", whirrVolume); else AudioManager.StopLoop("LeafCopter", 0.2f);
    }

    private void OnDisable()
    {
        Whirr(false);
        foreach (Flight f in flying) if (f.body != null) Destroy(f.body.gameObject);
        flying.Clear();
    }

    private void Update()
    {
        Whirr(flying.Count > 0);
        if (flying.Count == 0)
        {
            cooldown -= Time.deltaTime;
            if (cooldown <= 0f) Throw();
            return;
        }

        Vector3 pullTo = PullPoint();
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            Flight f = flying[i];
            if (f.rootLeft > 0f)
            {
                // Rooted at its farthest: it stays where it is, whirling, hurting what comes near.
                f.rootLeft -= Time.deltaTime;
                f.model.Rotate(Vector3.up, 360f * spin * 1.6f * Time.deltaTime, Space.World);
                Hit(f, f.rootAt, f.rootAt);
                if (f.rootLeft <= 0f) f.rootSlip = f.rootAt - PointOn(f);   // (the player has moved meanwhile: its way home starts from here)
                continue;
            }
            float before = f.t;
            f.t += Time.deltaTime / Mathf.Max(0.2f, flightSeconds / Mathf.Max(0.1f, speedMultiplier));
            if (rootSeconds > 0f && !f.rooted && before < 0.5f && f.t >= 0.5f)
            {
                f.t = 0.5f;
                f.rooted = true;
                f.rootLeft = rootSeconds;
                f.rootAt = PointOn(f);
                f.body.position = f.rootAt;
                f.last = f.rootAt;
                continue;
            }
            // each sapling of several is pulled the same way round its own throw
            Vector3 want = flying.Count > 1 ? Quaternion.Euler(0f, 360f * i / flying.Count, 0f) * (pullTo - Hand) + Hand : pullTo;
            // It takes no notice of the pointer until it has gone as far as it goes; from there it swings toward it.
            if (f.t < 0.5f) f.pull = FarPoint(f);
            else f.pull = Vector3.Lerp(f.pull, want, 1f - Mathf.Exp(-pullFollow * Time.deltaTime));

            if (f.t >= 1f)
            {
                if (healOnCatch > 0f)
                {
                    var health = GetComponent<PlayerHealth>();
                    if (health != null && !health.IsDead) health.Heal(healOnCatch);
                }
                Destroy(f.body.gameObject);
                flying.RemoveAt(i);
                continue;
            }
            Vector3 at = PointOn(f) + f.rootSlip * Mathf.Clamp01((1f - f.t) / 0.5f);
            f.body.position = at;
            f.model.Rotate(Vector3.up, 360f * spin * Time.deltaTime, Space.World);
            Hit(f, f.last, at);
            f.last = at;
        }
        if (flying.Count == 0) cooldown = PlayerStats.NextCooldown(this, Cooldown);
    }

    /// Where it is thrown from and caught: the player, at flying height.
    private Vector3 Hand
    {
        get
        {
            Vector3 p = transform.position;
            p.y = PlayerMove.FeetY(transform) + flyHeight;
            return p;
        }
    }

    /// The spot the way back is pulled toward: out from the player toward the mouse pointer.
    private Vector3 PullPoint()
    {
        Vector3 hand = Hand;
        Camera cam = Camera.main;
        Vector3? spot = cam != null ? PlayerMove.MouseOnGround(cam, PlayerMove.FeetY(transform)) : null;
        Vector3 to = spot.HasValue ? spot.Value - hand : transform.forward;
        to.y = 0f;
        float far = to.magnitude;
        if (far < 0.05f) { to = transform.forward; to.y = 0f; far = 1f; }
        float reach = Mathf.Clamp(far, Range * pullReach.x, Range * pullReach.y);
        return hand + to / far * reach;
    }

    private void Throw()
    {
        // The first goes the way the pointer is; with several, the rest are spread evenly round from it (two: one
        // ahead and one behind; three: a third of a turn apart...), each the mirror of the first about the player.
        Vector3 pullTo = PullPoint();
        Vector3 aim = pullTo - Hand;
        aim.y = 0f;
        float first = aim.sqrMagnitude > 0.0001f ? Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
        int n = Mathf.Max(1, count);
        for (int i = 0; i < n; i++)
        {
            var f = new Flight();
            f.from = Hand;
            f.outDir = Quaternion.Euler(0f, first + 360f * i / n, 0f) * Vector3.forward;
            f.pull = n > 1 ? Quaternion.Euler(0f, 360f * i / n, 0f) * (pullTo - f.from) + f.from : pullTo;
            f.last = f.from;
            Build(f);
            flying.Add(f);
        }
        AudioManager.Play("AirBlades", 0.35f, 0.1f);
    }

    /// Where it turns round: as far as it goes, straight out the way it was thrown - measured from where the player
    /// is now, not from where they stood when they threw it: walking after it would otherwise eat up its reach
    /// (and walking away from it stretch it).
    private Vector3 FarPoint(Flight f) { return Hand + f.outDir * Range; }

    /// Its path: straight out to its limit, slowing as it gets there; and only then round toward the pointer and
    /// home to the hand from that side.
    private Vector3 PointOn(Flight f)
    {
        Vector3 far = FarPoint(f);
        if (f.t <= 0.5f)
        {
            float u = f.t / 0.5f;
            return Vector3.Lerp(Hand, far, 1f - (1f - u) * (1f - u));
        }
        float v = (f.t - 0.5f) / 0.5f;
        float k = v * v * (0.6f + 0.4f * v);   // setting off slowly from where it stopped
        Vector3 hand = Hand;
        Vector3 b = Vector3.Lerp(far, f.pull, 0.7f);
        Vector3 c = f.pull;
        float w = 1f - k;
        return w * w * w * far + 3f * w * w * k * b + 3f * w * k * k * c + k * k * k * hand;
    }

    private void Build(Flight f)
    {
        var body = new GameObject("SaplingBoomerang");
        body.transform.position = f.from;
        f.body = body.transform;

        GameObject model;
        if (saplingPrefab != null)
        {
            model = Instantiate(saplingPrefab, body.transform);
            model.transform.localScale = saplingPrefab.transform.localScale * modelScale;
            foreach (var col in model.GetComponentsInChildren<Collider>()) Destroy(col);
        }
        else
        {
            // A plain sapling: a stem with two leaves at its top.
            model = new GameObject("Sapling");
            model.transform.SetParent(body.transform, false);
            model.transform.localScale = Vector3.one * modelScale;
            Part(PrimitiveType.Cylinder, model.transform, Vector3.zero, new Vector3(0.14f, 0.5f, 0.14f), Vector3.zero, new Color(0.45f, 0.3f, 0.16f));
            Part(PrimitiveType.Sphere, model.transform, new Vector3(0.28f, 0.5f, 0f), new Vector3(0.6f, 0.12f, 0.32f), new Vector3(0f, 0f, 25f), new Color(0.35f, 0.75f, 0.25f));
            Part(PrimitiveType.Sphere, model.transform, new Vector3(-0.28f, 0.5f, 0f), new Vector3(0.6f, 0.12f, 0.32f), new Vector3(0f, 0f, -25f), new Color(0.35f, 0.75f, 0.25f));
        }
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(modelTilt) * (saplingPrefab != null ? saplingPrefab.transform.localRotation : Quaternion.identity);
        f.model = model.transform;
        TalentProps.Thrown(body.transform);   // (the anvil of Iron Will rides on it)

        var trail = body.AddComponent<TrailRenderer>();
        trail.time = 0.3f;
        trail.startWidth = trailWidth;
        trail.endWidth = 0f;
        trail.startColor = trailColor;
        trail.endColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
        trail.sharedMaterial = Resources.Load<Material>("ShardTrail");
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Vector3 turn, Color color)
    {
        GameObject go = Primitives.Create(type);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = size;
        go.transform.localRotation = Quaternion.Euler(turn);
        var rend = go.GetComponent<Renderer>();
        if (rend != null) rend.material.color = color;
    }

    /// Every enemy whose body the sapling passed through between 'a' and 'b' is hurt (not again within rehitSeconds).
    private void Hit(Flight f, Vector3 a, Vector3 b)
    {
        float amount = Damage;
        Vector3 ab = b - a; ab.y = 0f;
        float len2 = ab.sqrMagnitude;
        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 p = e.transform.position - a; p.y = 0f;
            float along = len2 > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p, ab) / len2) : 0f;
            float gap = (p - ab * along).magnitude;
            if (gap > hitRadius + 4f) continue;   // (far off: not worth asking for its body)
            var chase = e.GetComponentInParent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            if (gap > hitRadius + chase.bodyRadius) continue;
            if (f.hitAt.TryGetValue(chase, out float when) && Time.time - when < rehitSeconds * rehitMultiplier) continue;
            f.hitAt[chase] = Time.time;
            chase.TakeDamage(amount, knockback);
            if (slowFactor < 1f && !chase.IsDead) chase.ApplySlow(slowFactor, slowSeconds);
        }
    }
}
