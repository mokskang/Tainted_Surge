using UnityEngine;

/// The plain shapes the interface is put together from: every one a white picture in Assets/Model/IMAGE/UI,
/// tinted and stretched where it is used. One asset of this kind lies in Resources (UiSprites); to change a
/// shape, draw a new picture and drag it into its slot there.
[CreateAssetMenu(fileName = "UiSprites", menuName = "Tainted Surge/UI Sprites")]
public class UiSprites : ScriptableObject
{
    [Tooltip("A filled rounded rectangle (sliced: its corners keep their size however it is stretched).")]
    public Sprite panel;
    [Tooltip("The line round that rectangle (sliced).")]
    public Sprite outline;
    [Tooltip("A filled circle.")]
    public Sprite disc;
    [Tooltip("A soft ball of light, fading to nothing at its edge.")]
    public Sprite glow;
    [Tooltip("A square stood on its corner.")]
    public Sprite diamond;
    [Tooltip("Clear in the middle, solid in the corners: laid over the whole screen.")]
    public Sprite vignette;
    [Tooltip("A triangle pointing up.")]
    public Sprite arrow;
    [Tooltip("A solid arrow pointing right with a dark rim: the pointers at the screen's edge.")]
    public Sprite objectiveArrow;
    [Tooltip("A soft round dot, fading out to its edge: the guide's light when it flies over the screen.")]
    public Sprite guideGlow;

    [Tooltip("The gem of each pollution, shown beside its meter: Air, Water, Waste, Soil (in that order).")]
    public Sprite[] pollutionGems;

    private static UiSprites instance;

    public static UiSprites Get
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<UiSprites>("UiSprites");
                if (instance == null)
                {
                    Debug.LogError("UiSprites: no 'UiSprites' asset in a Resources folder - the interface has no pictures.");
                    instance = CreateInstance<UiSprites>();
                }
            }
            return instance;
        }
    }
}
