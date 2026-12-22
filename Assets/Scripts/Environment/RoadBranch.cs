using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// Grows a side road out of a SplineRoad, inside the same object:
///
///  1. a knot is inserted into the road's spline at the point nearest to
///     'sidePoint' (the break point),
///  2. a new spline is added to the same Spline Container, starting at that
///     knot and heading toward the side 'sidePoint' is on, with a few knots
///     to drag,
///  3. the two knots are linked, so they move together and SplineRoad draws
///     a T junction there.
///
/// Used by the "Create Branches" button on SplineRoad.
public static class RoadBranch
{
    public const string PointName = "BranchPoint";

    // A new knot closer than this (metres) to an existing one reuses that knot.
    private const float ReuseKnotWithin = 0.5f;
    private const int BranchKnots = 3;

    /// Returns false when the road has no usable spline.
    public static bool Create(SplineRoad road, Vector3 sidePoint, float length)
    {
        var container = road.GetComponent<SplineContainer>();
        if (container == null) return false;

        // The spline closest to the point, and where on it (local space).
        float3 local = (float3)road.transform.InverseTransformPoint(sidePoint);
        int best = -1;
        float bestDistance = float.MaxValue, bestT = 0f;
        float3 bestPoint = float3.zero;

        for (int s = 0; s < container.Splines.Count; s++)
        {
            Spline candidate = container.Splines[s];
            if (candidate == null || candidate.Count < 2) continue;
            float distance = SplineUtility.GetNearestPoint(candidate, local, out float3 nearest, out float t);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = s;
                bestT = t;
                bestPoint = nearest;
            }
        }
        if (best < 0) return false;

        Spline spline = container.Splines[best];

        // Which side of the road the point is on decides where the branch goes.
        Vector3 along = spline.EvaluateTangent(bestT);
        along.y = 0f;
        if (along.sqrMagnitude < 1e-6f) return false;
        along.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, along);
        Vector3 toPoint = (Vector3)local - (Vector3)bestPoint;
        Vector3 outward = Vector3.Dot(toPoint, right) >= 0f ? right : -right;

        // ---- 1. the break point: a knot on the road ----
        int knot = KnotAt(spline, bestT, bestPoint);

        // ---- 2. the new road, starting there ----
        Vector3 start = spline[knot].Position;
        Spline branch = container.AddSpline();
        for (int i = 0; i < BranchKnots; i++)
        {
            Vector3 position = start + outward * (Mathf.Max(1f, length) * i / (BranchKnots - 1));
            branch.Add(new BezierKnot((float3)position), TangentMode.AutoSmooth);
        }
        int branchIndex = container.Splines.Count - 1;

        // ---- 3. link them: one junction ----
        container.LinkKnots(new SplineKnotIndex(best, knot), new SplineKnotIndex(branchIndex, 0));

        road.Rebuild();
        return true;
    }

    /// The index of the knot at 't' on the spline - an existing one if it is
    /// right there, otherwise a new one inserted into the curve.
    private static int KnotAt(Spline spline, float t, float3 point)
    {
        for (int k = 0; k < spline.Count; k++)
            if (math.distance(spline[k].Position, point) < ReuseKnotWithin)
                return k;

        int curve = spline.SplineToCurveT(t, out float curveT);
        int index = Mathf.Clamp(curve + 1, 1, spline.Count);
        spline.Insert(index, new BezierKnot(point), TangentMode.AutoSmooth);
        return index;
    }
}
