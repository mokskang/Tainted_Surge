using UnityEngine;

/// How the level looks when it is badly polluted: each pollution has its
/// own effect around the player, switched on while its meter is at or
/// above 'threshold' (High, 60) and fading out by itself once it drops
/// back under:
///   Air - thick fog; Water - black bubbles rising off the ground and
///   popping; Waste - ash drifting down; Soil - cracks opening in the ground.
///
/// It follows the player; the particles stay where they appeared. A level
/// without one gets the PollutionEffects prefab from Resources at start
/// (SystemsBootstrap), so nothing needs placing in a scene.
public class PollutionAmbience : MonoBehaviour
{
    [Tooltip("An effect shows while its pollution is at least this.")]
    public float threshold = 60f;
    [Tooltip("...and stops once it has dropped this far below (so it doesn't flicker at the line).")]
    public float margin = 2f;

    public ParticleSystem[] air;
    public ParticleSystem[] water;
    [Tooltip("How see-through the water's bubbles are, x what the effect has (1 = as made; lower = fainter, so they don't draw the eye from the fight).")]
    [Range(0f, 1f)] public float waterAlpha = 0.45f;
    public ParticleSystem[] waste;
    public ParticleSystem[] soil;

    private readonly bool[] on = new bool[PollutionManager.TypeCount];
    private Transform player;

    public bool IsOn(PollutionType type) { return on[(int)type]; }

    public static void EnsureExists()
    {
        if (FindObjectOfType<PollutionAmbience>() != null) return;
        var prefab = Resources.Load<GameObject>("PollutionEffects");
        if (prefab != null) Instantiate(prefab).name = "PollutionEffects";
    }

    private void Start()
    {
        // Drawn before every other see-through thing, so that what has to show through the fog (a boss's warnings,
        // its arena's fence) can be drawn right after it and still under the fight's own effects.
        foreach (ParticleSystemRenderer rend in GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (rend.sharedMaterial != null) rend.material.renderQueue = BossFx.AmbienceQueue;
            if (rend.trailMaterial != null) rend.trailMaterial = new Material(rend.trailMaterial) { renderQueue = BossFx.AmbienceQueue };
        }

        // The bubbles, fainter than they were made.
        if (water != null && waterAlpha < 1f)
            foreach (ParticleSystem bubbles in water)
            {
                if (bubbles == null) continue;
                foreach (ParticleSystem part in bubbles.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = part.main;
                    ParticleSystem.MinMaxGradient c = main.startColor;
                    Color a = c.colorMin, b = c.colorMax, one = c.color;
                    a.a *= waterAlpha; b.a *= waterAlpha; one.a *= waterAlpha;
                    switch (c.mode)
                    {
                        case ParticleSystemGradientMode.Color: main.startColor = one; break;
                        case ParticleSystemGradientMode.TwoColors: main.startColor = new ParticleSystem.MinMaxGradient(a, b); break;
                        default:
                            // (a gradient: dimmed through the renderer's own tint where the material has one)
                            var rend = part.GetComponent<ParticleSystemRenderer>();
                            if (rend != null && rend.sharedMaterial != null)
                            {
                                Material m = rend.material;
                                foreach (string tint in new[] { "_BaseColor", "_Color", "_TintColor" })
                                    if (m.HasProperty(tint)) { Color dimmed = m.GetColor(tint); dimmed.a *= waterAlpha; m.SetColor(tint, dimmed); }
                            }
                            break;
                    }
                }
            }

        // Nothing shows until its meter says so.
        foreach (PollutionType t in System.Enum.GetValues(typeof(PollutionType))) Set(t, false, true);
    }

    private void Update()
    {
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null)
        {
            Vector3 at = player.position;
            at.y = PlayerMove.FeetY(player);
            transform.position = at;
        }

        var pm = PollutionManager.Instance;
        if (pm == null) return;
        foreach (PollutionType t in System.Enum.GetValues(typeof(PollutionType)))
        {
            float v = pm.Get(t);
            bool now = on[(int)t] ? v >= threshold - margin : v >= threshold;
            if (now != on[(int)t]) Set(t, now, false);
        }
    }

    private ParticleSystem[] Of(PollutionType t)
    {
        switch (t)
        {
            case PollutionType.Air: return air;
            case PollutionType.Water: return water;
            case PollutionType.Waste: return waste;
            default: return soil;
        }
    }

    private void Set(PollutionType t, bool show, bool force)
    {
        on[(int)t] = show;
        var systems = Of(t);
        if (systems == null) return;
        foreach (var ps in systems)
        {
            if (ps == null) continue;
            if (show) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // what is already out fades by itself
        }
    }
}
