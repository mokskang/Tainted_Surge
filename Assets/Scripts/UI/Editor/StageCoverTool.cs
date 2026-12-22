using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// Tools > Tainted Surge: the level's picture for the stage-select page (Assets/Resources/Covers/<scene name>.png).
///   Save Level Cover From Scene View   what the Scene window is looking at, drawn the way the game draws it (no
///                                      gizmos, no grid, no UI) - frame the shot in the Scene window, then use this.
///                                      Works without pressing Play. The forest's trees are shown withered; the
///                                      player and the pools on the ground (oil slicks, toxic puddles) are left out;
///                                      cracks and rivers are sunk into the ground as they are in play.
///   Save Level Cover (F10)             while playing: what the game view shows, without the HUD (StageCoverShot).
public static class StageCoverTool
{
    private const int Width = 1920, Height = 1080;

    [MenuItem("Tools/Tainted Surge/Save Level Cover From Scene View")]
    private static void FromSceneView() { SceneViewShot(true); }

    [MenuItem("Tools/Tainted Surge/Save Level Cover From Scene View (trees as they are)")]
    private static void FromSceneViewAsIs() { SceneViewShot(false); }

    private static void SceneViewShot(bool witherTrees)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null || view.camera == null)
        {
            EditorUtility.DisplayDialog("Save Level Cover", "Open a Scene window and look at the level the way the picture should show it, then use this command.", "OK");
            return;
        }

        // The forest as the pollution leaves it: every tree's dead look for the shot, then back as they were.
        var changed = new List<KeyValuePair<GameObject, bool>>();
        if (witherTrees)
            foreach (ForestTree tree in Object.FindObjectsOfType<ForestTree>())
            {
                if (tree.healthyLook != null) { changed.Add(new KeyValuePair<GameObject, bool>(tree.healthyLook, tree.healthyLook.activeSelf)); tree.healthyLook.SetActive(false); }
                if (tree.deadLook != null) { changed.Add(new KeyValuePair<GameObject, bool>(tree.deadLook, tree.deadLook.activeSelf)); tree.deadLook.SetActive(true); }
            }

        // Not in the picture: the player, and the pools lying about the level (oil slicks, toxic puddles).
        var hidden = new List<GameObject>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) hidden.Add(player);
        foreach (ToxicPuddle pool in Object.FindObjectsOfType<ToxicPuddle>()) hidden.Add(pool.gameObject);
        hidden.RemoveAll(g => g == null || !g.activeSelf);
        foreach (GameObject g in hidden) g.SetActive(false);

        // Cracks and rivers sunk into the ground, as they are in play (built for the shot, taken down after it).
        var sunk = new List<SunkenCrack>();
        foreach (SunkenCrack crack in Object.FindObjectsOfType<SunkenCrack>())
        {
            if (crack.Built || !crack.isActiveAndEnabled) continue;
            crack.Build();
            if (crack.Built) sunk.Add(crack);
        }

        // A camera of the game's kind standing where the Scene window's eye is.
        var go = new GameObject("CoverCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        Camera eye = view.camera;
        cam.transform.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
        cam.orthographic = eye.orthographic;
        cam.orthographicSize = eye.orthographicSize;
        cam.fieldOfView = eye.fieldOfView;
        cam.nearClipPlane = Mathf.Max(0.05f, eye.nearClipPlane);
        cam.farClipPlane = Mathf.Max(eye.farClipPlane, 1500f);
        Camera main = Camera.main;
        if (main != null)
        {
            cam.clearFlags = main.clearFlags;
            cam.backgroundColor = main.backgroundColor;
            cam.cullingMask = main.cullingMask;
            cam.allowHDR = main.allowHDR;
        }
        cam.cameraType = CameraType.Game;
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = target;
        cam.aspect = (float)Width / Height;
        cam.Render();

        RenderTexture before = RenderTexture.active;
        RenderTexture.active = target;
        var shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        shot.Apply();
        RenderTexture.active = before;

        cam.targetTexture = null;
        Object.DestroyImmediate(go);
        target.Release();
        Object.DestroyImmediate(target);
        foreach (var pair in changed) if (pair.Key != null) pair.Key.SetActive(pair.Value);
        foreach (GameObject g in hidden) if (g != null) g.SetActive(true);
        foreach (SunkenCrack crack in sunk) if (crack != null) crack.TakeDown();

        string folder = Path.Combine(Application.dataPath, "Resources/Covers");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, SceneManager.GetActiveScene().name + ".png");
        File.WriteAllBytes(file, shot.EncodeToPNG());
        Object.DestroyImmediate(shot);
        AssetDatabase.Refresh();
        Debug.Log("Level cover saved from the Scene view: " + file + "  (" + Width + " x " + Height + ").");
    }

    [MenuItem("Tools/Tainted Surge/Save Level Cover (Play mode) _F10")]
    private static void Save()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Save Level Cover", "This one works while playing (it saves the game view). Without pressing Play, use 'Save Level Cover From Scene View'.", "OK");
            return;
        }
        new GameObject("StageCoverShot").AddComponent<StageCoverShot>();
    }

    [MenuItem("Tools/Tainted Surge/Save Level Cover (Play mode, trees as they are)")]
    private static void SaveAsIs()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Save Level Cover", "This one works while playing (it saves the game view). Without pressing Play, use 'Save Level Cover From Scene View'.", "OK");
            return;
        }
        var go = new GameObject("StageCoverShot");
        go.SetActive(false);
        go.AddComponent<StageCoverShot>().witherTrees = false;
        go.SetActive(true);
    }
}
