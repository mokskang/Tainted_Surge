using System.Collections.Generic;
using UnityEngine;

/// Corrosive Cloud: toxic clouds settle near the player and hurt enemies inside
/// them for cloudDuration; restAfterClouds after they are gone, the next ones come. The level sets how many
/// (cloudsByLevel: 1 / 1 / 2 / 2 / 3) - the levels that add no cloud add damage
/// instead - and there are never more than that many at once: a new drop
/// fades out the oldest. Clouds of one drop keep cloudSpacing - cloudSpacingMax apart. Lv 5 branches (set by
/// SkillUpgradeUI) change how the clouds work.
public class PlayerCloud : MonoBehaviour
{
    public int level;
    [Tooltip("No longer used: the next clouds come Rest After Clouds seconds after the last ones are gone.")]
    public float dropInterval = 3f;
    [Tooltip("Seconds between the clouds going and the next ones settling (cooldown bonuses shorten this).")]
    public float restAfterClouds = 1.5f;
    public float cloudDuration = 4f;
    public float tickInterval = 0.5f;

    public float baseDamage = 12f;
    [Tooltip("Clouds in a drop at level 1, 2, 3... (a level past the end uses the last).")]
    public int[] cloudsByLevel = { 1, 1, 2, 2, 3 };
    [Tooltip("A level that adds no cloud adds this share of the base damage instead (0.2 = +20%).")]
    public float damageStep = 0.2f;
    [Tooltip("Clouds of one drop settle at least this far from each other, in metres: picked anew for every drop, between these two.")]
    public float cloudSpacing = 14f;
    public float cloudSpacingMax = 18f;
    public float baseRadius = 7f;
    public float radiusPerLevel = 0.4f;

    public Material zoneMaterial;
    public GameObject vfxPrefab;
    [Tooltip("Cloud radius the effect prefab was built for (its Shape radius); it is scaled to fit every other size.")]
    public float vfxRadius = 4.5f;
    [Tooltip("Clouds settle anywhere around the player from Min Spawn Distance out to this far (metres), not on the player.")]
    public float spawnRange = 18f;
    public float minSpawnDistance = 14f;
    [Tooltip("Raises the effect a little above the ground, so low bubbles aren't hidden by uneven tiles.")]
    public float vfxLift = 0.1f;
    [Tooltip("Corrosion Fog (Lv 5): the one big merged cloud uses this effect instead. Empty: the usual effect, scaled up.")]
    public GameObject fogVfxPrefab;
    [Tooltip("Cloud radius the fog effect was built for; it is scaled to fit the real one.")]
    public float fogVfxRadius = 17f;
    [Tooltip("Carbon Capture (Lv 5): effect for its clouds (built for the same radius as the usual one). Empty: the usual effect.")]
    public GameObject captureVfxPrefab;
    [Tooltip("Carbon Capture clouds' area fades in and out this many times more slowly.")]
    public float captureFadeSlowdown = 2.5f;

    [Header("Lv 5 branch (set by the skill)")]
    // Corrosion Fog: one single cloud, bigger and stronger.
    public bool merged;
    // Miasma Zone: more clouds.
    public int extraClouds;
    public float damageMultiplier = 1f;
    public float radiusMultiplier = 1f;
    // Carbon Capture: clouds pull enemies in, and every this many clouds
    // that fade lower Air pollution by 1 (0 = off).
    public float pullSpeed;
    public int cloudsPerAirRecovery;

    private float timer;
    private int cloudsFaded;
    private readonly List<CorrosiveCloud> clouds = new List<CorrosiveCloud>();
    private float spacing;   // this drop's
    private readonly List<Vector2> dropped = new List<Vector2>();   // where this drop's clouds went (from the player)

    private int CloudsAt(int lv)
    {
        if (cloudsByLevel == null || cloudsByLevel.Length == 0) return Mathf.Max(1, lv);
        return Mathf.Max(1, cloudsByLevel[Mathf.Clamp(lv - 1, 0, cloudsByLevel.Length - 1)]);
    }

    /// How many levels so far added damage instead of a cloud.
    private int DamageSteps
    {
        get
        {
            int steps = 0;
            for (int lv = 2; lv <= level; lv++) if (CloudsAt(lv) == CloudsAt(lv - 1)) steps++;
            return steps;
        }
    }

    public int MaxClouds => merged ? 1 : CloudsAt(level) + extraClouds;
    public float Radius => (baseRadius + (level - 1) * radiusPerLevel) * radiusMultiplier * PlayerStats.AreaOf(this);
    public float Damage => baseDamage * (1f + damageStep * DamageSteps) * damageMultiplier;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = cloudDuration + PlayerStats.NextCooldown(this, restAfterClouds * PlayerStats.CooldownOf(this));

        // Clouds already fading out no longer count.
        clouds.RemoveAll(c => c == null || c.IsGone);
        dropped.Clear();
        spacing = Random.Range(cloudSpacing, Mathf.Max(cloudSpacing, cloudSpacingMax));
        for (int i = 0; i < MaxClouds; i++) DropCloud();

        // Never more than MaxClouds at once: the oldest give way.
        while (clouds.Count > MaxClouds)
        {
            CorrosiveCloud oldest = clouds[0];
            clouds.RemoveAt(0);
            oldest.Dissipate();
        }
    }

    /// A random point evenly spread over the ring between 'inner' and 'outer'.
    private static Vector2 RandomInRing(float inner, float outer)
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float d = Mathf.Sqrt(Random.Range(inner * inner, outer * outer));
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * d;
    }

    private void DropCloud()
    {
        float r = Radius;

        // Anywhere around the player (evenly over the ring between
        // minSpawnDistance and spawnRange), not on top of them.
        Vector2 offset = Vector2.zero;
        {
            // ... and cloudSpacing from the other clouds of this drop: of a few tries, the first far enough from
            // them all - or, with no room left, the one furthest from them.
            float outer = Mathf.Max(minSpawnDistance, spawnRange) * PlayerStats.AreaOf(this);
            float best = -1f;
            for (int tries = 0; tries < 24; tries++)
            {
                Vector2 spot = RandomInRing(minSpawnDistance, outer);
                float nearest = float.MaxValue;
                foreach (Vector2 other in dropped) nearest = Mathf.Min(nearest, Vector2.Distance(spot, other));
                if (nearest > best) { best = nearest; offset = spot; }
                if (nearest >= spacing) break;
            }
            dropped.Add(offset);
        }
        Vector3 pos = new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.y);
        pos.y = CorrosiveCloud.GroundY(pos, r, PlayerMove.FeetY(transform));

        var cloud = CorrosiveCloud.Create(pos, r, Damage, tickInterval, cloudDuration, zoneMaterial, new Color(0.6f, 0.2f, 0.7f));
        AudioManager.Play("CloudCast", 0.7f);
        cloud.pullSpeed = pullSpeed;

        // The effect sits upright beside the area disc, sized to this
        // cloud, and fades away with it.
        bool fog = merged && fogVfxPrefab != null && fogVfxRadius > 0f;
        bool capture = !fog && pullSpeed > 0f && captureVfxPrefab != null;
        if (capture)
        {
            cloud.fadeInTime *= captureFadeSlowdown;
            cloud.fadeOutTime *= captureFadeSlowdown;
        }
        GameObject fx = fog ? cloud.AttachVfx(fogVfxPrefab, r / fogVfxRadius)
                      : vfxRadius <= 0f ? null
                      : cloud.AttachVfx(capture ? captureVfxPrefab : vfxPrefab, r / vfxRadius);
        if (fx != null) fx.transform.localPosition = Vector3.up * vfxLift;

        cloud.dissipated = OnCloudFaded;
        clouds.Add(cloud);
    }

    /// Every cloud out fades now (the skill has been made into something else).
    public void ClearClouds()
    {
        foreach (CorrosiveCloud c in clouds) if (c != null && !c.IsGone) c.Dissipate();
        clouds.Clear();
    }

    private void OnCloudFaded()
    {
        if (cloudsPerAirRecovery <= 0) return;

        cloudsFaded++;
        if (cloudsFaded % cloudsPerAirRecovery == 0 && PollutionManager.Instance != null)
            PollutionManager.Instance.Add(PollutionType.Air, -1f);
    }
}
