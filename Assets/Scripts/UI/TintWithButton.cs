using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// A Button's Color Tint only changes its own Target Graphic. This gives
/// the same tint (Normal / Highlighted / Pressed colours from the Button)
/// to every Image and text inside it too, so the whole card greys when
/// pressed. Graphics inside another Button (e.g. a pair card's halves) are
/// left to that Button. It only tints the renderer, so code that sets
/// Image.color keeps working. SkillUpgradeUI adds it to its card buttons.
[RequireComponent(typeof(Selectable))]
public class TintWithButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Selectable selectable;
    private bool inside;
    private bool down;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
    }

    public void OnPointerEnter(PointerEventData eventData) { inside = true; Apply(false); }
    public void OnPointerExit(PointerEventData eventData) { inside = false; Apply(false); }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        down = true; Apply(false);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        down = false; Apply(false);
    }

    // Hidden after a pick: come back untinted next time.
    private void OnDisable()
    {
        inside = false;
        down = false;
        Apply(true);
    }

    /// The colour the Button would show now (like Selectable: pressed only
    /// while the pointer is still on it). A switched-off Button tints
    /// nothing, so e.g. a card showing its pair halves isn't greyed.
    public Color CurrentTint
    {
        get
        {
            if (selectable == null) selectable = GetComponent<Selectable>();
            if (selectable == null || !selectable.IsInteractable()) return Color.white;
            ColorBlock c = selectable.colors;
            Color tint = down && inside ? c.pressedColor : inside ? c.highlightedColor : c.normalColor;
            return tint * c.colorMultiplier;
        }
    }

    private void Apply(bool instant)
    {
        if (selectable == null) selectable = GetComponent<Selectable>();
        if (selectable == null) return;

        Color tint = CurrentTint;
        float fade = instant ? 0f : selectable.colors.fadeDuration;
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
        {
            if (graphic == selectable.targetGraphic) continue; // the Button tints that one
            if (graphic.GetComponentInParent<Selectable>(true) != selectable) continue; // inside another button
            graphic.CrossFadeColor(tint, fade, true, true);
        }
    }
}
