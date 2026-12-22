using System.Collections.Generic;
using UnityEngine;

/// Land Mine: every dropEvery seconds a mine is laid at the player's feet,
/// up to maxMines waiting at once. Mines stay until an enemy sets them
/// off, or - once all are laid and the player moves on - until the oldest
/// is taken away to make room for a new one. Damage and blast radius grow with the level; the Lv 5 branches
/// (set by SkillUpgradeUI) change the mines.
public class PlayerMineDropper : MonoBehaviour
{
    public int level;
    public float dropEvery = 2f;
    public int maxMines = 3;
    [Tooltip("With every mine laid, the next one takes the oldest one's place (it is removed without going off). Off: nothing more is laid until one goes off.")]
    public bool replaceOldest = true;
    [Tooltip("A mine is only replaced once the player is this far from the newest one, in metres.")]
    public float replaceDistance = 2f;

    public float baseDamage = 32f;
    public float damagePerLevel = 6f;
    public float baseRadius = 7.5f;
    public float radiusPerLevel = 0.4f;
    [Tooltip("How close (metres from an enemy's body) sets a mine off.")]
    public float triggerRadius = 3f;

    public GameObject explosionVfxPrefab;
    [Tooltip("Nuclear Blast's explosion (the mushroom cloud), built for a blast of Nuclear Vfx Radius and scaled to the real one. Empty: the usual explosion.")]
    public GameObject nuclearVfxPrefab;
    public float nuclearVfxRadius = 21f;
    [Tooltip("The mushroom cloud is drawn this many times bigger than the blast it stands for (the look only: damage and area stay).")]
    public float nuclearVfxScale = 1.3f;
    [Tooltip("Kept on Nuclear Blast's radiation area while it lasts (haze, rising radiation signs), built for the same radius.")]
    public GameObject radiationVfxPrefab;
    [Tooltip("Purifying Mine's explosion (the usual one in greens), same size as the usual one. Empty: the usual explosion.")]
    public GameObject purifyVfxPrefab;
    [Tooltip("The blast radius the explosion effects were built for; they are scaled to the real blast.")]
    public float explosionVfxRadius = 3f;
    public GameObject mineModelPrefab; // falls back to a plain cube if left empty
    public float mineScale = 0.4f;
    [Tooltip("The mine model sits this far above the ground (its lowest point), so it never sinks in.")]
    public float groundLift = 0.05f;
    // Fixes imported models whose own forward/up axes don't line up with
    // Unity's convention - tune in the Inspector, no need to touch code.
    public Vector3 modelRotationOffset;
    [Tooltip("Nuclear Blast's mine model (empty: the usual one) and its size, like Mine Scale (Meshy models import 100x small, hence the big numbers). It is still made twice as big by the branch.")]
    public GameObject nuclearMineModelPrefab;
    public float nuclearMineScale = 200f;
    [Tooltip("Purifying Mine's mine model (empty: the usual one) and its size, like Mine Scale.")]
    public GameObject purifyMineModelPrefab;
    public float purifyMineScale = 100f;

    [Header("Lv 5 marker: a line of light and ripples in the branch's colour")]
    [ColorUsage(false, true)] public Color nuclearColor = new Color(1.9f, 0.22f, 0.16f);
    [ColorUsage(false, true)] public Color modifiedColor = new Color(1.8f, 1.4f, 0.22f);
    [ColorUsage(false, true)] public Color purifyColor = new Color(0.3f, 1.8f, 0.55f);
    [Tooltip("Height and width of the line standing on the mine, in metres (0 = no line).")]
    public float beaconHeight = 3.2f;
    public float beaconWidth = 0.14f;
    [Tooltip("How far out the ripples spread from the mine, in metres (a bigger mine's spread further).")]
    public float rippleReach = 2.2f;
    [Tooltip("How many ripples are on their way at once, and how long each takes to spread out.")]
    public int ripples = 3;
    public float rippleSeconds = 2.4f;
    public float rippleWidth = 0.09f;

    [Header("Lv 5 branch (set by the skill)")]
    public int mineCapChange;               // Nuclear Blast: -2
    public float dropEveryMultiplier = 1f;  // Nuclear Blast: 2 (half as often)
    public float mineSizeMultiplier = 1f;   // Nuclear Blast: 2 (model and trigger area)
    public float blastDamageMultiplier = 1f;
    public float blastRadiusMultiplier = 1f;
    public float radiationSeconds;          // Nuclear Blast: radiation after the blast
    public float stunSeconds;               // Purifying Mine: blasts stun

    // Radiation hurts this share of the blast damage every 0.5 s.
    private const float RadiationShare = 0.2f;
    /// What Nuclear Blast's radiation does every 0.5 s.
    public float RadiationDamage => BlastDamage * RadiationShare;

    private float timer;
    private readonly List<GameObject> mines = new List<GameObject>();

    public int MaxMines => Mathf.Max(1, maxMines + mineCapChange);
    public float BlastDamage => (baseDamage + (level - 1) * damagePerLevel) * blastDamageMultiplier;
    public float BlastRadius => (baseRadius + (level - 1) * radiusPerLevel) * blastRadiusMultiplier * PlayerStats.AreaOf(this);

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = PlayerStats.NextCooldown(this, dropEvery * dropEveryMultiplier * PlayerStats.CooldownOf(this));

        mines.RemoveAll(m => m == null); // set off since

        // Full: as long as the player keeps moving, the oldest mine makes
        // way for a new one. Standing still (still by the newest mine)
        // lays nothing, so mines don't pile up on one spot.
        if (mines.Count >= MaxMines)
        {
            if (!replaceOldest) return;
            Vector3 away = transform.position - mines[mines.Count - 1].transform.position;
            away.y = 0f;
            if (away.magnitude < replaceDistance) return;
            while (mines.Count >= MaxMines)
            {
                Destroy(mines[0]);
                mines.RemoveAt(0);
            }
        }
        DropMine();
    }

    /// Lifts 'go' so the lowest point of its model is at 'groundY' (a model
    /// whose pivot is its middle would otherwise sink half into the ground).
    private static void SitOnGround(GameObject go, float groundY)
    {
        float lowest = float.MaxValue;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            if (r.bounds.extents.sqrMagnitude > 0f) lowest = Mathf.Min(lowest, r.bounds.min.y);
        if (lowest < float.MaxValue) go.transform.position += Vector3.up * (groundY - lowest);
    }

    private void DropMine()
    {
        AudioManager.Play("MineDrop", 0.5f);
        // On the ground at the player's feet, not at their middle.
        LayMine(new Vector3(transform.position.x, PlayerMove.FeetY(transform), transform.position.z), mines);
    }

    // Carpet Bombing (the fusion with Guardian Drone): mines left by drones.
    // They are counted apart from the player's own, so neither crowds the other out.
    private readonly List<GameObject> strayMines = new List<GameObject>();
    [Tooltip("Carpet Bombing: at most this many drone-laid mines lie about at once (the oldest goes).")]
    public int maxStrayMines = 10;

    /// Every mine lying about is taken away, unexploded (the skill has been made into something else).
    public void ClearMines()
    {
        foreach (GameObject m in mines) if (m != null) Destroy(m);
        foreach (GameObject m in strayMines) if (m != null) Destroy(m);
        mines.Clear();
        strayMines.Clear();
    }

    /// Lays one of this skill's mines at 'at' (on the ground there), beside the player's own.
    public void DropMineAt(Vector3 at)
    {
        if (level <= 0) return;
        strayMines.RemoveAll(m => m == null);
        while (strayMines.Count >= Mathf.Max(1, maxStrayMines))
        {
            Destroy(strayMines[0]);
            strayMines.RemoveAt(0);
        }
        LayMine(new Vector3(at.x, PlayerMove.FeetY(transform), at.z), strayMines);
    }

    private void LayMine(Vector3 pos, List<GameObject> into)
    {

        // The branch decides the model: Nuclear Blast and Purifying Mine have their own.
        GameObject model = mineModelPrefab;
        float scale = mineScale;
        if (radiationSeconds > 0f && nuclearMineModelPrefab != null) { model = nuclearMineModelPrefab; scale = nuclearMineScale; }
        else if (stunSeconds > 0f && purifyMineModelPrefab != null) { model = purifyMineModelPrefab; scale = purifyMineScale; }

        GameObject go;
        if (model != null)
        {
            go = Object.Instantiate(model, pos, Quaternion.Euler(modelRotationOffset));
        }
        else
        {
            go = Primitives.Create(PrimitiveType.Cube);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.6f, 0.1f);
        }

        go.name = "Mine";
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * (scale * mineSizeMultiplier);
        SitOnGround(go, pos.y + groundLift);

        // Mine.cs only ever checks distances, never physics collisions, so
        // the model doesn't need a Collider for gameplay to work.
        var mine = go.AddComponent<Mine>();
        mine.damage = BlastDamage;
        mine.explosionRadius = BlastRadius;
        mine.triggerRadius = triggerRadius * mineSizeMultiplier;
        mine.explosionVfxPrefab = explosionVfxPrefab;
        mine.vfxScale = BlastRadius / Mathf.Max(0.01f, explosionVfxRadius);
        if (radiationSeconds > 0f && nuclearVfxPrefab != null && nuclearVfxRadius > 0f)
        {
            mine.explosionVfxPrefab = nuclearVfxPrefab;
            mine.vfxScale = BlastRadius / nuclearVfxRadius * nuclearVfxScale;
        }
        else if (stunSeconds > 0f && purifyVfxPrefab != null)
        {
            mine.explosionVfxPrefab = purifyVfxPrefab;
        }
        mine.radiationVfxPrefab = radiationVfxPrefab;
        mine.radiationVfxRadius = nuclearVfxRadius;
        mine.stunSeconds = stunSeconds;
        mine.radiationSeconds = radiationSeconds;
        mine.radiationDamagePerTick = BlastDamage * RadiationShare;
        into.Add(go);

        // A branch's mines are marked in its colour.
        Color marker = BranchColor;
        if (marker.maxColorComponent <= 0.001f)
            // Before any branch: just the ripples (the Modified Mine's), no line - so a laid mine can be seen for what it is.
            MineBeacon.Create(go, pos, modifiedColor, 0f, 0f,
                              rippleReach * mineSizeMultiplier, ripples, rippleSeconds, rippleWidth * mineSizeMultiplier);
        else
            MineBeacon.Create(go, pos, marker, beaconHeight * Mathf.Sqrt(mineSizeMultiplier), beaconWidth * mineSizeMultiplier,
                              rippleReach * mineSizeMultiplier, ripples, rippleSeconds, rippleWidth * mineSizeMultiplier);
    }

    /// The colour of the branch taken, or black while there is none.
    private Color BranchColor
    {
        get
        {
            if (radiationSeconds > 0f) return nuclearColor;
            if (stunSeconds > 0f) return purifyColor;
            if (blastRadiusMultiplier > 1f) return modifiedColor;
            return Color.black;
        }
    }
}
