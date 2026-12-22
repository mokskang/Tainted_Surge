using UnityEngine;
using UnityEngine.EventSystems;

/// A skill card under the mouse lifts a little and breathes - swelling and
/// sinking gently - until the mouse leaves it. It works from the size the
/// card has in the scene, and on real time (the game is paused while the
/// cards are up). SkillUpgradeUI puts it on each card.
public class CardBreathe : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("How much bigger the card is while the mouse is on it (0.03 = 3%).")]
    public float lift = 0.03f;
    [Tooltip("How much it swells and sinks on top of that.")]
    public float breath = 0.018f;
    [Tooltip("Breaths a second.")]
    public float rate = 0.9f;

    private Vector3 rest;
    private bool known, over;
    private float k, clock;

    /// The card's own size, when it is known before the card is first shown.
    public void SetRest(Vector3 scale) { rest = scale; known = true; }

    private void OnEnable()
    {
        if (!known) { rest = transform.localScale; known = true; }
    }

    private void OnDisable()
    {
        over = false; k = 0f;
        if (known) transform.localScale = rest;
    }

    /// Back to its own size and still, as if the mouse had never been on it.
    /// The reveal asks for this before it brings the cards in again: when
    /// two levels are gained at once the panel stays open between them, so
    /// the card just clicked would otherwise hold its lifted size and never
    /// be seen to arrive.
    public void Settle()
    {
        over = false; k = 0f;
        if (known) transform.localScale = rest;
    }

    public void OnPointerEnter(PointerEventData e) { over = true; clock = 0f; }
    public void OnPointerExit(PointerEventData e) { over = false; }

    private void Update()
    {
        float to = over ? 1f : 0f;
        if (k == to && !over) return;
        // Still being brought in (smaller than its own size): leave it alone.
        if (transform.localScale.x < rest.x * 0.999f && k == 0f) { over = false; return; }
        k = Mathf.MoveTowards(k, to, Time.unscaledDeltaTime * 7f);
        clock += Time.unscaledDeltaTime;
        float eased = k * k * (3f - 2f * k);
        // Starts from the lifted size and swells first, so it never dips as the mouse arrives.
        float wave = 0.5f - 0.5f * Mathf.Cos(clock * rate * Mathf.PI * 2f);
        transform.localScale = rest * (1f + eased * (lift + breath * wave));
    }
}
