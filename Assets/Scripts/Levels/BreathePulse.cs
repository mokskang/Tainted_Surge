using UnityEngine;

/// Makes something look as if it breathes: it swells and sinks back,
/// over and over (the pollution tumours of the forest level). It scales
/// the object it is on about its own origin, so put it on an object whose
/// origin is at the ground and the base stays where it is.
public class BreathePulse : MonoBehaviour
{
    [Tooltip("Seconds for one breath.")]
    public float period = 2.8f;
    [Tooltip("How much wider it gets at the top of a breath (0.06 = 6%).")]
    public float swell = 0.06f;
    [Tooltip("How much taller it gets (a moment after it widens).")]
    public float rise = 0.045f;
    [Tooltip("Breathes in quicker than it breathes out (0.5 = even).")]
    [Range(0.2f, 0.8f)] public float inShare = 0.38f;

    private Vector3 baseScale;
    private float offset;

    private void Awake()
    {
        baseScale = transform.localScale;
        offset = Random.value * 10f;   // so several of them aren't in step
    }

    private void OnDisable()
    {
        transform.localScale = baseScale;
    }

    private void Update()
    {
        float p = Mathf.Max(0.1f, period);
        float wide = Breath(((Time.time + offset) / p) % 1f);
        float tall = Breath(((Time.time + offset) / p + 0.92f) % 1f);   // the top follows a little behind
        transform.localScale = new Vector3(baseScale.x * (1f + swell * wide),
                                           baseScale.y * (1f + rise * tall),
                                           baseScale.z * (1f + swell * wide));
    }

    /// 0 -> 1 over the first 'inShare' of the breath, back to 0 over the rest, eased both ways.
    private float Breath(float phase)
    {
        float k = phase < inShare ? phase / inShare : 1f - (phase - inShare) / (1f - inShare);
        return Mathf.SmoothStep(0f, 1f, k);
    }
}
