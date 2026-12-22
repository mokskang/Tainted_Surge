using UnityEngine;

/// Soil enemies leave mud behind them as they go: every 'spacing' metres
/// a patch of mud (patchVfx) lies on the ground for 'patchLife' seconds,
/// and the player standing in one is slowed to 'slow' of their speed.
public class MudTrail : MonoBehaviour
{
    public GameObject patchVfx;
    public float spacing = 1.2f;
    public float patchLife = 3f;
    public float radius = 1.2f;
    [Range(0.1f, 1f)] public float slow = 0.6f;

    private Vector3 lastDrop;
    private bool started;

    private void Update()
    {
        Vector3 here = transform.position;
        if (!started) { lastDrop = here; started = true; return; }

        Vector3 moved = here - lastDrop;
        moved.y = 0f;
        if (moved.magnitude < spacing) return;
        lastDrop = here;
        MudPatch.Create(here, patchLife, radius, slow, patchVfx);
    }
}
