using UnityEngine;

/// An experience gem. It keeps cycling through the four pollution colours
/// (the HUD meter colours: Air, Water, Waste, Soil), lingering a moment on
/// each, and glows, the glow swelling and fading so the gems shimmer -
/// each gem on its own beat, so a pile of them doesn't change in step.
/// When the player comes within their pickup radius it flies to them and
/// gives them its XP.
///
/// Put it on the gem prefab's top object. The model's materials should be
/// URP Lit with Emission switched on and an emission colour that isn't
/// black (Unity switches emission off for black); the script replaces the
/// colour anyway. A white texture takes the colours best. Particle systems
/// under the gem (sparkles) follow the colour too.
public class ExpGem : MonoBehaviour
{
    [Tooltip("XP given when it is picked up.")]
    public float xpValue = 1f;

    [Header("Pickup")]
    [Tooltip("Speed it starts flying at once the player comes within their pickup radius (PlayerXP).")]
    public float flySpeed = 6f;

    [Tooltip("How quickly it speeds up while flying, so it always catches a running player.")]
    public float flyAcceleration = 40f;

    [Header("Colour")]
    [Tooltip("How many colours it moves through per second.")]
    public float colourCycleSpeed = 0.6f;

    [Header("Glow")]
    [Tooltip("Glow strength at its dimmest and brightest. Above 1 lights up the Bloom.")]
    public float glowMin = 0.3f;
    public float glowMax = 3f;

    [Tooltip("How fast the glow swells and fades.")]
    public float glowSpeed = 3f;

    private static readonly PollutionType[] Cycle =
        { PollutionType.Air, PollutionType.Water, PollutionType.Waste, PollutionType.Soil };

    // Collected once it is this close to the player.
    private const float CollectDistance = 0.5f;

    private MeshRenderer[] meshes;
    private ParticleSystem[] sparkles;
    private MaterialPropertyBlock block;
    private float colourOffset;
    private float glowPhase;

    private PlayerXP player;
    private bool flying;
    private float speed;

    /// Called by whatever drops the gem.
    public void Setup(float xp)
    {
        xpValue = xp;
    }

    /// Flies to the player now, however far away (Gem Affinity Lv 5).
    public void Attract()
    {
        if (flying) return;
        flying = true;
        speed = flySpeed;
    }

    private void Start()
    {
        meshes = GetComponentsInChildren<MeshRenderer>();
        sparkles = GetComponentsInChildren<ParticleSystem>();
        block = new MaterialPropertyBlock();
        colourOffset = Random.Range(0f, Cycle.Length);
        glowPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        if (FlyToPlayer()) return;

        Color color = CurrentColour();

        // 0..1 and back; squared so the bright moments are short glints.
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * glowSpeed + glowPhase);
        float glow = Mathf.Lerp(glowMin, glowMax, wave * wave);

        // A property block colours this gem only, without copying materials.
        block.SetColor("_BaseColor", color);
        block.SetColor("_EmissionColor", color * glow);
        foreach (var r in meshes) r.SetPropertyBlock(block);

        foreach (var ps in sparkles)
        {
            var main = ps.main;
            main.startColor = color;
        }
    }

    /// Waits until the player comes within their pickup radius, then flies
    /// to them, faster and faster, and gives them its XP on arrival.
    /// Returns true once collected (the gem is being destroyed).
    private bool FlyToPlayer()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return false;
            player = p.GetComponent<PlayerXP>();
            if (player == null) return false;
        }

        // Along the ground only - the gem keeps its own height.
        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (!flying)
        {
            if (distance > player.PickupRadius) return false;
            flying = true;
            speed = flySpeed;
        }

        speed += flyAcceleration * Time.deltaTime;
        float step = speed * Time.deltaTime;

        if (distance <= Mathf.Max(step, CollectDistance))
        {
            player.AddXp(xpValue * Mathf.Max(0.1f, player.gemXpMultiplier));
            // The Basket: every gem puts a little health in store.
            var health = player.GetComponent<PlayerHealth>();
            if (health != null) health.StoreFromGem();
            AudioManager.Play("GemPickup", 0.45f, 0.15f);
            Destroy(gameObject);
            return true;
        }

        transform.position += toPlayer / distance * step;
        return false;
    }

    /// Where the gem is in its Air -> Water -> Waste -> Soil -> Air loop.
    private Color CurrentColour()
    {
        float t = Mathf.Repeat(Time.time * colourCycleSpeed + colourOffset, Cycle.Length);
        int from = (int)t;
        int to = (from + 1) % Cycle.Length;

        // Smoothstep: rests on each colour, then blends quickly to the next.
        float blend = t - from;
        blend = blend * blend * (3f - 2f * blend);

        return Color.Lerp(PollutionPalette.ColorOf(Cycle[from]), PollutionPalette.ColorOf(Cycle[to]), blend);
    }
}
