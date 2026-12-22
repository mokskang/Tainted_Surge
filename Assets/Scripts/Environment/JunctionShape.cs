using System.Collections.Generic;
using UnityEngine;

/// The shape of a flat road junction, shared by RoadJunction (a junction
/// object you place yourself) and SplineRoad (junctions where its own
/// splines are linked together).
///
/// A junction is a set of arms - the places where a road comes in. Around
/// them it draws a straight edge across each arm's mouth, rounded
/// inward-curving corners between neighbouring arms (like kerbs at a real
/// crossroads) and dashed lane lines from each arm to a hub point.
/// Everything is flat, on the ground plane (x, z).
public static class JunctionShape
{
    public struct Arm
    {
        public Vector3 position;  // middle of the mouth, where the road meets the junction (flat)
        public Vector3 outward;   // along the road, away from the junction (flat, normalised)
        public bool drawLine;
        public float bend;        // 0-1, how wide the lane line curves toward the hub
    }

    public struct Settings
    {
        public float width;
        public float cornerRadius;
        public int cornerSegments;
        public float textureSize;
        public float lineWidth;
        public float dashLength;
        public float gapLength;
    }

    // Between two arms this close to opposite each other (or further round)
    // the edge is simply straight - e.g. the far side of a T.
    private const float StraightAboveDegrees = 170f;
    private const int LineSamples = 48;

    /// Sorts the arms anticlockwise (seen from above) around 'centre'.
    public static void SortAround(List<Arm> arms, Vector3 centre)
    {
        arms.Sort((a, b) => Mathf.Atan2(a.position.z - centre.z, a.position.x - centre.x)
                     .CompareTo(Mathf.Atan2(b.position.z - centre.z, b.position.x - centre.x)));
    }

    // ---------- the surface ----------

    /// Adds the junction surface: a fan of triangles from 'centre' to the
    /// outline. Every point of a junction's edge can be seen from its middle,
    /// so this covers it with no gaps. The arms must be sorted (SortAround).
    public static void AddSurface(List<Arm> arms, Vector3 centre, float y, Settings s,
                                  List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        List<Vector3> outline = Outline(arms, s);
        if (outline.Count < 3) return;

        float size = Mathf.Max(0.01f, s.textureSize);
        int first = vertices.Count;
        vertices.Add(new Vector3(centre.x, y, centre.z));
        uvs.Add(new Vector2(centre.x / size, centre.z / size));

        foreach (var p in outline)
        {
            vertices.Add(new Vector3(p.x, y, p.z));
            uvs.Add(new Vector2(p.x / size, p.z / size));
        }

        for (int i = 0; i < outline.Count; i++)
        {
            int a = first + 1 + i;
            int b = first + 1 + (i + 1) % outline.Count;
            // The outline runs anticlockwise seen from above; Unity's front
            // faces are clockwise, so go centre -> b -> a.
            triangles.Add(first); triangles.Add(b); triangles.Add(a);
        }
    }

    /// The junction's edge, anticlockwise: across each arm's mouth, then a
    /// curved corner (or a straight edge) to the next arm.
    public static List<Vector3> Outline(List<Arm> arms, Settings s)
    {
        var outline = new List<Vector3>();
        if (arms.Count < 2) return outline;

        float halfWidth = s.width * 0.5f;

        for (int i = 0; i < arms.Count; i++)
        {
            Arm arm = arms[i];
            Arm next = arms[(i + 1) % arms.Count];

            // Left = the anticlockwise side, looking outward along the arm.
            Vector3 left = new Vector3(-arm.outward.z, 0f, arm.outward.x);
            Vector3 nextLeft = new Vector3(-next.outward.z, 0f, next.outward.x);

            Vector3 rightCorner = arm.position - left * halfWidth;   // first point of this arm's mouth
            Vector3 leftCorner = arm.position + left * halfWidth;    // last point of this arm's mouth
            Vector3 nextRightCorner = next.position - nextLeft * halfWidth;

            outline.Add(rightCorner);
            outline.Add(leftCorner);
            AddCorner(outline, leftCorner, arm.outward, nextRightCorner, next.outward, s);
        }
        return outline;
    }

    /// The edge from one arm's left corner to the next arm's right corner.
    /// Both kerbs run inward from their mouths; where they would meet, the
    /// corner is rounded off with an arc of 'cornerRadius'.
    private static void AddCorner(List<Vector3> outline, Vector3 from, Vector3 fromOutward,
                                  Vector3 to, Vector3 toOutward, Settings s)
    {
        float between = Vector3.Angle(fromOutward, toOutward);
        if (between >= StraightAboveDegrees || between < 1f) return; // straight edge: nothing to add

        // Where the two kerb lines cross: from + fromOutward * a = to + toOutward * b.
        if (!Intersect(from, fromOutward, to, toOutward, out Vector3 meet)) return;

        // The kerbs must reach the crossing point by heading inward
        // (against 'outward'); otherwise this arm layout is unusual and a
        // straight edge is the safe choice.
        float alongFrom = Vector3.Dot(from - meet, fromOutward);
        float alongTo = Vector3.Dot(to - meet, toOutward);
        if (alongFrom < 0f || alongTo < 0f) return;

        // Rounded corner: tangent to both kerbs. The arc must start between
        // the crossing point and the arm's mouth, so the radius is limited.
        float halfAngle = between * 0.5f * Mathf.Deg2Rad;
        float tangentLength = s.cornerRadius / Mathf.Tan(halfAngle);
        tangentLength = Mathf.Min(tangentLength, alongFrom, alongTo);
        float radius = tangentLength * Mathf.Tan(halfAngle);

        if (radius < 0.01f)
        {
            outline.Add(meet); // sharp corner
            return;
        }

        Vector3 start = meet + fromOutward * tangentLength;
        Vector3 end = meet + toOutward * tangentLength;
        Vector3 bisector = (fromOutward + toOutward).normalized;
        Vector3 centre = meet + bisector * (radius / Mathf.Sin(halfAngle));

        Vector3 startDir = (start - centre).normalized;
        Vector3 endDir = (end - centre).normalized;
        int segments = Mathf.Max(2, s.cornerSegments);

        for (int i = 0; i <= segments; i++)
        {
            Vector3 dir = Vector3.Slerp(startDir, endDir, i / (float)segments);
            outline.Add(centre + dir * radius);
        }
    }

    private static bool Intersect(Vector3 p, Vector3 d, Vector3 q, Vector3 e, out Vector3 point)
    {
        // Solve p + d * a = q + e * b on the ground plane (x, z).
        float denominator = d.x * e.z - d.z * e.x;
        point = Vector3.zero;
        if (Mathf.Abs(denominator) < 1e-6f) return false;

        float a = ((q.x - p.x) * e.z - (q.z - p.z) * e.x) / denominator;
        point = p + d * a;
        return true;
    }

    // ---------- lane lines ----------

    /// One dashed line per arm: it starts in the middle of the arm's mouth,
    /// heads inward along the road and curves to 'hub' (a quadratic Bezier
    /// whose middle point sits 'bend' of the way along the road's direction).
    public static void AddLaneLines(List<Arm> arms, Vector3 hub, float y, Settings s,
                                    List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        float halfLine = s.lineWidth * 0.5f;
        float period = Mathf.Max(0.01f, s.dashLength + s.gapLength);

        foreach (Arm arm in arms)
        {
            if (!arm.drawLine) continue;

            Vector3 start = arm.position;
            float reach = Vector3.Distance(start, hub);
            if (reach < 0.05f) continue;
            Vector3 control = start - arm.outward * (reach * Mathf.Clamp01(arm.bend));

            Vector3 previous = start;
            float travelled = 0f;

            for (int i = 1; i <= LineSamples; i++)
            {
                Vector3 point = Bezier(start, control, hub, i / (float)LineSamples);
                float step = Vector3.Distance(previous, point);

                // Each little piece is drawn if its start falls on a dash -
                // the same rhythm as a dashed line painted on the road.
                if (step > 1e-5f && Mathf.Repeat(travelled, period) < s.dashLength)
                    AddStrip(previous, point, step, halfLine, y, vertices, uvs, triangles);

                travelled += step;
                previous = point;
            }
        }
    }

    private static void AddStrip(Vector3 from, Vector3 to, float length, float halfWidth, float y,
                                 List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Vector3 along = (to - from) / length;
        Vector3 side = new Vector3(-along.z, 0f, along.x) * halfWidth;
        int first = vertices.Count;

        vertices.Add(new Vector3(from.x, y, from.z) - side);
        vertices.Add(new Vector3(from.x, y, from.z) + side);
        vertices.Add(new Vector3(to.x, y, to.z) - side);
        vertices.Add(new Vector3(to.x, y, to.z) + side);
        uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

        // 'side' points left of the direction of travel, so this order is
        // clockwise from above (facing up).
        triangles.Add(first + 1); triangles.Add(first + 3); triangles.Add(first + 2);
        triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first);
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return a * (u * u) + b * (2f * u * t) + c * (t * t);
    }
}
