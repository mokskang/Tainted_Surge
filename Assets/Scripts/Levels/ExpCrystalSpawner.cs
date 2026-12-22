using System.Collections.Generic;
using UnityEngine;

/// Makes experience crystals appear now and then on the ground around the
/// player - the stage's second source of XP next to defeating enemies.
///
/// Put it on any object in the level (e.g. the one with the EnemySpawner)
/// and give it the crystal prefab (an object with an ExpGem script). A
/// crystal is never placed inside a wall or prop: spots where something
/// with a collider is in the way are skipped, and so are rivers and ground
/// the player cannot walk to.
public class ExpCrystalSpawner : MonoBehaviour
{
    [Tooltip("The crystal to place: a prefab with an ExpGem script.")]
    public GameObject crystalPrefab;

    [Tooltip("Seconds between crystals: a random time between these two.")]
    public float minInterval = 6f;
    public float maxInterval = 12f;

    [Tooltip("How far from the player a crystal appears, in metres.")]
    public float minDistance = 18f;
    public float maxDistance = 30f;

    [Tooltip("No new crystals while this many are already lying around.")]
    public int maxCrystals = 6;
    /// This many times as many crystals: they come that much sooner, and that many more may lie about (items raise it).
    [System.NonSerialized] public float countMultiplier = 1f;

    [Tooltip("XP each crystal gives: the same at every level.")]
    public float crystalXp = 10f;

    [Tooltip("Free space a crystal needs around it (metres); spots closer than this to a collider are skipped.")]
    public float clearance = 0.5f;

    private const int SpotTries = 24;

    private Transform player;
    private float timer;
    private readonly List<GameObject> crystals = new List<GameObject>();

    private void Start()
    {
        timer = Random.Range(minInterval, maxInterval) / Mathf.Max(0.1f, countMultiplier);
    }

    private void Update()
    {
        if (crystalPrefab == null) return;
        if (EndingSequence.Active) return;   // nobody is playing while the ending flies over: nothing new to pick up
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = Random.Range(minInterval, maxInterval) / Mathf.Max(0.1f, countMultiplier);

        // Picked-up crystals are destroyed; forget them.
        crystals.RemoveAll(c => c == null);
        if (crystals.Count >= Mathf.CeilToInt(maxCrystals * Mathf.Max(0.1f, countMultiplier))) return;

        // Not while the story has taken over (the guide's turn, the hand's fall and what follows).
        var story = StoryDirector.Instance;
        if (story != null && story.InCutscene) return;

        // None in the void: the fight with the hand has no experience to give.
        if (HandBoss.Instance != null || FindObjectOfType<VoidScene>() != null) return;

        // During a boss fight the player is shut in the arena.
        var pollution = PollutionManager.Instance;
        if (pollution != null && pollution.BossActive) return;

        if (!FindSpot(out Vector3 spot)) return;

        GameObject crystal = Instantiate(crystalPrefab, spot, crystalPrefab.transform.rotation);
        crystals.Add(crystal);

        var gem = crystal.GetComponent<ExpGem>();
        if (gem != null) gem.Setup(crystalXp);
    }

    /// A free spot on the ground around the player. Gives up after a few
    /// tries (e.g. the player is boxed in by buildings) until next time.
    private bool FindSpot(out Vector3 spot)
    {
        float ground = PlayerMove.FeetY(player);
        for (int i = 0; i < SpotTries; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(minDistance, maxDistance);
            spot = new Vector3(player.position.x + Mathf.Cos(angle) * distance, ground,
                               player.position.z + Mathf.Sin(angle) * distance);

            // Tested just above the ground so the floor itself doesn't count;
            // triggers (enemies, pickups) don't count either.
            Vector3 probe = spot + Vector3.up * (clearance + 0.1f);
            if (Physics.CheckSphere(probe, clearance, ~0, QueryTriggerInteraction.Ignore)) continue;
            // Not in a river, nor anywhere else the player cannot walk to.
            if (WalkableGround.Reachable(spot, player.position, clearance)) return true;
        }
        spot = Vector3.zero;
        return false;
    }
}
