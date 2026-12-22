using UnityEngine;

/// A short-lived line between two points, for the chain-lightning jump.
public class ZapEffect : MonoBehaviour
{
    public static void Spawn(Vector3 from, Vector3 to, Material material, float duration = 0.15f)
    {
        GameObject go = new GameObject("Zap");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = lr.endWidth = 0.08f;
        lr.material = material != null ? material : new Material(Shader.Find("Sprites/Default"));

        var runner = go.AddComponent<ZapEffect>();
        runner.duration = duration;
    }

    private float duration;
    private float t;

    private void Update()
    {
        t += Time.deltaTime;
        if (t >= duration) Destroy(gameObject);
    }
}
