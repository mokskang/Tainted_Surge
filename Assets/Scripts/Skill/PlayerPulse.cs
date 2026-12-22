using UnityEngine;

/// Air Pulse: a slow, wide blast of air round the player that damages and
/// knocks back every enemy in reach. Lv 5 branches:
///  - Compressed Air Blades (Fast): no knockback; the blast becomes
///    'bladeCount' air blades flying out every way, x bladeDamageMultiplier.
///  - Aftershock (Neutral): a smaller blast follows each one.
///  - Tailwind (Sustainable): each blast speeds the player up for a while.
public class PlayerPulse : MonoBehaviour
{
    public int level;
    [Tooltip("Seconds between blasts (the same at every level).")]
    public float baseInterval = 3f;
    public float baseRadius = 15f;
    public float baseDamage = 10f;
    [Tooltip("How hard the blast throws enemies back, as so many times an ordinary hit's push (1 = no more than any hit).")]
    public float knockback = 3.5f;
    [Tooltip("How long they are thrown back for. With the usual enemy that is about 6 m at 3.5.")]
    public float knockbackSeconds = 0.3f;
    [Header("The blast's look (AirPulseWave: drawn in code)")]
    [Tooltip("Off: the old ring material and effect prefab below are used instead.")]
    public bool energyWave = true;
    [ColorUsage(false, true)] public Color waveColor = new Color(0.75f, 1.25f, 1.5f);
    [Tooltip("The follow-up blast (Aftershock) in its own colour.")]
    [ColorUsage(false, true)] public Color aftershockColor = new Color(1.4f, 1.05f, 0.6f);
    [Tooltip("How long the wave takes to reach the edge of the blast.")]
    public float waveSeconds = 0.5f;
    [Tooltip("Height of the wall of light on the wave's front, in metres (0 = flat).")]
    public float waveHeight = 1.4f;
    [Tooltip("Streaks of air thrown out with the wave.")]
    public int waveStreaks = 60;

    [Header("The old look (used while Energy Wave is off)")]
    [Tooltip("A flat expanding ring drawn under the blast. Empty: none (the effect below shows the blast).")]
    public Material pulseMaterial;
    [Tooltip("The blast's effect, played once and sized to the blast.")]
    public GameObject vfxPrefab;
    [Tooltip("The blast radius the effect is built for (vfx_Shockwave_01: about 5 m).")]
    public float vfxRadius = 5f;

    [Header("Compressed Air Blades (Fast)")]
    public bool blades;
    public int bladeCount = 12;
    [Tooltip("The blades fly this many times as far as the blast reached.")]
    public float bladeRangeMultiplier = 1.25f;
    public float bladeDamageMultiplier = 3f;
    [Tooltip("Metres a second.")]
    public float bladeSpeed = 20f;
    [Tooltip("How wide a blade cuts (enemies whose body is within half of this either side are hit).")]
    public float bladeWidth = 1.4f;
    [Tooltip("The old look, used while Energy Wave is off.")]
    public GameObject bladeVfxPrefab;
    [Tooltip("The new blade: a crescent of light running along the ground.")]
    [ColorUsage(false, true)] public Color bladeColor = new Color(0.75f, 1.25f, 1.5f);
    [Tooltip("Its height in metres, and its width as so many times the width it cuts.")]
    public float bladeHeight = 1.9f;
    public float bladeLookWidth = 1.7f;

    [Header("Aftershock (Neutral)")]
    public bool aftershock;
    public float aftershockDelay = 0.5f;
    [Tooltip("Size and damage of the follow-up blast, x the first.")]
    public float aftershockScale = 0.6f;

    [Header("Tailwind (Sustainable)")]
    [Tooltip("Move speed bonus after each blast (0.1 = +10%; 0 = off).")]
    public float tailwindBonus;
    public float tailwindSeconds = 4f;
    [Tooltip("Tailwind's blast in its own colour, throwing off motes of light.")]
    [ColorUsage(false, true)] public Color tailwindColor = new Color(0.45f, 1.6f, 0.7f);
    public int tailwindMotes = 70;

    [Header("Sulfur Gale (the fusion of Tailwind with Rainfall's Sulfur Rain)")]
    [Tooltip("On: each blast also deals one tick of the rain's damage, and where it stops a ring of sulfur cloud stays, hurting what touches it.")]
    public bool gale;
    public PlayerRain galeRain;
    public float galeSeconds = 2f;
    public float galeTick = 0.25f;
    [Tooltip("How wide the ring that stays is, in metres (an enemy touching it is hurt).")]
    public float galeWidth = 3.5f;
    [ColorUsage(false, true)] public Color galeColor = new Color(1.5f, 2.3f, 0.3f);

    /// One tick of the Sulfur Rain's damage (0 without the fusion).
    public float GaleDamage => gale && galeRain != null ? galeRain.Dps * galeRain.tickInterval : 0f;

    private float cooldown;
    private float aftershockTimer = -1f;

    public float Radius => (baseRadius + (level - 1) * 1f) * PlayerStats.AreaOf(this);
    public float Damage => baseDamage + (level - 1) * 5f;

    private void Update()
    {
        if (level <= 0) return;

        if (aftershockTimer >= 0f)
        {
            aftershockTimer -= Time.deltaTime;
            if (aftershockTimer < 0f) Blast(aftershockScale);
        }

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        cooldown = PlayerStats.NextCooldown(this, Mathf.Max(0.5f, baseInterval) * PlayerStats.CooldownOf(this));
        Emit();
    }

    private void Emit()
    {
        if (blades)
        {
            Blades();
            // The flash they burst out of.
            if (energyWave)
                AirPulseWave.Spawn(new Vector3(transform.position.x, PlayerMove.FeetY(transform), transform.position.z),
                                   Radius * 0.22f, bladeColor, 0.3f, 0f, 0, 0.9f);
        }
        else Blast(1f);

        if (aftershock && !blades) aftershockTimer = aftershockDelay;
        if (tailwindBonus > 0f)
        {
            var move = GetComponent<PlayerMove>();
            if (move != null) move.SpeedBoost(tailwindBonus, tailwindSeconds);
        }
    }

    /// The blast: every enemy within the radius is hit and knocked back.
    private void Blast(float scale)
    {
        AudioManager.Play("PulseBlast", Mathf.Lerp(0.4f, 0.7f, scale));
        float radius = Radius * scale;
        float damage = Damage * scale + GaleDamage;
        bool tailwind = tailwindBonus > 0f;

        if (energyWave)
        {
            Vector3 ground = new Vector3(transform.position.x, PlayerMove.FeetY(transform), transform.position.z);
            bool follow = scale < 1f;
            Color look = follow ? aftershockColor : gale ? galeColor : tailwind ? tailwindColor : waveColor;
            float reachIn = waveSeconds * Mathf.Lerp(0.7f, 1f, scale);
            AirPulseWave.Spawn(ground, radius, look, reachIn, waveHeight * scale, Mathf.RoundToInt(waveStreaks * scale), follow ? 0.8f : 1f);
            if (tailwind || gale) Motes(ground, radius, look, reachIn, gale ? 2f : 1f);
            if (gale) SulfurGaleRing.Create(ground, radius, reachIn, galeSeconds, galeTick, GaleDamage, galeWidth, galeColor);
        }
        else if (pulseMaterial != null) ShockwaveEffect.Spawn(transform.position, radius, 0.4f, pulseMaterial);
        var vfx = energyWave ? null : VfxSpawner.Spawn(vfxPrefab, transform.position, Quaternion.identity);
        if (vfx != null)
        {
            if (vfxRadius > 0f) vfx.transform.localScale = Vector3.one * (radius / vfxRadius);
            foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.loop = false;                                         // one ring per blast
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // follow the size above
            }
        }

        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            if (d.magnitude > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase == null) continue;
            chase.TakeDamage(damage);
            // Thrown well back, harder the nearer the middle it stood.
            float near = 1f - Mathf.Clamp01(d.magnitude / Mathf.Max(0.01f, radius));
            chase.Knockback(transform.position, knockback * scale * Mathf.Lerp(0.7f, 1.2f, near), knockbackSeconds);
        }
    }

    /// Twinkling points of light thrown out with the wave, all the way round, drifting up as they go out.
    private void Motes(Vector3 ground, float radius, Color colour, float reachIn, float more = 1f)
    {
        int n = Mathf.RoundToInt(Mathf.Max(0, tailwindMotes) * more);
        float speed = radius / Mathf.Max(0.1f, reachIn);
        Color pale = Color.Lerp(colour, Color.white, 0.45f);
        for (int i = 0; i < n; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 from = ground + dir * Random.Range(0.5f, radius * 0.3f) + Vector3.up * Random.Range(0.3f, 1.6f);
            Twinkles.Emit(from, dir * speed * Random.Range(0.55f, 1.15f) + Vector3.up * Random.Range(0.3f, 1.6f),
                          Random.Range(0.35f, 0.9f) * (more > 1f ? 1.5f : 1f), Random.Range(0.6f, 1.3f), Color.Lerp(colour, pale, Random.value));
        }
    }

    /// Compressed Air Blades: evenly round the player from a random start,
    /// each flying out as far as the blast would reach.
    private void Blades()
    {
        AudioManager.Play("AirBlades");
        int n = Mathf.Max(1, bladeCount);
        float first = Random.Range(0f, 360f);
        Vector3 from = transform.position;
        from.y = PlayerMove.FeetY(transform) + (energyWave ? 0f : 0.6f);    // the new blades run along the ground
        for (int i = 0; i < n; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, first + 360f * i / n, 0f) * Vector3.forward;
            AirBlade.Launch(from, dir, Radius * bladeRangeMultiplier, bladeSpeed, bladeWidth, Damage * bladeDamageMultiplier,
                            energyWave ? null : bladeVfxPrefab, bladeColor, bladeHeight, bladeLookWidth);
        }
    }
}
