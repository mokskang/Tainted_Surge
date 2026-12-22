using UnityEngine;

/// The line a Needle Storm spike draws through the air: straight from where it was shot to where it is now, and
/// left hanging there after the spike has hit or gone, burning out from a bright scratch to nothing.
public class NeedleTrace : MonoBehaviour
{
    private Transform spike;
    private LineRenderer line;
    private Material look;
    private Color colour;
    private Vector3 from, to;
    private float width, lingers, gone;

    public static void Follow(Transform spike, Vector3 from, Color colour, float width, float lingers)
    {
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow == null || spike == null) return;
        var go = new GameObject("NeedleTrace");
        var trace = go.AddComponent<NeedleTrace>();
        trace.spike = spike;
        trace.from = from;
        trace.to = from;
        trace.colour = colour;
        trace.width = width;
        trace.lingers = Mathf.Max(0.05f, lingers);

        trace.line = go.AddComponent<LineRenderer>();
        trace.line.useWorldSpace = true;
        trace.line.positionCount = 2;
        trace.line.alignment = LineAlignment.View;
        trace.line.numCapVertices = 2;
        trace.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trace.line.receiveShadows = false;
        trace.look = new Material(glow);
        trace.line.sharedMaterial = trace.look;
        trace.Draw(1f);
    }

    private void Draw(float left)
    {
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        // A thin bright scratch that narrows as it burns out.
        float w = width * Mathf.Lerp(0.25f, 1f, left);
        line.startWidth = w * 0.6f;
        line.endWidth = w;
        Color c = colour * (left * left);
        c.a = 1f;
        look.SetColor("_Color", c);
    }

    private void LateUpdate()
    {
        if (spike != null) { to = spike.position; Draw(1f); return; }

        gone += Time.deltaTime;
        float left = 1f - gone / lingers;
        if (left <= 0f) { Destroy(gameObject); return; }
        Draw(left);
    }

    private void OnDestroy()
    {
        if (look != null) Destroy(look);
    }
}
