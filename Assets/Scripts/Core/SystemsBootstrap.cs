using UnityEngine;
using UnityEngine.SceneManagement;

/// Creates the code-built game systems (pollution, levels) in any scene that
/// has a Player, so none of them needs setting up in the Editor. It runs
/// once when the game starts and again for every scene loaded after that
/// (e.g. the reload behind a retry), because the managers live and die with
/// their scene.
public static class SystemsBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        CreateSystems();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A scene lit by its sky, with no lighting baked for it, only gets that light worked out when it is the
        // scene open in the Editor: loaded from another scene (from the menu, and always in a build) it has none,
        // and whatever faces away from the sun is black. Work it out now.
        DynamicGI.UpdateEnvironment();
        CreateSystems();
    }

    private static void CreateSystems()
    {
        // Only gameplay scenes - a future menu scene has no Player.
        if (GameObject.FindGameObjectWithTag("Player") == null) return;

        ShowHudCanvas();
        OccluderFader.EnsureOnMainCamera();
        PollutionManager.EnsureExists();
        LevelManager.EnsureExists();
        ItemSystem.EnsureExists();
        LevelRewards.EnsureExists();
        ObjectivePointer.EnsureExists();
        PollutionAmbience.EnsureExists();
        StoryDirector.EnsureExists();
    }

    /// The HUD canvas (health bar, XP bar, timer and the skill cards) is often
    /// switched off in the Editor so it doesn't cover the scene while building
    /// a level. Switch it back on for play - only while playing, so the scene
    /// keeps it off. Scripts on a switched-off object never run, which is why
    /// this check lives here and not on the canvas itself.
    private static void ShowHudCanvas()
    {
        foreach (var skills in Object.FindObjectsOfType<SkillUpgradeUI>(true))
        {
            if (!skills.gameObject.activeSelf) skills.gameObject.SetActive(true);
            if (skills.panel == null) continue;

            // Every parent of the skill panel up to the canvas; the panel
            // itself stays hidden until a level-up opens it.
            for (Transform parent = skills.panel.transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.gameObject.activeSelf) continue;
                parent.gameObject.SetActive(true);
                Debug.Log("'" + parent.name + "' was switched off in the scene - turned it on for play.", parent);
            }
        }
    }
}
