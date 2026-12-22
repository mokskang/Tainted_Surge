using UnityEngine;
using UnityEngine.SceneManagement;

public enum LevelState { Playing, Won, Lost }

/// Runs the current level: works through its missions in order, wins when the
/// last one is done, loses when the player dies, freezes the game at either
/// and offers the way on (R to retry / replay, Enter for the next level).
///
/// What the level is comes from the scene itself (see LevelSettings and
/// LevelExit), so there is nothing to edit here to make or tune a level:
///
///   1. Survive N seconds.
///   2. Reach the exit - only if the scene has a LevelExit (Level 1's manhole).
///
/// When the survive time is up the level moves on to its finale (see
/// BeginFinale): regular waves stop, a boss that is still alive loses its
/// arena and keeps chasing, and the exit opens.
///
/// Like PollutionManager it needs no scene setup: SystemsBootstrap creates
/// one in every scene that has a Player, including after a retry.
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    private static readonly Color ExitBanner = new Color(0.55f, 0.95f, 0.60f);

    // ---------- what this level is ----------

    /// The level this scene defines.
    public LevelDefinition Level { get; private set; }

    /// The scene's exit (the manhole), or null when it has none.
    public LevelExit Exit { get; private set; }

    /// True when Enter on the win screen can load another scene (the next
    /// scene is named in LevelSettings and is in Build Settings).
    public bool HasNextLevel { get; private set; }

    // ---------- state of this run ----------

    public LevelState State { get; private set; }
    public bool Finished { get { return State != LevelState.Playing; } }

    /// The mission the player is working on; equals the number of missions
    /// once they are all done.
    public int ActiveObjectiveIndex { get; private set; }

    /// True once the survive time is up and the exit has opened.
    public bool FinaleStarted { get; private set; }

    public int Kills { get; private set; }

    /// Frozen at the moment the level ended (what the result screen shows).
    public LevelStats FinalStats { get; private set; }

    /// The mission that was active when the level ended.
    public int FinalObjectiveIndex { get; private set; }

    /// Pollution meters at the moment the level ended, in PollutionType order.
    public float[] FinalPollution { get { return finalPollution; } }

    /// Why the level was lost when it wasn't the player's death (the final
    /// level: a pollution meter filled up); empty otherwise.
    public string LossReason { get; private set; } = "";

    /// Fired once when the level is won or lost.
    public event System.Action<LevelState> Ended;

    public LevelStats CurrentStats
    {
        get
        {
            var pollution = PollutionManager.Instance;
            return new LevelStats
            {
                // The spawner's RunTime is the clock the on-screen timer
                // already shows, so "5:00" on the timer is the finish line.
                time = spawner != null ? spawner.RunTime : 0f,
                kills = Kills,
                bossesDefeated = pollution != null ? pollution.BossKills : 0,
                playerLevel = playerXp != null ? playerXp.level : 1,
                averagePollution = pollution != null ? pollution.RunAverage : 0f,
                exitOpen = Exit != null && Exit.IsOpen,
                exitReached = exitReached,
                exitDistance = DistanceToExit(),
                exitStartDistance = exitStartDistance,
            };
        }
    }

    private readonly float[] finalPollution = new float[PollutionManager.TypeCount];

    private EnemySpawner spawner;
    private PlayerHealth playerHealth;
    private PlayerXP playerXp;
    private Transform playerTransform;

    private bool exitReached;
    private float exitStartDistance;

    // ---------- creation ----------

    /// Creates the manager if the scene doesn't already have one (called by
    /// SystemsBootstrap).
    public static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<LevelManager>() != null) return;

        new GameObject("LevelManager").AddComponent<LevelManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // A retry reloads the scene while the game is frozen at 0.
        Time.timeScale = 1f;

        Exit = FindObjectOfType<LevelExit>();
        var settings = FindObjectOfType<LevelSettings>();
        // A level whose way out only appears once it is survived: it waits, unseen, to be put down then.
        if (Exit == null && settings != null && settings.exitAppears && settings.waves <= 0) Exit = LevelExit.CreateWaiting(settings);
        Level = LevelSettings.BuildDefinition(settings, Exit);
        HasNextLevel = CheckNextScene();

        EnemyChase.Killed += OnEnemyKilled;

        var hud = gameObject.AddComponent<LevelHUD>();
        hud.Init(this);
    }

    private void Start()
    {
        spawner = FindObjectOfType<EnemySpawner>();
        playerHealth = FindObjectOfType<PlayerHealth>();
        playerXp = FindObjectOfType<PlayerXP>();
        if (playerHealth != null) playerTransform = playerHealth.transform;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Testing (LevelSettings' Test Survive Almost Over): straight to the end of the survive time.
        var settings = FindObjectOfType<LevelSettings>();
        if (settings != null && settings.testSurviveAlmostOver && spawner != null) spawner.SkipTo(settings.surviveSeconds - 2f);
#endif
    }

    private void OnDestroy()
    {
        EnemyChase.Killed -= OnEnemyKilled;
        if (Instance == this) Instance = null;
    }

    private void OnEnemyKilled(EnemyChase enemy)
    {
        if (State == LevelState.Playing) Kills++;
    }

    /// Tells the designer (once, in the Console) when the next level has been
    /// named but can't be loaded - the usual cause is a scene missing from
    /// File > Build Settings.
    private bool CheckNextScene()
    {
        if (!Level.HasNextScene) return false;

        if (Application.CanStreamedLevelBeLoaded(Level.nextSceneName)) return true;

        Debug.LogWarning("Level '" + Level.name + "': next scene '" + Level.nextSceneName
                       + "' can't be loaded - add it in File > Build Settings (Add Open Scenes).");
        return false;
    }

    // ---------- per-frame ----------

    private void Update()
    {
        if (State != LevelState.Playing)
        {
            HandleResultInput();
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            // (Killed by JIM the result screen comes up as usual - it is choosing to retry or to leave that he answers: FourthWall.)
            Finish(LevelState.Lost);
            return;
        }

        // A level-up panel has the game frozen: judge nothing until it closes.
        if (Time.timeScale <= 0f) return;

        AdvanceMissions();
    }

    /// Moves on to the next mission whenever the active one is complete -
    /// activating it first - and wins once there are none left.
    private void AdvanceMissions()
    {
        LevelObjective[] missions = Level.objectives;

        while (ActiveObjectiveIndex < missions.Length
               && missions[ActiveObjectiveIndex].IsComplete(CurrentStats))
        {
            ActiveObjectiveIndex++;
            if (ActiveObjectiveIndex < missions.Length)
                missions[ActiveObjectiveIndex].OnActivated(this);
        }

        if (ActiveObjectiveIndex >= missions.Length) Finish(LevelState.Won);
    }

    /// The time to show for 'seconds' on the level's clock: in a level to survive it stops at the time that had to
    /// be survived (what comes after - the way out - is not more of it).
    public float ClockTime(float seconds)
    {
        if (Level != null && Level.objectives != null)
            foreach (LevelObjective mission in Level.objectives)
            {
                var survive = mission as SurviveObjective;
                if (survive != null) return Mathf.Min(seconds, survive.Seconds);
            }
        return seconds;
    }

    // ---------- finale ----------

    /// The survive time is up: regular waves stop, a living boss loses its
    /// arena (and keeps chasing), and the exit opens. Called by the exit
    /// mission when it is activated.
    public void BeginFinale()
    {
        if (FinaleStarted) return;
        FinaleStarted = true;

        if (spawner != null) spawner.HaltSpawning();

        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.BeginFinale();

        if (Exit != null)
        {
            Exit.Open();
            exitStartDistance = Mathf.Max(1f, DistanceToExit());
        }

        if (pollution != null)
        {
            string label = Exit != null ? Exit.label : "exit";
            pollution.Announce("THE " + label.ToUpper() + " IS OPEN - GET THERE!", ExitBanner);
        }
    }

    /// Called by the exit once the player has dropped through it.
    public void ExitReached()
    {
        exitReached = true;
    }

    /// Ground distance from the player to the exit; -1 when there is none.
    public float DistanceToExit()
    {
        if (Exit == null || playerTransform == null) return -1f;

        Vector3 a = playerTransform.position;
        Vector3 b = Exit.transform.position;
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------- ending ----------

    /// Loses the level on the spot for a reason other than the player's
    /// death; the result screen shows 'reason'.
    public void Fail(string reason)
    {
        if (State != LevelState.Playing) return;
        LossReason = reason ?? "";
        Finish(LevelState.Lost);
    }


    /// Cheat mode: the level is won on the spot.
    public void CheatWin()
    {
        if (State == LevelState.Playing) Finish(LevelState.Won);
    }

    private void Finish(LevelState result)
    {
        FinalStats = CurrentStats;
        FinalObjectiveIndex = ActiveObjectiveIndex;

        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            for (int i = 0; i < PollutionManager.TypeCount; i++)
                finalPollution[i] = pollution.Get((PollutionType)i);
        }

        State = result;
        AudioManager.StopLoop("Rain", 0.5f);
        AudioManager.Play(result == LevelState.Won ? "Win" : "Lose", 1f, 0f);
        Time.timeScale = 0f;

        if (Ended != null) Ended(result);
    }

    private void HandleResultInput()
    {
        // Won or lost: M goes back to the main menu (when the game has one).
        if (Input.GetKeyDown(KeyCode.M) && MainMenu.Available)
        {
            if (FourthWall.TakeOverLeave()) return;   // JIM's fight: he throws the player out himself
            MainMenu.Load();
            return;
        }

        // After a death PlayerHealth already listens for R, so that case
        // isn't handled here (otherwise it would reload twice).
        if (State != LevelState.Won)
        {
            bool dead = playerHealth != null && playerHealth.IsDead;
            if (!dead && Input.GetKeyDown(KeyCode.R))
            {
                if (FourthWall.TakeOverRestart()) return;
                Time.timeScale = 1f;
                LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            Time.timeScale = 1f;
            LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex);
            return;
        }

        if (HasNextLevel && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            Time.timeScale = 1f;
            LoadingScreen.Load(Level.nextSceneName);
        }
    }
}
