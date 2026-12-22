using System.Collections;
using UnityEngine;

/// A puddle of toxic water lying on the ground: standing in it costs the
/// player health, a bite every 'interval' seconds. It breathes a little so
/// it reads as liquid. When the level is purified (the ending's wave
/// reaches it) it shrinks away.
///
/// Set up: a flat sprite on the ground (turned 90 degrees to lie down).
/// 'radius' is measured on the sprite at scale 1, so a bigger puddle hurts
/// over a bigger area by itself.
public class ToxicPuddle : MonoBehaviour
{
    [Tooltip("Health lost each bite while the player stands in it (0 = it doesn't hurt).")]
    public float damage = 6f;
    [Tooltip("Seconds between bites.")]
    public float interval = 0.6f;
    [Tooltip("The player's speed while standing in it, x their own (0.55 = slowed to 55%; 1 = not slowed). An oil slick slows, a toxic puddle hurts.")]
    [Range(0.1f, 1f)] public float slow = 1f;
    [Tooltip("How far from its middle it hurts, at scale 1 (the puddle's body, not its droplets).")]
    public float radius = 1.35f;
    [Tooltip("It swells and settles by this much (0.04 = 4%), this many seconds a breath.")]
    public float breath = 0.04f;
    public float breathSeconds = 3f;

    private static Transform player;
    private static PlayerHealth health;
    private static PlayerMove mover;
    private Vector3 size;
    private float wait, phase;
    private bool leaving;

    private void Start()
    {
        size = transform.localScale;
        phase = Random.value * 10f;
    }

    private void Update()
    {
        if (leaving) return;
        if (breath > 0f)
            transform.localScale = size * (1f + breath * Mathf.Sin((Time.time + phase) / Mathf.Max(0.2f, breathSeconds) * Mathf.PI * 2f));

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
            health = p.GetComponent<PlayerHealth>();
            mover = p.GetComponent<PlayerMove>();
        }
        wait -= Time.deltaTime;

        Vector3 d = player.position - transform.position;
        d.y = 0f;
        float reach = radius * Mathf.Abs(size.x);
        if (d.sqrMagnitude > reach * reach) return;

        // Slowed for as long as they stand in it (and a moment after stepping out).
        if (slow < 1f && mover != null) mover.ApplySlow(slow, 0.25f);
        if (damage > 0f && wait <= 0f && health != null)
        {
            health.TakeDamage(damage);
            wait = interval;
        }
    }

    /// Purified: it shrinks to nothing and is gone.
    public void Purify()
    {
        if (leaving || !isActiveAndEnabled) return;
        leaving = true;
        StartCoroutine(Leave());
    }

    private IEnumerator Leave()
    {
        Vector3 from = transform.localScale;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            transform.localScale = from * (1f - Mathf.SmoothStep(0f, 1f, t / 0.7f));
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
