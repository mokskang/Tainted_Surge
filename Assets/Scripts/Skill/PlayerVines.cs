using System.Collections.Generic;
using UnityEngine;

/// Vine Spirit: a vine pod spirit floats above the player's head and every so often
/// shoots a spike at the nearest enemy in range. Each level adds
/// damagePerLevel and cuts the time between shots by cooldownCutPerLevel.
/// The Lv 5 branches (set by SkillUpgradeUI) add a second pod, splash
/// damage, or flowers that heal.
public class PlayerVines : MonoBehaviour
{
    public int level;
    [Tooltip("How far above the top of the player's head the pod floats.")]
    public float hoverHeight = 0.8f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 2f;
    [Tooltip("With more than one pod, they circle the spot above the head this far out.")]
    public float podSpacing = 0.7f;
    public float rotSpeed = 1.2f;
    public float fireInterval = 0.75f;
    [Tooltip("Time between shots is multiplied by (1 - this) every level after the first.")]
    public float cooldownCutPerLevel = 0.2f;
    public float baseDamage = 10f;
    public float damagePerLevel = 5f;
    public float range = 20f;
    public float spikeSpeed = 18.75f;
    public float spikeSize = 0.3f;

    [Header("Glowing look (drawn in code)")]
    [Tooltip("The spirit is a glowing ball throwing off sparks, and its spikes glowing rods, all in Glow Color. Off: the models below.")]
    public bool glowLook = true;
    [ColorUsage(false, true)] public Color glowColor = new Color(0.7f, 2.6f, 1f);
    [Tooltip("The ball's width in metres.")]
    public float orbSize = 1f;
    [Tooltip("Sparks the ball throws off, a second.")]
    public float orbSparks = 26f;
    [Tooltip("The sparks drift upwards at about this speed (metres a second) and live longer the higher it is.")]
    public float sparkRise = 2.2f;
    [Tooltip("The light the ball sheds on what is round it (0 = none).")]
    public float orbLight = 1.4f;
    [Tooltip("A spike's length and thickness in metres.")]
    public float spikeLength = 1.5f;
    public float spikeThickness = 0.17f;

    [Tooltip("Acid Spikes: the spirit and its spikes turn this colour, and round motes are drawn in toward the ball.")]
    [ColorUsage(false, true)] public Color acidGlow = new Color(2.3f, 2.7f, 0.15f);
    [Tooltip("Healing Bloom: the spirit and its spikes turn this colour, and bright points float up off the ball.")]
    [ColorUsage(false, true)] public Color bloomGlow = new Color(0.45f, 2.6f, 1.75f);

    [Header("The old look (used while Glow Look is off)")]
    [Tooltip("Optional pod model; a plain sphere is used when empty. The model keeps its own prefab scale.")]
    public GameObject podModelPrefab;
    [Tooltip("Multiplies the pod's size (on top of the model's own scale). Can be changed while playing.")]
    public float podScale = 0.3f;
    public Material podMaterial;
    public GameObject vfxPrefab;     // attached as a child of each pod, not a one-shot burst
    [Tooltip("Optional thorn model for the spikes; a small sphere is shown when empty. It keeps its own prefab scale.")]
    public GameObject spikeModelPrefab;
    [Tooltip("Multiplies the thorn model's size. The hit area stays spikeSize.")]
    public float spikeModelScale = 1f;
    [Tooltip("Turns the thorn model so its tip points the way it flies.")]
    public Vector3 spikeModelRotationOffset;
    public GameObject fireVfxPrefab; // one-shot burst where a spike launches from
    public GameObject hitVfxPrefab;  // one-shot burst where a spike hits
    [Tooltip("Flower model for Healing Bloom, used at the size and standing the way it has in its prefab; a flat sphere (Flower Scale wide) when empty.")]
    public GameObject flowerPrefab;
    public float flowerScale = 0.5f;

    [Header("Lv 5 branch (set by the skill)")]
    // Rapid Growth: the pod splits, each one aims at a different enemy.
    public int extraPods;
    // Acid Spikes: more damage, and each hit splashes this share of it on
    // the enemies around (0 = off).
    public float damageMultiplier = 1f;
    public float splashFraction;
    public float splashRadius = 1.5f;
    // Healing Bloom: a spike kill leaves a flower that heals; every
    // bloomsPerSoil flowers picked lower Soil pollution by 1.
    public bool healingBloom;
    public float bloomHeal = 3f;
    public float bloomLifetime = 6f;
    public int bloomsPerSoil = 5;

    private readonly List<GameObject> pods = new List<GameObject>();
    private float angle;
    private float bobTime;
    private float fireTimer;
    private int bloomsPicked;

    public int PodCount => level > 0 ? (barrage ? 1 : 1 + extraPods) : 0;   // (the Needle Storm is one spirit)
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;
    public float FireInterval => fireInterval * Mathf.Pow(1f - cooldownCutPerLevel, Mathf.Max(0, level - 1)) * PlayerStats.CooldownOf(this);
    public float Range => range * PlayerStats.AreaOf(this);

    /// Which Lv 5 branch its look follows: 0 none, 1 Acid Spikes, 2 Healing Bloom.
    private int Style { get { return barrage ? 3 : splashFraction > 0f ? 1 : healingBloom ? 2 : 0; } }
    private Color GlowNow { get { return Style == 3 ? techGlow : Style == 1 ? acidGlow : Style == 2 ? bloomGlow : glowColor; } }

    [Header("Needle Storm (the fusion of Rapid Growth with Guardian Drone's Scorched Earth Strike)")]
    [Tooltip("On: no more aimed shots. The spirit throws Barrage Count exploding spikes out every way over Barrage Seconds, then rests Barrage Cooldown times its usual time between shots.")]
    public bool barrage;
    public int barrageCount = 20;
    public float barrageSeconds = 1.5f;
    public float barrageCooldown = 5f;
    [Tooltip("The burst's spikes fly this many times as fast as the spirit's ordinary ones.")]
    public float barrageSpeed = 1.8f;
    [Tooltip("A spike leaves the spirit slanting down and is level with an enemy's middle this many metres out.")]
    public float barrageDropOver = 4f;
    [Tooltip("The drones this was made with: a spike hits for the spirit's damage + a drone's, and bursts as wide as a drone does.")]
    public PlayerDrones barrageDrones;
    [Tooltip("The spirit and its spikes become machines (Resources/TechOrb) lit in this colour.")]
    [ColorUsage(false, true)] public Color techGlow = new Color(0.4f, 1.5f, 2.2f);

    [Tooltip("The tail behind a Needle Storm spike: how long it lasts (seconds) and how wide it is, x the spike's thickness.")]
    public float techTrailSeconds = 0.4f;
    public float techTrailWidth = 3.2f;
    [Tooltip("The straight line a Needle Storm spike leaves from where it was shot to where it ended: how long it hangs there after the spike is gone (seconds; 0 = no line), how wide it is (metres) and how bright.")]
    public float traceSeconds = 0.7f;
    public float traceWidth = 0.22f;
    public float traceBrightness = 0.7f;

    private int volleyLeft;
    private float volleyTimer;

    public float BarrageDamage => Damage + (barrageDrones != null ? barrageDrones.Damage : 0f);

    /// The fused spirit: a burst of loose spikes, a long rest, another burst.
    private void Barrage()
    {
        if (volleyLeft > 0)
        {
            volleyTimer -= Time.deltaTime;
            float gap = barrageSeconds / Mathf.Max(1, barrageCount);
            while (volleyTimer <= 0f && volleyLeft > 0)
            {
                FireLoose(pods[volleyLeft % pods.Count]);
                volleyLeft--;
                volleyTimer += Mathf.Max(0.01f, gap);
            }
            if (volleyLeft == 0) fireTimer = PlayerStats.NextCooldown(this, FireInterval * barrageCooldown);
            return;
        }

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;
        if (EnemiesInRange().Count == 0) return;   // nothing near: it waits, ready
        volleyLeft = Mathf.Max(1, barrageCount);
        volleyTimer = 0f;
    }

    /// One exploding spike thrown out level with the ground, any way at all.
    private void FireLoose(GameObject pod)
    {
        AudioManager.Play("VineShot", 0.45f, 0.18f);
        float a = Random.Range(0f, Mathf.PI * 2f);
        var level = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        // Out of the spirit itself, slanting down to the height of an enemy's middle a few metres out, where it
        // levels off and flies on along the ground (flying straight on from overhead it would pass over the near ones).
        Vector3 from = pod.transform.position;
        float bodyY = PlayerMove.FeetY(transform) + 1f;
        Vector3 dir = level * barrageDropOver + Vector3.up * Mathf.Min(0f, bodyY - from.y);
        dir.Normalize();

        pod.transform.rotation = Quaternion.LookRotation(level, Vector3.up);
        VfxSpawner.Spawn(fireVfxPrefab, pod.transform.position, Quaternion.LookRotation(dir, Vector3.up));

        float fast = spikeSpeed * Mathf.Max(0.1f, barrageSpeed);
        Bullet spike = Bullet.Spawn(from, dir * fast, BarrageDamage, Range / fast, spikeSize * 1.6f);
        spike.gameObject.name = "NeedleSpike";
        spike.levelAt = bodyY;
        spike.impactVfxPrefab = hitVfxPrefab;
        spike.explosionFraction = 1f;
        if (barrageDrones != null)
        {
            spike.explosionRadius = barrageDrones.explosionRadius * PlayerStats.AreaOf(this);
            spike.explosionVfxPrefab = barrageDrones.explosionVfxPrefab;
        }
        if (glowLook) GlowSpike(spike, dir);
        else if (spikeModelPrefab != null) DressSpike(spike, dir);
        // The straight line it leaves through the air, from here to wherever it ends.
        if (traceSeconds > 0f) NeedleTrace.Follow(spike.transform, from, GlowNow * traceBrightness, traceWidth, traceSeconds);

        if (!glowLook) return;
        Color tint = glowMaterial != null ? glowMaterial.GetColor("_BaseColor") : Color.cyan;
        Sparks(from, dir, tint, 10, new Vector2(3f, 8f), 24f, new Vector2(0.1f, 0.26f), new Vector2(0.25f, 0.5f), 0.4f);
        SpikeMotes(spike, tint);
    }
    private int builtStyle;

    private void Update()
    {
        // A branch taken: the spirit is made again in that branch's colour, with its own motes.
        if (builtStyle != Style)
        {
            builtStyle = Style;
            foreach (GameObject old in pods) if (old != null) Destroy(old);
            pods.Clear();
            glowMaterial = null;
            streakMaterial = null;
        }

        while (pods.Count < PodCount)
            SpawnPod();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // pods orbiting forever.
        while (pods.Count > PodCount)
        {
            int last = pods.Count - 1;
            if (pods[last] != null) Destroy(pods[last]);
            pods.RemoveAt(last);
        }

        if (pods.Count == 0) return;

        angle += rotSpeed * Time.deltaTime;
        bobTime += Time.deltaTime;
        Vector3 above = transform.position;
        above.y = HeadY() + hoverHeight + Mathf.Sin(bobTime * bobSpeed) * bobAmount;
        float spread = pods.Count > 1 ? podSpacing : 0f;
        for (int i = 0; i < pods.Count; i++)
        {
            float a = angle + i * (Mathf.PI * 2f / pods.Count);
            pods[i].transform.position = above + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * spread;
            pods[i].transform.localScale = Vector3.one * podScale;
        }

        if (barrage) { Barrage(); return; }

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;

        // Wait (ready to fire) until something comes into range.
        List<GameObject> targets = EnemiesInRange();
        if (targets.Count == 0) return;
        fireTimer = PlayerStats.NextCooldown(this, FireInterval);

        // Pod i aims at the i-th nearest enemy, so two pods spread their
        // shots; with fewer enemies than pods they share the nearest.
        for (int i = 0; i < pods.Count; i++)
            Fire(pods[i], targets[i < targets.Count ? i : 0]);
    }

    /// A flower was picked up (HealingBloom calls this).
    public void OnBloomPicked()
    {
        bloomsPicked++;
        if (bloomsPerSoil > 0 && bloomsPicked % bloomsPerSoil == 0 && PollutionManager.Instance != null)
            PollutionManager.Instance.Add(PollutionType.Soil, -1f);
    }

    private void SpawnPod()
    {
        // The root moves, turns and is sized by podScale; the model inside
        // keeps the scale and rotation set on its prefab.
        var pod = new GameObject("VinePod");
        pod.transform.position = transform.position;
        pod.transform.localScale = Vector3.one * podScale;

        GameObject model;
        if (glowLook)
        {
            model = GlowOrb(pod.transform);
        }
        else if (podModelPrefab != null)
        {
            model = Instantiate(podModelPrefab, pod.transform);
        }
        else
        {
            model = Primitives.Create(PrimitiveType.Sphere);
            Destroy(model.GetComponent<Collider>());
            var rend = model.GetComponent<Renderer>();
            if (podMaterial != null) rend.material = podMaterial;
            else if (rend != null) rend.material.color = new Color(0.3f, 0.8f, 0.4f);
            model.transform.SetParent(pod.transform, false);
        }
        model.transform.localPosition = Vector3.zero;

        if (vfxPrefab != null && !glowLook)
            Instantiate(vfxPrefab, pod.transform.position, Quaternion.identity, pod.transform);

        pods.Add(pod);
    }

    private void Fire(GameObject pod, GameObject target)
    {
        AudioManager.Play("VineShot", 0.5f, 0.1f);
        // From above the head, down at the target's middle, so the spike
        // meets its body whatever its size.
        Vector3 from = pod.transform.position;
        Vector3 dir = EnemyChase.AimPoint(target) - from;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 0.0001f) pod.transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
        VfxSpawner.Spawn(fireVfxPrefab, from, Quaternion.LookRotation(dir, Vector3.up));

        Bullet spike = Bullet.Spawn(from, dir * spikeSpeed, Damage, Range * 1.5f / spikeSpeed, spikeSize);
        spike.gameObject.name = "VineSpike";
        spike.lockedOn = target;   // never misses: it follows the enemy it was shot at
        spike.impactVfxPrefab = hitVfxPrefab;
        if (glowLook) GlowSpike(spike, dir);
        else if (spikeModelPrefab != null) DressSpike(spike, dir);
        if (splashFraction > 0f)
        {
            spike.explosionFraction = splashFraction;
            spike.explosionRadius = splashRadius * PlayerStats.AreaOf(this);
        }
        if (healingBloom) spike.killed = DropBloom;

        if (!glowLook) return;
        Color tint = glowMaterial != null ? glowMaterial.GetColor("_BaseColor") : Color.green;
        // The shot: a spray of sparks out of the ball the way the spike goes, motes shed along its flight,
        // and a burst where it strikes.
        Sparks(from, dir, tint, 16, new Vector2(3f, 8f), 24f, new Vector2(0.1f, 0.26f), new Vector2(0.25f, 0.5f), 0.4f);
        SpikeMotes(spike, tint);
        bool acid = splashFraction > 0f;
        float splash = splashRadius * PlayerStats.AreaOf(this);
        float groundY = PlayerMove.FeetY(transform);
        spike.struckAt = (at, back) =>
        {
            Sparks(at, back, tint, 12, new Vector2(2f, 6f), 55f, new Vector2(0.08f, 0.22f), new Vector2(0.2f, 0.45f), 1.5f);
            if (acid) AcidSplash(at, groundY, splash);
        };
    }

    [Header("Acid Spikes: the liquid thrown about where a spike strikes")]
    public Color acidColor = new Color(0.62f, 0.95f, 0.18f);
    public Color acidDeep = new Color(0.2f, 0.42f, 0.04f);

    /// Acid flung out of the hit - drops thrown up and outward - and a pool of it on the ground as wide as the splash reaches, soon gone.
    private void AcidSplash(Vector3 at, float groundY, float radius)
    {
        WaterFx.Splash(at, acidColor, 16, 7f, 0.55f, 0.3f);
        WaterFx.Splash(at, acidDeep, 8, 4.5f, 0.2f, 0.42f);
        Vector3 ground = new Vector3(at.x, groundY, at.z);
        Material pool = WaterFx.Water("acidpool", acidDeep, 0.5f, acidColor, new Vector2(0.1f, 0.07f), 7f, 0f);
        if (pool != null) WaterPuddle.Create(ground, radius, 1.1f, pool);
    }

    /// A one-off spray of glowing motes from 'at', within 'spread' degrees of 'dir' (out of the shared pool of sparks).
    private static void Sparks(Vector3 at, Vector3 dir, Color tint, int count, Vector2 speed, float spread, Vector2 size, Vector2 life, float gravity)
    {
        SparkPool.Burst(at, dir, spread, count, speed, size, life, Color.white, tint, gravity, 2.2f);
    }

    /// Motes shed along a spike's flight: left where they fall, drifting a little, soon out.
    private static void SpikeMotes(Bullet spike, Color tint)
    {
        var go = new GameObject("Motes");
        go.transform.SetParent(spike.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.18f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, tint);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 40;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 5f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        ParticleSystem.SizeOverLifetimeModule shrink = ps.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    private Material glowMaterial, streakMaterial;
    private readonly Dictionary<Sprite, Material> dotMaterials = new Dictionary<Sprite, Material>();

    /// The motes' material with another picture on it (a plain round dot, a soft point of light).
    private Material Dots(Sprite picture)
    {
        Material source = Resources.Load<Material>("PurifySparkle");
        if (source == null || picture == null) return source;
        Material made;
        if (dotMaterials.TryGetValue(picture, out made) && made != null) return made;
        made = new Material(source);
        if (made.HasProperty("_MainTex")) made.SetTexture("_MainTex", picture.texture);
        if (made.HasProperty("_BaseMap")) made.SetTexture("_BaseMap", picture.texture);
        dotMaterials[picture] = made;
        return made;
    }

    /// The glowing material in Glow Color (one copy for the ball and every spike).
    private Material GlowMaterial()
    {
        if (glowMaterial != null) return glowMaterial;
        Material look = Style == 3 ? Resources.Load<Material>("TechOrb") : null;
        if (look == null) look = Resources.Load<Material>("VineOrb");
        if (look == null) return null;
        glowMaterial = new Material(look);
        Color now = GlowNow;
        float brightest = Mathf.Max(1f, now.maxColorComponent);
        Color flat = new Color(now.r / brightest, now.g / brightest, now.b / brightest, 1f);
        glowMaterial.SetColor("_BaseColor", flat);
        glowMaterial.SetColor("_EmissionColor", now);
        return glowMaterial;
    }

    /// The spirit as a glowing ball: the ball itself, sparks flying out of
    /// it every way, and a little light of its colour.
    private GameObject GlowOrb(Transform pod)
    {
        GameObject ball = Primitives.Create(PrimitiveType.Sphere);
        ball.name = "Orb";
        Destroy(ball.GetComponent<Collider>());
        ball.transform.SetParent(pod, false);
        // The pod is sized by Pod Scale; the ball is Orb Size whatever that is.
        ball.transform.localScale = Vector3.one * (orbSize / Mathf.Max(0.0001f, podScale));
        var rend = ball.GetComponent<Renderer>();
        Material look = GlowMaterial();
        if (look != null) rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Color tint = glowMaterial != null ? glowMaterial.GetColor("_BaseColor") : Color.green;
        if (orbSparks > 0f)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(pod, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            // They leave the ball slowly and float up, like motes off something alive.
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.19f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, tint);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 160;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = orbSparks;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = orbSize * 0.5f / Mathf.Max(0.0001f, podScale);
            shape.radiusThickness = 0f;         // from its surface, straight outwards
            if (sparkRise > 0f)
            {
                ParticleSystem.VelocityOverLifetimeModule rise = ps.velocityOverLifetime;
                rise.enabled = true;
                rise.space = ParticleSystemSimulationSpace.World;
                rise.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                rise.y = new ParticleSystem.MinMaxCurve(sparkRise * 0.6f, sparkRise * 1.2f);
                rise.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            }
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Resources.Load<Material>("PurifySparkle");
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float ballRadius = orbSize * 0.5f / Mathf.Max(0.0001f, podScale);
            if (Style == 1)
            {
                // Acid Spikes: round motes appear a way off all round the ball and are drawn in to it, shrinking as they come.
                pr.sharedMaterial = Dots(UiSprites.Get.disc);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(-orbSize * 1.5f, -orbSize * 1.0f);   // inward
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
                main.startColor = new ParticleSystem.MinMaxGradient(tint, Color.Lerp(tint, Color.white, 0.5f));
                emission.rateOverTime = orbSparks * 1.2f;
                shape.radius = ballRadius * 2.4f;
                ParticleSystem.VelocityOverLifetimeModule still = ps.velocityOverLifetime;
                still.enabled = false;
                var inFade = new Gradient();
                inFade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                               new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
                fade.color = inFade;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f)));
            }
            else if (Style == 2)
            {
                // Healing Bloom: small bright points float straight up off the ball, a long way, twinkling out.
                pr.sharedMaterial = Dots(UiSprites.Get.glow);
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, Color.Lerp(tint, Color.white, 0.35f));
                emission.rateOverTime = orbSparks * 1.3f;
                ParticleSystem.VelocityOverLifetimeModule up = ps.velocityOverLifetime;
                up.enabled = true;
                up.space = ParticleSystemSimulationSpace.World;
                up.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                up.y = new ParticleSystem.MinMaxCurve(sparkRise * 0.9f, sparkRise * 1.6f);
                up.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1f), new Keyframe(0.5f, 0.55f), new Keyframe(0.7f, 0.95f), new Keyframe(1f, 0f)));
            }
            ps.Play();
        }

        if (orbLight > 0f)
        {
            var lamp = new GameObject("Glow").AddComponent<Light>();
            lamp.transform.SetParent(pod, false);
            lamp.type = LightType.Point;
            lamp.color = tint;
            lamp.intensity = orbLight;
            lamp.range = 4f;
            lamp.shadows = LightShadows.None;
        }
        return ball;
    }

    /// A spike as a glowing rod along its flight, with a short streak behind.
    private void GlowSpike(Bullet spike, Vector3 dir)
    {
        var sphere = spike.GetComponent<Renderer>();
        if (sphere != null) sphere.enabled = false;
        spike.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        // A capsule stands upright and is 2 high: laid along the flight and sized in metres.
        float unit = 1f / Mathf.Max(0.0001f, spikeSize);
        GameObject rod = Primitives.Create(PrimitiveType.Capsule);
        rod.name = "Rod";
        Destroy(rod.GetComponent<Collider>());
        rod.transform.SetParent(spike.transform, false);
        rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rod.transform.localScale = new Vector3(spikeThickness, spikeLength * 0.5f, spikeThickness) * unit;
        var rend = rod.GetComponent<Renderer>();
        Material look = GlowMaterial();
        if (look != null) rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Material streak = Resources.Load<Material>("ShardTrail");
        if (streak == null) return;
        var trail = new GameObject("Streak").AddComponent<TrailRenderer>();
        trail.transform.SetParent(spike.transform, false);
        bool tech = Style == 3;   // the Needle Storm's spikes draw a long tail of light behind them
        trail.time = tech ? techTrailSeconds : 0.14f;
        trail.minVertexDistance = 0.05f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        trail.widthMultiplier = spikeThickness * (tech ? techTrailWidth : 1.6f);
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = fade;
        if (streakMaterial == null)
        {
            streakMaterial = new Material(streak);
            streakMaterial.SetColor("_Color", GlowNow * (Style == 3 ? 0.85f : 0.6f));
        }
        trail.sharedMaterial = streakMaterial;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
    }

    /// The sphere stays as the spike's (now invisible) hit area; the thorn
    /// model rides inside it, tip along the flight, at its prefab size and
    /// rotation (turned further by spikeModelRotationOffset) times
    /// spikeModelScale whatever spikeSize is.
    private void DressSpike(Bullet spike, Vector3 dir)
    {
        var sphere = spike.GetComponent<Renderer>();
        if (sphere != null) sphere.enabled = false;
        spike.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        GameObject model = Instantiate(spikeModelPrefab, spike.transform);
        model.transform.localPosition = Vector3.zero;
        // The prefab's own rotation is kept; the offset turns it on top.
        model.transform.localRotation = Quaternion.Euler(spikeModelRotationOffset) * model.transform.localRotation;
        model.transform.localScale *= spikeModelScale / Mathf.Max(0.0001f, spikeSize);
        // Only the sphere may hit things.
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    private void DropBloom(Vector3 at)
    {
        at.y = PlayerMove.FeetY(transform);

        GameObject go;
        if (flowerPrefab != null)
        {
            // The model as it is in its prefab - its own size, standing as it stands there - turned some way round.
            go = Instantiate(flowerPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * flowerPrefab.transform.rotation);
        }
        else
        {
            go = Primitives.Create(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(1f, 0.55f, 0.75f);
            go.transform.localScale = new Vector3(flowerScale, flowerScale * 0.3f, flowerScale);
        }
        go.name = "HealingBloom";
        go.transform.position = at;

        BloomMotes(go.transform, at);
        var bloom = go.AddComponent<HealingBloom>();
        bloom.owner = this;
        bloom.heal = bloomHeal;
        bloom.lifetime = bloomLifetime;
    }

    /// Bright points drifting up off the ground round a flower, for as long as it lies there.
    private void BloomMotes(Transform flower, Vector3 at)
    {
        var go = new GameObject("BloomMotes");
        go.transform.position = at + Vector3.up * 0.1f;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // (its circle lies flat; they leave it upward)
        go.AddComponent<BloomMotesLife>().flower = flower;         // beside the flower, not inside its scale; gone when it goes
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Color mint = bloomGlow / Mathf.Max(1f, bloomGlow.maxColorComponent);
        mint.a = 1f;
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, Color.Lerp(mint, Color.white, 0.3f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 9f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f), new Keyframe(0.15f, 1f), new Keyframe(0.5f, 0.55f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0f)));
        ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Dots(UiSprites.Get.glow);
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    /// Top of the player's collider (about 1 m above its middle without one).
    private float HeadY()
    {
        var col = GetComponent<Collider>();
        return col != null && col.enabled ? col.bounds.max.y : transform.position.y + 1f;
    }

    /// Enemies within range (to the edge of their body, along the ground),
    /// nearest first.
    private List<GameObject> EnemiesInRange()
    {
        var found = new List<GameObject>();
        var distances = new List<float>();
        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            var chase = e.GetComponent<EnemyChase>();
            float d = Mathf.Max(0f, offset.magnitude - (chase != null ? chase.bodyRadius : 0f));
            if (d > Range) continue;

            int at = 0;
            while (at < distances.Count && distances[at] <= d) at++;
            found.Insert(at, e);
            distances.Insert(at, d);
        }
        return found;
    }
}

/// The motes round a Healing Bloom flower: when the flower goes (picked or wilted) no more come, and the last float away.
public class BloomMotesLife : MonoBehaviour
{
    public Transform flower;
    private bool done;

    private void Update()
    {
        if (done || flower != null) return;
        done = true;
        var ps = GetComponent<ParticleSystem>();
        if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(gameObject, 2.2f);
    }
}
