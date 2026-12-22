using UnityEngine;

/// The Tainted Bulwark breaking: the ball flares and swells as it goes, and its skin flies apart in glowing
/// pieces that tumble, fall and shrink away, among a burst of twinkling points.
/// Played backwards (Gather) it is the ball coming back: the pieces fly in from all round, growing, to their
/// places on the ball, which flares as it closes.
public class BulwarkShatter : MonoBehaviour
{
    private const int Pieces = 46;
    private const float FlashSeconds = 0.4f, PieceSeconds = 1f, Gravity = 13f;

    /// How long the ball takes to gather.
    public const float GatherSeconds = PieceSeconds;
    private bool gathering;
    private readonly Vector3[] starts = new Vector3[Pieces];   // where each piece sits on the ball, from its middle
    private readonly Quaternion[] turns = new Quaternion[Pieces];

    private Transform flash;
    private Material flashLook, pieceLook;
    private float radius, age;
    private readonly Transform[] pieces = new Transform[Pieces];
    private readonly Vector3[] speeds = new Vector3[Pieces];
    private readonly Vector3[] spins = new Vector3[Pieces];
    private readonly float[] sizes = new float[Pieces];
    private readonly float[] lives = new float[Pieces];

    public static void Spawn(Vector3 centre, float radius, Color colour)
    {
        var go = new GameObject("BulwarkShatter");
        go.transform.position = centre;
        var shatter = go.AddComponent<BulwarkShatter>();
        shatter.radius = radius;
        shatter.Build(colour);
        AudioManager.Play("ShieldBlock", 1f, 0.05f);
        AudioManager.Play("EnergyBurst", 0.6f, 0.1f);
    }

    /// The same, backwards: the ball gathers at 'centre' over GatherSeconds. Move the returned object to keep it
    /// on the spot where the ball will be.
    public static BulwarkShatter Gather(Vector3 centre, float radius, Color colour)
    {
        var go = new GameObject("BulwarkGather");
        go.transform.position = centre;
        var shatter = go.AddComponent<BulwarkShatter>();
        shatter.radius = radius;
        shatter.gathering = true;
        shatter.Build(colour);
        shatter.Place();
        return shatter;
    }

    private void Build(Color colour)
    {
        // The ball itself, for a moment: all alight and swelling.
        Material shield = Resources.Load<Material>("EnergyShield");
        if (shield != null)
        {
            GameObject ball = Primitives.Create(PrimitiveType.Sphere);
            ball.name = "Flash";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.SetParent(transform, false);
            ball.transform.localScale = Vector3.one * (radius * 2f);
            flashLook = new Material(shield);
            flashLook.SetColor("_Color", colour);
            flashLook.SetFloat("_Hit", 1f);
            flashLook.SetFloat("_Charges", 0f);
            var rend = ball.GetComponent<Renderer>();
            rend.sharedMaterial = flashLook;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            flash = ball.transform;
        }

        // Its skin in pieces: flat glowing plates thrown outward from where they were on the ball.
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow != null)
        {
            pieceLook = new Material(glow);
            Color c = colour * 0.9f; c.a = 1f;
            pieceLook.SetColor("_Color", c);
        }
        Color pale = Color.Lerp(colour, Color.white, 0.5f);
        for (int i = 0; i < Pieces; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (dir.y < -0.25f) dir.y = -dir.y;   // (little of it is under the ground)
            Vector3 at = transform.position + dir * radius;

            if (pieceLook != null)
            {
                GameObject plate = Primitives.Create(PrimitiveType.Quad);
                plate.name = "Piece";
                Destroy(plate.GetComponent<Collider>());
                plate.transform.SetParent(transform, true);
                plate.transform.position = at;
                turns[i] = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                plate.transform.rotation = turns[i];
                sizes[i] = radius * Random.Range(0.1f, 0.22f);
                plate.transform.localScale = Vector3.one * sizes[i];
                var rend = plate.GetComponent<Renderer>();
                rend.sharedMaterial = pieceLook;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                pieces[i] = plate.transform;
            }
            starts[i] = dir * radius;
            speeds[i] = dir * Random.Range(5f, 13f) + Vector3.up * Random.Range(1f, 5f);
            spins[i] = Random.insideUnitSphere * 540f;
            lives[i] = Random.Range(0.55f, PieceSeconds);

            for (int k = 0; k < 2 && !gathering; k++)
                Twinkles.Emit(at, dir * Random.Range(3f, 11f) + Vector3.up * Random.Range(0f, 3f),
                              Random.Range(0.5f, 1.2f), Random.Range(0.4f, 0.9f), Color.Lerp(colour, pale, Random.value));
        }
    }

    /// Everything where it is 'age' seconds in: thrown apart, or (gathering) that film run backwards.
    private void Place()
    {
        // The flash: at the start of a shatter, at the end of a gathering.
        if (flash != null)
        {
            float u = gathering ? Mathf.Clamp01((PieceSeconds - age) / FlashSeconds) : Mathf.Clamp01(age / FlashSeconds);
            flash.localScale = Vector3.one * (radius * 2f * Mathf.Lerp(1f, 1.28f, u));
            if (flashLook != null) { flashLook.SetFloat("_Alpha", 1f - u * u); flashLook.SetFloat("_Hit", 1f - u); }
            if (!gathering && u >= 1f) { Destroy(flash.gameObject); flash = null; }
        }

        float since = gathering ? Mathf.Max(0f, PieceSeconds - age) : age;   // seconds since (or until) it was whole
        for (int i = 0; i < Pieces; i++)
        {
            Transform p = pieces[i];
            if (p == null) continue;
            float u = since / lives[i];
            if (u >= 1f)
            {
                if (gathering) { p.localScale = Vector3.zero; continue; }   // (not come into sight yet)
                Destroy(p.gameObject); pieces[i] = null; continue;
            }
            p.position = transform.position + starts[i] + speeds[i] * since + Vector3.down * (0.5f * Gravity * since * since);
            p.rotation = turns[i] * Quaternion.Euler(spins[i] * since);
            p.localScale = Vector3.one * (sizes[i] * (1f - u * u));
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        Place();
        if (age >= PieceSeconds + (gathering ? 0f : 0.1f)) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (flashLook != null) Destroy(flashLook);
        if (pieceLook != null) Destroy(pieceLook);
    }
}
