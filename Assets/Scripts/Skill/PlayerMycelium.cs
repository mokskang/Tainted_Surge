using System.Collections.Generic;
using UnityEngine;

/// Mycelium Network: a web of fungus spreads on the ground around the
/// player and moves with them. Every tickInterval it hurts and slows every
/// enemy on it. Each level adds damagePerLevel and radiusPerLevel. The Lv 5
/// branches (set by SkillUpgradeUI) make it bigger, root enemies, or heal.
public class PlayerMycelium : MonoBehaviour
{
    public int level;
    public float baseRadius = 2.6f;
    public float radiusPerLevel = 0.3f;
    public float baseDamage = 1f;
    public float damagePerLevel = 1f;
    public float tickInterval = 0.25f;
    [Tooltip("Enemies on the web move at this share of their speed.")]
    public float slowMultiplier = 0.55f;

    [Tooltip("Ground quad of the web; plain brown when empty.")]
    public Material zoneMaterial;
    [Tooltip("Looping effect kept on the web (e.g. spores), scaled with its radius.")]
    public GameObject vfxPrefab;

    [Header("Web animation (on the ground quad)")]
    [Tooltip("Played once, in order, when the web appears; it then rests on the last one. Sprites: separate images, or cells sliced from one sheet (slice by grid so every frame is the same size).")]
    public Sprite[] growFrames;
    [Tooltip("The wobble after growing: last growth frame -> these -> back again, over and over.")]
    public Sprite[] idleFrames;
    public float growFps = 12f;
    public float idleFps = 6f;

    [Header("Lv 5 branch (set by the skill)")]
    // Spore Empire: a bigger, stronger web.
    public float radiusMultiplier = 1f;
    public float damageMultiplier = 1f;
    // Dense Mycelium: an enemy hit this many times by the web is rooted
    // for rootSeconds (0 = off).
    public int hitsPerRoot;
    public float rootSeconds = 1f;
    // Decomposition: each enemy the web kills heals the player this much.
    public float healPerKill;

    private readonly Dictionary<EnemyChase, int> hitCounts = new Dictionary<EnemyChase, int>();
    private GameObject web;
    private Transform ground;
    private Material webMaterial;
    private Mesh webMesh;
    private Vector2[] fullUVs;
    private bool growing;
    private float animTime;
    private Sprite shownFrame;
    private Transform vfx;
    private PlayerHealth health;
    private float tickTimer;

    public float Radius => (baseRadius + (level - 1) * radiusPerLevel) * radiusMultiplier * PlayerStats.AreaOf(this);
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0)
        {
            if (web != null) web.SetActive(false);
            return;
        }

        if (web == null) BuildWeb();
        if (!web.activeSelf)
        {
            web.SetActive(true);
            StartGrowing();
        }
        AnimateWeb(Time.deltaTime);

        // Lie on the ground under the player, sized to the current radius.
        Vector3 feet = transform.position;
        feet.y = PlayerMove.FeetY(transform) + 0.02f;
        web.transform.position = feet;
        float r = Radius;
        ground.localScale = Vector3.one * (r * 2f);
        if (vfx != null) vfx.localScale = Vector3.one * (r / baseRadius);

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        Tick(r);
    }

    private void Tick(float r)
    {
        foreach (var e in EnemyChase.Tagged())
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;

            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude - chase.bodyRadius > r) continue;

            chase.TakeDamage(Damage, false);
            if (chase.IsDead)
            {
                hitCounts.Remove(chase);
                if (healPerKill > 0f)
                {
                    if (health == null) health = GetComponent<PlayerHealth>();
                    if (health != null) health.Heal(healPerKill);
                }
                continue;
            }

            // Slightly longer than the tick so the slow doesn't lapse for a
            // frame between ticks while it stays on the web.
            chase.ApplySlow(slowMultiplier, tickInterval + 0.1f);

            if (hitsPerRoot > 0)
            {
                hitCounts.TryGetValue(chase, out int hits);
                hits++;
                if (hits >= hitsPerRoot) { chase.Stun(rootSeconds); hits = 0; }
                hitCounts[chase] = hits;
            }
        }
    }

    /// Growth plays from the first frame again (the web just appeared).
    private void StartGrowing()
    {
        animTime = 0f;
        growing = growFrames != null && growFrames.Length > 0;
    }

    /// Growth frames once, then the idle wobble going back and forth:
    /// with growth ending on frame 11 and idle frames 12-14 that is
    /// 11, 12, 13, 14, 13, 12, 11, 12...
    private void AnimateWeb(float dt)
    {
        // Pick the frame for the time so far, then move the clock on, so
        // the very first frame is shown too.
        float t = animTime;
        animTime += dt;
        int grown = growFrames != null ? growFrames.Length : 0;
        int idle = idleFrames != null ? idleFrames.Length : 0;

        if (growing)
        {
            int i = Mathf.FloorToInt(t * growFps);
            if (i < grown) { ShowFrame(growFrames[i]); return; }
            growing = false;
            t = 0f;
            animTime = dt;
        }

        // The wobble's frames: the last growth frame (if any), then the idle ones.
        int count = (grown > 0 ? 1 : 0) + idle;
        if (count == 0) return;
        int k = 0;
        if (count > 1)
        {
            int cycle = 2 * (count - 1);
            int step = Mathf.FloorToInt(t * idleFps) % cycle;
            k = step < count ? step : cycle - step;
        }
        if (grown > 0) ShowFrame(k == 0 ? growFrames[grown - 1] : idleFrames[k - 1]);
        else ShowFrame(idleFrames[k]);
    }

    /// Shows one sprite on the web: its image, cropped to the sprite's own
    /// cell when it comes from a sheet. The crop moves the quad's UVs rather
    /// than the texture's tiling/offset, which URP's particle shaders ignore.
    private void ShowFrame(Sprite frame)
    {
        if (frame == null || frame == shownFrame || webMaterial == null) return;
        shownFrame = frame;

        Texture2D tex = frame.texture;
        webMaterial.SetTexture(webMaterial.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex", tex); // URP shaders use _BaseMap
        if (webMesh == null || fullUVs == null) return;

        Rect cell = frame.rect;
        float sx = cell.width / tex.width, sy = cell.height / tex.height;
        float ox = cell.x / tex.width, oy = cell.y / tex.height;
        var uv = new Vector2[fullUVs.Length];
        for (int i = 0; i < uv.Length; i++)
            uv[i] = new Vector2(ox + fullUVs[i].x * sx, oy + fullUVs[i].y * sy);
        webMesh.uv = uv;
    }

    private void BuildWeb()
    {
        web = new GameObject("MyceliumWeb");

        GameObject quad = Primitives.Create(PrimitiveType.Quad);
        quad.name = "Ground";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(web.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var rend = quad.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.5f, 0.35f, 0.2f);
        if (rend != null) webMaterial = rend.material; // this web's own copy, so frames don't touch the asset
        var filter = quad.GetComponent<MeshFilter>();
        if (filter != null)
        {
            webMesh = filter.mesh; // likewise its own copy of the quad
            fullUVs = webMesh.uv;
        }
        ground = quad.transform;
        web.SetActive(false); // shown (and grown) by Update

        if (vfxPrefab != null)
            vfx = Instantiate(vfxPrefab, web.transform.position, Quaternion.identity, web.transform).transform;
    }

    private void OnDisable()
    {
        if (web != null) web.SetActive(false);
    }

    private void OnDestroy()
    {
        if (web != null) Destroy(web);
    }
}
