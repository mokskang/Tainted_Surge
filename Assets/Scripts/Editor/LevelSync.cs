using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Every level scene carries its own copy of the Player, the skill panel
/// and the enemy spawner, so a number changed in one level stays in that
/// level. This copies the open scene's settings onto the same objects in
/// the other level scenes:
///
///   Tools > Tainted Surge > Copy Player, Skills and Spawner To Other Levels
///
/// What is copied: every value of every script on the objects named in
/// 'Roots' and on their children (matched by name) - numbers, ticks,
/// texts, colours, curves, and links to assets (prefabs, materials,
/// sprites). What is left alone: links to objects in the scene (each
/// level keeps its own), where things stand (Transforms), and components
/// that aren't scripts. Nothing is added or removed: an object or script
/// that only one side has is reported in the Console and skipped.
///
/// The other levels are every enabled scene in Build Settings that has a
/// root object called Player. They are opened, changed, saved and closed
/// again; the open scene is not touched.
public static class LevelSync
{
    /// Root objects whose scripts are copied (with everything under them).
    private static readonly string[] Roots = { "Player", "SkillUpgradeUI", "EnemySpawner", "GemSpawner" };

    [MenuItem("Tools/Tainted Surge/Copy Player, Skills and Spawner To Other Levels")]
    private static void CopyToOtherLevels()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Level sync", "Stop Play first.", "OK");
            return;
        }

        Scene source = SceneManager.GetActiveScene();
        if (FindRoot(source, "Player") == null)
        {
            EditorUtility.DisplayDialog("Level sync", "The open scene '" + source.name + "' has no root object called Player.", "OK");
            return;
        }
        if (source.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var targets = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.enabled && s.path != source.path) targets.Add(s.path);

        if (!EditorUtility.DisplayDialog("Level sync",
                "Copy the script settings of " + string.Join(", ", Roots) + " from '" + source.name + "' to the other levels in Build Settings?\n\n"
                + "Their own values are overwritten. Links to scene objects and positions are kept.", "Copy", "Cancel")) return;

        int changedScenes = 0, copied = 0;
        var notes = new List<string>();
        foreach (string path in targets)
        {
            Scene target = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (FindRoot(target, "Player") == null) continue;   // the menu, not a level

                int before = copied;
                foreach (string rootName in Roots)
                {
                    GameObject from = FindRoot(source, rootName), to = FindRoot(target, rootName);
                    if (from == null) continue;
                    if (to == null) { notes.Add(target.name + ": no root object '" + rootName + "'"); continue; }
                    copied += CopyHierarchy(from.transform, to.transform, target.name, notes);
                }
                if (copied > before)
                {
                    EditorSceneManager.MarkSceneDirty(target);
                    EditorSceneManager.SaveScene(target);
                    changedScenes++;
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(target, true);
            }
        }

        foreach (string note in notes) Debug.LogWarning("Level sync - skipped: " + note);
        Debug.Log("Level sync: " + copied + " scripts copied from '" + source.name + "' into " + changedScenes + " level(s)."
                + (notes.Count > 0 ? " " + notes.Count + " thing(s) skipped - see the warnings above." : ""));
        EditorUtility.DisplayDialog("Level sync", copied + " scripts copied into " + changedScenes + " level(s)."
                + (notes.Count > 0 ? "\n" + notes.Count + " thing(s) were skipped - see the Console." : ""), "OK");
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name) return go;
        return null;
    }

    /// Copies the scripts of 'from' and of every child that 'to' also has (by name).
    private static int CopyHierarchy(Transform from, Transform to, string sceneName, List<string> notes)
    {
        int count = CopyScripts(from.gameObject, to.gameObject, sceneName, notes);
        foreach (Transform child in from)
        {
            Transform match = to.Find(child.name);
            if (match == null) { notes.Add(sceneName + ": no '" + PathOf(child) + "'"); continue; }
            count += CopyHierarchy(child, match, sceneName, notes);
        }
        return count;
    }

    private static int CopyScripts(GameObject from, GameObject to, string sceneName, List<string> notes)
    {
        int count = 0;
        var seen = new Dictionary<System.Type, int>();
        foreach (MonoBehaviour script in from.GetComponents<MonoBehaviour>())
        {
            if (script == null) continue;   // a missing script
            System.Type type = script.GetType();
            int index;
            seen.TryGetValue(type, out index);
            seen[type] = index + 1;

            Component[] same = to.GetComponents(type);
            if (index >= same.Length) { notes.Add(sceneName + ": '" + PathOf(to.transform) + "' has no " + type.Name); continue; }

            if (CopyValues(script, same[index])) count++;
        }
        return count;
    }

    /// Every value but links to scene objects. True when something changed.
    private static bool CopyValues(Object from, Object to)
    {
        var source = new SerializedObject(from);
        var target = new SerializedObject(to);
        SerializedProperty p = source.GetIterator();
        bool into = true;
        while (p.Next(into))
        {
            into = true;
            if (p.propertyPath == "m_Script" || p.propertyPath.StartsWith("m_ObjectHideFlags") || p.propertyPath.StartsWith("m_Prefab")
                || p.propertyPath.StartsWith("m_CorrespondingSourceObject") || p.propertyPath.StartsWith("m_GameObject")
                || p.propertyPath.StartsWith("m_EditorHideFlags") || p.propertyPath.StartsWith("m_EditorClassIdentifier")
                || p.propertyPath == "m_Name")
            {
                into = false;
                continue;
            }

            if (p.propertyType == SerializedPropertyType.Generic) continue;       // a group or a list: its parts follow

            if (p.propertyType == SerializedPropertyType.ObjectReference)
            {
                Object link = p.objectReferenceValue;
                if (link != null && !EditorUtility.IsPersistent(link)) continue;  // an object of that scene: the other level keeps its own
                SerializedProperty there = target.FindProperty(p.propertyPath);
                if (there != null && there.objectReferenceValue != null && !EditorUtility.IsPersistent(there.objectReferenceValue) && link == null) continue;
            }
            if (p.propertyType == SerializedPropertyType.ManagedReference || p.propertyType == SerializedPropertyType.ExposedReference) continue;

            target.CopyFromSerializedProperty(p);
        }
        return target.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string PathOf(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
