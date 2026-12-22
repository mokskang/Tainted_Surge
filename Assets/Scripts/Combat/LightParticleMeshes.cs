using System.Collections.Generic;
using UnityEngine;

/// Particles that are whole models (a cloud puff, a lump of smoke) are built on the processor, particle by particle,
/// every frame - the shader they wear can't be instanced. With a model of three thousand triangles and a few
/// hundred puffs in the air (a toxic cloud, a blast, the trail behind every Air enemy) that came to more than a
/// million triangles put together by hand each frame: forty milliseconds of a crowded fight.
///
/// So every particle effect that draws a heavy model gets a light copy of it instead - the same shape in a
/// couple of hundred triangles, made once for each model the first time it is met (its corners are gathered onto a
/// coarse grid, one corner a cell). Nothing has to be set up: this makes itself when the game starts, looks over
/// the particle effects there are a few times a second, and VfxSpawner hands it each effect it makes.
///
/// The model must be readable (Read/Write on in its import settings); one that isn't is left as it is.
public class LightParticleMeshes : MonoBehaviour
{
    private const int Heavy = 600;     // triangles: a model with more than this is replaced
    private const int Target = 350;    // ...by one of about this many at most
    private const float Every = 0.2f;  // seconds between looks over the scene

    private static readonly Dictionary<Mesh, Mesh> lightOf = new Dictionary<Mesh, Mesh>();   // (null: nothing to do for that one)
    private static readonly HashSet<Mesh> made = new HashSet<Mesh>();
    private float wait;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        if (FindObjectOfType<LightParticleMeshes>() != null) return;
        var go = new GameObject("LightParticleMeshes");
        DontDestroyOnLoad(go);
        go.AddComponent<LightParticleMeshes>();
    }

    private void Update()
    {
        wait -= Time.unscaledDeltaTime;
        if (wait > 0f) return;
        wait = Every;
        foreach (ParticleSystemRenderer drawn in FindObjectsOfType<ParticleSystemRenderer>()) Lighten(drawn);
    }

    /// Every particle effect under 'root' (one that has just been made).
    public static void Lighten(GameObject root)
    {
        if (root == null) return;
        foreach (ParticleSystemRenderer drawn in root.GetComponentsInChildren<ParticleSystemRenderer>(true)) Lighten(drawn);
    }

    public static void Lighten(ParticleSystemRenderer drawn)
    {
        if (drawn == null || drawn.renderMode != ParticleSystemRenderMode.Mesh) return;
        Mesh model = drawn.mesh;
        if (model == null || made.Contains(model)) return;
        Mesh light;
        if (!lightOf.TryGetValue(model, out light))
        {
            light = Triangles(model) > Heavy && model.isReadable ? Simplify(model) : null;
            lightOf[model] = light;
            if (light != null) made.Add(light);
        }
        if (light != null) drawn.mesh = light;
    }

    private static int Triangles(Mesh model)
    {
        long indices = 0;
        for (int i = 0; i < model.subMeshCount; i++) indices += model.GetIndexCount(i);
        return (int)(indices / 3);
    }

    /// The same shape in far fewer triangles: the finest grid (9 cells along the model's longest side down to 3)
    /// whose result is within Target.
    private static Mesh Simplify(Mesh model)
    {
        Vector3[] corners = model.vertices;
        Vector2[] maps = model.uv;
        int[] faces = model.triangles;
        Bounds box = model.bounds;
        float longest = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
        if (corners.Length == 0 || faces.Length < 3 || longest <= 0f) return null;
        bool mapped = maps != null && maps.Length == corners.Length;

        for (int cells = 9; cells >= 3; cells--)
        {
            float cell = longest / cells;
            int span = cells + 2;
            var cellOf = new Dictionary<int, int>();
            var index = new int[corners.Length];
            var sum = new List<Vector3>();
            var mapSum = new List<Vector2>();
            var count = new List<int>();
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 p = corners[i] - box.min;
                int key = Mathf.FloorToInt(p.x / cell) + span * (Mathf.FloorToInt(p.y / cell) + span * Mathf.FloorToInt(p.z / cell));
                int n;
                if (!cellOf.TryGetValue(key, out n))
                {
                    n = sum.Count;
                    cellOf[key] = n;
                    sum.Add(Vector3.zero); mapSum.Add(Vector2.zero); count.Add(0);
                }
                sum[n] += corners[i];
                if (mapped) mapSum[n] += maps[i];
                count[n]++;
                index[i] = n;
            }

            var kept = new List<int>();
            var seen = new HashSet<long>();
            for (int f = 0; f + 2 < faces.Length; f += 3)
            {
                int a = index[faces[f]], b = index[faces[f + 1]], c = index[faces[f + 2]];
                if (a == b || b == c || a == c) continue;   // (squeezed flat: all in one or two cells)
                int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)), mid = a + b + c - lo - hi;
                if (!seen.Add(((long)lo << 42) | ((long)mid << 21) | (long)hi)) continue;   // (the same face again)
                kept.Add(a); kept.Add(b); kept.Add(c);
            }
            if (kept.Count == 0) continue;
            if (kept.Count / 3 > Target && cells > 3) continue;

            var points = new Vector3[sum.Count];
            var uvs = new Vector2[sum.Count];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = sum[i] / count[i];
                uvs[i] = mapSum[i] / count[i];
            }
            var light = new Mesh { name = model.name + " (light)" };
            light.vertices = points;
            if (mapped) light.uv = uvs;
            light.triangles = kept.ToArray();
            light.RecalculateNormals();
            light.RecalculateBounds();
            light.hideFlags = HideFlags.HideAndDontSave;
            return light;
        }
        return null;
    }
}
