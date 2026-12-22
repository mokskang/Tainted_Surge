using System.Collections.Generic;
using UnityEngine;

/// The Sulfur Gale's blast: a rolling ring of sulfur cloud (Resources/CloudRing - its shader keeps it churning)
/// that rises out of the ground as it runs out with the wave, twinkling with yellow-green points of light. At
/// the blast's edge it does not stop: it creeps on outward for a while, hurting every enemy that touches it each
/// tick, and then thins away.
public class SulfurGaleRing : MonoBehaviour
{
    public float height = 3.2f;
    [Tooltip("How much further out the ring creeps after reaching the blast's edge, in metres.")]
    public float creep = 3f;
    [Tooltip("Twinkles a second, for a ring 15 m in radius.")]
    public float twinkles = 170f;

    private float limit, travel, stay, tick, damage, width, age, timer, owed;
    private Color colour;
    private Material look;

    private static Mesh mesh;

    /// 'travel' is how long the wave takes to reach 'radius'; the ring then stays 'seconds', creeping on.
    public static SulfurGaleRing Create(Vector3 ground, float radius, float travel, float seconds, float tick, float damage, float width, Color colour)
    {
        var go = new GameObject("SulfurGaleRing");
        go.transform.position = ground + Vector3.up * 0.05f;
        var ring = go.AddComponent<SulfurGaleRing>();
        ring.limit = radius;
        ring.travel = Mathf.Max(0.05f, travel);
        ring.stay = Mathf.Max(0.1f, seconds);
        ring.tick = Mathf.Max(0.05f, tick);
        ring.damage = damage;
        ring.width = Mathf.Max(0.5f, width);
        ring.colour = colour;
        ring.Build();
        return ring;
    }

    /// Every point only knows where round the ring and where across the arch it is; the shader puts it there.
    private static Mesh RingMesh()
    {
        if (mesh != null) return mesh;
        const int Sides = 96, Rows = 8;
        var points = new Vector3[(Sides + 1) * (Rows + 1)];
        var uvs = new Vector2[points.Length];
        var triangles = new int[Sides * Rows * 6];
        int t = 0;
        for (int i = 0; i <= Sides; i++)
            for (int j = 0; j <= Rows; j++)
            {
                int at = i * (Rows + 1) + j;
                float a = Mathf.PI * 2f * i / Sides;
                points[at] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                uvs[at] = new Vector2((float)i / Sides, (float)j / Rows);
                if (i == Sides || j == Rows) continue;
                int next = at + Rows + 1;
                triangles[t++] = at; triangles[t++] = at + 1; triangles[t++] = next;
                triangles[t++] = next; triangles[t++] = at + 1; triangles[t++] = next + 1;
            }
        mesh = new Mesh { name = "CloudRing" };
        mesh.vertices = points; mesh.uv = uvs; mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(400f, 60f, 400f));   // (the shader moves the points: never culled by the mesh's own size)
        return mesh;
    }

    private void Build()
    {
        Material cloud = Resources.Load<Material>("CloudRing");
        if (cloud == null) return;
        look = new Material(cloud);
        look.SetFloat("_Width", width);
        look.SetFloat("_Height", height);
        gameObject.AddComponent<MeshFilter>().sharedMesh = RingMesh();
        var rend = gameObject.AddComponent<MeshRenderer>();
        rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        Shape(limit * 0.1f, 0f, 0f);
    }

    private void Shape(float radius, float risen, float shown)
    {
        if (look == null) return;
        look.SetFloat("_Radius", radius);
        look.SetFloat("_Form", risen);
        look.SetFloat("_Alpha", shown);
    }

    private void Update()
    {
        age += Time.deltaTime;

        float radius, risen, shown;
        bool hurts = age >= travel;
        if (!hurts)
        {
            // Running out with the wave (fast at first, easing to the edge) and rising as it goes.
            float u = age / travel, eased = 1f - (1f - u) * (1f - u);
            radius = limit * Mathf.Lerp(0.1f, 1f, eased);
            risen = u;
            shown = Mathf.Clamp01(u * 2.5f);
        }
        else
        {
            float u = (age - travel) / stay;
            if (u >= 1f) { Destroy(gameObject); return; }
            radius = limit + creep * u;
            risen = 1f;
            shown = Mathf.Clamp01((1f - u) / 0.3f);
        }
        Shape(radius, risen, shown);

        // Points of light all through the cloud: they flare and are gone.
        Color pale = Color.Lerp(colour, Color.white, 0.45f);
        owed += twinkles * (radius / 15f) * shown * Time.deltaTime;
        while (owed >= 1f)
        {
            owed -= 1f;
            float a = Random.Range(0f, Mathf.PI * 2f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 at = transform.position + dir * (radius + Random.Range(-width, width) * 0.45f) + Vector3.up * Random.Range(0.2f, height * risen + 0.4f);
            // Most are the gale's own yellow-green; some burn white-hot, and a few are big.
            Color spark = Random.value < 0.25f ? Color.Lerp(pale, Color.white, 0.7f) : Color.Lerp(colour, pale, Random.value);
            float big = Random.value < 0.15f ? 1.8f : 1f;
            Twinkles.Emit(at, dir * Random.Range(0.3f, 1.8f) + Vector3.up * Random.Range(0.2f, 1.6f),
                          Random.Range(0.7f, 1.5f) * big, Random.Range(0.3f, 0.7f), spark);
        }

        if (!hurts) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = tick;

        Vector3 here = transform.position;
        List<GameObject> all = EnemyChase.Tagged();
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            Vector3 d = e.transform.position - here;
            d.y = 0f;
            if (Mathf.Abs(d.magnitude - radius) > width * 0.5f + chase.bodyRadius) continue;
            chase.TakeDamage(damage, false);
        }
    }

    private void OnDestroy()
    {
        if (look != null) Destroy(look);
    }
}
