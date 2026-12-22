using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public float maxHp = 100f;
    public float invincibleDuration = 0.6f;
    public float regenPerSecond;
    public float damageReduction;
    public float maxDamageReduction = 0.6f;
    /// The share of a hit that is taken off it: what has been added up, no more than the most allowed.
    public float DamageReduction => Mathf.Min(maxDamageReduction, damageReduction);

    [Header("Basket")]
    [Tooltip("Health kept in store: a hit takes from this first.")]
    public float storedHp;
    [Tooltip("Each gem picked up adds this much to the store (the Basket: 1 each).")]
    public float storedHpPerGem;
    [Tooltip("The store holds no more than this share of max HP (0.2 = 20%).")]
    public float storedHpCap = 0.2f;

    /// A gem was picked up: the Basket's share goes into the store, as far as there is room.
    public void StoreFromGem()
    {
        if (storedHpPerGem <= 0f || isDead) return;
        storedHp = Mathf.Min(Mathf.Max(storedHp, maxHp * storedHpCap), storedHp + storedHpPerGem);
    }

    [Header("Neutral skills / items")]
    [Tooltip("Regenerate, Energy Drink: also heals this share of max HP every second (0.003 = 0.3%).")]
    public float regenPercentPerSecond;
    [Tooltip("Regenerate Lv 5: dropping below Low Hp Threshold heals this share of max HP a second for Low Hp Regen Seconds (once each time it drops that low).")]
    public float lowHpRegenPercent;
    public float lowHpThreshold = 0.2f;
    public float lowHpRegenSeconds = 4f;
    [Tooltip("Robust Lv 5: every level-up heals this share of max HP.")]
    public float levelUpHeal;
    [Tooltip("Resilience Lv 5: a hit taken hurts the enemies within Thorns Radius by this share of it.")]
    public float thornsFraction;
    public float thornsRadius = 3f;
    [Tooltip("Played around the player when the thorns hit back.")]
    public GameObject thornsVfx;

    private float lowRegenLeft;
    private bool lowRegenArmed = true;

    private float hp;
    private bool isDead;
    private float invincibleTimer;

    public float Hp => hp;
    public float HpRatio => maxHp > 0f ? hp / maxHp : 0f;
    public bool IsDead => isDead;
    /// Just hit: nothing can hurt them for a moment.
    public bool Invincible => invincibleTimer > 0f;

    /// The most health the player began the level with (before any skill or item changed it).
    public float StartMaxHp { get; private set; }

    private void Start()
    {
        StartMaxHp = maxHp;
        hp = maxHp;
    }

    private void Update()
    {
        invincibleTimer -= Time.deltaTime;

        if (!isDead)
        {
            // Regenerate Lv 5: once each time it drops low, a burst of healing.
            if (lowHpRegenPercent > 0f)
            {
                if (HpRatio >= lowHpThreshold) lowRegenArmed = true;
                else if (lowRegenArmed) { lowRegenArmed = false; lowRegenLeft = lowHpRegenSeconds; }
            }
            float perSecond = regenPerSecond + maxHp * (regenPercentPerSecond + (lowRegenLeft > 0f ? lowHpRegenPercent : 0f));
            lowRegenLeft -= Time.deltaTime;
            if (perSecond > 0f) Gain(perSecond * Time.deltaTime);
        }

        // Kept alive (not disabled) after death specifically so this can
        // still listen for the restart key.
        if (isDead && Input.GetKeyDown(KeyCode.R))
        {
            // Killed by JIM: there is no starting over - he says so and throws the game back to the menu (FourthWall).
            if (FourthWall.TakeOverRestart()) return;
            LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
        }
    }

    public void ApplyMaxHpBonus(float amount)
    {
        maxHp = Mathf.Max(1f, maxHp + amount);
        // More: the health they have goes up with it. Less (Adrenaline): only the most they can have comes down -
        // the health they have is left alone unless it no longer fits (taking it too could kill a wounded player).
        hp = amount >= 0f ? Mathf.Clamp(hp + amount, 1f, maxHp) : Mathf.Min(hp, maxHp);
    }

    /// A level-up: Robust Lv 5 heals.
    public void OnLevelUp()
    {
        if (levelUpHeal > 0f) Heal(maxHp * levelUpHeal);
    }

    public void ApplyDamageReduction(float amount)
    {
        // (added up as it is, and held to the most allowed only when a hit is taken: what an item adds now and takes
        // back later then leaves nothing behind)
        damageReduction += amount;
    }

    public void Heal(float amount)
    {
        if (!isDead) Gain(amount);
    }

    private float gainShown;   // health won back and not yet shown as a number

    /// Health comes back (never past full). What really came back is counted up, and every whole point of it is
    /// shown as a number over the player: a slow trickle shows "+1" each time it has added up to one, never a fraction.
    private void Gain(float amount)
    {
        float won = Mathf.Min(maxHp - hp, amount);
        if (won <= 0f) return;
        hp += won;
        gainShown += won;
        if (gainShown < 0.999f) return;
        int whole = Mathf.FloorToInt(gainShown + 0.001f);
        gainShown = Mathf.Max(0f, gainShown - whole);
        DamageNumbers.ShowPlayerGain(transform.position + Vector3.up * 2.2f, whole);
    }

    /// Nothing can hurt the player for the next 'seconds' (e.g. while they
    /// drop into the level's exit).
    public void GrantInvincibility(float seconds)
    {
        invincibleTimer = Mathf.Max(invincibleTimer, seconds);
    }

    /// Ends any invincibility at once (a cutscene that granted it is over).
    public void EndInvincibility()
    {
        invincibleTimer = 0f;
    }

    public void TakeDamage(float amount)
    {
        if (isDead || invincibleTimer > 0f || amount <= 0f) return;

        // A dodged hit misses completely (and gives no invincibility).
        var stats = GetComponent<PlayerStats>();
        if (stats != null && stats.RollDodge()) return;

        float damage = amount * (1f - DamageReduction);
        invincibleTimer = invincibleDuration;

        // Purifying Shield gets the first say: a blocked hit does nothing.
        var shield = GetComponent<PlayerShield>();
        if (shield != null && shield.TryBlock(damage, hp, this)) return;

        // The Basket: what is in store goes first.
        if (storedHp > 0f)
        {
            float soaked = Mathf.Min(storedHp, damage);
            storedHp -= soaked;
            damage -= soaked;
            if (damage <= 0.001f) { AudioManager.Play("PlayerHurt"); return; }
        }

        hp -= damage;
        DamageNumbers.ShowPlayerLoss(transform.position + Vector3.up * 2.2f, damage);
        HitBack(damage);
        AudioManager.Play("PlayerHurt");
        Debug.Log("Player HP: " + hp);
        if (hp <= 0f) Die();
    }

    /// Resilience Lv 5: the enemies close by take a share of the hit.
    private void HitBack(float damage)
    {
        if (thornsFraction <= 0f || damage <= 0f) return;
        VfxSpawner.Spawn(thornsVfx, transform.position, Quaternion.identity);
        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 d = e.transform.position - transform.position;
            d.y = 0f;
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead || d.magnitude - chase.bodyRadius > thornsRadius) continue;
            chase.TakeDamage(damage * thornsFraction);
        }
    }

    private void Die()
    {
        isDead = true;
        Debug.Log("Player died. Press R to restart.");
        AudioManager.Play("PlayerDie");

        var move = GetComponent<PlayerMove>();
        if (move != null) move.enabled = false;

        var shoot = GetComponent<PlayerShoot>();
        if (shoot != null) shoot.enabled = false;
    }
}
