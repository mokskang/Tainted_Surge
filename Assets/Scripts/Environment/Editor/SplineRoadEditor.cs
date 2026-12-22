using UnityEditor;
using UnityEngine;

/// Branch buttons under a SplineRoad in the Inspector (undoable with Ctrl+Z).
///
/// 1. "Add Branch Point" puts a child called BranchPoint beside the road.
///    Move it to where the side road should leave, on the side it should go.
/// 2. "Create Branches" breaks the road at each BranchPoint (a new knot),
///    grows a new linked spline in this same object from there - the road
///    draws a T junction where they meet - and removes the point.
[CustomEditor(typeof(SplineRoad))]
public class SplineRoadEditor : Editor
{
    private const float BranchLength = 20f;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var road = (SplineRoad)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Branches", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Branch Point")) AddBranchPoint(road);
        if (GUILayout.Button("Create Branches")) CreateBranches(road);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox("Move each BranchPoint (yellow ball) next to the road where a side road should start, "
                              + "on the side it should go, then press Create Branches.", MessageType.Info);
    }

    private static void AddBranchPoint(SplineRoad road)
    {
        var point = new GameObject(RoadBranch.PointName).transform;
        point.SetParent(road.transform, false);

        // Halfway along the road, just off its right edge.
        Vector3 centre = road.transform.TransformPoint(road.PointOnRoad(0.5f, out Vector3 right));
        point.position = centre + road.transform.TransformDirection(right) * (road.width * 0.5f + 1f);

        Undo.RegisterCreatedObjectUndo(point.gameObject, "Add Branch Point");
        Selection.activeTransform = point;
    }

    private static void CreateBranches(SplineRoad road)
    {
        var container = road.GetComponent<UnityEngine.Splines.SplineContainer>();
        int made = 0;
        for (int i = road.transform.childCount - 1; i >= 0; i--)
        {
            Transform point = road.transform.GetChild(i);
            if (!point.name.StartsWith(RoadBranch.PointName)) continue;

            Undo.RecordObject(container, "Create Branch");
            if (!RoadBranch.Create(road, point.position, BranchLength)) continue;

            Undo.DestroyObjectImmediate(point.gameObject);
            made++;
        }

        Debug.Log("SplineRoad '" + road.name + "': created " + made + " branch(es)."
                + (made == 0 ? " Add a BranchPoint first." : ""), road);
    }
}
