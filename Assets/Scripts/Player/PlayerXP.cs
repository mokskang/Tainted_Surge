using UnityEngine;

public class PlayerXP : MonoBehaviour
{
    public int level = 1;
    public float xp;

    // XP needed for each level-up: firstLevelXp for the first one, then
    // xpIncreasePerLevel more for every level after it (40, 62, 84, 106...).
    // Growing by a fixed amount keeps level-ups coming at a steady pace as
    // the waves get bigger; growing by a percentage (the old x1.4) gave a
    // burst of level-ups at the start and almost none late in a run.
    [Tooltip("XP needed to go from level 1 to level 2.")]
    public float firstLevelXp = 40f;

    [Tooltip("How much more XP each following level needs than the one before.")]
    public float xpIncreasePerLevel = 22f;
    [Tooltip("An item is given at every this-many-th level (5 = at levels 5, 10, 15...). 0 = never: items come from chests and from the enemies that carry them.")]
    public int itemEveryLevels = 0;

    public SkillUpgradeUI skillUpgradeUI;
    public float xpGainMultiplier = 1f;

    [Tooltip("Exp gems within this distance fly to the player.")]
    public float pickupRadius = 3f;
    [Tooltip("Gem Affinity: pickup range x this (added up: +0.33 a level).")]
    public float pickupRadiusMultiplier = 1f;
    [Tooltip("Eco Poster: XP from gems x this.")]
    public float gemXpMultiplier = 1f;

    /// How close a gem has to be to start flying to the player.
    public float PickupRadius => pickupRadius * pickupRadiusMultiplier;

    /// XP needed to go from the current level to the next one.
    public float XpToNextLevel => XpNeededAt(level);

    public float XpRatio => xp / XpToNextLevel;

    /// XP needed to level up from 'fromLevel' to the one after it (never
    /// less than 1, so a bad Inspector value can't level up forever).
    public float XpNeededAt(int fromLevel)
    {
        return Mathf.Max(1f, firstLevelXp + xpIncreasePerLevel * (fromLevel - 1));
    }

    public void AddXp(float amount)
    {
        // A player who is down gains nothing more (a kill landing after their death would otherwise
        // level them up and bring the skill cards up over the result screen).
        var health = GetComponent<PlayerHealth>();
        if (health != null && health.IsDead) return;
        xp += amount * xpGainMultiplier;
        while (xp >= XpToNextLevel)
        {
            xp -= XpToNextLevel;
            level++;
            AudioManager.Play("LevelUp");
            OnLevelUp();
        }
    }

    private void OnLevelUp()
    {
        Debug.Log("Level up! Now level " + level);
        var health = GetComponent<PlayerHealth>();
        if (health != null) health.OnLevelUp();
        if (skillUpgradeUI != null) skillUpgradeUI.OnPlayerLevelUp();
        // An item at every so many levels, where the level is set up so (its card waits for the skill cards to be done with).
        if (itemEveryLevels > 0 && level % itemEveryLevels == 0 && ItemSystem.Instance != null)
            ItemRewardCard.Show(ItemSystem.Instance.RandomUnowned(), "Level " + level);
    }
}
