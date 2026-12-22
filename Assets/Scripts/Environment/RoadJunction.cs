using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// A flat road junction (T, cross, Y...) that joins SplineRoads.
///
/// Every child object is one "arm": the place where a road comes in. Put
/// the arm at the end of the road and point its blue (Z) arrow outward,
/// along the road away from the junction. The junction builds a flat
/// surface: a straight edge across each arm (Width wide), with rounded,
/// inward-curving corners between neighbouring arms, like the kerbs at a
/// real crossroads.
///
/// The buttons in the Inspector make a T, cross or Y layout, add an arm,
/// and snap every arm onto the nearest SplineRoad end so the edges, the
/// direction and the height line up exactly.
///
/// Lane lines: from the middle of every arm a dashed line runs in along its
/// road and curves to the child called "Hub" (the junction's centre when
/// there is none) - drag the Hub to steer them, and set each arm's bend or
/// switch its line off on its RoadJunctionArm. The lines are the mesh's
/// second part: give the Mesh Renderer a second material (white or yellow)
/// to see them.
///
/// Keep this object in the middle of the junction. The mesh rebuilds in the
/// Editor whenever an arm or the Hub is moved or a setting changes.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class RoadJunction : MonoBehaviour
{
    [Tooltip("Width of every road that joins here, in metres. Snapping copies it from the roads.")]
    public float width = 8f;

    [Tooltip("Radius of the curved corners between the roads, in metres.")]
    public float cornerRadius = 4f;

    [Tooltip("Points per corner curve. More = rounder.")]
    public int cornerSegments = 10;

    [Tooltip("How big one copy of the texture is, in metres (use the material with Tiling 1 x 1).")]
    public float textureSize = 8f;

    [Tooltip("Lifts the surface a little above whatever is under it - a bit more than a SplineRoad (0.01), so a junction laid over a road covers it.")]
    public float heightOffset = 0.015f;

    [Tooltip("How far away (metres) a road end can be and still be found by Snap.")]
    public float snapDistance = 12f;

    [Header("Lane lines (second material on the Mesh Renderer)")]
    public bool drawLines = true;
    public float lineWidth = 0.25f;
    public float dashLength = 1.5f;
    public float gapLength = 1.5f;

    public const string HubName = "Hub";
    private const float LineLift = 0.005f; // lines sit just above the surface

    private Mesh mesh;
    private string lastLayout = "";

    private void OnEnable()
    {
        lastLayout = "";
        Rebuild();
    }

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    private void OnValidate()
    {
        lastLayout = ""; // rebuild on the next Update
    }

    // In the Editor: rebuild whenever an arm or a setting changed. While the
    // game runs the junction never changes, so it is built once.
    private void Update()
    {
        if (Application.isPlaying && mesh != null) return;

        string layout = Layout();
        if (layout != lastLayout) Rebuild();
    }

    /// A short text describing the arms and settings - when it changes, the
    /// mesh is out of date.
    private string Layout()
    {
        var text = new System.Text.StringBuilder();
        text.Append(width).Append(cornerRadius).Append(cornerSegments).Append(textureSize).Append(heightOffset);
        text.Append(drawLines).Append(lineWidth).Append(dashLength).Append(gapLength);
        foreach (Transform child in transform)
        {
            text.Append(child.name).Append(child.localPosition.ToString("F4")).Append(child.localRotation.ToString("F4"));
            var settings = child.GetComponent<RoadJunctionArm>();
            if (settings != null) text.Append(settings.drawLine).Append(settings.bend);
        }
        return text.ToString();
    }

    // ---------- building the mesh ----------

    public void Rebuild()
    {
        lastLayout = Layout();

        if (mesh == null)
        {
            mesh = new Mesh { name = "RoadJunction" };
            mesh.hideFlags = HideFlags.DontSave; // rebuilt from the arms, not saved in the scene
        }
        mesh.Clear();
        mesh.subMeshCount = 2; // 0 = road surface, 1 = lane lines

        List<JunctionShape.Arm> arms = CollectArms();
        JunctionShape.Settings shape = Shape;

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var surface = new List<int>();
        var lines = new List<int>();

        JunctionShape.AddSurface(arms, Vector3.zero, heightOffset, shape, vertices, uvs, surface);
        if (drawLines && surface.Count > 0)
            JunctionShape.AddLaneLines(arms, HubPosition, heightOffset + LineLift, shape, vertices, uvs, lines);

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(surface, 0);
        mesh.SetTriangles(lines, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // needed for normal maps
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private JunctionShape.Settings Shape
    {
        get
        {
            return new JunctionShape.Settings
            {
                width = width, cornerRadius = cornerRadius, cornerSegments = cornerSegments,
                textureSize = textureSize, lineWidth = lineWidth, dashLength = dashLength, gapLength = gapLength,
            };
        }
    }

    private List<JunctionShape.Arm> CollectArms()
    {
        var arms = new List<JunctionShape.Arm>();
        foreach (Transform child in transform)
        {
            if (child.name == HubName) continue;

            Vector3 position = child.localPosition;
            position.y = 0f;

            // The arm's blue arrow, laid flat; if it points nowhere useful,
            // fall back to "away from the centre".
            Vector3 outward = transform.InverseTransformDirection(child.forward);
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-6f) outward = position;
            if (outward.sqrMagnitude < 1e-6f) continue;
            outward.Normalize();

            var settings = child.GetComponent<RoadJunctionArm>();
            arms.Add(new JunctionShape.Arm
            {
                position = position,
                outward = outward,
                drawLine = settings == null || settings.drawLine,
                bend = settings != null ? settings.bend : 0.5f,
            });
        }

        JunctionShape.SortAround(arms, Vector3.zero);
        return arms;
    }

    /// The Hub's position (local, flat), or the centre without one.
    public Vector3 HubPosition
    {
        get
        {
            Transform hub = transform.Find(HubName);
            if (hub == null) return Vector3.zero;
            Vector3 p = hub.localPosition;
            p.y = 0f;
            return p;
        }
    }

    // ---------- layouts and snapping (the Inspector buttons) ----------

    /// How far from the centre the buttons put a new arm: far enough for a
    /// full corner curve between neighbouring roads.
    public float DefaultArmDistance
    {
        get { return width * 0.5f + cornerRadius + 1f; }
    }

    /// A new arm at 'angle' degrees (0 = +Z, clockwise seen from above),
    /// 'distance' from the centre, pointing outward.
    public Transform AddArm(float angle, float distance)
    {
        var arm = new GameObject("Arm").transform;
        arm.SetParent(transform, false);
        arm.gameObject.AddComponent<RoadJunctionArm>();
        Quaternion facing = Quaternion.Euler(0f, angle, 0f);
        arm.localRotation = facing;
        arm.localPosition = facing * Vector3.forward * distance;
        return arm;
    }

    /// The point the lane lines curve to, at the junction's centre.
    public Transform AddHub()
    {
        var hub = new GameObject(HubName).transform;
        hub.SetParent(transform, false);
        hub.localPosition = Vector3.zero;
        return hub;
    }

    /// Moves every arm onto the nearest SplineRoad end (within Snap
    /// Distance), points it along that road, takes the road's width, and
    /// puts the junction at the road's height. Returns how many arms snapped.
    public int SnapArmsToRoads()
    {
        var ends = new List<RoadEnd>();
        foreach (var road in FindObjectsOfType<SplineRoad>())
            CollectEnds(road, ends);

        int snapped = 0;
        var used = new HashSet<int>();

        foreach (Transform arm in transform)
        {
            if (arm.name == HubName) continue;

            int best = -1;
            float bestDistance = snapDistance;
            for (int i = 0; i < ends.Count; i++)
            {
                if (used.Contains(i)) continue;
                Vector3 offset = ends[i].position - arm.position;
                offset.y = 0f;
                float d = offset.magnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            if (best < 0) continue;

            RoadEnd end = ends[best];
            used.Add(best);

            if (snapped == 0)
            {
                // The first road found decides the width and the height.
                width = end.width;
                Vector3 position = transform.position;
                position.y = end.height;
                transform.position = position;
            }

            arm.position = new Vector3(end.position.x, transform.position.y, end.position.z);
            arm.rotation = Quaternion.LookRotation(end.outward, Vector3.up);
            snapped++;
        }

        Rebuild();
        return snapped;
    }

    private struct RoadEnd
    {
        public Vector3 position; // world
        public Vector3 outward;  // along the road, away from this end
        public float width;
        public float height;     // world height of the road object (its surface sits at this + its offset)
    }

    private static void CollectEnds(SplineRoad road, List<RoadEnd> ends)
    {
        var container = road.GetComponent<SplineContainer>();
        if (container == null) return;

        Transform t = road.transform;
        foreach (var spline in container.Splines)
        {
            if (spline == null || spline.Count < 2 || spline.Closed) continue;

            for (int e = 0; e < 2; e++)
            {
                float at = e == 0 ? 0f : 1f;
                Vector3 position = t.TransformPoint((Vector3)spline.EvaluatePosition(at));
                Vector3 tangent = t.TransformDirection((Vector3)spline.EvaluateTangent(at));
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 1e-6f) continue;
                tangent.Normalize();

                // The junction sits beyond this end of the road, so "away
                // from the junction" is along the road at the start and
                // back along it at the end.
                ends.Add(new RoadEnd
                {
                    position = position,
                    outward = e == 0 ? tangent : -tangent,
                    width = road.width,
                    height = t.position.y,
                });
            }
        }
    }
}
