using UnityEngine;

/// Stats every skill shares, on the Player: shorter cooldowns, bigger areas
/// and a chance to dodge hits. Skills read them through CooldownOf / AreaOf
/// (a Player without this component plays as if all were at their start
/// values), PlayerHealth rolls the dodge, and the pause screen shows them.
public class PlayerStats : MonoBehaviour
{
    [Tooltip("Skill cooldowns are this much shorter (0.2 = 20% shorter). The auto-shot uses fire rate instead.")]
    public float cooldownReduction;
    public float maxCooldownReduction = 0.6f;
    [Tooltip("Skill areas and ranges are multiplied by this (1.2 = 20% bigger).")]
    public float areaMultiplier = 1f;
    [Tooltip("Chance (0-1) that a hit misses the player completely.")]
    public float dodgeChance;
    public float maxDodgeChance = 0.6f;

    [Header("Damage (neutral skills, items)")]
    [Tooltip("All skill damage +this (0.1 = +10%), added up.")]
    public float damageBonus;
    [Tooltip("Clean Pro Lv 5: extra damage to enemies above half their health.")]
    public float bonusVsHealthy;
    [Tooltip("Vacuum Cleaner: extra damage to Waste enemies.")]
    public float bonusVsWaste;
    [Tooltip("Glue Trap: every enemy moves this much slower (0.05 = 5%).")]
    public float enemySlow;
    [Tooltip("Disinfectant: extra damage to enemies above 70% of their health.")]
    public float bonusVsFresh;
    [Tooltip("Trash Bag: added to every hit, before the bonuses above (a hit of 0 stays 0).")]
    public float flatDamage;
    [Tooltip("Rusty Nail: chance (0-1) that a hit is critical, and what a critical hit is multiplied by.")]
    public float critChance;
    public float critMultiplier = 1.5f;
    [Tooltip("Yuu's Fist: critical chance can't go past this (0 = no such limit); a critical hit is bigger by what the chance has past it (25% over = 25% more).")]
    public float critCapLock;
    [Tooltip("Jeff's Ember Soul: the limit above is this much higher.")]
    public float critCapBonus;
    [Tooltip("Stray Hair, Wig: a hit slows the enemy by this much (0.05 = 5%) for Hit Slow Seconds.")]
    public float hitSlow;
    public float hitSlowSeconds;

    [Header("Lv 5 extras (set by the skills)")]
    [Tooltip("Agile Lv 5: every this many seconds the next hit is dodged for sure (0 = off).")]
    public float sureDodgeEvery;
    [Tooltip("Excited Lv 5: every Casts Per Cut uses of a skill, that use's cooldown is this many seconds shorter (0 = off).")]
    public float castCut;
    public int castsPerCut = 5;

    private float sureDodgeTimer;
    private bool sureDodgeReady;
    private readonly System.Collections.Generic.Dictionary<Component, int> casts = new System.Collections.Generic.Dictionary<Component, int>();

    /// Agile Lv 5's sure dodge is waiting for the next hit.
    public bool SureDodgeReady => sureDodgeReady;

    /// Fired when a hit is dodged (e.g. for a "Dodge" pop-up later).
    public event System.Action Dodged;

    // (below 0 = longer cooldowns: the Sledgehammer)
    public float CooldownMultiplier => 1f - Mathf.Clamp(cooldownReduction, -1f, maxCooldownReduction);
    public float Area => Mathf.Max(0.1f, areaMultiplier);
    public float Dodge => Mathf.Clamp(dodgeChance, 0f, maxDodgeChance);
    /// The chance of a critical hit as it is rolled: never past Yuu's Fist's limit while that is held.
    public float Crit => Mathf.Clamp(critChance, 0f, critCapLock > 0f ? critCapLock + critCapBonus : 1f);
    /// What a critical hit is multiplied by. With Yuu's Fist, the chance over its limit makes the whole critical hit
    /// that much bigger again (25% over: a hit of 20 at x6.5 is 130, and 25% more - 162.5).
    public float CritTimes => Mathf.Max(1f, critMultiplier) * (1f + (critCapLock > 0f ? Mathf.Max(0f, critChance - (critCapLock + critCapBonus)) : 0f));

    /// The Player's stats, added if it has none yet.
    public static PlayerStats For(GameObject player)
    {
        if (player == null) return null;
        var stats = player.GetComponent<PlayerStats>();
        return stats != null ? stats : player.AddComponent<PlayerStats>();
    }

    /// Multiply a skill's cooldown by this (1 when the Player has no stats).
    public static float CooldownOf(Component skill)
    {
        var stats = skill != null ? skill.GetComponent<PlayerStats>() : null;
        return stats != null ? stats.CooldownMultiplier : 1f;
    }

    /// Multiply a skill's area or range by this (1 when the Player has no stats).
    public static float AreaOf(Component skill)
    {
        var stats = skill != null ? skill.GetComponent<PlayerStats>() : null;
        return stats != null ? stats.Area : 1f;
    }

    /// Rolls the dodge for one hit (Agile Lv 5's sure dodge goes first).
    public bool RollDodge()
    {
        if (sureDodgeReady)
        {
            sureDodgeReady = false;
            sureDodgeTimer = 0f;
            Dodged?.Invoke();
            return true;
        }
        if (Dodge <= 0f || Random.value >= Dodge) return false;
        Dodged?.Invoke();
        return true;
    }

    private void Update()
    {
        if (sureDodgeEvery <= 0f || sureDodgeReady) return;
        sureDodgeTimer += Time.deltaTime;
        if (sureDodgeTimer >= sureDodgeEvery) sureDodgeReady = true;
    }

    /// How hard the player's skills hit 'enemy': the damage bonus, plus the
    /// bonuses against enemies above half health and against Waste enemies.
    public float DamageMultiplierAgainst(EnemyChase enemy)
    {
        float m = 1f + damageBonus;
        if (enemy != null)
        {
            if (bonusVsHealthy > 0f && enemy.HpRatio > 0.5f) m += bonusVsHealthy;
            if (bonusVsFresh > 0f && enemy.HpRatio > 0.7f) m += bonusVsFresh;
            if (bonusVsWaste > 0f && enemy.HasFamily && enemy.family == PollutionType.Waste) m += bonusVsWaste;
        }
        return m;
    }

    /// A skill is used again and its cooldown starts: the cooldown to use.
    /// With Excited Lv 5, every castsPerCut-th use of the same skill comes
    /// back castCut seconds sooner (then the count starts again).
    public static float NextCooldown(Component skill, float cooldown)
    {
        var stats = skill != null ? skill.GetComponent<PlayerStats>() : null;
        if (stats == null || stats.castCut <= 0f || stats.castsPerCut <= 0) return cooldown;
        stats.casts.TryGetValue(skill, out int n);
        n++;
        if (n >= stats.castsPerCut) { stats.casts[skill] = 0; return Mathf.Max(0.1f, cooldown - stats.castCut); }
        stats.casts[skill] = n;
        return cooldown;
    }
}
