using System.Collections.Generic;
using UnityEngine;

/// The items whose effect changes as the level goes on, kept up to date on the player:
///  - Spring: move speed +20% at first; every 30 s that falls by 2% (4% a minute), 12% in all: down to +8% after
///    three minutes. Each spring has its own clock.
///  - Thermometer: while the four meters add up to more than 200, all damage +8%; otherwise damage taken -8%
///    (for each thermometer held).
///  - Dirty Handkerchief: +1 attack for every 15 of the highest pollution meter, up to +3. Clean Handkerchief: 2%
///    less damage taken for every 5 of the lowest meter, up to 6%. (Schrodinger's counts as two of each.)
///  - Mosquito: dodge +5%, and +1% for every 2% of move speed the player has gained since the level began.
///  - Mushroom: a level, given as soon as the game is running again (never under an item card).
public class ItemEffects : MonoBehaviour
{
    public const float SpringStart = 0.20f, SpringStep = 0.02f, SpringEvery = 30f, SpringFloor = 0.08f;
    public const float ThermometerLine = 200f, ThermometerAttack = 0.08f, ThermometerDefence = 0.08f;
    public const float DirtyEvery = 15f, DirtyMost = 3f, CleanEvery = 5f, CleanStep = 0.02f, CleanMost = 0.06f;
    public const float MosquitoDodge = 0.05f, MosquitoPerSpeed = 0.5f;   // (dodge for each 100% of speed gained: 1% for 2%)

    private readonly List<float> springAges = new List<float>();
    private float speedApplied = 1f;
    private int thermometers;
    private float attackApplied, defenceApplied;
    private int dirty, clean, mosquitoes, levelsOwed;
    private float dirtyApplied, cleanApplied, dodgeApplied;
    private PlayerMove move;
    private PlayerHealth health;

    public static ItemEffects For(GameObject player)
    {
        if (player == null) return null;
        var effects = player.GetComponent<ItemEffects>();
        return effects != null ? effects : player.AddComponent<ItemEffects>();
    }

    public void AddSpring() { springAges.Add(0f); Apply(); }
    public void AddThermometer() { thermometers++; Apply(); }
    /// How many handkerchiefs' worth of each kind the player holds now.
    public void SetHandkerchiefs(int dirtyOnes, int cleanOnes) { dirty = Mathf.Max(0, dirtyOnes); clean = Mathf.Max(0, cleanOnes); Apply(); }
    public void AddMosquito() { mosquitoes++; Apply(); }
    public void OweLevel() { levelsOwed++; }

    private void Update()
    {
        for (int i = 0; i < springAges.Count; i++) springAges[i] += Time.deltaTime;
        Apply();

        // The Mushroom's level: once nothing is holding the game still (its skill cards come up as for any level).
        if (levelsOwed > 0 && Time.timeScale > 0f)
        {
            levelsOwed--;
            var xp = GetComponent<PlayerXP>();
            if (xp != null) xp.AddXp((xp.XpToNextLevel - xp.xp) / Mathf.Max(0.01f, xp.xpGainMultiplier) + 0.01f);
        }
    }

    private void Apply()
    {
        // The springs: what they add now, in place of what they added a moment ago.
        if (move == null) move = GetComponent<PlayerMove>();
        float speed = 1f;
        foreach (float age in springAges)
            speed *= 1f + Mathf.Max(SpringFloor, SpringStart - SpringStep * Mathf.Floor(age / SpringEvery));
        if (move != null && !Mathf.Approximately(speed, speedApplied))
        {
            move.moveSpeed *= speed / speedApplied;
            speedApplied = speed;
        }

        // The mosquitoes: a dodge each, and more of it the faster the player has become.
        if (mosquitoes > 0 || dodgeApplied != 0f)
        {
            float gained = move != null ? Mathf.Max(0f, move.SpeedGain) : 0f;
            float dodge = mosquitoes * (MosquitoDodge + MosquitoPerSpeed * gained);
            if (!Mathf.Approximately(dodge, dodgeApplied))
            {
                PlayerStats stats = PlayerStats.For(gameObject);
                if (stats != null) stats.dodgeChance += dodge - dodgeApplied;
                dodgeApplied = dodge;
            }
        }

        var pollution = PollutionManager.Instance;
        float sum = 0f, highest = 0f, lowest = float.MaxValue;
        if (pollution != null)
            for (int i = 0; i < PollutionManager.TypeCount; i++)
            {
                float meter = pollution.Get((PollutionType)i);
                sum += meter;
                highest = Mathf.Max(highest, meter);
                lowest = Mathf.Min(lowest, meter);
            }
        if (pollution == null) lowest = 0f;

        // The handkerchiefs: attack by the dirtiest meter, defence by the cleanest.
        float dirtyNow = dirty * Mathf.Min(DirtyMost, Mathf.Floor(highest / DirtyEvery));
        if (!Mathf.Approximately(dirtyNow, dirtyApplied))
        {
            PlayerStats stats = PlayerStats.For(gameObject);
            if (stats != null) stats.flatDamage += dirtyNow - dirtyApplied;
            dirtyApplied = dirtyNow;
        }
        float cleanNow = clean * Mathf.Min(CleanMost, CleanStep * Mathf.Floor(lowest / CleanEvery));
        if (!Mathf.Approximately(cleanNow, cleanApplied))
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.ApplyDamageReduction(cleanNow - cleanApplied);
            cleanApplied = cleanNow;
        }

        // The thermometers: attack while the world is hot, defence while it is not.
        if (thermometers <= 0) return;
        bool hot = sum > ThermometerLine;
        float attack = hot ? ThermometerAttack * thermometers : 0f;
        float defence = hot ? 0f : ThermometerDefence * thermometers;
        if (!Mathf.Approximately(attack, attackApplied))
        {
            PlayerStats stats = PlayerStats.For(gameObject);
            if (stats != null) stats.damageBonus += attack - attackApplied;
            attackApplied = attack;
        }
        if (!Mathf.Approximately(defence, defenceApplied))
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.ApplyDamageReduction(defence - defenceApplied);
            defenceApplied = defence;
        }
    }
}
