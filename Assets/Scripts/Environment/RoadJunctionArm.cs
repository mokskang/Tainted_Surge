using UnityEngine;

/// Optional settings for one arm of a RoadJunction (the junction adds this
/// to the arms it creates; an arm without it uses the defaults).
public class RoadJunctionArm : MonoBehaviour
{
    [Tooltip("Draw this arm's lane line from the road's end to the junction's Hub.")]
    public bool drawLine = true;

    [Tooltip("How far the line keeps the road's direction before turning toward the Hub: 0 = straight at the Hub, 1 = a wide curve.")]
    [Range(0f, 1f)] public float bend = 0.5f;
}
