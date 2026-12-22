using System.Collections.Generic;
using UnityEngine;

/// Owns the four pollution meters (Air / Water / Waste / Soil, each 0-100).
///
///  - Every meter drifts upward on its own, so standing still never helps.
///  - Picking a Fast skill pushes meters up, a Sustainable skill pushes them
///    down (SkillUpgradeUI -> Apply). Neutral skills leave them alone.
///  - EnemySpawner reads the meters: the higher a meter, the more often its
///    enemy family spawns, the tougher they are and the more often they are
///    elite.
///  - When a meter reaches CriticalLevel (100 in the report) a boss of that
///    pollution type spawns. It swallows every enemy still on the field
///    (adding to its health), a walled arena rises around the player, and
///    regular waves pause. Defeating it lowers the arena and knocks that
///    meter back down (by 50 in the report).
///  - When the level's finale begins (the exit opens, see LevelManager) no
///    new boss is summoned, and one that is still alive loses its arena and
///    simply keeps chasing the player.
///
/// The numbers - start values, how fast each meter rises, the warning /
/// critical levels and the drop for a boss kill - come from the scene's
/// LevelSettings (its PollutionProfile), so every level is tuned in the
/// Inspector. A scene without LevelSettings uses the profile's defaults.
///
/// No scene setup is needed: SystemsBootstrap creates one automatically
/// whenever a scene containing a Player starts (including after a retry).
/// The automatic one is skipped when a scene already has one, so you can put
/// one on an empty GameObject yourself if you ever want it in the Hierarchy.
public class PollutionManager : MonoBehaviour
{
    public static PollutionManager Instance { get; private set; }

    public const int TypeCount = 4;
    public const float MaxValue = 100f;

    /// Past this the HUD starts warning (label turns orange, screen edges
    /// start to pulse red).
    public float WarningLevel { get { return Mathf.Clamp(profile.warningLevel, 0f, MaxValue); } }
    /// At this a boss of that pollution type appears (never above the meter's maximum).
    public float CriticalLevel { get { return Mathf.Clamp(profile.criticalLevel, 1f, MaxValue); } }
    /// How far the meter falls when its boss is defeated.
    public float BossPollutionDrop { get { return Mathf.Max(0f, profile.bossPollutionDrop); } }

    /// Radius of the walled arena that rises around the player for a boss
    /// fight. The camera shows roughly 14 units above/below the player and
    /// 17 to each side, so this keeps the whole box on screen.
    public const float ArenaRadius = 25f;
    /// The boss appears this fraction of the way from the arena's centre
    /// to its wall.
    private const float BossSpawnFraction = 0.8f;

    /// Fired when a meter is moved by an event (skill pick, boss defeat) -
    /// not by the constant background drift. The float is the amount that
    /// was actually applied after clamping to 0-100.
    public event System.Action<PollutionType, float> Changed;

    /// Short message for the HUD banner ("AIR POLLUTION CRITICAL...").
    public event System.Action<string, Color> Announced;

    private readonly float[] values = new float[TypeCount];
    private PollutionProfile profile;
    private bool paused;

    // One sample per second, so a game-over screen can later report the
    // average pollution over the whole run (same idea as the 2D project).
    private float sampleTimer;
    private float sampleSum;
    private int sampleCount;

    private PlayerHealth playerHealth;
    private EnemySpawner spawner;

    private bool bossActive;
    private EnemyChase activeBoss;
    private PollutionType activeBossType;
    private BossArena arena;
    /// Middle of the current (or last) boss arena, on the ground.
    public Vector3 ArenaCenter { get; private set; }
    private float bossRetryTimer;
    private bool finale;

    public int BossKills { get; private set; }
    public bool BossActive { get { return bossActive; } }
    /// True while a boss fight has the field to itself (a fenced fight):
    /// regular enemies hold off. A boss without a fence (the final level's
    /// wave bosses) fights alongside them.
    public bool BossHoldsWaves { get { return bossActive && arena != null; } }
    public EnemyChase ActiveBoss { get { return activeBoss; } }
    public PollutionType ActiveBossType { get { return activeBossType; } }

    public float Get(PollutionType type) { return values[(int)type]; }

    public float Total
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < TypeCount; i++) sum += values[i];
            return sum;
        }
    }

    public float Average { get { return Total / TypeCount; } }

    public float Highest
    {
        get
        {
            float best = 0f;
            for (int i = 0; i < TypeCount; i++) best = Mathf.Max(best, values[i]);
            return best;
        }
    }

    /// Mean pollution over the run so far (falls back to the current average
    /// before the first sample).
    public float RunAverage { get { return sampleCount > 0 ? sampleSum / sampleCount : Average; } }

    // ---------- creation ----------

    /// Creates the manager if the scene doesn't already have one (called by
    /// SystemsBootstrap).
    public static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<PollutionManager>() != null) return;

        new GameObject("PollutionManager").AddComponent<PollutionManager>();
    }

    // ---------- lifecycle ----------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        profile = LevelSettings.FindProfile();
        for (int i = 0; i < TypeCount; i++) values[i] = profile.StartOf((PollutionType)i);

        var hud = gameObject.AddComponent<PollutionHUD>();
        hud.Init(this);
    }

    private void Start()
    {
        playerHealth = FindObjectOfType<PlayerHealth>();
        spawner = FindObjectOfType<EnemySpawner>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (paused) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        // 0 while the level-up panel has the game frozen, so nothing below
        // moves during it.
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = 0; i < TypeCount; i++)
        {
            float drift = profile.DriftOf((PollutionType)i);
            if (drift > 0f) drift *= riseRateMultiplier; // Face Mask
            values[i] = Mathf.Clamp(values[i] + drift * dt, 0f, MaxValue);
        }

        sampleTimer += dt;
        if (sampleTimer >= 1f)
        {
            sampleTimer -= 1f;
            sampleSum += Average;
            sampleCount++;
        }

        UpdateBoss(dt);
    }

    // ---------- changing the meters ----------

    public void Add(PollutionType type, float delta)
    {
        int i = (int)type;
        float before = values[i];
        values[i] = Mathf.Clamp(before + delta, 0f, MaxValue);

        float applied = values[i] - before;
        if (Mathf.Abs(applied) > 0.01f && Changed != null) Changed(type, applied);
    }

    public void Apply(PollutionChange[] changes)
    {
        if (changes == null) return;
        for (int i = 0; i < changes.Length; i++)
            Add(changes[i].type, changes[i].amount);
    }

    /// The Codex practice scene freezes the pollution state while it is open.
    public void SetPaused(bool value)
    {
        paused = value;
    }

    /// Face Mask: pollution creeps up this much slower (0.95 = 5% slower).
    public float riseRateMultiplier = 1f;

    public void Announce(string message, Color color)
    {
        if (Announced != null) Announced(Loc.T(message), color);
    }

    /// The level's finale has begun (LevelManager calls this when the exit
    /// opens): no further bosses are summoned, and a boss that is still alive
    /// loses its arena so the player is free to run - it keeps chasing.
    public void BeginFinale()
    {
        finale = true;

        if (arena != null)
        {
            arena.Close();
            arena = null;
        }
    }

    // ---------- critical -> boss ----------

    /// The final level: a full meter brings a horde of its family (and falls back), instead of ending the run.
    private void Horde(PollutionType type)
    {
        Add(type, -Mathf.Max(1f, profile.hordePollutionDrop));   // (falls at least a little, or the horde would come every frame)
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null)
            for (int n = 0; n < profile.criticalHorde; n++) spawner.SpawnOutside(type);
        Announce(type.ToString().ToUpper() + " POLLUTION CRITICAL - A HORDE IS COMING", PollutionPalette.ColorOf(type));
    }

    private void UpdateBoss(float dt)
    {
        // The final level: a full meter is the end of the run, not a boss.
        if (profile.criticalEndsLevel && !finale)
        {
            for (int i = 0; i < TypeCount; i++)
            {
                if (values[i] < CriticalLevel) continue;
                if (profile.criticalHorde > 0) { Horde((PollutionType)i); continue; }
                string name = ((PollutionType)i).ToString();
                Announce(name.ToUpper() + " POLLUTION CRITICAL - THE SOURCE HAS WON", PollutionPalette.ColorOf((PollutionType)i));
                if (LevelManager.Instance != null) LevelManager.Instance.Fail(name + " pollution reached " + Mathf.RoundToInt(CriticalLevel));
                return;
            }
        }

        if (bossActive)
        {
            // Boss vanished without being killed (destroyed some other way):
            // free the slot so the next critical meter can summon one.
            if (activeBoss == null) EndBossFight();
            return;
        }

        // The level is about to end - nothing new may show up.
        if (finale) return;

        if (bossRetryTimer > 0f)
        {
            bossRetryTimer -= dt;
            return;
        }

        if (profile.criticalEndsLevel) return;   // bosses there come by wave (WaveDirector)

        int worst = -1;
        float worstValue = CriticalLevel;
        for (int i = 0; i < TypeCount; i++)
        {
            if (values[i] >= worstValue)
            {
                worstValue = values[i];
                worst = i;
            }
        }

        if (worst >= 0) TriggerBoss((PollutionType)worst);
    }

    /// A boss of 'type' on request (the final level sends one every few
    /// waves). Without the arena nothing is swallowed and no fence rises:
    /// it simply joins the fight. False when one is already up or it
    /// couldn't be made - ask again later.
    public bool SummonBoss(PollutionType type, bool withArena)
    {
        if (bossActive || finale) return false;
        TriggerBoss(type, withArena);
        return bossActive;
    }

    private void TriggerBoss(PollutionType type, bool withArena = true)
    {
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spawner == null || spawner.player == null)
        {
            // No spawner / player (yet) - look again in a second instead of every frame.
            bossRetryTimer = 1f;
            return;
        }

        // Everything still alive on the field is about to be swallowed.
        List<EnemyChase> swallowed = withArena ? CollectLiveEnemies() : new List<EnemyChase>();
        float swallowedHp = 0f;
        foreach (var enemy in swallowed) swallowedHp += enemy.CurrentHp;

        Vector3 center = spawner.player.position;
        center.y = spawner.GroundY;

        EnemyChase boss = spawner.SpawnBoss(type, ArenaRadius * BossSpawnFraction, swallowedHp, swallowed.Count);
        if (boss == null)
        {
            bossRetryTimer = 1f;
            return;
        }

        foreach (var enemy in swallowed) AbsorbedEnemy.Begin(enemy, boss.transform);

        ArenaCenter = center;
        if (withArena) arena = BossArena.Create(center, ArenaRadius, PollutionPalette.ColorOf(type), spawner.player);

        activeBoss = boss;
        activeBossType = type;
        bossActive = true;
        AudioManager.Play("BossAppear", 1f, 0f);
        AudioManager.PlayMusic("Boss");
        boss.onKilled = OnBossKilled;
        BossIntro.Play(boss.transform, type);

        string what = swallowed.Count == 0
            ? "a boss has appeared!"
            : "boss absorbed " + swallowed.Count + (swallowed.Count == 1 ? " enemy!" : " enemies!");
        Announce(withArena ? type.ToString().ToUpper() + " POLLUTION CRITICAL - " + what
                           : type.ToString().ToUpper() + " BOSS HAS RISEN FROM THE SOURCE!", PollutionPalette.ColorOf(type));
    }

    private static List<EnemyChase> CollectLiveEnemies()
    {
        var found = new List<EnemyChase>();
        foreach (var go in EnemyChase.Tagged())
        {
            var chase = go.GetComponent<EnemyChase>();
            if (go.GetComponent<PollutionSource>() != null) continue;   // a boss doesn't swallow the level's sources
            if (chase != null && !chase.IsDead) found.Add(chase);
        }
        return found;
    }

    /// Clears the fight state and lowers the arena (frees the player).
    private void EndBossFight()
    {
        bossActive = false;
        activeBoss = null;
        if (arena != null)
        {
            arena.Close();
            arena = null;
        }
    }

    private void OnBossKilled()
    {
        AudioManager.Play("BossDie", 1f, 0f);
        AudioManager.SceneMusic();
        PollutionType type = activeBossType;
        if (activeBoss != null && ItemSystem.Instance != null) ItemSystem.Instance.DropAt(activeBoss.transform.position, true);
        EndBossFight();
        BossKills++;

        Add(type, -BossPollutionDrop);
        Announce(type.ToString().ToUpper() + " boss defeated - " + type + " pollution -" + BossPollutionDrop,
                 new Color(0.45f, 0.9f, 0.5f));
    }

}
