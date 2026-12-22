using System.Collections.Generic;
using UnityEngine;

/// Makes a river (or any flat strip built by SplineRoad) impossible to walk
/// into: an invisible wall follows the whole outline of its mesh, so it
/// always matches the river as it is drawn - move the spline and the wall
/// moves with it.
///
/// Crossings (bridges) stay open: at each one the two banks are opened
/// 'crossingWidth' wide and a rail runs along both sides of the way over, so
/// nobody steps off the bridge into the water.
///
/// The wall is built in the Editor too (it is not saved in the scene, it is
/// rebuilt whenever the scene opens), so a NavMesh bake that reads
/// colliders sees it and enemies keep out of the river as well.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class RiverBarrier : MonoBehaviour
{
    [Tooltip("Every child of this object is a crossing (a bridge). Empty: no crossings.")]
    public Transform crossings;
    [Tooltip("How wide the way over is at a crossing, in metres.")]
    public float crossingWidth = 7f;
    [Tooltip("A crossing further than this from the river is ignored, in metres.")]
    public float crossingReach = 14f;
    [Tooltip("The wall goes from this far under the river to this far above it, in metres.")]
    public float below = 1f;
    public float above = 5f;
    [Tooltip("Draws the wall in the Scene view (green lines).")]
    public bool showInScene = true;

    private struct Edge
    {
        public Vector3 a, b, inside;   // world space
        public Vector3 Mid { get { return (a + b) * 0.5f; } }
    }

    private Mesh wall;
    private GameObject built;
    private int seenCorners = -1;
    private Bounds seenBounds;
    private Vector3 seenPlace;
    private readonly List<Vector3> lines = new List<Vector3>();

    private static readonly List<RiverBarrier> All = new List<RiverBarrier>();

    private void OnEnable()
    {
        seenCorners = -1;
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
        Clear();
    }

    /// True when the spot (x, z) lies in a river: a line drawn from it
    /// crosses the river's wall an odd number of times.
    public static bool Inside(float x, float z)
    {
        foreach (RiverBarrier river in All)
        {
            if (river == null) continue;
            if (river.built == null)
            {
                // Asked before its first frame (a scene just loaded): build it now.
                river.Update();
                Physics.SyncTransforms();
            }
            if (river.built == null) continue;
            var collider = river.built.GetComponent<MeshCollider>();
            if (collider == null) continue;
            float left = collider.bounds.max.x - x + 1f;
            if (left <= 0f || z < collider.bounds.min.z || z > collider.bounds.max.z) continue;

            var from = new Vector3(x, river.transform.position.y + 0.5f, z);
            int crossings = 0;
            for (int guard = 0; guard < 200 && left > 0f; guard++)
            {
                RaycastHit hit;
                if (!collider.Raycast(new Ray(from, Vector3.right), out hit, left)) break;
                crossings++;
                from.x += hit.distance + 0.01f;
                left -= hit.distance + 0.01f;
            }
            if (crossings % 2 == 1) return true;
        }
        return false;
    }

    private void OnValidate()
    {
        seenCorners = -1;
    }

    private void Update()
    {
        // The river's mesh is rebuilt by SplineRoad whenever its spline changes: follow it.
        var filter = GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null) return;
        if (built != null && mesh.vertexCount == seenCorners && mesh.bounds == seenBounds && transform.position == seenPlace) return;
        seenCorners = mesh.vertexCount;
        seenBounds = mesh.bounds;
        seenPlace = transform.position;
        Build(mesh);
    }

    private void Clear()
    {
        if (built != null)
        {
            if (Application.isPlaying) Destroy(built); else DestroyImmediate(built);
        }
        if (wall != null)
        {
            if (Application.isPlaying) Destroy(wall); else DestroyImmediate(wall);
        }
        built = null;
        wall = null;
        lines.Clear();
    }

    private void Build(Mesh mesh)
    {
        Clear();
        List<Edge> outline = Outline(mesh);
        if (outline.Count == 0) return;

        var open = new bool[outline.Count];
        var rails = new List<Edge>();
        if (crossings != null)
            foreach (Transform crossing in crossings)
                if (crossing != null && crossing.gameObject.activeInHierarchy) Open(crossing.position, outline, open, rails);

        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < outline.Count; i++)
            if (!open[i]) Panel(outline[i].a, outline[i].b, vertices, triangles);
        foreach (Edge rail in rails) Panel(rail.a, rail.b, vertices, triangles);
        if (vertices.Count == 0) return;

        wall = new Mesh { name = "RiverBarrier" };
        wall.hideFlags = HideFlags.DontSave;
        wall.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        wall.SetVertices(vertices);
        wall.SetTriangles(triangles, 0);
        wall.RecalculateBounds();

        // The wall's corners are in world space: its object sits at the world's origin, unturned.
        built = new GameObject("RiverBarrier (built)");
        built.hideFlags = HideFlags.DontSave;
        built.layer = gameObject.layer;
        built.transform.SetParent(transform, false);
        built.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Vector3 s = transform.lossyScale;
        built.transform.localScale = new Vector3(1f / Mathf.Max(1e-5f, s.x), 1f / Mathf.Max(1e-5f, s.y), 1f / Mathf.Max(1e-5f, s.z));
        built.AddComponent<MeshCollider>().sharedMesh = wall;
    }

    /// One upright panel of the wall over the ground line a-b, seen from both sides.
    private void Panel(Vector3 a, Vector3 b, List<Vector3> vertices, List<int> triangles)
    {
        float y = transform.position.y;
        Vector3 a0 = new Vector3(a.x, y - below, a.z), b0 = new Vector3(b.x, y - below, b.z);
        Vector3 a1 = new Vector3(a.x, y + above, a.z), b1 = new Vector3(b.x, y + above, b.z);
        int first = vertices.Count;
        vertices.Add(a0); vertices.Add(b0); vertices.Add(b1); vertices.Add(a1);
        triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first);
        triangles.Add(first + 3); triangles.Add(first + 2); triangles.Add(first);
        lines.Add(new Vector3(a.x, y + 0.3f, a.z));
        lines.Add(new Vector3(b.x, y + 0.3f, b.z));
    }

    /// Opens both banks at a crossing and adds the two rails along the way over.
    private void Open(Vector3 at, List<Edge> outline, bool[] open, List<Edge> rails)
    {
        // The nearer bank...
        int near = Nearest(at, outline);
        if (near < 0 || Flat(outline[near].Mid - at).magnitude > crossingReach) return;
        Vector3 m1 = outline[near].Mid;
        // ... and the one across the water from it: the bank nearest to the point as far beyond the crossing as the first bank is before it.
        Vector3 across = Flat(at - m1);
        if (across.sqrMagnitude < 0.01f) across = Flat(outline[near].inside - m1);
        if (across.sqrMagnitude < 1e-6f) return;
        int far = Nearest(at + across, outline);
        if (far < 0 || far == near) return;
        Vector3 m2 = outline[far].Mid;

        Vector3 way = Flat(m2 - m1);
        float length = way.magnitude;
        if (length < 1f || length > crossingReach * 3f) return;
        way /= length;
        Vector3 side = new Vector3(-way.z, 0f, way.x);
        float half = Mathf.Max(0.5f, crossingWidth * 0.5f);

        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 d = Flat(outline[i].Mid - m1);
            float along = Vector3.Dot(d, way), sideways = Vector3.Dot(d, side);
            if (Mathf.Abs(sideways) <= half && along > -2f && along < length + 2f) open[i] = true;
        }
        // The rails start a little outside each bank, so no slit is left between rail and bank wall.
        Vector3 from = m1 - way * 1f, to = m2 + way * 1f;
        rails.Add(new Edge { a = from + side * half, b = to + side * half });
        rails.Add(new Edge { a = from - side * half, b = to - side * half });
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    private static int Nearest(Vector3 point, List<Edge> outline)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < outline.Count; i++)
        {
            float d = Flat(outline[i].Mid - point).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = i; }
        }
        return best;
    }

    /// The river's outline: the edges that belong to only one triangle of
    /// its surface (the first part of the mesh; lane lines are left out).
    private List<Edge> Outline(Mesh mesh)
    {
        var outline = new List<Edge>();
        if (!mesh.isReadable || mesh.subMeshCount == 0) return outline;
        Vector3[] v = mesh.vertices;
        int[] t = mesh.GetTriangles(0);

        // Corners at the same spot count as one.
        const float cell = 0.01f;
        var spots = new Dictionary<Vector3Int, int>();
        var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(v[i].x / cell), Mathf.RoundToInt(v[i].y / cell), Mathf.RoundToInt(v[i].z / cell));
            int first;
            if (!spots.TryGetValue(key, out first)) { first = i; spots[key] = i; }
            id[i] = first;
        }

        var uses = new Dictionary<long, int>();
        var last = new Dictionary<long, Edge>();
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            for (int e = 0; e < 3; e++)
            {
                int p = t[i + e], q = t[i + (e + 1) % 3], r = t[i + (e + 2) % 3];
                int a = Mathf.Min(id[p], id[q]), b = Mathf.Max(id[p], id[q]);
                if (a == b) continue;
                long key = ((long)a << 32) | (uint)b;
                int n;
                uses.TryGetValue(key, out n);
                uses[key] = n + 1;
                last[key] = new Edge { a = transform.TransformPoint(v[p]), b = transform.TransformPoint(v[q]), inside = transform.TransformPoint(v[r]) };
            }
        }
        foreach (var use in uses)
            if (use.Value == 1) outline.Add(last[use.Key]);
        return outline;
    }

    private void OnDrawGizmos()
    {
        if (!showInScene) return;
        Gizmos.color = new Color(0.3f, 1f, 0.4f);
        for (int i = 0; i + 1 < lines.Count; i += 2) Gizmos.DrawLine(lines[i], lines[i + 1]);
    }
}
