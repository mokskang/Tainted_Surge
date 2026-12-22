using UnityEngine;

/// Put on an enemy's prefab: a coloured line is drawn round its model (OutlineHull), so it stands out from a
/// dark level like a drawing does.
public class ToonOutline : MonoBehaviour
{
    [ColorUsage(false, true)] public Color color = new Color(0.85f, 1.15f, 0.95f);
    [Tooltip("The line's thickness, as a share of the screen's height (0.0015 = thin).")]
    public float width = 0.0015f;

    private void Start()
    {
        OutlineHull.Add(gameObject, color, width);
    }
}
