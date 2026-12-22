using UnityEngine;

/// Simple shapes and checks the boss attacks share. Everything is built
/// from plain primitives in the boss's pollution colour for now.
public static class BossFx
{
    /// The colour of a plain warning on the ground: here something is about to hit.
    public static readonly Color WarningRed = new Color(0.9f, 0.1f, 0.08f);

    /// A flat disc lying on the ground at 'at' (no collider).
    public static GameObject Disc(Vector3 at, float radius, Color color, string name = "BossDisc", float height = 0.06f)
    {
        GameObject go = Primitives.Create(PrimitiveType.Cylinder);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.position = at + Vector3.up * (height * 0.5f + 0.02f);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        Paint(go, color);
        return go;
    }

    public static GameObject Ball(Vector3 at, float radius, Color color, string name = "BossBall")
    {
        GameObject go = Primitives.Create(PrimitiveType.Sphere);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.position = at;
        go.transform.localScale = Vector3.one * (radius * 2f);
        Paint(go, color);
        return go;
    }

    /// Drawn after the pollution's own effects on the scene (PollutionAmbience: the fog, the cracks on the ground)
    /// and before every other see-through effect: what must be seen through the fog - a warning, the arena's
    /// fence - is drawn at this place in the order.
    public const int OverAmbience = 2700;
    /// ...and those effects themselves at this one.
    public const int AmbienceQueue = 2600;

    private static Material warningLook;

    /// The warnings' own material: plain red whatever the level's lights are (green and purple ones, in the last
    /// level, turned it brown), with no fog on it, drawn over the pollution's fog and cracks. Null if it can't be made.
    private static Material WarningLook()
    {
        if (warningLook != null) return warningLook;
        Material plain = Resources.Load<Material>("LoadingUnlit");
        if (plain == null) return null;
        warningLook = new Material(plain);
        warningLook.name = "BossWarning";
        warningLook.SetTexture("_BaseMap", null);
        warningLook.SetColor("_BaseColor", WarningRed);
        warningLook.renderQueue = OverAmbience;
        return warningLook;
    }

    private static readonly System.Collections.Generic.Dictionary<Color, Material> flatLooks = new System.Collections.Generic.Dictionary<Color, Material>();

    /// A warning disc in a colour of its own: like Disc, but drawn in that plain colour whatever light there is
    /// (or isn't: the void has none) and over the pollution's fog, as the red warnings are.
    public static GameObject WarningDisc(Vector3 at, float radius, Color color, string name, float height)
    {
        GameObject go = Disc(at, radius, color, name, height);
        Material plain = Resources.Load<Material>("LoadingUnlit");
        var rend = go.GetComponent<Renderer>();
        if (plain == null || rend == null) return go;
        Material look;
        if (!flatLooks.TryGetValue(color, out look) || look == null)
        {
            look = new Material(plain);
            look.name = "BossWarningFlat";
            look.SetTexture("_BaseMap", null);
            look.SetColor("_BaseColor", color);
            look.renderQueue = OverAmbience;
            flatLooks[color] = look;
        }
        rend.sharedMaterial = look;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return go;
    }

    public static void Paint(GameObject go, Color color)
    {
        var rend = go.GetComponent<Renderer>();
        if (rend == null) return;
        if (color == WarningRed && WarningLook() != null)
        {
            rend.sharedMaterial = WarningLook();
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return;
        }
        rend.material.color = color;
    }

    public static bool HurtPlayerWithin(Transform player, Vector3 at, float radius, float damage)
    {
        if (player == null) return false;
        Vector3 d = player.position - at;
        d.y = 0f;
        if (d.magnitude > radius) return false;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(damage);
        return true;
    }
}

/// A patch on the ground that lasts 'life' seconds: the player standing in
/// it is hurt every 'tick' seconds and / or slowed. Shrinks away at the end.
public class BossZone : MonoBehaviour
{
    public float radius = 1.5f;
    public float life = 3f;
    public float damage;
    public float tick = 0.5f;
    [Tooltip("Move speed multiplier while standing in it (1 = no slow).")]
    public float slow = 1f;

    private float age, tickTimer;
    private Vector3 fullScale;
    private Transform player;

    public static BossZone Create(Vector3 at, float radius, float life, Color color, float damage, float slow = 1f, string name = "BossZone", float height = 0.06f)
    {
        GameObject go = BossFx.Disc(at, radius, color, name, height);
        var z = go.AddComponent<BossZone>();
        z.radius = radius; z.life = life; z.damage = damage; z.slow = slow;
        z.fullScale = go.transform.localScale;
        return z;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        float left = life - age;
        if (left < 0.3f) transform.localScale = new Vector3(fullScale.x * left / 0.3f, fullScale.y, fullScale.z * left / 0.3f);

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude > radius) return;

        if (slow < 1f)
        {
            var move = player.GetComponent<PlayerMove>();
            if (move != null) move.ApplySlow(slow, 0.2f);
        }
        if (damage > 0f)
        {
            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0f)
            {
                tickTimer = tick;
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(damage);
            }
        }
    }
}

/// A shot flying straight along the ground: hurts the player it touches
/// and goes; gone after 'range' metres. With trailEvery > 0 it leaves
/// small puffs behind that fade fast (and hurt nothing).
public class BossShot : MonoBehaviour
{
    public Vector3 direction = Vector3.forward;
    public float speed = 10f;
    public float radius = 0.5f;
    public float damage = 10f;
    public float range = 40f;
    public float trailEvery;

    private float travelled, sinceTrail;
    private Transform player;
    private Color color;

    public static BossShot Fire(Vector3 from, Vector3 direction, float speed, float radius, float damage, float range, Color color, float trailEvery = 0f, string name = "BossShot")
    {
        GameObject go = BossFx.Ball(from, radius, color, name);
        var s = go.AddComponent<BossShot>();
        direction.y = 0f;
        s.direction = direction.normalized; s.speed = speed; s.radius = radius; s.damage = damage; s.range = range; s.trailEvery = trailEvery; s.color = color;
        return s;
    }

    private void Update()
    {
        float step = speed * Time.deltaTime;
        transform.position += direction * step;
        travelled += step;

        if (trailEvery > 0f)
        {
            sinceTrail += step;
            if (sinceTrail >= trailEvery)
            {
                sinceTrail = 0f;
                GameObject puff = BossFx.Ball(transform.position, radius * 0.7f, Color.Lerp(color, Color.white, 0.3f), "BossShotPuff");
                puff.AddComponent<BossPuff>();
            }
        }

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null && BossFx.HurtPlayerWithin(player, transform.position, radius + 0.5f, damage)) { Destroy(gameObject); return; }
        if (travelled >= range) Destroy(gameObject);
    }
}

/// A puff left behind a shot: shrinks to nothing in a moment.
public class BossPuff : MonoBehaviour
{
    public float life = 0.35f;
    private float age;
    private Vector3 start;

    private void Update()
    {
        if (age == 0f) start = transform.localScale;
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        transform.localScale = start * (1f - age / life);
    }
}
