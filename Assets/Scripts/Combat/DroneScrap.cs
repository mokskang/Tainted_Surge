using UnityEngine;

/// Scrap left on the ground by an exploded Guardian Drone. Like an exp gem,
/// it flies to the player once they come within their pickup radius
/// (PlayerXP), and on arrival speeds up the drone being built. It rusts away
/// after 'lifetime' if nobody picks it up. While it waits it flashes white
/// and a hint effect (e.g. red sparks rising) plays on it, so the player
/// notices it; both stop once it flies.
public class DroneScrap : MonoBehaviour
{
    public PlayerDrones owner;
    public float lifetime = 12f;
    public float flySpeed = 6f;
    public float flyAcceleration = 40f;
    [Tooltip("Played on the scrap while it waits to be picked up.")]
    public GameObject hintVfxPrefab;
    [Tooltip("How bright the model's white flash glows (emission) and how fast it flashes (a second).")]
    public float flashStrength = 1.2f;
    public float flashRate = 2f;

    private GameObject hintVfx;
    private Material[] glowMaterials; // the model's own copies, glowing white
    private Color[] baseEmission;
    private float age;

    private const float CollectDistance = 0.5f;
    private const float FallbackPickupRadius = 3f;

    private PlayerXP playerXP;
    private bool flying;
    private float speed;

    private void Update()
    {
        if (owner == null) { Destroy(gameObject); return; }

        lifetime -= Time.deltaTime;
        if (lifetime <= 0f && !flying) { Destroy(gameObject); return; }

        if (playerXP == null) playerXP = owner.GetComponent<PlayerXP>();
        float pickup = playerXP != null ? playerXP.pickupRadius : FallbackPickupRadius;

        Vector3 toPlayer = owner.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (!flying)
        {
            Hint();
            if (distance > pickup) return;
            flying = true;
            speed = flySpeed;
            StopHint();
        }

        speed += flyAcceleration * Time.deltaTime;
        float step = speed * Time.deltaTime;
        if (distance <= Mathf.Max(step, CollectDistance))
        {
            owner.CollectScrap();
            Destroy(gameObject);
            return;
        }
        transform.position += toPlayer / distance * step;
    }

    private void OnDestroy()
    {
        StopHint();
        if (glowMaterials != null)
            foreach (var m in glowMaterials) if (m != null) Destroy(m);
    }

    /// Flashes the model white (it glows) and keeps the hint effect playing on it.
    private void Hint()
    {
        age += Time.deltaTime;
        if (hintVfx == null && hintVfxPrefab != null)
            hintVfx = Instantiate(hintVfxPrefab, transform.position, Quaternion.identity);

        if (glowMaterials == null)
        {
            var renderers = GetComponentsInChildren<Renderer>();
            glowMaterials = new Material[renderers.Length];
            baseEmission = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].material; // this scrap's own copy
                glowMaterials[i] = m;
                if (m == null) continue;
                baseEmission[i] = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                m.EnableKeyword("_EMISSION");
            }
        }
        float flash = (0.5f + 0.5f * Mathf.Sin(age * flashRate * Mathf.PI * 2f)) * flashStrength;
        for (int i = 0; i < glowMaterials.Length; i++)
            if (glowMaterials[i] != null) glowMaterials[i].SetColor("_EmissionColor", baseEmission[i] + Color.white * flash);
    }

    /// The hint stops: the model back to its colours, the effect winds down.
    private void StopHint()
    {
        if (glowMaterials != null)
            for (int i = 0; i < glowMaterials.Length; i++)
                if (glowMaterials[i] != null) glowMaterials[i].SetColor("_EmissionColor", baseEmission[i]);
        if (hintVfx == null) return;
        float linger = 0.05f;
        foreach (var ps in hintVfx.GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
        }
        Destroy(hintVfx, linger);
        hintVfx = null;
    }
}
