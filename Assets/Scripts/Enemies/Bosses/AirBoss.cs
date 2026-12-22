using System.Collections.Generic;
using UnityEngine;

/// Air boss.
///  1. Acid rings: three half circles of fog round the middle of the arena, each a different size and
///     each open on a different side, drawn out along their curve. Touching fog hurts. Between and
///     through them there is room to move. They stay until the toxic volleys that follow are over.
///  2. Toxic volleys: three volleys of three shots at the player, 1.5 s
///     apart, each volley 50% faster than the last, with a quick-fading trail.
public class AirBoss : BossBehaviour
{
    [Header("1. Acid rings")]
    [Tooltip("Seconds the half circles take to draw themselves out.")]
    public float spiralGrowSeconds = 2.5f;
    [Tooltip("How big each half circle is, as a share of the arena's radius (as many half circles as numbers here).")]
    public float[] ringSizes = { 0.32f, 0.58f, 0.84f };
    [Tooltip("How much of a full circle each one is (0.5 = half).")]
    [Range(0.2f, 0.9f)] public float ringArc = 0.5f;
    public float puffRadius = 1.2f;
    [Tooltip("Damage per touch (twice a second), x its touch damage.")]
    public float fogDamageMult = 0.5f;

    [Header("2. Toxic volleys")]
    public int volleys = 3;
    public float volleyEvery = 1.5f;
    public int shotsPerVolley = 3;
    [Tooltip("Shots added with every volley after the first (3, 4, 5).")]
    public int shotsMorePerVolley = 1;
    public float fanAngle = 16f;
    public float shotSpeed = 8f;
    public float speedUpPerVolley = 1.5f;
    public float shotDamageMult = 0.8f;

    [Header("Haze (how the two attacks look)")]
    [Tooltip("The spiral's fog: thin, so the lanes between its arms and what stands in it can still be seen.")]
    public Color fogColorA = new Color(0.42f, 0.66f, 0.06f, 0.8f);
    public Color fogColorB = new Color(0.62f, 0.5f, 0.08f, 0.7f);
    [Tooltip("The shots: thicker and brighter than the fog - they are what has to be dodged.")]
    public Color shotColorA = new Color(0.6f, 1f, 0.1f, 0.9f);
    public Color shotColorB = new Color(0.95f, 0.9f, 0.2f, 0.8f);

    private HazeField fog;
    private Vector3 origin;
    private float baseAngle;
    private int placed, fired;
    private readonly List<List<Vector3>> rings = new List<List<Vector3>>();   // every puff of each half circle, in the order it is drawn
    private readonly List<int> ringPlaced = new List<int>();
    private float fogSeconds;

    protected override void Begin(int act)
    {
        if (act == 1)
        {
            origin = OnGround(ArenaCenter);          // they lie round the middle of the arena
            baseAngle = Random.Range(0f, 360f);
            fog = null;   // (what a turn before this one left fades out by itself)
            rings.Clear();
            ringPlaced.Clear();
            float step = puffRadius * 1.5f;
            for (int i = 0; i < ringSizes.Length; i++)
            {
                // Each opens a third of a turn on from the one inside it, so their gaps never line up.
                float radius = ArenaRadius * Mathf.Clamp(ringSizes[i], 0.1f, 0.95f);
                float start = baseAngle + 360f * i / ringSizes.Length;
                float sweep = 360f * ringArc;
                int count = Mathf.Max(2, Mathf.CeilToInt(Mathf.Deg2Rad * sweep * radius / step));
                var points = new List<Vector3>();
                for (int p = 0; p <= count; p++)
                    points.Add(origin + Turn(Vector3.forward, start + sweep * p / count) * radius);
                rings.Add(points);
                ringPlaced.Add(0);
            }
            // They last through the chase after this and the volleys after that.
            fogSeconds = spiralGrowSeconds + restTime + (volleys - 1) * volleyEvery + 1.4f;
        }
        else fired = 0;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        if (act == 1)
        {
            float drawn = Mathf.Clamp01(t / spiralGrowSeconds);
            for (int r = 0; r < rings.Count; r++)
            {
                int due = Mathf.Min(rings[r].Count, Mathf.CeilToInt(rings[r].Count * drawn));
                for (; ringPlaced[r] < due; ringPlaced[r]++)
                {
                    Vector3 at = rings[r][ringPlaced[r]];
                    if (Vector3.Distance(Flat(at), Flat(ArenaCenter)) > ArenaRadius) continue;   // nothing outside the fence
                    float life = Mathf.Max(0.5f, fogSeconds - t);
                    // What hurts is a zone as before; what is seen is haze lying over it (the zone's own solid disc is hidden).
                    BossZone zone = BossZone.Create(at, puffRadius, life, Color.Lerp(color, new Color(0.6f, 0.9f, 0.2f), 0.5f), Damage * fogDamageMult, 1f, "AcidFog", 1.2f);
                    var solid = zone.GetComponent<Renderer>();
                    if (solid != null) solid.enabled = false;
                    if (fog == null)
                    {
                        fog = HazeField.Create("AcidSpiralHaze", fogColorA, fogColorB);
                        // Thick and low, so where it lies reads as a shape on the ground.
                        fog.puffsPerSpot = 4.5f;
                        fog.height = new Vector2(0.3f, 1.1f);
                        fog.puffSize = new Vector2(2f, 2.7f);
                    }
                    fog.Add(at, puffRadius, life);
                }
            }
            // It stands still while they are drawn, then goes back to chasing; the fog stays behind.
            return t >= spiralGrowSeconds;
        }

        self.TurnToward(toPlayer);
        if (fired < volleys && t >= fired * volleyEvery + 0.4f)
        {
            Vector3 aim = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
            float speed = shotSpeed * Mathf.Pow(speedUpPerVolley, fired);
            int shots = shotsPerVolley + shotsMorePerVolley * fired;
            for (int i = 0; i < shots; i++)
            {
                float off = shots > 1 ? (i - (shots - 1) * 0.5f) * fanAngle : 0f;
                // A knot of thick haze (it leaves its own wisp behind, so the shot's usual trail of puffs is off).
                BossShot shot = BossShot.Fire(OnGround(transform.position) + Vector3.up * 0.8f, Turn(aim, off), speed, 0.45f, Damage * shotDamageMult, ArenaRadius * 2.2f, color, 0f, "ToxicShot");
                HazeBall.Attach(shot.gameObject, 0.75f, shotColorA, shotColorB);
            }
            fired++;
        }
        return fired >= volleys && t >= (volleys - 1) * volleyEvery + 0.9f;
    }
}
