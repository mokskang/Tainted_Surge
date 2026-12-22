using UnityEngine;

/// Purifying Shield: each shield blocks one hit completely. A used shield
/// recharges over RechargeTime (shorter every level), one at a time, up to
/// MaxShields (one more from Lv 3). PlayerHealth asks TryBlock before every
/// hit. The Lv 5 branches (set by SkillUpgradeUI) make a blocked hit blow
/// up, add a shield, or save the player from a killing blow.
public class PlayerShield : MonoBehaviour
{
    public int level;
    public float rechargeTime = 20f;
    [Tooltip("Recharge time is multiplied by (1 - this) every level after the first.")]
    public float rechargeCutPerLevel = 0.1f;
    public int baseShields = 1;
    [Tooltip("From this level the player holds one more shield.")]
    public int extraShieldLevel = 3;

    [Tooltip("Looping effect around the player while at least one shield is up (e.g. a see-through bubble).")]
    public GameObject shieldVfxPrefab;
    [Tooltip("One-shot burst when a shield takes a hit (at the player's middle). Its particles take the colour of the shield that broke, except any named Flash.")]
    public GameObject blockVfxPrefab;
    [Tooltip("Energy Backlash's blast, at the player's feet, sized with Skill Area and tinted like the block effect.")]
    public GameObject burstVfxPrefab;
    [Tooltip("Energy Feedback saving the player, at their feet.")]
    public GameObject lastStandVfxPrefab;

    [Tooltip("Never more shields than this, whatever adds them.")]
    public int maxShieldCap = 3;
    [Tooltip("Bubble colour by shields up: element 0 = 1 shield, 1 = 2 shields, 2 = 3 shields. Set on the bubble shader's colour property below.")]
    public Color[] shieldColors =
    {
        new Color(0.75f, 1f, 0.2f),     // 1 shield: yellow-green
        new Color(0.298f, 1f, 0.582f),  // 2 shields: mint
        new Color(0.35f, 0.8f, 1f),     // 3 shields: light blue
    };
    [Tooltip("The bubble shader's colour property.")]
    public string shieldColorProperty = "_RimColor";
    [Tooltip("How fast the bubble eases to its new colour (1 / seconds).")]
    public float colorChangeSpeed = 6f;

    [Header("Lv 5 branch (set by the skill)")]
    // Energy Backlash: a shield taking a hit blasts the enemies around
    // the player for burstDamage (0 = off).
    public float burstDamage;
    public float burstRadius = 3f;
    [Tooltip("The burst effect is made for a burst of this radius, in metres: it is drawn bigger or smaller for another.")]
    public float burstVfxRadius = 3f;
    // Energy Frame: one more shield.
    public int extraShields;
    // Energy Feedback: a hit that would kill the player is blocked and
    // they heal lastStandHeal of their max HP. It can only happen again
    // once every shield has recharged, and the next shield then takes
    // lastStandPenalty longer.
    public bool lastStand;
    public float lastStandHeal = 0.5f;
    public float lastStandPenalty = 0.2f;

    private GameObject shieldVfx;
    private Renderer[] shieldRenderers;
    private MaterialPropertyBlock shieldBlock;
    private Color shownColor;
    private bool colorSet;
    private bool started;
    private bool lastStandReady;
    private float rechargeFactor = 1f;

    public int Shields { get; private set; }
    /// How far the shield being recharged is, 0 to 1.
    public float RechargeProgress { get; private set; }
    public bool LastStandReady => lastStand && lastStandReady;

    public int MaxShields => level <= 0 ? 0 : Mathf.Min(maxShieldCap, baseShields + (level >= extraShieldLevel ? 1 : 0) + extraShields);

    /// The bubble's colour for the shields up now.
    public Color ShieldColor => shieldColors == null || shieldColors.Length == 0 ? Color.white
        : shieldColors[Mathf.Clamp(Shields - 1, 0, shieldColors.Length - 1)];
    public float RechargeTime => rechargeTime * Mathf.Pow(1f - rechargeCutPerLevel, Mathf.Max(0, level - 1)) * PlayerStats.CooldownOf(this);

    private void Update()
    {
        if (level <= 0) { ShowShield(false); return; }

        // The first pick comes with its shield already up.
        if (!started) { started = true; Shields = MaxShields; }

        if (Shields > MaxShields) Shields = MaxShields;
        if (Shields < MaxShields)
        {
            RechargeProgress += Time.deltaTime / (RechargeTime * rechargeFactor);
            if (RechargeProgress >= 1f)
            {
                RechargeProgress = 0f;
                rechargeFactor = 1f;
                Shields++;
            }
        }
        if (Shields >= MaxShields)
        {
            RechargeProgress = 0f;
            lastStandReady = true;
        }

        ShowShield(Shields > 0);
        TintShield();
    }

    private bool stoodDown;

    /// The player's own shields are given up for good (the skill has been made into something else): nothing is
    /// blocked any more and the bubble goes. Its numbers can still be read.
    public void StandDown()
    {
        stoodDown = true;
        Shields = 0;
        RechargeProgress = 0f;
        lastStandReady = false;
        ShowShield(false);
        enabled = false;
    }

    /// Eases the bubble to the colour for the shields up now.
    private void TintShield()
    {
        if (shieldVfx == null || !shieldVfx.activeSelf) return;
        if (shieldRenderers == null)
        {
            shieldRenderers = shieldVfx.GetComponentsInChildren<Renderer>();
            shieldBlock = new MaterialPropertyBlock();
        }
        Color target = ShieldColor;
        shownColor = colorSet ? Color.Lerp(shownColor, target, 1f - Mathf.Exp(-colorChangeSpeed * Time.deltaTime)) : target;
        colorSet = true;
        foreach (var r in shieldRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(shieldBlock);
            shieldBlock.SetColor(shieldColorProperty, shownColor);
            r.SetPropertyBlock(shieldBlock);
        }
    }

    /// Called by PlayerHealth before a hit lands ('damage' after armour,
    /// 'hp' before the hit). True means the hit is stopped.
    public bool TryBlock(float damage, float hp, PlayerHealth health)
    {
        if (level <= 0 || stoodDown) return false;

        if (Shields > 0)
        {
            Color broken = ShieldColor; // the colour of the layer that just broke
            Shields--;
            Tint(VfxSpawner.Spawn(blockVfxPrefab, transform.position, Quaternion.identity), broken);
            if (burstDamage > 0f) Burst(broken);
            if (Shields == 0) ShowShield(false);
            return true;
        }

        if (LastStandReady && damage >= hp)
        {
            lastStandReady = false;
            rechargeFactor = 1f + lastStandPenalty;
            health.Heal(health.maxHp * lastStandHeal);
            VfxSpawner.Spawn(lastStandVfxPrefab, Feet, Quaternion.identity);
            return true;
        }
        return false;
    }

    private Vector3 Feet => new Vector3(transform.position.x, PlayerMove.FeetY(transform), transform.position.z);

    /// Gives the effect's particles 'color' (keeping their alpha), except
    /// any system on an object named Flash, which stays as made.
    private static void Tint(GameObject fx, Color color)
    {
        if (fx == null) return;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
        {
            if (ps.gameObject.name == "Flash") continue;
            var main = ps.main;
            Color c = color;
            c.a = main.startColor.color.a;
            main.startColor = c;
        }
    }

    private void Burst(Color color)
    {
        AudioManager.Play("ShieldBlock");
        GameObject burstFx = VfxSpawner.Spawn(burstVfxPrefab, Feet, Quaternion.identity);
        Tint(burstFx, color);
        if (burstFx != null) burstFx.transform.localScale *= PlayerStats.AreaOf(this) * burstRadius / Mathf.Max(0.1f, burstVfxRadius);
        foreach (var e in EnemyChase.Tagged())
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null) continue;

            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude - chase.bodyRadius <= burstRadius * PlayerStats.AreaOf(this)) chase.TakeDamage(burstDamage);
        }
    }

    private void ShowShield(bool show)
    {
        if (shieldVfxPrefab == null) return;
        if (shieldVfx == null)
        {
            if (!show) return;
            shieldVfx = Instantiate(shieldVfxPrefab, transform.position, Quaternion.identity, transform);
        }
        if (shieldVfx.activeSelf != show) shieldVfx.SetActive(show);
    }
}
