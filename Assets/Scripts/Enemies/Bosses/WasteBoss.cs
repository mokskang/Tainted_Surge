using UnityEngine;

/// Waste boss.
///  1. Trash heaps: four heaps lobbed at the player, one every 0.5 s. A heap
///     hurts where it lands and then stays as an obstacle for 6 s.
///  2. Scrap burst: fast scrap flies out in 8 directions.
public class WasteBoss : BossBehaviour
{
    [Header("1. Trash heaps")]
    public int heaps = 4;
    public float heapEvery = 0.5f;
    public float heapFlight = 0.9f;
    [Tooltip("How wide the landing's warning and its hit are, in metres - about the heap model's own half width.")]
    public float heapRadius = 2.9f;
    public float heapDamageMult = 1.2f;
    public float heapSeconds = 6f;
    [Tooltip("The thrown ball's size, x the size it has in its prefab.")]
    public float ballSize = 1f;

    [Header("2. Scrap burst")]
    public int directions = 8;
    public float scrapSpeed = 23f;
    [Tooltip("The scrap's size: the mud ball's model, x this of the size it has in its prefab.")]
    public float scrapSize = 0.45f;
    public float scrapDamageMult = 0.8f;
    [Tooltip("Seconds it gathers itself before the burst.")]
    public float burstWindUp = 0.6f;

    private int thrown;
    private bool burst;

    [Header("Trait: shedding")]
    [Tooltip("Each time it has lost this share of its health, scrap flies off it.")]
    [Range(0.02f, 0.5f)] public float shedEvery = 0.1f;
    public int shedPieces = 8;
    private int sheds;

    protected override void Always()
    {
        if (self == null || self.CurrentHp <= 0f) return;
        if (self.HpRatio > 1f - shedEvery * (sheds + 1)) return;
        sheds++;
        WasteShards.Burst(OnGround(transform.position) + Vector3.up * 0.8f, shedPieces, scrapSpeed, 0.4f, Damage * scrapDamageMult, ArenaRadius * 2.2f, Color.Lerp(color, Color.gray, 0.4f), scrapSize);
    }

    protected override void Begin(int act)
    {
        thrown = 0;
        burst = false;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        self.TurnToward(toPlayer);
        if (act == 1)
        {
            if (thrown < heaps && t >= thrown * heapEvery + 0.3f && player != null)
            {
                Vector3 to = OnGround(player.position);
                GameObject warn = BossFx.Disc(to, heapRadius, BossFx.WarningRed, "HeapWarning");
                Destroy(warn, heapFlight);
                // What is thrown is the ball of mud (Resources/Boss/BossMudBall), tumbling; a plain blob without it.
                GameObject ball = Resources.Load<GameObject>("Boss/BossMudBall");
                SludgeBlob blob = SludgeBlob.Launch(OnGround(transform.position) + Vector3.up * 1.5f, to, heapFlight, 4f, heapRadius, Damage * heapDamageMult, ball, color, null);
                if (ball != null)
                {
                    blob.transform.localScale = ball.transform.localScale * ballSize;
                    blob.gameObject.AddComponent<Tumble>();
                }
                else blob.transform.localScale = Vector3.one * 1.4f;
                // The heap keeps the size it has in its prefab; the warning and the hit are as wide as it is (heapRadius).
                blob.onLand = at => TrashHeap.Create(at, ball != null ? 0f : heapRadius * 0.8f, heapSeconds, color);
                thrown++;
            }
            return thrown >= heaps && t >= (heaps - 1) * heapEvery + 0.8f;
        }

        if (!burst && t >= burstWindUp)
        {
            burst = true;
            WasteShards.Burst(OnGround(transform.position) + Vector3.up * 0.8f, directions, scrapSpeed, 0.4f, Damage * scrapDamageMult, ArenaRadius * 2.2f, Color.Lerp(color, Color.gray, 0.4f), scrapSize);
        }
        return t >= burstWindUp + 0.5f;
    }
}

/// A heap of trash left on the ground: a solid obstacle the player has to
/// walk round. Sinks away after its time.
public class TrashHeap : MonoBehaviour
{
    private float life, age;
    private Vector3 full;
    private bool model;
    private float restY;

    public static TrashHeap Create(Vector3 at, float radius, float life, Color color)
    {
        GameObject go;
        GameObject cluster = Resources.Load<GameObject>("Boss/BossMudCluster");
        if (cluster != null)
        {
            // The heap's own model (its collider is the one set on its prefab: it blocks the player), turned at
            // random, sized so that it covers the circle it landed on, standing on the ground.
            go = Instantiate(cluster, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * cluster.transform.rotation);
            float wide = 0f, low = at.y;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                wide = Mathf.Max(wide, Mathf.Max(r.bounds.extents.x, r.bounds.extents.z));
                low = any ? Mathf.Min(low, r.bounds.min.y) : r.bounds.min.y;
                any = true;
            }
            // (radius 0 or less: the size it has in its prefab)
            float fit = radius > 0f && wide > 0.01f ? radius * 1.25f / wide : 1f;
            go.transform.localScale *= fit;
            go.transform.position += Vector3.up * ((at.y - low) * fit);
        }
        else
        {
            go = Primitives.Create(PrimitiveType.Cylinder);   // keeps its collider: it blocks the player
            go.transform.position = at + Vector3.up * 0.7f;
            go.transform.localScale = new Vector3(radius * 2f, 0.7f, radius * 2f);
            BossFx.Paint(go, Color.Lerp(color, Color.black, 0.25f));
        }
        go.name = "TrashHeap";
        var h = go.AddComponent<TrashHeap>();
        h.life = life; h.full = go.transform.localScale;
        h.model = cluster != null;
        h.restY = go.transform.position.y;
        return h;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        float left = life - age;
        if (!model)
        {
            if (left < 0.4f) transform.localScale = new Vector3(full.x, full.y * left / 0.4f, full.z);
            return;
        }
        // The model: thuds down a little bigger and settles; at the end it sinks into the ground.
        float pop = age < 0.25f ? Mathf.Lerp(1.18f, 1f, age / 0.25f) : 1f;
        transform.localScale = full * pop;
        if (left < 0.5f)
        {
            Vector3 p = transform.position;
            p.y = restY - (1f - left / 0.5f) * 3f;
            transform.position = p;
        }
    }
}

/// Something thrown, turning over and over as it flies.
public class Tumble : MonoBehaviour
{
    private Vector3 axis;
    private float speed;

    private void Start()
    {
        axis = Random.onUnitSphere;
        speed = Random.Range(260f, 420f);
    }

    private void Update()
    {
        transform.Rotate(axis, speed * Time.deltaTime, Space.World);
    }
}

/// Pieces of waste flying out evenly all round a spot: what a Waste enemy throws off as it dies, and its boss as it is worn down.
public static class WasteShards
{
    private static GameObject ball;
    private static readonly Color Warning = new Color(1.7f, 0.2f, 0.12f);

    public static void Burst(Vector3 at, int count, float speed, float radius, float damage, float range, Color color, float size)
    {
        if (ball == null) ball = Resources.Load<GameObject>("Boss/BossMudBall");
        float first = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, first + 360f * i / count, 0f) * Vector3.forward;
            BossShot shot = BossShot.Fire(at, dir, speed, radius, damage, range, color, 0f, "Scrap");
            if (ball == null) { OutlineHull.Add(shot.gameObject, Warning, 0.004f); continue; }
            // The ball of mud, small and tumbling, carried by the shot in place of its plain sphere.
            var plain = shot.GetComponent<Renderer>();
            if (plain != null) plain.enabled = false;
            GameObject look = Object.Instantiate(ball, shot.transform.position, ball.transform.rotation);
            look.name = "ScrapBall";
            look.transform.localScale = ball.transform.localScale * size;
            look.transform.SetParent(shot.transform, true);
            look.AddComponent<Tumble>();
            // A red line round it: dark scrap is lost against dark ground (the sewers, the source).
            OutlineHull.Add(look, Warning, 0.004f);
        }
    }
}
