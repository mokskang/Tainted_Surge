using System.Collections.Generic;
using UnityEngine;

/// Runs the final level (the pollution source): 'totalWaves' waves of
/// 'waveSeconds' each, counted on the HUD. When a wave's time is up every enemy left is gone at once, and
/// 'waveBreak' seconds later the next begins - unless a boss is still standing: then the wave goes on, its
/// enemies with it, until the boss is down.
///
///  - At every 'bossEvery'-th wave a pollution boss of a random kind rises,
///    with no fence and without swallowing anything - the waves go on
///    round it. No kind comes twice until all four have come, so 20 waves
///    with a boss every 5 show all four. If the boss before is still alive
///    the next one waits for it to fall.
///  - After wave 'elitesAfterWave' elites come even with every meter
///    below High.
///  - The waves are cleared once the last one has run out and no boss is
///    left. Then the sealed altar opens (OpenAltar): the regular waves
///    stop and the meters can no longer end the run. As the player comes
///    within 'ambushTrigger' of the altar (or its own range, if wider), 'ambushCount' enemies appear
///    round it at once. Repairing the altar drives every enemy off, and
///    'endingSeconds' later the level is won.
///
/// (A meter reaching 100 losing the run is the pollution profile's
/// 'Critical Ends Level' - see PollutionManager.)
///
/// Nothing to set up: LevelSettings creates it when its Waves is above 0
/// and hands over its numbers.
public class WaveDirector : MonoBehaviour
{
    public static WaveDirector Instance { get; private set; }

    public int totalWaves = 20;
    public float waveSeconds = 20f;
    public int bossEvery = 5;
    public int elitesAfterWave = 10;
    public int ambushCount = 40;
    public float ambushTrigger = 14f;
    public Vector2 ambushRing = new Vector2(6f, 13f);
    [Tooltip("Seconds between the altar's repair and the level being won.")]
    public float endingSeconds = 2.5f;

    private static readonly Color WaveColor = new Color(0.80f, 0.55f, 1f);
    private static readonly Color AltarColor = new Color(0.75f, 1f, 0.35f);

    /// The wave being fought, from 1; 0 before the first frame.
    public int Wave { get; private set; }
    /// The last wave's time has run out (a boss may still be alive).
    public bool LastWaveOver { get; private set; }
    /// Every wave survived and every boss dead.
    public bool WavesCleared { get; private set; }
    /// The altar is unsealed (the waves are over).
    public bool AltarOpen { get; private set; }
    public bool AmbushSprung { get; private set; }
    /// The altar is repaired and the ending has played out.
    public bool EndingDone { get; private set; }
    /// Testing: this run skips everything and starts in the void (LevelSettings' Test Start In Void).
    public bool StartInVoid { get; private set; }
    /// Testing: the hand falls as soon as the fight in the void begins (LevelSettings' Test Jim Defeated).
    public bool FellHand { get; private set; }
    /// Testing: this run starts with the waves done, at the unsealed altar (LevelSettings' Test Start At Altar).
    public bool StartAtAltar { get; private set; }

    /// 0-1 over all the waves (for the tracker bar).
    public float WaveProgress
    {
        get
        {
            if (totalWaves <= 0 || LastWaveOver) return 1f;
            float inWave = waveSeconds > 0f ? 1f - Mathf.Clamp01(waveTimer / waveSeconds) : 0f;
            return Mathf.Clamp01((Mathf.Max(0, Wave - 1) + inWave) / totalWaves);
        }
    }

    [Tooltip("Seconds of quiet between one wave ending (its enemies gone) and the next beginning.")]
    public float waveBreak = 5f;
    [Tooltip("Enemies that come at a time (each time the spawner sends any) in the first waves.")]
    public int enemiesAtOnce = 3;
    [Tooltip("Once the waves are past Health From Wave, enemies come with this much more health for every wave beyond it (0.05 with 8 = +5% in wave 9, +60% in wave 20). Bosses are left alone.")]
    public float healthPerWave = 0.05f;
    public int healthFromWave = 8;
    [Tooltip("...and once each of these waves is over, that many more of them: 5, 10, 15 with 1, 2, 2 = 2 at a time up to wave 5, 3 up to wave 10, 5 up to wave 15, 7 after it.")]
    public int[] moreAfterWaves = { 5, 10, 15 };
    public int[] moreEnemies = { 1, 2, 2 };
    [Tooltip("The player gets Heal Amount health back when every this-many-th wave is over (5 = after waves 5, 10, 15, 20). 0 = never.")]
    public int healEveryWaves = 5;
    public float healAmount = 30f;
    private float breakLeft;
    private float waveTimer;
    private int bossesDue;
    private readonly List<PollutionType> bossPool = new List<PollutionType>();
    private float bossRetry;
    private float endingTimer = -1f;

    private EnemySpawner spawner;
    private Transform player;

    /// Set by the cheat screen just before it loads the level of waves: 1 = start at the altar (the waves done),
    /// 2 = start in the void (the hand's fight), 3 = the hand already beaten. Used once, then 0 again.
    public static int CheatStart;

    public static WaveDirector Create(LevelSettings settings)
    {
        if (Instance != null) return Instance;
        var d = settings.gameObject.AddComponent<WaveDirector>();
        d.totalWaves = Mathf.Max(1, settings.waves);
        d.waveSeconds = Mathf.Max(1f, settings.waveSeconds);
        d.bossEvery = settings.bossEveryWaves;
        d.elitesAfterWave = settings.elitesAfterWave;
        d.ambushCount = settings.ambushCount;
        d.ambushTrigger = settings.ambushTriggerDistance;
        d.ambushRing = settings.ambushRing;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // (not while the ending flies over this level: the test switches would put its player in the void again)
        if (!EndingSequence.Active)
        {
            d.StartInVoid = settings.testStartInVoid || settings.testJimDefeated;
            d.FellHand = settings.testJimDefeated;
            d.StartAtAltar = settings.testStartAtAltar && !d.StartInVoid;
        }
#endif
        // Cheat mode (in a build too): the same three starts, asked for once, for the level about to begin.
        int from = CheatStart;
        CheatStart = 0;
        if (from != 0 && !EndingSequence.Active)
        {
            d.StartInVoid = from >= 2;
            d.FellHand = from == 3;
            d.StartAtAltar = from == 1;
        }
        return d;
    }

    private void Awake()
    {
        Instance = this;
        Altar.AnyRepaired += OnAltarRepaired;
    }

    private void OnDestroy()
    {
        Altar.AnyRepaired -= OnAltarRepaired;
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        spawner = FindObjectOfType<EnemySpawner>();
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;

        // Sealed until the waves are over.
        foreach (var altar in FindObjectsOfType<Altar>()) altar.locked = true;

        if (StartInVoid) SkipToVoid();
        else if (StartAtAltar) SkipToAltar();
    }

    /// Testing: the waves count as survived (the altar mission then opens
    /// the altar as usual) and the player is put a few steps south of the
    /// altar, inside the cave.
    private void SkipToAltar()
    {
        Wave = totalWaves;
        LastWaveOver = true;
        WavesCleared = true;

        Altar[] altars = FindObjectsOfType<Altar>();
        if (altars.Length > 0 && player != null)
        {
            Vector3 at = altars[0].transform.position + Vector3.back * Mathf.Max(AmbushReach(altars[0]) + 4f, 18f);
            at.y = player.position.y;
            PlayerMove.Teleport(player, at);
        }
        Debug.Log("Test Start At Altar: waves skipped.");
    }

    /// Testing: the waves, the altar and the cutscene count as done and
    /// the player is put in the void at once.
    private void SkipToVoid()
    {
        VoidScene theVoid = FindObjectOfType<VoidScene>(true);
        if (theVoid == null)
        {
            Debug.LogWarning("Test Start In Void: this scene has no VoidScene - starting the level as usual.");
            StartInVoid = false;
            return;
        }

        Wave = totalWaves;
        LastWaveOver = true;
        WavesCleared = true;
        AmbushSprung = true;
        theVoid.Enter(player);
        EndingDone = true;
        Debug.Log("Test Start In Void: skipped to the hand.");
    }

    private void Update()
    {
        var level = LevelManager.Instance;
        if (level != null && level.Finished) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;   // a level-up panel has the game frozen

        if (!WavesCleared) UpdateWaves(dt);
        else if (AltarOpen && !AmbushSprung) UpdateAmbush();

        if (endingTimer >= 0f)
        {
            endingTimer -= dt;
            if (endingTimer < 0f) EndingDone = true;
        }
    }

    // ---------- waves ----------

    private void UpdateWaves(float dt)
    {
        if (Wave == 0) BeginWave(1);

        var pollution = PollutionManager.Instance;
        bool bossUp = pollution != null && pollution.BossActive;

        if (!LastWaveOver)
        {
            if (breakLeft > 0f)
            {
                // The quiet between two waves: nothing on the field, nothing coming.
                breakLeft -= dt;
                if (breakLeft <= 0f)
                {
                    if (Wave < totalWaves)
                    {
                        if (spawner != null) spawner.ResumeSpawning();
                        BeginWave(Wave + 1);
                    }
                    else LastWaveOver = true;   // (nothing more comes: the altar is next)
                }
            }
            else
            {
                waveTimer -= dt;
                if (waveTimer <= 0f)
                {
                    // A wave with its boss still standing (or still to rise) does not end: it goes on, enemies and all, until the boss is down.
                    if (bossUp || bossesDue > 0) waveTimer = 0f;
                    else EndWave();
                }
            }
        }

        if (bossesDue > 0 && !bossUp)
        {
            bossRetry -= dt;
            if (bossRetry <= 0f)
            {
                PollutionType type = NextBossType();
                if (pollution != null && pollution.SummonBoss(type, false))
                {
                    bossPool.Remove(type);
                    bossesDue--;
                }
                else bossRetry = 1f;
            }
        }

        if (LastWaveOver && bossesDue == 0 && !bossUp) WavesCleared = true;
    }

    /// The wave's time is up: every enemy left on the field is gone on the spot (with its own death effect; nothing
    /// is paid out for it), no more come, and after 'waveBreak' seconds the next wave begins.
    private void EndWave()
    {
        breakLeft = Mathf.Max(0.01f, waveBreak);
        if (spawner != null) spawner.HaltSpawning();
        foreach (var go in EnemyChase.Tagged())
        {
            if (go == null) continue;
            if (go.GetComponent<PollutionSource>() != null || go.GetComponent<HandBoss>() != null) continue;
            var chase = go.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            if (chase.deathVfx != null)
            {
                var vfx = VfxSpawner.Spawn(chase.deathVfx, EnemyChase.AimPoint(go), chase.deathVfx.transform.rotation);
                if (vfx != null) vfx.transform.localScale *= chase.deathVfxScale;
            }
            Destroy(go);
        }
        bool heals = healEveryWaves > 0 && healAmount > 0f && Wave % healEveryWaves == 0;
        if (heals)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            var health = p != null ? p.GetComponent<PlayerHealth>() : null;
            if (health != null) health.Heal(healAmount);
        }
        var pollution = PollutionManager.Instance;
        if (pollution != null && Wave < totalWaves)
            pollution.Announce("WAVE " + Wave + " CLEARED" + (heals ? "  -  +" + Mathf.RoundToInt(healAmount) + " HP" : ""), WaveColor);
    }

    private void BeginWave(int wave)
    {
        AudioManager.Play("WaveStart", 0.8f, 0f);
        Wave = wave;
        waveTimer = waveSeconds;

        bool boss = bossEvery > 0 && wave % bossEvery == 0;
        if (boss) bossesDue++;

        if (wave == elitesAfterWave + 1 && spawner != null) spawner.elitesAlways = true;

        if (spawner != null)
        {
            int atOnce = enemiesAtOnce;
            if (moreAfterWaves != null && moreEnemies != null)
                for (int i = 0; i < moreAfterWaves.Length && i < moreEnemies.Length; i++)
                    if (wave > moreAfterWaves[i]) atOnce += moreEnemies[i];
            spawner.spawnsAtOnce = Mathf.Max(1, atOnce);
            spawner.lateHealth = 1f + Mathf.Max(0f, healthPerWave) * Mathf.Max(0, wave - healthFromWave);
        }

        var pollution = PollutionManager.Instance;
        if (pollution != null && !boss)   // the boss has its own banner
        {
            string text = "WAVE " + wave + " / " + totalWaves;
            if (wave == elitesAfterWave + 1) text += " - ELITES ARE COMING";
            pollution.Announce(text, WaveColor);
        }
    }

    /// A random kind that hasn't come yet; once all four have, they start over.
    private PollutionType NextBossType()
    {
        if (bossPool.Count == 0)
            for (int i = 0; i < PollutionManager.TypeCount; i++) bossPool.Add((PollutionType)i);
        return bossPool[Random.Range(0, bossPool.Count)];
    }

    // ---------- the altar ----------

    /// The waves are over (called by the altar mission as it starts).
    public void OpenAltar()
    {
        if (AltarOpen) return;
        AltarOpen = true;

        if (spawner != null) spawner.HaltSpawning();
        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            pollution.BeginFinale();   // no more bosses, and a full meter no longer ends the run
            if (!StartInVoid) pollution.Announce("THE SOURCE FALLS QUIET - ACTIVATE THE ALTAR IN THE CAVE", AltarColor);
        }

        foreach (var altar in Altar.All) altar.locked = false;
    }

    private void UpdateAmbush()
    {
        if (player == null || spawner == null) return;

        foreach (var altar in Altar.All)
        {
            if (altar.IsRepaired) continue;
            Vector3 d = player.position - altar.transform.position;
            d.y = 0f;
            if (d.magnitude > AmbushReach(altar)) continue;
            SpringAmbush(altar.transform.position);
            return;
        }
    }

    /// How close to 'altar' springs the ambush: 'ambushTrigger', and never less than the altar's own range (its
    /// ring on the ground) - an altar made bigger is not activated from outside the ambush.
    private float AmbushReach(Altar altar)
    {
        return altar != null ? Mathf.Max(ambushTrigger, altar.interactRadius) : ambushTrigger;
    }

    /// 'ambushCount' enemies of every family, all at once - from where the level's enemies always come (the spawner's
    /// distance from the player), not out of the ground at the player's feet.
    private void SpringAmbush(Vector3 center)
    {
        AmbushSprung = true;

        for (int i = 0; i < ambushCount; i++)
            spawner.SpawnOutside((PollutionType)(i % PollutionManager.TypeCount));

        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.Announce("AMBUSH! THE SOURCE GUARDS ITS ALTAR", new Color(1f, 0.35f, 0.45f));
    }

    private void OnAltarRepaired(Altar altar)
    {
        if (!AltarOpen || endingTimer >= 0f || EndingDone) return;

        // The altar's light drives every enemy off: gone, with their own
        // death effect, and nothing paid out.
        foreach (var go in EnemyChase.Tagged())
        {
            var chase = go.GetComponent<EnemyChase>();
            if (chase != null && chase.deathVfx != null)
            {
                var vfx = VfxSpawner.Spawn(chase.deathVfx, EnemyChase.AimPoint(go), Quaternion.identity);
                if (vfx != null) vfx.transform.localScale *= chase.deathVfxScale;
            }
            Destroy(go);
        }

        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.Announce("THE ALTAR'S LIGHT SCATTERS THE SWARM", AltarColor);

        // The story takes it from here (the guide's turn, then the void) when
        // the scene is set up for it; otherwise the level is simply won.
        var story = StoryDirector.Instance;
        if (story != null && story.PlaySourceEnding(altar, () => EndingDone = true))
        {
            endingTimer = float.MaxValue;   // never runs out: the story decides
            return;
        }

        endingTimer = Mathf.Max(0f, endingSeconds);
    }
}
