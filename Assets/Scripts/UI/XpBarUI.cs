using UnityEngine;
using UnityEngine.UI;

/// The player's experience bar, under the health bar: thinner, with the
/// level written at its left. The slider in the scene only says where the
/// bar is; what is seen is built over it (BarSkin). It flashes when a level
/// is gained.
public class XpBarUI : MonoBehaviour
{
    public PlayerXP player;
    public Slider slider;
    [Tooltip("The bar's size on the screen (canvas units).")]
    public Vector2 size = new Vector2(230f, 11f);

    private BarSkin skin;
    private int shownLevel = -1;

    private void Start()
    {
        skin = BarSkin.Dress(slider, size.x, size.y, new Color(0.05f, 0.3f, 0.5f), new Color(0.25f, 0.85f, 1f), false, false);
    }

    private void Update()
    {
        if (player == null || slider == null) return;
        float ratio = player.XpRatio;
        slider.value = ratio;
        if (skin == null) return;
        skin.Show(ratio, 0f);

        if (player.level != shownLevel)
        {
            if (shownLevel >= 0) skin.Flash();
            shownLevel = player.level;
            skin.label.text = "LV " + player.level;
        }
    }
}
