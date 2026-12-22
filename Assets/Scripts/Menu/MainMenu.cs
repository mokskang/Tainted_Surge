using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The main menu (its own scene, first in Build Settings). The screen is
/// made of ordinary scene objects - move, restyle or animate them freely;
/// this script only needs to be told which is which:
///
///  - Main Page: Start Game, Settings and Exit.
///  - Character Page (opened by Start Game): the characters make their
///    entrance one at a time (CharacterSelect); Next, Confirm and Back.
///  - Stage Page (opened by Confirm): a screen of its own with a cover
///    card per stage (StageSelect), and Back.
///
/// A stage button loads its scene with the chosen character. A stage whose
/// scene isn't in Build Settings is greyed out. Exit asks first. Settings
/// opens the same page the pause screen uses (SettingsPanel).
public class MainMenu : MonoBehaviour
{
    public const string SceneName = "MainMenu";

    [System.Serializable]
    public class StageButton
    {
        public Button button;
        [Tooltip("The scene this button loads (it must be in Build Settings).")]
        public string sceneName;
    }

    [Header("Pages (one shown at a time)")]
    public GameObject mainPage;
    [Tooltip("Shown between the main page and the stages. Empty: Start Game goes straight to the stages.")]
    public GameObject characterPage;
    public GameObject stagePage;

    [Header("Main page")]
    public Button startButton;
    public Button settingsButton;
    public Button exitButton;

    [Header("Character page")]
    public CharacterSelect characterSelect;
    public Button confirmButton;
    public Button characterBackButton;

    [Header("Stage page")]
    public StageButton[] stages;
    [Tooltip("Switches the character to play; its text shows the current one.")]
    public Button characterButton;
    [Tooltip("Where the character's name is written. Empty: the text on Character Button.")]
    public TMP_Text characterLabel;
    [Tooltip("Playable characters, in the order of the Player's PlayerCharacter list.")]
    public string[] characters = { "Jiji", "MOMO" };
    public Button backButton;

    public int Character
    {
        get { return characterSelect != null ? characterSelect.index : character; }
        private set { character = value; if (characterSelect != null) characterSelect.index = value; }
    }
    private int character;

    private Canvas overlay;   // settings page and the "are you sure?" box
    private GameObject dialog;

    /// True when the game has a menu scene to go back to.
    public static bool Available { get { return Application.CanStreamedLevelBeLoaded(SceneName); } }

    /// Leaves the current run for the menu.
    public static void Load()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        MenuBuilder.EnsureEventSystem();
        int count = characterSelect != null && characterSelect.characters != null ? characterSelect.characters.Length : characters.Length;
        Character = Mathf.Clamp(PlayerCharacter.chosen, 0, Mathf.Max(0, count - 1));

        if (startButton != null) startButton.onClick.AddListener(() => { if (characterPage != null) ShowCharacters(); else ShowStages(); });
        if (confirmButton != null) confirmButton.onClick.AddListener(ShowStages);
        if (characterBackButton != null) characterBackButton.onClick.AddListener(ShowMain);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (exitButton != null) exitButton.onClick.AddListener(AskExit);
        if (backButton != null) backButton.onClick.AddListener(() => { if (characterPage != null) ShowCharacters(); else ShowMain(); });
        if (characterButton != null) characterButton.onClick.AddListener(NextCharacter);

        if (stages != null)
            foreach (StageButton s in stages)
            {
                if (s == null || s.button == null) continue;
                StageButton stage = s;
                bool ready = Application.CanStreamedLevelBeLoaded(stage.sceneName);
                stage.button.interactable = ready;
                if (!ready)
                {
                    var text = stage.button.GetComponentInChildren<TMP_Text>(true);
                    if (text != null) text.text += "  (locked)";
                }
                stage.button.onClick.AddListener(() => StartStage(stage.sceneName));
            }

        // JIM killed the player and threw the game back here: the menu flickers with snow (FourthWall).
        if (FourthWall.MenuBroken)
        {
            Canvas top = HudBuilder.CreateCanvas(null, "BrokenMenuCanvas", 90);
            StaticScreen snow = StaticScreen.Cover(top.transform, 170f, 24f);
            snow.flicker = true;
            AudioManager.PlayLoop("TvStatic", 0.22f);   // its hiss, low, for as long as the menu stays broken
        }

        RefreshCharacter();
        ShowMain();
        Loc.ApplyAll(true);
    }

    /// Back from the stage page: to the characters, when there is such a page.
    public void BackFromStages() { if (characterPage != null) ShowCharacters(); else ShowMain(); }

    public void ShowMain() { Show(mainPage); }
    public void ShowCharacters() { Show(characterPage); }
    public void ShowStages() { Show(stagePage); }

    private void Show(GameObject page)
    {
        if (mainPage != null) mainPage.SetActive(page == mainPage);
        if (characterPage != null) characterPage.SetActive(page == characterPage);
        if (stagePage != null) stagePage.SetActive(page == stagePage);
    }

    private Transform Overlay()
    {
        if (overlay == null) overlay = MenuBuilder.Canvas("MenuOverlay", 100);
        return overlay.transform;
    }

    public void OpenSettings()
    {
        if (dialog != null) return;
        dialog = SettingsPanel.Open(Overlay());
    }

    public void NextCharacter()
    {
        Character = (Character + 1) % Mathf.Max(1, characters.Length);
        RefreshCharacter();
    }

    private void RefreshCharacter()
    {
        TMP_Text label = characterLabel;
        if (label == null && characterButton != null) label = characterButton.GetComponentInChildren<TMP_Text>(true);
        if (label != null && characters.Length > 0) Loc.Set(label, "Character:  " + characters[Character]);
    }

    public void StartStage(string sceneName)
    {
        PlayerCharacter.chosen = Character;
        // (from the menu JIM broke, the one stage left opens on his fight, the player as he threw them out)
        FourthWall.TakeUpAgain();
        Time.timeScale = 1f;
        LoadingScreen.Load(sceneName);
    }

    public void AskExit()
    {
        if (dialog != null) return;
        dialog = MenuBuilder.Confirm(Overlay(), "Quit the game?", "Quit", "Cancel", QuitGame);
    }

    public static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
