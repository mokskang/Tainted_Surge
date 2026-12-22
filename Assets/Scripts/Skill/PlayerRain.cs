using System.Collections.Generic;
using UnityEngine;

/// Rainfall: one big rain cloud gathers over the player, lifts away out
/// of sight (so it never hides the fight) and rains for rainDuration on a
/// circle round the player that follows them - the circle is drawn on the
/// ground. The next rain comes 'cooldown' seconds later. Rain hurts every
/// enemy in the circle (to the edge of its body, along the ground).
/// Each level widens the circle and adds dpsPerLevel. The Lv 5 branches
/// (set by SkillUpgradeUI) add burning rain, a wider circle, or a damage
/// blessing.
public class PlayerRain : MonoBehaviour
{
    public int level;
    public float cooldown = 3f;
    public float rainDuration = 4f;
    [Tooltip("Seconds the rain's sound takes to die away when the rain stops.")]
    public float rainFadeOut = 0.7f;
    public int baseClouds = 3;
    public float baseDps = 5f;
    public float dpsPerLevel = 3f;
    public float tickInterval = 0.5f;
    [Tooltip("No longer used (the rain falls on Area Radius below).")]
    public float rainRadius = 2.25f;
    [Tooltip("No longer used (the single cloud sits over the player).")]
    public float cloudDistance = 4.2f;
    [Tooltip("How high above the player's feet the rain starts. The rain effects reach down to the ground from any height.")]
    public float cloudHeight = 40f;

    [Header("One big cloud")]
    [Tooltip("Radius of the rain's circle round the player at Lv 1.")]
    public float areaRadius = 16f;
    [Tooltip("The circle's area grows by this share of the Lv 1 area with every level (and with each of Cloud Seeding's extra clouds).")]
    public float areaPerLevel = 0.33f;
    [Tooltip("How thick the rain is next to the effect as it was made (1 = as thick). Lower keeps the fight in view.")]
    [Range(0.02f, 1f)] public float rainDensity = 0.02f;
    [Tooltip("How solid the falling drops are next to the effect as it was made (0.5 = half as see-through again). The splashes on the ground are left alone.")]
    [Range(0f, 1f)] public float rainAlpha = 0.5f;
    [Tooltip("The big cloud's size, x one of the old small clouds (Cloud Scale). It does not grow with the circle.")]
    public float bigCloudSize = 2.5f;
    [Tooltip("The cloud gathers this high above the player's feet...")]
    public float cloudShowHeight = 24f;
    [Tooltip("...stays this long, then lifts this far in this many seconds, fading out as it goes.")]
    public float cloudStay = 0.15f;
    public float cloudLift = 4f;
    public float cloudLiftTime = 0.6f;
    [Tooltip("How solid the cloud is while it gathers (it fades from this to nothing).")]
    [Range(0f, 1f)] public float cloudStartAlpha = 0.85f;
    [Tooltip("The circle on the ground: its colour (the Lv 5 rains use their cloud colours), how bright, and how wide its line is.")]
    public Color ringColor = new Color(0.45f, 0.72f, 1f);
    [Range(0f, 2f)] public float ringBrightness = 0.9f;
    public float ringWidth = 0.14f;
    [Tooltip("The cloud height the rain effects were made for: their splashes and ground haze sit this far below the cloud, and their drops fall this far.")]
    public float rainVfxDesignHeight = 5f;
    [Tooltip("The rain radius the rain effects were made for; they are widened (with more drops) to the real one.")]
    public float rainVfxRadius = 1.5f;

    [Header("See-through clouds")]
    [Tooltip("Every cloud is see-through all the time.")]
    public bool alwaysSeeThrough = true;
    [Tooltip("Otherwise: a cloud between the camera and the player turns see-through, so the player stays in view.")]
    public bool fadeBlockingClouds = true;
    [Tooltip("See-through material for a fading cloud (a transparent Lit material); its colour and alpha are set per cloud.")]
    public Material cloudFadeMaterial;
    [Tooltip("How see-through a blocking cloud gets (0 = invisible, 1 = solid).")]
    [Range(0f, 1f)] public float fadedAlpha = 0.25f;
    public float fadeSpeed = 4f;
    [Tooltip("A faded cloud's colour (the usual cloud). The Lv 5 clouds use their own colours.")]
    public Color cloudFadeColor = new Color(0.45f, 0.5f, 0.56f);

    [Tooltip("Optional cloud model; a flat grey sphere is used when empty. It keeps its own prefab scale.")]
    public GameObject cloudModelPrefab;
    [Tooltip("Multiplies the cloud model's size (not the rain effect's).")]
    public float cloudScale = 1.4f;
    [Tooltip("Looping rain effect at each cloud (its origin is the cloud's middle; the ground is cloudHeight below). It stops when the wave ends and its last drops still land.")]
    public GameObject rainVfxPrefab;
    [Tooltip("Looping fire effect kept on a burning enemy (Sulfur Rain).")]
    public GameObject burnVfxPrefab;

    [Header("Lv 5 looks (optional)")]
    [Tooltip("Sulfur Rain's rain (e.g. yellow-green, with a grey haze on the ground). Empty: the usual rain.")]
    public GameObject sulfurRainVfxPrefab;
    [Tooltip("Blessed Rain's rain (e.g. green, with twinkles thrown off the cloud). Empty: the usual rain.")]
    public GameObject blessedRainVfxPrefab;
    [Tooltip("Cloud colours for each branch, set on the cloud model's shader (Tint and Shadow Color of the toon cloud).")]
    public Color sulfurCloudTint = new Color(0.42f, 0.46f, 0.24f);
    public Color sulfurCloudShadow = new Color(0.72f, 0.78f, 0.4f);
    public Color blessedCloudTint = new Color(0.3f, 0.55f, 0.38f);
    public Color blessedCloudShadow = new Color(0.6f, 0.86f, 0.62f);

    [Header("Lv 5 branch (set by the skill)")]
    // Sulfur Rain: stronger rain that sets enemies alight for burnSeconds,
    // burning burnFraction of the rain's damage a second (0 = off).
    public float damageMultiplier = 1f;
    public float burnFraction;
    public float burnSeconds = 3f;
    // Sulfur Rain: its rain doesn't slow.
    public bool noSlow;
    // Sulfur Rain: its own look (the yellow-green cloud and rain) - whatever else the branch does or no longer does.
    public bool sulfur;
    // Cloud Seeding: more clouds in every wave.
    public int extraClouds;
    // Blessed Rain: all of the player's damage +blessingBonus, and every
    // wavesPerRecovery waves that end lower Soil and Air pollution by 1.
    public float blessingBonus;
    public int wavesPerRecovery;
    [Tooltip("Enemies in the rain move at this share of their speed (0.8 = 20% slower; 0 or 1 = not slowed). The Acid Storm fusion lowers it further.")]
    public float stormSlow = 0.8f;

    private readonly List<GameObject> clouds = new List<GameObject>();
    private float waveTimer;
    private float tickTimer;
    private float waveAngle;
    private int wavesEnded;
    private float waveArea = 1f;
    private float waveRadius = 16f;

    private RainRing ring;

    public bool Raining => clouds.Count > 0;
    /// What used to be the number of clouds: now each one past the first three widens the circle.
    public int CloudCount => baseClouds + (level - 1) + extraClouds;
    /// The rain circle's radius at this level (before the player's area bonus).
    public float Radius => areaRadius * Mathf.Sqrt(1f + areaPerLevel * Mathf.Max(0, CloudCount - baseClouds));
    public float Dps => (baseDps + (level - 1) * dpsPerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0)
        {
            if (Raining) EndWave(false);
            return;
        }

        waveTimer -= Time.deltaTime;
        if (!Raining)
        {
            if (waveTimer > 0f) return;
            StartWave();
        }

        if (waveTimer <= 0f) { EndWave(true); return; }

        PlaceClouds();

        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer += tickInterval;
            Rain();
        }
    }

    /// Blessed Rain: from now on every skill hits 10% harder.
    public void Bless(float bonus)
    {
        blessingBonus = bonus;
        EnemyChase.playerDamageMultiplier = 1f + bonus;
    }

    private void StartWave()
    {
        AudioManager.PlayLoop("Rain", 0.7f);   // goes on until the wave ends (EndWave fades it out)
        waveTimer = rainDuration;
        waveArea = PlayerStats.AreaOf(this); // fixed for the wave, so the clouds don't resize mid-rain
        tickTimer = 0f; // the first drops hit straight away
        waveAngle = Random.Range(0f, Mathf.PI * 2f);

        waveRadius = Radius * waveArea;
        {
            // The root is placed (over the player, where the rain starts)
            // and does the raining; inside it the model (its prefab scale
            // times cloudScale) and the rain effect (its own size) sit side
            // by side, so neither scales the other.
            var cloud = new GameObject("RainCloud");
            float modelSize = cloudScale * bigCloudSize;   // its own size: the circle may be far wider than any cloud should be
            GameObject model;
            if (cloudModelPrefab != null)
            {
                model = BuildBigCloud(cloud.transform);
                model.transform.localScale = Vector3.one * modelSize;
            }
            else
            {
                model = Primitives.Create(PrimitiveType.Sphere);
                Destroy(model.GetComponent<Collider>());
                var rend = model.GetComponent<Renderer>();
                if (rend != null) rend.material.color = new Color(0.35f, 0.37f, 0.42f);
                model.transform.SetParent(cloud.transform, false);
                model.transform.localScale = new Vector3(2.4f, 0.9f, 2.4f) * modelSize;
            }
            model.transform.localPosition = Vector3.zero;

            Color fadeColor = cloudFadeColor, circle = ringColor;
            if (sulfur) { TintCloud(model, sulfurCloudTint, sulfurCloudShadow); fadeColor = Color.Lerp(sulfurCloudTint, sulfurCloudShadow, 0.5f); circle = sulfurCloudShadow; }
            else if (blessingBonus > 0f) { TintCloud(model, blessedCloudTint, blessedCloudShadow); fadeColor = Color.Lerp(blessedCloudTint, blessedCloudShadow, 0.5f); circle = blessedCloudShadow; }

            GameObject rainPrefab = sulfur && sulfurRainVfxPrefab != null ? sulfurRainVfxPrefab
                                  : blessingBonus > 0f && blessedRainVfxPrefab != null ? blessedRainVfxPrefab
                                  : rainVfxPrefab;
            if (rainPrefab != null)
            {
                GameObject rainFx = Instantiate(rainPrefab, cloud.transform);
                rainFx.transform.localPosition = Vector3.zero;
                FitRainToHeight(rainFx.transform);
                ScaleRainArea(rainFx.transform, waveRadius, rainDensity);
                FadeDrops(rainFx.transform, rainAlpha);
                StartMidFall(rainFx.transform);
            }

            var look = cloud.AddComponent<RainCloud>();
            look.fadeMaterial = cloudFadeMaterial;
            look.fadeColor = fadeColor;
            look.fadedAlpha = cloudStartAlpha;
            look.fadeSpeed = fadeSpeed;
            look.SetFaded(true);
            // It gathers low over the player, then lifts away and is gone.
            look.LiftAway(cloudShowHeight - cloudHeight, cloudStay, cloudLift, cloudLiftTime);
            look.Setup(model.transform, CloudRadius(model));
            clouds.Add(cloud);

            if (ring != null) ring.Leave();
            ring = RainRing.Create(waveRadius, ringWidth, circle, ringBrightness);
        }
        PlaceClouds();
    }

    /// The rain effects are made for a cloud rainVfxDesignHeight above the
    /// ground. For another cloudHeight, the parts below the cloud (splashes,
    /// ground haze) are put back on the ground, and the falling drops
    /// (Stretched Billboard particles) live longer so they still reach it.
    private void FitRainToHeight(Transform rainFx)
    {
        if (rainVfxDesignHeight <= 0f) return;
        // Each part keeps its height above the ground (a splash 0, the haze
        // 0.7 m), whatever the cloud's height and the effect's scale.
        float scaleY = Mathf.Max(0.0001f, rainFx.localScale.y);
        foreach (Transform part in rainFx)
        {
            Vector3 p = part.localPosition;
            if (p.y >= 0f) continue;
            float aboveGround = rainVfxDesignHeight + p.y;
            p.y = (aboveGround - cloudHeight) / scaleY;
            part.localPosition = p;
        }

        float fall = cloudHeight / rainVfxDesignHeight;
        if (Mathf.Approximately(fall, 1f)) return;
        foreach (var ps in rainFx.GetComponentsInChildren<ParticleSystem>())
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || pr.renderMode != ParticleSystemRenderMode.Stretch) continue;
            var main = ps.main;
            main.startLifetimeMultiplier *= fall;
            main.maxParticles = Mathf.CeilToInt(main.maxParticles * fall);   // more of them are in the air at once
        }
    }

    // The big cloud: copies of the cloud model heaped together. Each row is
    // a puff's place (in cloud-widths: right, up, forward) and its size.
    private static readonly float[,] Puffs =
    {
        {  0.00f,  0.10f,  0.00f, 1.00f },   // the heart of it
        {  0.85f, -0.05f,  0.15f, 0.78f },
        { -0.90f, -0.02f, -0.10f, 0.82f },
        {  0.40f,  0.02f, -0.62f, 0.70f },
        { -0.42f,  0.00f,  0.60f, 0.72f },
        {  0.35f,  0.42f,  0.20f, 0.62f },   // heaped on top
        { -0.30f,  0.38f, -0.22f, 0.58f },
        {  1.45f, -0.12f, -0.25f, 0.50f },   // trailing wisps
        { -1.50f, -0.10f,  0.30f, 0.52f },
        {  0.05f, -0.10f,  1.05f, 0.48f },
        { -0.10f, -0.12f, -1.08f, 0.50f },
    };

    /// One big cloud made of many: the cloud model copied into a heap of
    /// puffs of different sizes, each turned its own way, so it reads as a
    /// proper bank of cloud instead of one blob blown up.
    private GameObject BuildBigCloud(Transform parent)
    {
        var heap = new GameObject("BigCloud");
        heap.transform.SetParent(parent, false);

        // How wide one copy of the model is, to space the puffs by.
        GameObject first = Instantiate(cloudModelPrefab, heap.transform);
        float width = 0f;
        foreach (var rend in first.GetComponentsInChildren<Renderer>())
            width = Mathf.Max(width, Mathf.Max(rend.bounds.extents.x, rend.bounds.extents.z));
        if (width <= 0f) width = 1f;
        Vector3 own = first.transform.localScale;

        var random = new System.Random(clouds.Count * 31 + wavesEnded);
        for (int i = 0; i < Puffs.GetLength(0); i++)
        {
            GameObject puff = i == 0 ? first : Instantiate(cloudModelPrefab, heap.transform);
            float size = Puffs[i, 3] * PuffScale;
            puff.transform.localPosition = new Vector3(Puffs[i, 0], Puffs[i, 1], Puffs[i, 2]) * (width * PuffScale);
            puff.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * puff.transform.localRotation;
            // A little squashed or stretched, so no two look the same.
            float wide = 0.9f + (float)random.NextDouble() * 0.25f;
            puff.transform.localScale = Vector3.Scale(own, new Vector3(wide, 0.85f + (float)random.NextDouble() * 0.2f, wide)) * size;
        }
        return heap;
    }

    /// The puffs are this much smaller than a lone cloud, so the whole heap comes out about Big Cloud Size.
    private const float PuffScale = 0.6f;

    /// The falling drops (the Stretched Billboard particles) are made 'alpha' times as solid.
    private static void FadeDrops(Transform rainFx, float alpha)
    {
        if (alpha >= 0.999f) return;
        foreach (var ps in rainFx.GetComponentsInChildren<ParticleSystem>())
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || pr.renderMode != ParticleSystemRenderMode.Stretch) continue;
            var main = ps.main;
            ParticleSystem.MinMaxGradient c = main.startColor;
            switch (c.mode)
            {
                case ParticleSystemGradientMode.Color:
                    c.color = Thinner(c.color, alpha);
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    c.colorMin = Thinner(c.colorMin, alpha);
                    c.colorMax = Thinner(c.colorMax, alpha);
                    break;
                default:
                    // A gradient: one colour at its middle, thinned, is close enough for rain.
                    c = new ParticleSystem.MinMaxGradient(Thinner(c.Evaluate(0.5f), alpha));
                    break;
            }
            main.startColor = c;
        }
    }

    private static Color Thinner(Color c, float alpha)
    {
        c.a *= alpha;
        return c;
    }

    /// The rain starts far above the view, so its first drops would take
    /// seconds to come down: the falling drops begin as if they had already
    /// been falling for one whole drop's life, and the rain is there at once.
    private static void StartMidFall(Transform rainFx)
    {
        foreach (var ps in rainFx.GetComponentsInChildren<ParticleSystem>())
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || pr.renderMode != ParticleSystemRenderMode.Stretch) continue;
            ps.Simulate(ps.main.startLifetime.constantMax, false, true);
            ps.Play(false);
        }
    }

    /// The rain effect falls on exactly the circle of 'radius' (the one
    /// drawn on the ground): every particle system's shape is given that
    /// radius, and rains as much more as its area grew, x 'density' - as
    /// thick as it was made at density 1, thinner below.
    private static void ScaleRainArea(Transform rainFx, float radius, float density)
    {
        foreach (var ps in rainFx.GetComponentsInChildren<ParticleSystem>())
        {
            var shape = ps.shape;
            var main = ps.main;
            // The shape is measured in the system's own scale.
            float scale = main.scalingMode == ParticleSystemScalingMode.Local ? ps.transform.localScale.x : ps.transform.lossyScale.x;
            float wanted = radius / Mathf.Max(0.0001f, Mathf.Abs(scale) * Mathf.Max(0.0001f, Mathf.Abs(shape.scale.x)));
            float was = Mathf.Max(0.01f, shape.radius);
            float amount = wanted / was * (wanted / was) * density;
            shape.radius = wanted;
            var emission = ps.emission;
            emission.rateOverTimeMultiplier *= amount;
            main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(main.maxParticles * amount));
        }
    }

    /// Half the size of the cloud model (at its full size), for telling
    /// whether it is in the way of the camera.
    private static float CloudRadius(GameObject model)
    {
        float r = 0f;
        foreach (var rend in model.GetComponentsInChildren<Renderer>())
        {
            Vector3 e = rend.bounds.extents;
            r = Mathf.Max(r, Mathf.Max(e.x, Mathf.Max(e.y, e.z)));
        }
        return r > 0f ? r : 1.5f;
    }

    /// The segment from 'eye' to 'target' passes within 'radius' of 'center'.
    public static bool Blocks(Vector3 eye, Vector3 target, Vector3 center, float radius)
    {
        Vector3 seg = target - eye;
        float t = seg.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(center - eye, seg) / seg.sqrMagnitude) : 0f;
        return (eye + seg * t - center).sqrMagnitude <= radius * radius;
    }

    /// Recolours the cloud for a branch through a property block, so the
    /// shared cloud material itself is left alone.
    private static void TintCloud(GameObject model, Color tint, Color shadow)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(block);
            block.SetColor("_Tint", tint);
            block.SetColor("_ShadowColor", shadow);
            r.SetPropertyBlock(block);
        }
    }

    /// The cloud's root (where the rain starts) stays over the player, and the circle under them.
    private void PlaceClouds()
    {
        float feet = PlayerMove.FeetY(transform);
        Vector3 p = transform.position;
        p.y = feet + cloudHeight;
        foreach (var cloud in clouds) cloud.transform.position = p;
        if (ring != null) ring.transform.position = new Vector3(p.x, feet + 0.06f, p.z);
    }

    /// One tick of rain: every enemy under any cloud is hit once.
    private void Rain()
    {
        float damage = Dps * tickInterval;
        foreach (var e in EnemyChase.Tagged())
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead || !UnderACloud(e, chase.bodyRadius)) continue;

            chase.TakeDamage(damage, false);
            // The rain slows what it falls on (more so with the Acid Storm fusion).
            if (!noSlow && stormSlow > 0f && stormSlow < 1f && !chase.IsDead) chase.ApplySlow(stormSlow, tickInterval + 0.35f);
            if (burnFraction > 0f && !chase.IsDead)
                Burning.Apply(e, Dps * burnFraction, burnSeconds, burnVfxPrefab);
        }
    }

    /// Inside the rain's circle (which is centred on the player).
    private bool UnderACloud(GameObject enemy, float bodyRadius)
    {
        Vector3 offset = enemy.transform.position - transform.position;
        offset.y = 0f;
        return offset.magnitude - bodyRadius <= waveRadius;
    }

    /// All clouds go together. 'finished' is false when the wave is cut
    /// short (skill removed), which doesn't count toward Blessed Rain.
    private void EndWave(bool finished)
    {
        AudioManager.StopLoop("Rain", rainFadeOut);
        // All of them go together: each stops raining and shrinks away.
        foreach (var cloud in clouds)
        {
            if (cloud == null) continue;
            var look = cloud.GetComponent<RainCloud>();
            if (look != null) look.Leave();
            else Destroy(cloud);
        }
        clouds.Clear();
        if (ring != null) { ring.Leave(); ring = null; }
        waveTimer = PlayerStats.NextCooldown(this, cooldown * PlayerStats.CooldownOf(this));

        if (!finished) return;
        wavesEnded++;
        if (wavesPerRecovery > 0 && wavesEnded % wavesPerRecovery == 0 && PollutionManager.Instance != null)
        {
            PollutionManager.Instance.Add(PollutionType.Soil, -1f);
            PollutionManager.Instance.Add(PollutionType.Air, -1f);
        }
    }

    /// The rain out now ends (the skill has been made into something else).
    public void StopRain()
    {
        if (Raining) EndWave(false);
    }

    private void OnDestroy()
    {
        foreach (var cloud in clouds)
            if (cloud != null) Destroy(cloud);
        if (ring != null) Destroy(ring.gameObject);
        // The bonus is static, so it must not outlive this run's player.
        if (blessingBonus > 0f) EnemyChase.playerDamageMultiplier = 1f;
    }
}
