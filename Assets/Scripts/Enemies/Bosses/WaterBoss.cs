using UnityEngine;

/// Water boss.
///  1. Bursting bubbles: a bubble swells under the player's feet and bursts,
///     hurting whoever is on it and throwing droplets out all round, which
///     splash where they land. Several, one after another.
///  2. Water jet: a long jet of water that swings round after the player
///     for a while; standing in it hurts.
public class WaterBoss : BossBehaviour
{
    [Header("1. Bursting bubbles")]
    public int bubbles = 4;
    public float bubbleEvery = 0.9f;
    [Tooltip("Seconds a bubble swells before it bursts.")]
    public float bubbleFuse = 0.8f;
    public float bubbleRadius = 2f;
    public float bubbleDamageMult = 1f;
    public int droplets = 6;
    public float dropletReach = 3.8f;
    public float dropletRadius = 1.1f;
    public float dropletDamageMult = 0.5f;

    [Header("2. Water jet")]
    [Tooltip("Seconds the thin warning jet shows before the real one.")]
    public float jetWarn = 1.2f;
    [Tooltip("Of that warning, the last this many seconds are the line swelling to the jet's full width - the time to get out of its way.")]
    public float jetSwell = 0.5f;
    public float jetSeconds = 7f;
    [Tooltip("The jet stops at once when it has hurt the player this many times (it lasts Jet Seconds at most). 0 = it always runs its full time.")]
    public int jetHits = 2;
    public float jetWidth = 1.4f;
    [Tooltip("Degrees a second it swings after the player by the end of the jet. While it only warns it doesn't follow at all (it is aimed once, where the player stood); once it fires it starts to follow, slowly, and gets faster and faster up to this.")]
    public float jetTurnSpeed = 70f;
    [Tooltip("...but where the player stands the jet never sweeps sideways faster than this (metres a second, by the end of the jet). Turning at a fixed rate, a jet is slow next to the boss and impossibly fast far from it (70 degrees a second is 30 m/s at 25 m): with this, running across it gets the player clear at any distance. The player runs at 15. 0 = no such limit.")]
    public float jetSweepSpeed = 11f;
    [Tooltip("Share of that speed it has the moment it starts to fire.")]
    [Range(0f, 1f)] public float jetTurnStart = 0.5f;   // 35 degrees a second
    [Tooltip("Damage per touch (four times a second), x its touch damage.")]
    public float jetDamageMult = 0.4f;

    // The colours everything of its is made in: its pollution's own, lightened; and a pale foam.
    // (the boss's own blue-green: a deep teal body, pale aqua where the light catches it)
    public static readonly Color Teal = new Color(0.07f, 0.45f, 0.44f);
    public static readonly Color Aqua = new Color(0.62f, 0.95f, 0.88f);
    public static readonly Color Mist = new Color(0.3f, 0.78f, 0.72f);
    private Color Deep { get { return Teal; } }
    private Color Foam { get { return Aqua; } }

    public Material BubbleWater { get { return WaterFx.Water("bubble", Deep, 0.42f, Foam, new Vector2(0.15f, 0.5f), 5f, 1.6f, 0.07f); } }
    public Material DropWater { get { return WaterFx.Water("drop", Deep, 0.7f, Foam, new Vector2(0f, 1f), 3f, 1.2f); } }
    public Material PuddleWater { get { return WaterFx.Water("puddle", Deep, 0.45f, Foam, new Vector2(0.12f, 0.08f), 7f, 0f); } }
    private Material JetWater { get { return WaterFx.Water("jet", Deep, 0.78f, Foam, new Vector2(0.2f, -3.2f), 6f, 0.9f, 0.015f, 0f, 0.12f); } }
    private Material JetWarning { get { return WaterFx.Water("jetwarn", Foam, 0.35f, Color.white, new Vector2(0f, -2f), 14f, 0f, 0f, 0f, 0.2f); } }

    private int made;
    private GameObject jet;
    private ParticleSystem nozzle, impact;
    private float jetAngle, jetTick;

    [Header("Trait: splitting")]
    [Tooltip("Each time it has lost this share of its health, elites of its kind split off it.")]
    [Range(0.05f, 0.5f)] public float splitEvery = 0.25f;
    public int splitElites = 2;
    [Tooltip("Its size after each split, x what it was.")]
    [Range(0.5f, 1f)] public float splitShrink = 0.9f;
    private int splits;
    private EnemySpawner spawner;

    /// A bead of water lobbed from 'from' to 'to': a thin tail behind it, a little splash and a small puddle where it comes down.
    /// (its own bubbles throw these; the Water elite spits the same)
    public static SludgeBlob Drop(Vector3 from, Vector3 to, float flight, float arc, float radius, float damage, Color drop, float size = 0.6f)
    {
        SludgeBlob blob = SludgeBlob.Launch(from, to, flight, arc, radius, damage, null, drop, null);
        blob.transform.localScale = Vector3.one * size;
        WaterFx.Wear(blob.gameObject, WaterFx.Water("drop", Teal, 0.7f, Aqua, new Vector2(0f, 1f), 3f, 1.2f));
        var tail = blob.gameObject.AddComponent<TrailRenderer>();
        tail.time = 0.22f;
        tail.startWidth = 0.32f * size / 0.6f;
        tail.endWidth = 0f;
        tail.startColor = new Color(drop.r, drop.g, drop.b, 0.8f);
        tail.endColor = new Color(drop.r, drop.g, drop.b, 0f);
        tail.sharedMaterial = Resources.Load<Material>("ShardTrail");
        tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Material puddle = WaterFx.Water("puddle", Teal, 0.45f, Aqua, new Vector2(0.12f, 0.08f), 7f, 0f);
        blob.onLand = spot =>
        {
            WaterFx.Splash(spot + Vector3.up * 0.15f, drop, 12, 6f, 0.35f, 0.3f);
            WaterPuddle.Create(spot, radius, 1.6f, puddle);
        };
        return blob;
    }

    protected override void Always()
    {
        if (self == null || self.CurrentHp <= 0f) return;
        if (self.HpRatio > 1f - splitEvery * (splits + 1)) return;
        splits++;
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        Vector3 here = OnGround(transform.position);
        if (spawner != null)
        {
            float first = Random.Range(0f, 360f);
            for (int i = 0; i < splitElites; i++)
            {
                Vector3 at = here + Turn(Vector3.forward, first + 360f * i / Mathf.Max(1, splitElites)) * (self.bodyRadius + 1.5f);
                // (kept inside the fence)
                Vector3 fromMiddle = Flat(at - ArenaCenter);
                if (fromMiddle.magnitude > ArenaRadius - 2f) at = OnGround(ArenaCenter + fromMiddle.normalized * (ArenaRadius - 2f));
                spawner.SpawnEliteOf(PollutionType.Water, at);
            }
        }
        // It has given some of itself away: a little smaller every time.
        transform.localScale *= splitShrink;
        self.bodyRadius *= splitShrink;
        WaterFx.Splash(here + Vector3.up * 0.5f, Aqua, 30, 7f, 6f);
    }

    protected override void Begin(int act)
    {
        if (act == 1) { made = 0; return; }
        Vector3 d = player != null ? Flat(player.position - transform.position) : transform.forward;
        jetAngle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        // A round stream (a cylinder lying along its way) of flowing water; thin and pale while it only warns.
        jet = Primitives.Create(PrimitiveType.Cylinder);
        jet.name = "WaterJet";
        var col = jet.GetComponent<Collider>();
        if (col != null) Destroy(col);
        BossFx.Paint(jet, Color.Lerp(color, Color.white, 0.5f));
        WaterFx.Wear(jet, JetWarning);
        jetLive = false;
        jetHurt = 0;
        jetTick = 0f;
        PlaceJet(0.15f);
    }

    private float JetLength { get { return ArenaRadius * 2f; } }

    private void PlaceJet(float width)
    {
        Vector3 dir = Turn(Vector3.forward, jetAngle);
        Vector3 from = OnGround(transform.position) + Vector3.up * 0.7f;
        jet.transform.position = from + dir * (JetLength * 0.5f);
        // (a cylinder stands along its own Y: laid down along the jet's way; its length is twice its Y scale)
        jet.transform.rotation = Quaternion.Euler(0f, jetAngle, 0f) * Quaternion.Euler(90f, 0f, 0f);
        jet.transform.localScale = new Vector3(width, JetLength * 0.5f, Mathf.Min(width, 0.9f));
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        if (act == 1)
        {
            if (made < bubbles && t >= made * bubbleEvery && player != null)
            {
                WaterBubble.Create(OnGround(player.position), this);
                made++;
            }
            holds = false;                       // keeps chasing while the bubbles come
            return made >= bubbles && t >= (bubbles - 1) * bubbleEvery + 0.3f;
        }

        // swing toward the player, no faster than jetTurnSpeed
        if (toPlayer.sqrMagnitude > 0.0001f)
        {
            float want = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(jetAngle, want);
            // Aimed once, at the start: the warning stays where it was put. Firing, it comes after the player -
            // hardly at all at first, then quicker and quicker.
            float firing = Mathf.Clamp01((t - jetWarn) / Mathf.Max(0.1f, jetSeconds));
            float turn = jetTurnSpeed;
            if (jetSweepSpeed > 0f) turn = Mathf.Min(turn, jetSweepSpeed / Mathf.Max(1f, distance) * Mathf.Rad2Deg);
            float max = t < jetWarn ? 0f : turn * Mathf.Lerp(jetTurnStart, 1f, firing * firing) * Time.deltaTime;
            jetAngle += Mathf.Clamp(delta, -max, max);
        }
        transform.rotation = Quaternion.Euler(0f, jetAngle, 0f);
        bool live = t >= jetWarn;
        // It swells from the thin warning line to its full width over the last moment before it starts to hurt.
        float swell = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(jetWarn - jetSwell, jetWarn, t));
        PlaceJet(Mathf.Lerp(0.15f, jetWidth, swell));
        if (live && !jetLive)
        {
            jetLive = true;
            WaterFx.Wear(jet, JetWater);
            CameraFollow.Shake(0.2f, 0.3f);
        }
        JetSpray(live);

        if (live && player != null)
        {
            jetTick -= Time.deltaTime;
            Vector3 dir = Turn(Vector3.forward, jetAngle);
            Vector3 rel = Flat(player.position - transform.position);
            float along = Vector3.Dot(rel, dir);
            float off = (rel - dir * along).magnitude;
            if (jetTick <= 0f && along > 0f && along < JetLength && off <= jetWidth * 0.5f + 0.4f)
            {
                jetTick = 0.25f;
                var health = player.GetComponent<PlayerHealth>();
                if (health != null)
                {
                    float before = health.Hp;
                    health.TakeDamage(Damage * jetDamageMult);
                    // (only a hit that took health counts: not one dodged, shielded or landing in the moment after another)
                    if (health.Hp < before) jetHurt++;
                }
            }
        }
        if (jetHits > 0 && jetHurt >= jetHits) return true;
        return t >= jetWarn + jetSeconds;
    }

    private bool jetLive;
    private int jetHurt;   // times this jet has hurt the player

    /// Water flying off where the jet leaves the boss, and where it breaks on the arena's fence.
    private void JetSpray(bool live)
    {
        if (!live) return;
        Vector3 dir = Turn(Vector3.forward, jetAngle);
        Vector3 from = OnGround(transform.position) + Vector3.up * 0.7f;
        if (nozzle == null) nozzle = Spray("JetNozzle", 60f, 9f);
        if (impact == null) impact = Spray("JetImpact", 80f, 7f);
        nozzle.transform.position = from + dir * 1.2f;
        nozzle.transform.rotation = Quaternion.LookRotation(dir + Vector3.up * 0.25f);

        // Where it ends: at the fence along its way (or at its full length).
        Vector3 toCentre = Flat(ArenaCenter - from);
        float along = Vector3.Dot(toCentre, dir);
        float side = (toCentre - dir * along).sqrMagnitude;
        float reach = ArenaRadius * ArenaRadius > side ? along + Mathf.Sqrt(ArenaRadius * ArenaRadius - side) : JetLength;
        reach = Mathf.Clamp(reach, 2f, JetLength);
        impact.transform.position = from + dir * reach;
        impact.transform.rotation = Quaternion.LookRotation(Vector3.up - dir * 0.6f);
    }

    private ParticleSystem Spray(string sprayName, float perSecond, float speed)
    {
        var go = new GameObject(sprayName);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        main.startColor = new ParticleSystem.MinMaxGradient(Mist, Foam);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.8f;
        main.maxParticles = 160;
        var emission = ps.emission;
        emission.rateOverTime = perSecond;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = jetWidth * 0.4f;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        Material drop = Resources.Load<Material>("PurifySparkle");
        if (drop != null) rend.sharedMaterial = drop;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    private void StopJet()
    {
        if (jet != null) Destroy(jet);
        // (the sprays stop and their last drops fall)
        foreach (ParticleSystem spray in new[] { nozzle, impact })
        {
            if (spray == null) continue;
            spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(spray.gameObject, 1f);
        }
        nozzle = impact = null;
    }

    protected override void End(int act)
    {
        StopJet();
    }

    private void OnDestroy()
    {
        StopJet();
    }

    /// The bubble 'at' has burst.
    public void Burst(Vector3 at)
    {
        BossFx.HurtPlayerWithin(player, at, bubbleRadius, Damage * bubbleDamageMult);

        // It bursts: a ring of spray along the ground, a spout straight up, and a puddle where it stood.
        Color drop = Mist;
        WaterFx.Splash(at + Vector3.up * 0.2f, drop, 46, 11f, 0f, 0.45f);
        WaterFx.Splash(at + Vector3.up * 0.3f, Foam, 26, 13f, 1f, 0.5f);
        WaterPuddle.Create(at, bubbleRadius * 1.05f, 2.6f, PuddleWater);
        CameraFollow.Shake(0.18f, 0.2f);

        float first = Random.Range(0f, 360f);
        for (int i = 0; i < droplets; i++)
        {
            Vector3 to = at + Turn(Vector3.forward, first + 360f * i / droplets) * dropletReach;
            Drop(at + Vector3.up * 0.5f, to, 0.55f, 2f, dropletRadius, Damage * dropletDamageMult, drop);
        }
    }
}

/// A bubble swelling on the ground; bursts after the boss's fuse.
public class WaterBubble : MonoBehaviour
{
    private WaterBoss boss;
    private float age, fuse, radius;
    private GameObject ring;

    private WaterRipples ripples;

    public static WaterBubble Create(Vector3 at, WaterBoss boss)
    {
        Color c = WaterBoss.Mist;
        GameObject go = BossFx.Ball(at, 0.2f, c, "WaterBubble");
        // A see-through ball of water whose surface wobbles, with a bright edge.
        WaterFx.Wear(go, boss.BubbleWater);
        var b = go.AddComponent<WaterBubble>();
        b.boss = boss; b.fuse = boss.bubbleFuse; b.radius = boss.bubbleRadius;
        // Where it will burst: a plain red disc on the ground (no water look, no ripples: nothing to mistake it for).
        b.ring = BossFx.Disc(at, boss.bubbleRadius, BossFx.WarningRed, "BubbleWarning", 0.04f);
        return b;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / fuse);
        // It swells in fits rather than evenly, and strains just before it goes.
        float fits = 1f + 0.06f * Mathf.Sin(age * 22f) * k;
        float strain = k > 0.85f ? 1f + 0.12f * (k - 0.85f) / 0.15f : 1f;
        float size = Mathf.Lerp(0.4f, radius * 1.6f, Mathf.SmoothStep(0f, 1f, k)) * fits * strain;
        transform.localScale = new Vector3(size, size * (1f - 0.08f * Mathf.Sin(age * 15f) * k), size);
        if (ripples != null) ripples.urgency = k;
        if (age < fuse) return;
        if (ring != null) Destroy(ring);
        if (ripples != null) Destroy(ripples.gameObject);
        if (boss != null) boss.Burst(transform.position);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (ring != null) Destroy(ring);
        if (ripples != null) Destroy(ripples.gameObject);
    }
}
