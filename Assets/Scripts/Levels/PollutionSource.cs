using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A source of pollution the player has to destroy (Level 3 has several,
/// one in each area). It stands still, can be hit by every weapon and
/// skill like an enemy, and keeps sending out enemies of its pollution -
/// faster while the player is near. Destroyed, it is purified: its
/// polluted look gives way to the purified one, that pollution drops, and
/// the level's "Purify the sources" mission counts it.
///
/// Set up: an empty object with this on it, standing on the ground, with
/// its two looks as children (Polluted shown, Purified hidden).
public class PollutionSource : EliteMover
{
    public PollutionType type = PollutionType.Soil;
    public float hp = 500f;
    [Tooltip("How big it is for hits (metres).")]
    public float bodyRadius = 2.5f;
    public float xp = 30f;

    [Header("Looks (children)")]
    public GameObject pollutedLook;
    public GameObject purifiedLook;
    [Tooltip("Played once when it is purified.")]
    public GameObject purifiedVfx;

    [Header("Enemies it sends out")]
    [Tooltip("Seconds between groups while the player is far away.")]
    public float spawnEvery = 7f;
    [Tooltip("Seconds between groups while the player is within Near Distance.")]
    public float nearSpawnEvery = 3.5f;
    public float nearDistance = 28f;
    public int spawnCount = 2;
    [Tooltip("How far from the source they appear.")]
    public float spawnRadius = 6f;
    [Tooltip("Nothing comes out of it while the player is further away than this (metres): it wakes when they come near. 0 = always awake.")]
    public float wakeDistance = 90f;

    /// Is the player near enough for enemies to come out of this one?
    public bool AwakeFor(Vector3 playerAt)
    {
        if (wakeDistance <= 0f) return true;
        Vector3 d = playerAt - transform.position;
        d.y = 0f;
        return d.sqrMagnitude <= wakeDistance * wakeDistance;
    }

    /// Is the player near enough to any source still standing?
    public static bool AnyAwake(Vector3 playerAt)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i] != null && All[i].AwakeFor(playerAt)) return true;
        return false;
    }

    [Header("When purified")]
    [Tooltip("How much its pollution meter drops.")]
    public float pollutionDrop = 10f;
    [Tooltip("Health the player gets back.")]
    public float healAmount = 20f;

    [Header("Its last breath")]
    [Tooltip("When the source is destroyed this many ordinary enemies of its type burst out round it...")]
    public int lastEnemies = 10;
    [Tooltip("...and this many of its type's elites.")]
    public int lastElites = 3;

    [Header("Line round it, in its pollution's colour")]
    [Tooltip("The line's thickness, as a share of the screen's height. 0 = no line.")]
    public float outlineWidth = 0.004f;
    public float outlineBrightness = 1.6f;

    [Header("Health bar")]
    [Tooltip("How high above the source its health bar floats, in metres. It shows while the source is awake.")]
    public float barHeight = 7f;
    public Vector2 barSize = new Vector2(120f, 10f);

    private static Canvas barCanvas;
    private RectTransform barRoot;
    private Image barFill;

    /// Every source still polluted in the scene.
    public static readonly List<PollutionSource> All = new List<PollutionSource>();
    /// How many sources the level started with, and how many are purified.
    public static int Total { get; private set; }
    public static int Purified { get; private set; }

    private EnemyChase chase;
    private EnemySpawner spawner;
    private Vector3 home;
    private float timer;
    private bool awake;

    private void Awake()
    {
        // The first source of a freshly loaded level starts the count again.
        if (All.Count == 0) { Total = 0; Purified = 0; }
        All.Add(this);
        Total++;
    }

    private void OnDestroy()
    {
        All.Remove(this);
        if (barRoot != null) Destroy(barRoot.gameObject);
    }

    // ---------- health bar ----------

    private void BuildBar()
    {
        if (barCanvas == null) barCanvas = HudBuilder.CreateCanvas(null, "SourceBars", 5);
        var root = new GameObject("SourceBar", typeof(RectTransform));
        root.transform.SetParent(barCanvas.transform, false);
        barRoot = (RectTransform)root.transform;
        HudBuilder.Pin(barRoot, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, barSize);

        var back = HudBuilder.CreateImage("Back", barRoot, new Color(0f, 0f, 0f, 0.65f));
        HudBuilder.StretchFraction(back.rectTransform, 0f, 0f, 1f, 1f);
        barFill = HudBuilder.CreateImage("Fill", back.transform, PollutionPalette.ColorOf(type));
        HudBuilder.StretchFraction(barFill.rectTransform, 0.02f, 0.15f, 0.98f, 0.85f);
    }

    private void UpdateBar()
    {
        bool show = chase != null && !EndingSequence.Active && awake;
        Camera cam = Camera.main;
        Vector3 sp = Vector3.zero;
        if (show && cam != null) sp = cam.WorldToScreenPoint(home + Vector3.up * barHeight);
        if (!show || cam == null || sp.z < 0f) { if (barRoot != null) barRoot.gameObject.SetActive(false); return; }

        if (barRoot == null) BuildBar();
        barRoot.gameObject.SetActive(true);
        float scale = barCanvas.scaleFactor > 0f ? barCanvas.scaleFactor : 1f;
        barRoot.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
        barFill.rectTransform.anchorMax = new Vector2(0.02f + 0.96f * Mathf.Clamp01(chase.HpRatio), 0.85f);
    }

    private void Start()
    {
        home = transform.position;
        timer = spawnEvery * 0.5f;
        if (pollutedLook != null) pollutedLook.SetActive(true);
        if (purifiedLook != null) purifiedLook.SetActive(false);
        if (outlineWidth > 0f)
        {
            Color line = PollutionPalette.ColorOf(type) * outlineBrightness; line.a = 1f;
            OutlineHull.Add(pollutedLook != null ? pollutedLook : gameObject, line, outlineWidth);
        }

        // An enemy that never moves or bites: this is what lets every
        // weapon and skill find it and hurt it.
        gameObject.tag = "Enemy";
        chase = gameObject.AddComponent<EnemyChase>();
        chase.maxHp = hp;
        chase.moveSpeed = 0f;
        chase.contactDamage = 0f;
        chase.xpValue = xp;
        chase.bodyRadius = bodyRadius;
        chase.knockbackForce = 0f;
        chase.knockbackDuration = 0f;
        chase.family = type;
        chase.HasFamily = true;
        chase.onKilled += OnPurified;

        // Something for a bullet to touch (bullets hit colliders; everything else goes by distance and Body Radius):
        // a ball of the body's size, a trigger so that nobody bumps into it, its middle at the height shots fly at.
        if (GetComponent<Collider>() == null)
        {
            Vector3 size = transform.lossyScale;
            float widest = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
            var ball = gameObject.AddComponent<SphereCollider>();
            ball.isTrigger = true;
            ball.radius = Mathf.Max(0.5f, bodyRadius) / widest;
            ball.center = Vector3.up * (1f / Mathf.Max(0.0001f, Mathf.Abs(size.y)));
        }
    }

    /// Stands still (EnemyChase asks every frame) and sends out enemies.
    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        if (EndingSequence.Active) return true;   // the ending is flying over: nothing comes out
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        var pollution = PollutionManager.Instance;
        bool bossUp = pollution != null && pollution.BossActive;

        // Asleep while the player is far away (and the first group comes a moment after they arrive, not at once).
        awake = !(wakeDistance > 0f && distance > wakeDistance);
        if (!awake)
        {
            timer = Mathf.Max(timer, spawnEvery * 0.3f);
            return true;
        }

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = distance <= nearDistance ? nearSpawnEvery : spawnEvery;
            if (spawner != null && !bossUp)
                for (int i = 0; i < spawnCount; i++)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    Vector3 at = home + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnRadius;
                    spawner.SpawnAt(type, at);
                }
        }
        return true;
    }

    // Nothing moves it: not a pull, not the crowd.
    private void LateUpdate()
    {
        transform.position = home;
        UpdateBar();
    }

    /// Only the look: the polluted model gives way to the purified one
    /// (the ending; in play a source is purified by destroying it).
    public void ShowPurified()
    {
        if (pollutedLook != null) pollutedLook.SetActive(false);
        if (purifiedLook != null) purifiedLook.SetActive(true);
    }

    private void OnPurified()
    {
        AudioManager.Play("SourcePurified", 1f, 0f);
        Purified++;
        All.Remove(this);
        var level = FindObjectOfType<LevelSettings>();
        if (level != null) LevelSettings.SendMore(level.moreEnemiesPerSource);

        // Its last breath: a crowd of its own kind bursts out of where it stood.
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null && !EndingSequence.Active)
        {
            int all = Mathf.Max(0, lastEnemies) + Mathf.Max(0, lastElites);
            float first = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < all; i++)
            {
                float angle = first + Mathf.PI * 2f * i / Mathf.Max(1, all);
                Vector3 at = home + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Max(1f, spawnRadius);
                bool elite = i < lastElites;
                if (!elite || spawner.SpawnEliteOf(type, at) == null) spawner.SpawnAt(type, at);
            }
        }

        // The object is about to go (it died as an enemy): leave the purified look behind.
        if (purifiedLook != null)
        {
            purifiedLook.transform.SetParent(null, true);
            purifiedLook.SetActive(true);
        }
        if (purifiedVfx != null) VfxSpawner.Spawn(purifiedVfx, home, Quaternion.identity);

        if (healAmount > 0f)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            var health = p != null ? p.GetComponent<PlayerHealth>() : null;
            if (health != null) health.Heal(healAmount);
        }

        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            pollution.Add(type, -pollutionDrop);
            pollution.Announce("SOURCE PURIFIED (" + Purified + "/" + Total + ") - " + type + " pollution -" + pollutionDrop
                               + (healAmount > 0f ? "  -  +" + Mathf.RoundToInt(healAmount) + " HP" : ""),
                               new Color(0.55f, 1f, 0.75f));
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.7f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, nearDistance);
    }
}
