using UnityEngine;
using UnityEngine.UI;

/// The player's health bar. The slider in the scene only says where the
/// bar is; what is seen is built over it (BarSkin): the fill drops at once
/// when hit, with a pale ghost of what was lost trailing behind, and the
/// bar throbs red when health is low.
public class HealthBarUI : MonoBehaviour
{
    public PlayerHealth player;
    public Slider slider;
    [Tooltip("The bar's size on the screen (canvas units).")]
    public Vector2 size = new Vector2(230f, 16f);
    [Tooltip("Below this share of health the bar throbs.")]
    [Range(0f, 1f)] public float lowAt = 0.3f;

    private BarSkin skin;
    private int shownHp = -1, shownMax = -1, shownStored = -1;

    private void Start()
    {
        skin = BarSkin.Dress(slider, size.x, size.y, new Color(0.55f, 0.05f, 0.1f), new Color(1f, 0.3f, 0.28f), true, true);
        if (skin != null) skin.label.text = "HP";
    }

    private void Update()
    {
        if (player == null || slider == null) return;
        float ratio = player.HpRatio;
        slider.value = ratio;
        if (skin == null) return;
        skin.Show(ratio, ratio > 0f && ratio < lowAt ? Mathf.InverseLerp(lowAt, lowAt * 0.3f, ratio) * 0.6f + 0.4f : 0f);

        int hp = Mathf.CeilToInt(Mathf.Max(0f, player.Hp)), max = Mathf.CeilToInt(player.maxHp);
        int stored = Mathf.CeilToInt(Mathf.Max(0f, player.storedHp));   // (the Basket's)
        if (hp != shownHp || max != shownMax || stored != shownStored)
        {
            shownHp = hp;
            shownMax = max;
            shownStored = stored;
            skin.number.text = hp + " / " + max + (stored > 0 ? "  <color=#2EF5B4>+" + stored + "</color>" : "");
        }
    }
}
