using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// One row of the pause screen's skill list, built in the Editor. PauseMenu
/// copies it once per skill taken (the original stays hidden) and fills in
/// the parts set here; any part can be left empty. Hovering the row shows
/// the skill's description in PauseMenu's tooltip; for that the row needs
/// an Image with Raycast Target on (e.g. its background).
public class PauseSkillRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image icon;
    public TMP_Text nameText;
    [Tooltip("\"Lv 3\" or \"MAX\".")]
    public TMP_Text levelText;
    [Tooltip("The Lv 5 branch taken, e.g. \"Sulfur Rain\" (hidden when there is none).")]
    public TMP_Text branchText;

    /// Set by PauseMenu when it fills the row.
    [HideInInspector] public PauseMenu menu;
    [HideInInspector] public string title;
    [HideInInspector] public string description;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (menu != null) menu.ShowTooltip(title, description);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (menu != null) menu.HideTooltip();
    }

    private void OnDisable()
    {
        if (menu != null) menu.HideTooltip();
    }
}
