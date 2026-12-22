using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// Turns the splines of a Spline Container into a flat road surface that
/// bends with them - one smooth mesh, no seams, no overlapping copies.
///
/// Put it on the same object as the Spline Container (it adds a Mesh Filter
/// and Mesh Renderer), give the Mesh Renderer a road material and edit the
/// spline: the road rebuilds itself in the Editor as you drag the knots.
///
/// The texture follows the road: across the road it is stretched once over
/// the full width (so a centre line painted in the texture stays in the
/// middle), and along the road it repeats every 'Texture Length' metres.
/// Use the material with Tiling 1 x 1 - this script sets the scale.
///
/// Junctions: wherever knots of this container's splines are linked
/// (Splines' "Link Knots", or the Create Branches button), the roads are cut
/// back and joined by a junction with rounded corners - a branch leaving the
/// middle of a road makes a T, roads meeting end to end are simply joined.
/// Lane lines curve through each junction; they are the mesh's second part,
/// so give the Mesh Renderer a second material (white or yellow) to see them.
[ExecuteAlways]
[RequireComponent(typeof(SplineContainer), typeof(MeshFilter), typeof(MeshRenderer))]
public class SplineRoad : MonoBehaviour
{
    [Tooltip("Road width in metres.")]
    public float width = 8f;

    [Tooltip("How long one copy of the texture is along the road, in metres.")]
    public float textureLength = 8f;

    [Tooltip("Distance between cross-sections. Smaller = smoother curves, more triangles.")]
    public float segmentLength = 0.5f;

    [Header("Junctions")]
    [Tooltip("A material of their own for the junctions (where roads meet or cross) - e.g. the road without painted lines, since the road texture cannot follow every arm of a junction at once. Empty: the junctions use the road's material. When set, it becomes the Mesh Renderer's third material.")]
    public Material junctionMaterial;
    [Tooltip("How big one copy of the junction material's texture is on the ground, in metres (0 = the road's Texture Length).")]
    public float junctionTextureSize;

    [Header("Bends (for a texture that smears or tears in a turn)")]
    [Tooltip("How many strips the road is cut into across its width. 1 = as before. 8 or so stops the texture shearing in a bend (each strip is narrow, so it stretches evenly).")]
    [Range(1, 32)] public int widthSegments = 1;
    [Tooltip("In a bend tighter than half the road's width, the inside edge would cross over itself and the texture tears. On: the inside edge stops at the middle of the bend instead.")]
    public bool preventFolds;

    [Tooltip("Ignore the knots' heights and lay the whole road flat at this object's height, so every part lines up.")]
    public bool keepFlat = true;

    [Tooltip("Lifts the surface a little above whatever is under it, to stop flickering against the ground.")]
    public float heightOffset = 0.01f;

    [Header("Junctions (where knots are linked)")]
    [Tooltip("Radius of the curved corners between roads at a junction, in metres.")]
    public float cornerRadius = 4f;
    [Tooltip("Points per corner curve. More = rounder.")]
    public int cornerSegments = 10;

    [Header("Lane lines through junctions (second material)")]
    public bool junctionLines = true;
    public float lineWidth = 0.25f;
    public float dashLength = 1.5f;
    public float gapLength = 1.5f;

    private const float LineLift = 0.005f; // lines sit just above the surface

    private SplineContainer container;
    private Mesh mesh;
    private bool dirty = true;
    private string lastLinks = "";

    private void OnEnable()
    {
        container = GetComponent<SplineContainer>();
        Spline.Changed += OnSplineChanged;
        dirty = true;
        Rebuild();
    }

    private void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
    }

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    // Inspector values changed: rebuild on the next Update (building inside
    // OnValidate itself is not allowed for every operation).
    private void OnValidate()
    {
        dirty = true;
    }

    private void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if (container == null) return;
        foreach (var own in container.Splines)
        {
            if (own == spline)
            {
                dirty = true;
                return;
            }
        }
    }

    private void Update()
    {
        // Linking or unlinking knots doesn't count as a spline change, so in
        // the Editor also watch how many splines, knots and links there are.
        if (!Application.isPlaying && container != null)
        {
            string links = LinkSummary();
            if (links != lastLinks) dirty = true;
            KeepBranchPointsOnRoad();
        }

        if (dirty) Rebuild();
    }

    private string LinkSummary()
    {
        var text = new System.Text.StringBuilder();
        text.Append(container.Splines.Count).Append('/').Append(container.KnotLinkCollection.Count);
        foreach (var spline in container.Splines) text.Append('/').Append(spline.Count);
        return text.ToString();
    }

    /// A point on the first spline's centre line (local space, 't' 0-1 along
    /// it) and the road's sideways direction there (pointing right).
    public Vector3 PointOnRoad(float t, out Vector3 right)
    {
        right = Vector3.right;
        if (container == null) container = GetComponent<SplineContainer>();
        if (container == null || container.Splines.Count == 0 || container.Splines[0].Count < 2) return Vector3.zero;

        Spline spline = container.Splines[0];
        Vector3 forward = spline.EvaluateTangent(t);
        forward.y = 0f;
        if (forward.sqrMagnitude > 1e-6f) right = Vector3.Cross(Vector3.up, forward.normalized).normalized;
        return spline.EvaluatePosition(t);
    }

    /// BranchPoints can't be dragged off the road: each one is pulled back
    /// onto the nearest road edge (the side it was dragged to), so it only
    /// slides along the road.
    public void KeepBranchPointsOnRoad()
    {
        if (container == null) container = GetComponent<SplineContainer>();
        if (container == null) return;

        foreach (Transform child in transform)
        {
            if (!child.name.StartsWith(RoadBranch.PointName)) continue;

            Vector3 local = transform.InverseTransformPoint(child.position);
            float bestDistance = float.MaxValue;
            Vector3 edge = local;

            foreach (var spline in container.Splines)
            {
                if (spline == null || spline.Count < 2) continue;
                float distance = SplineUtility.GetNearestPoint(spline, local, out var nearest, out float t);
                if (distance >= bestDistance) continue;
                bestDistance = distance;

                Vector3 centre = nearest;
                Vector3 forward = spline.EvaluateTangent(t);
                forward.y = 0f;
                Vector3 right = forward.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, forward.normalized).normalized : Vector3.right;
                Vector3 offset = local - centre;
                offset.y = 0f;
                float side = Vector3.Dot(offset, right) >= 0f ? 1f : -1f;

                if (keepFlat) centre.y = 0f;
                edge = centre + right * (side * width * 0.5f);
                edge.y += heightOffset;
            }

            Vector3 world = transform.TransformPoint(edge);
            if ((world - child.position).sqrMagnitude > 1e-8f) child.position = world;
        }
    }

#if UNITY_EDITOR
    // BranchPoints (see RoadBranch) are empty objects - show them as yellow balls.
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        foreach (Transform child in transform)
            if (child.name.StartsWith(RoadBranch.PointName))
                Gizmos.DrawSphere(child.position, 0.6f);
    }
#endif

    // ---------- sampling the splines ----------

    /// One spline, measured: positions and directions at even steps, plus how
    /// far along the road each step is.
    private class Path
    {
        public readonly List<Vector3> positions = new List<Vector3>();
        public readonly List<Vector3> forwards = new List<Vector3>();
        public readonly List<float> distances = new List<float>();
        public float Length { get { return distances[distances.Count - 1]; } }
        public bool closed;

        /// Position and direction 'distance' metres along the road.
        public void At(float distance, out Vector3 position, out Vector3 forward)
        {
            distance = Mathf.Clamp(distance, 0f, Length);
            int i = 1;
            while (i < distances.Count - 1 && distances[i] < distance) i++;
            float span = distances[i] - distances[i - 1];
            float f = span > 1e-6f ? (distance - distances[i - 1]) / span : 0f;
            position = Vector3.Lerp(positions[i - 1], positions[i], f);
            forward = Vector3.Lerp(forwards[i - 1], forwards[i], f).normalized;
            if (forward.sqrMagnitude < 1e-6f) forward = forwards[i];
        }

        /// How far along the road the spline parameter 't' (0-1) is.
        public float DistanceAt(float t)
        {
            float exact = t * (distances.Count - 1);
            int i = Mathf.Clamp((int)exact, 0, distances.Count - 2);
            return Mathf.Lerp(distances[i], distances[i + 1], exact - i);
        }
    }

    private Path Measure(Spline spline)
    {
        if (spline == null || spline.Count < 2) return null;
        float length = spline.GetLength();
        if (length < 0.01f) return null;

        var path = new Path { closed = spline.Closed };
        int sections = Mathf.Max(2, Mathf.CeilToInt(length / Mathf.Max(0.05f, segmentLength)) + 1);

        for (int i = 0; i < sections; i++)
        {
            float t = i / (float)(sections - 1);
            Vector3 position = spline.EvaluatePosition(t);
            Vector3 forward = spline.EvaluateTangent(t);
            if (keepFlat) position.y = 0f;

            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = i > 0 ? path.forwards[i - 1] : Vector3.forward;

            // Measure the real distance, so the texture keeps the same size
            // on tight curves and long straights.
            float distance = i == 0 ? 0f : path.distances[i - 1] + Vector3.Distance(path.positions[i - 1], position);

            path.positions.Add(position);
            path.forwards.Add(forward.normalized);
            path.distances.Add(distance);
        }
        return path;
    }

    // ---------- junctions ----------

    private class Junction
    {
        public Vector3 centre;
        public readonly List<JunctionShape.Arm> arms = new List<JunctionShape.Arm>();
    }

    /// Finds every group of linked knots, adds a junction for it and marks
    /// the stretch of each road it covers (so the road isn't drawn there).
    private List<Junction> FindJunctions(List<Path> paths, List<List<Vector2>> cuts)
    {
        var junctions = new List<Junction>();
        var done = new HashSet<string>();
        var links = container.KnotLinkCollection;
        // From the centre to each arm's mouth: room for a full corner curve.
        float reach = width * 0.5f + cornerRadius + 0.5f;

        for (int s = 0; s < container.Splines.Count; s++)
        {
            Spline spline = container.Splines[s];
            if (paths[s] == null) continue;

            for (int k = 0; k < spline.Count; k++)
            {
                var index = new SplineKnotIndex(s, k);
                if (done.Contains(s + ":" + k)) continue;
                if (!links.TryGetKnotLinks(index, out IReadOnlyList<SplineKnotIndex> linked) || linked.Count < 2) continue;

                var junction = new Junction();
                bool centreSet = false;

                foreach (var knot in linked)
                {
                    done.Add(knot.Spline + ":" + knot.Knot);
                    if (knot.Spline < 0 || knot.Spline >= paths.Count || paths[knot.Spline] == null) continue;

                    Path path = paths[knot.Spline];
                    Spline owner = container.Splines[knot.Spline];
                    float at = path.DistanceAt(owner.CurveToSplineT(knot.Knot));

                    if (!centreSet)
                    {
                        path.At(at, out junction.centre, out _);
                        centreSet = true;
                    }

                    bool isStart = knot.Knot == 0 && !path.closed;
                    bool isEnd = knot.Knot == owner.Count - 1 && !path.closed;

                    // The road leaves the junction forwards (unless this is
                    // its last knot) and backwards (unless it's its first).
                    if (!isEnd) AddArm(junction, path, Mathf.Min(at + reach, path.Length), +1f);
                    if (!isStart) AddArm(junction, path, Mathf.Max(at - reach, 0f), -1f);

                    cuts[knot.Spline].Add(new Vector2(isStart ? -1f : at - reach, isEnd ? path.Length + 1f : at + reach));
                }

                if (junction.arms.Count >= 2)
                {
                    JunctionShape.SortAround(junction.arms, junction.centre);
                    junctions.Add(junction);
                }
            }
        }
        return junctions;
    }

    private static void AddArm(Junction junction, Path path, float distance, float direction)
    {
        path.At(distance, out Vector3 position, out Vector3 forward);
        Vector3 outward = forward * direction;
        outward.y = 0f;
        junction.arms.Add(new JunctionShape.Arm
        {
            position = position,
            outward = outward.normalized,
            drawLine = true,
            bend = 0.5f,
        });
    }

    // ---------- building the mesh ----------

    public void Rebuild()
    {
        dirty = false;
        if (container == null) container = GetComponent<SplineContainer>();
        if (container == null) return;
        lastLinks = LinkSummary();

        if (mesh == null)
        {
            // Not saved into the scene: it is rebuilt from the spline whenever
            // the scene opens, so the scene file stays small.
            mesh = new Mesh { name = "SplineRoad" };
            mesh.hideFlags = HideFlags.DontSave;
        }

        var paths = new List<Path>();
        var cuts = new List<List<Vector2>>();
        foreach (var spline in container.Splines)
        {
            paths.Add(Measure(spline));
            cuts.Add(new List<Vector2>());
        }

        List<Junction> junctions = FindJunctions(paths, cuts);

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var surface = new List<int>();
        var lines = new List<int>();
        // With a material of their own the junctions are a third part of the mesh; otherwise they are road surface.
        var crossings = junctionMaterial != null ? new List<int>() : surface;

        for (int i = 0; i < paths.Count; i++)
            if (paths[i] != null) AddRoad(paths[i], cuts[i], vertices, uvs, surface);

        var shape = new JunctionShape.Settings
        {
            width = width, cornerRadius = cornerRadius, cornerSegments = cornerSegments,
            textureSize = junctionMaterial != null && junctionTextureSize > 0f ? junctionTextureSize : textureLength, lineWidth = lineWidth, dashLength = dashLength, gapLength = gapLength,
        };
        foreach (var junction in junctions)
        {
            float y = junction.centre.y + heightOffset;
            JunctionShape.AddSurface(junction.arms, junction.centre, y, shape, vertices, uvs, crossings);
            if (junctionLines)
                JunctionShape.AddLaneLines(junction.arms, junction.centre, y + LineLift, shape, vertices, uvs, lines);
        }

        mesh.Clear();
        bool ownJunctions = junctionMaterial != null;
        mesh.subMeshCount = ownJunctions ? 3 : 2; // 0 = road surface, 1 = lane lines, 2 = junctions (when they have their own material)
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(surface, 0);
        mesh.SetTriangles(lines, 1);
        if (ownJunctions)
        {
            mesh.SetTriangles(crossings, 2);
            // The Mesh Renderer's third material is the junctions': kept in step with the field.
            var rend = GetComponent<MeshRenderer>();
            Material[] mats = rend.sharedMaterials;
            if (mats.Length < 3 || mats[2] != junctionMaterial)
            {
                var three = new Material[3];
                for (int m = 0; m < 3; m++) three[m] = m < mats.Length ? mats[m] : null;
                if (three[1] == null) three[1] = three[0];   // no line material was set: the lines keep showing as road
                three[2] = junctionMaterial;
                rend.sharedMaterials = three;
            }
        }
        mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // needed for normal maps
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    /// One road as strips of quads, skipping the stretches that junctions
    /// cover. Each strip starts and ends exactly where a junction arm's mouth
    /// is, so road and junction meet edge to edge.
    private void AddRoad(Path path, List<Vector2> cuts, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        float length = path.Length;

        // The parts of the road that are left once the junctions are cut out.
        cuts.Sort((a, b) => a.x.CompareTo(b.x));
        var pieces = new List<Vector2>();
        float from = 0f;
        foreach (var cut in cuts)
        {
            if (cut.x > from) pieces.Add(new Vector2(from, Mathf.Min(cut.x, length)));
            from = Mathf.Max(from, cut.y);
        }
        if (from < length) pieces.Add(new Vector2(from, length));

        foreach (var piece in pieces)
        {
            if (piece.y - piece.x < 0.01f) continue;

            // Cross-sections: the piece's two ends plus every measured step between.
            var stations = new List<float> { piece.x };
            foreach (float d in path.distances)
                if (d > piece.x + 1e-4f && d < piece.y - 1e-4f) stations.Add(d);
            stations.Add(piece.y);

            AddStrip(path, stations, vertices, uvs, triangles);
        }
    }

    private void AddStrip(Path path, List<float> stations, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        float halfWidth = width * 0.5f;
        float repeat = Mathf.Max(0.01f, textureLength);
        int first = vertices.Count;
        int columns = Mathf.Clamp(widthSegments, 1, 32);
        int perStation = columns + 1;

        // Each cross-section's middle and direction first: the bend of the
        // road at a cross-section comes from its neighbours' directions.
        var centres = new Vector3[stations.Count];
        var forwards = new Vector3[stations.Count];
        for (int i = 0; i < stations.Count; i++)
        {
            path.At(stations[i], out centres[i], out forwards[i]);
            centres[i].y += heightOffset;
        }

        for (int i = 0; i < stations.Count; i++)
        {
            Vector3 centre = centres[i], forward = forwards[i];

            // Sideways direction on the ground, at right angles to the road.
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float v = stations[i] / repeat;

            // How far to each side the road can reach here before its edge
            // would cross over itself: on the inside of a bend, no further
            // than the middle of the bend's circle.
            float leftReach = halfWidth, rightReach = halfWidth;
            if (preventFolds && stations.Count > 2)
            {
                int before = Mathf.Max(0, i - 1), after = Mathf.Min(stations.Count - 1, i + 1);
                float span = stations[after] - stations[before];
                // + = the road bends to the right here, - = to the left; 1 / |bend| is the radius.
                float bend = span > 1e-4f ? Vector3.Dot(forwards[after] - forwards[before], right) / span : 0f;
                if (bend > 1e-4f) rightReach = Mathf.Min(halfWidth, 0.96f / bend);
                else if (bend < -1e-4f) leftReach = Mathf.Min(halfWidth, 0.96f / -bend);
            }

            for (int k = 0; k <= columns; k++)
            {
                float u = (float)k / columns;
                float across = Mathf.Lerp(-halfWidth, halfWidth, u);
                across = Mathf.Clamp(across, -leftReach, rightReach);
                vertices.Add(centre + right * across);
                uvs.Add(new Vector2(u, v));
            }

            if (i == 0) continue;

            // Clockwise seen from above, so the surface faces up.
            int row0 = first + (i - 1) * perStation, row1 = row0 + perStation;
            for (int k = 0; k < columns; k++)
            {
                int left0 = row0 + k, right0 = left0 + 1, left1 = row1 + k, right1 = left1 + 1;
                triangles.Add(left0); triangles.Add(left1); triangles.Add(right1);
                triangles.Add(left0); triangles.Add(right1); triangles.Add(right0);
            }
        }
    }
}
