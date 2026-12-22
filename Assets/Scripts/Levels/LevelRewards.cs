using UnityEngine;

/// An item for getting somewhere in a level, shown on a card (ItemRewardCard) and the player's at once:
///   a level to survive (Level 1)        at each of 'surviveAt' seconds on the clock (1:00, 2:00, 3:00, 4:00)
///   a level of altars (Level 2)         for every altar repaired
///   a level of pollution sources (3)    for every source destroyed
///   the level of waves (Level 4)        when each of 'afterWaves' is over (5, 10, 15)
/// Which of these a level is, is read from its first mission. Made for every level by SystemsBootstrap; drop one
/// in a scene to change its numbers there. Nothing is given once every item is owned.
public class LevelRewards : MonoBehaviour
{
    [Tooltip("A level to survive: an item when the clock reaches each of these (seconds).")]
    public float[] surviveAt = { 60f, 120f, 180f, 240f };
    [Tooltip("The level of waves: an item when each of these waves is over.")]
    public int[] afterWaves = { 5, 10, 15 };
    [Tooltip("An item for every altar repaired (a level whose mission is the altars).")]
    public bool perAltar = true;
    [Tooltip("An item for every pollution source destroyed.")]
    public bool perSource = true;

    private EnemySpawner spawner;
    private int timesGiven, wavesGiven, sourcesSeen;
    private bool altarLevel;

    public static void EnsureExists()
    {
        if (FindObjectOfType<LevelRewards>() != null) return;
        new GameObject("LevelRewards").AddComponent<LevelRewards>();
    }

    private void OnEnable() { Altar.AnyRepaired += OnAltarRepaired; }
    private void OnDisable() { Altar.AnyRepaired -= OnAltarRepaired; }

    private void Start()
    {
        spawner = FindObjectOfType<EnemySpawner>();
        sourcesSeen = PollutionSource.Purified;
    }

    private LevelObjective FirstMission()
    {
        var level = LevelManager.Instance;
        return level != null && level.Level != null && level.Level.objectives != null && level.Level.objectives.Length > 0 ? level.Level.objectives[0] : null;
    }

    private void Update()
    {
        if (EndingSequence.Active) return;   // the ending cleans the levels itself: nothing is earned by it
        LevelObjective mission = FirstMission();
        if (mission == null) return;
        altarLevel = mission is RepairAltarsObjective;

        if (mission is SurviveObjective && spawner != null && surviveAt != null)
        {
            // (one at a time, in the order of the list)
            if (timesGiven < surviveAt.Length && spawner.RunTime >= surviveAt[timesGiven])
            {
                timesGiven++;
                Give("Survived " + LevelObjective.FormatMinutes(surviveAt[timesGiven - 1]));
            }
        }
        else if (mission is SurviveWavesObjective && afterWaves != null)
        {
            var waves = WaveDirector.Instance;
            // (started straight in the void - JIM's fight taken up again, or a test: the waves were never fought here, nothing is earned for them)
            if (waves != null && waves.StartInVoid) wavesGiven = afterWaves.Length;
            // (a wave is over when the next one has begun, or - the last - when the waves are cleared)
            if (waves != null && wavesGiven < afterWaves.Length && (waves.Wave > afterWaves[wavesGiven] || (waves.WavesCleared && waves.Wave >= afterWaves[wavesGiven])))
            {
                wavesGiven++;
                Give("Wave " + afterWaves[wavesGiven - 1] + " survived");
            }
        }

        if (perSource && PollutionSource.Purified > sourcesSeen)
        {
            sourcesSeen++;
            Give("Source purified");
        }
        else if (PollutionSource.Purified < sourcesSeen) sourcesSeen = PollutionSource.Purified;   // (a new level began)
    }

    private void OnAltarRepaired(Altar altar)
    {
        if (perAltar && altarLevel) Give("Altar repaired");
    }

    private void Give(string reason)
    {
        var items = ItemSystem.Instance;
        if (items == null) return;
        ItemSystem.Item item = items.RandomUnowned();
        if (item == null) return;
        ItemRewardCard.Show(item, reason);   // (the card gives it)
    }
}
