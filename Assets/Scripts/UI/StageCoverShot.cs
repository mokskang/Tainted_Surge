#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Editor only: takes the picture of the level that the stage-select page shows on its card. Made by the menu
/// command Tools > Tainted Surge > Save Level Cover while the level is being played: for one frame the HUD is
/// hidden (and, in the forest, every tree shown withered), the game view is saved as
/// Assets/Resources/Covers/<scene name>.png, and everything is put back.
public class StageCoverShot : MonoBehaviour
{
    public bool witherTrees = true;

    private IEnumerator Start()
    {
        // No HUD, no pause screen, no cursor: only the level.
        var hidden = new List<Canvas>();
        foreach (Canvas c in FindObjectsOfType<Canvas>())
            if (c.enabled) { c.enabled = false; hidden.Add(c); }

        // The forest as the pollution leaves it: every tree withered.
        var trees = new List<ForestTree>();
        if (witherTrees)
            foreach (ForestTree t in FindObjectsOfType<ForestTree>()) { t.Force(true); trees.Add(t); }

        yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();

        foreach (Canvas c in hidden) if (c != null) c.enabled = true;
        foreach (ForestTree t in trees) if (t != null) t.Release();

        string folder = Path.Combine(Application.dataPath, "Resources/Covers");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, SceneManager.GetActiveScene().name + ".png");
        File.WriteAllBytes(file, shot.EncodeToPNG());
        Debug.Log("Level cover saved: " + file + "  (" + shot.width + " x " + shot.height + "). It shows on the stage-select page from the next time the menu opens.");
        Destroy(shot);
        UnityEditor.AssetDatabase.Refresh();
        Destroy(gameObject);
    }
}
#endif
