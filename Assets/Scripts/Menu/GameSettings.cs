using UnityEngine;

/// The player's settings, kept between runs (PlayerPrefs): music and sound
/// volume, graphics quality and fullscreen. Loaded and applied when the
/// game starts; the settings page changes them through Set... and they are
/// saved at once.
///
/// Volumes are 0-1. Anything that plays sound should multiply its volume by
/// MusicVolume or SfxVolume (and listen to Changed to follow the sliders).
public static class GameSettings
{
    public static float MusicVolume { get; private set; } = 0.8f;
    public static float SfxVolume { get; private set; } = 0.8f;
    /// Index into QualitySettings.names.
    public static int Quality { get; private set; }
    public static bool Fullscreen { get; private set; } = true;
    /// JIM's fight breaks the HUD and, if he wins, the menu (see FourthWall).
    public static bool FourthWall { get; private set; } = true;

    /// Raised after any setting changes.
    public static event System.Action Changed;

    private const string MusicKey = "settings.music", SfxKey = "settings.sfx", QualityKey = "settings.quality", FullscreenKey = "settings.fullscreen", FourthWallKey = "settings.fourthwall";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Load()
    {
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.8f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 0.8f));
        Quality = QualitySettings.GetQualityLevel();   // (no longer a setting: whatever the game is built with, not a choice saved earlier)
        Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
        FourthWall = true;   // (no longer a setting: always on, whatever was saved earlier)
        Apply();
    }

    public static void SetMusicVolume(float v) { MusicVolume = Mathf.Clamp01(v); Save(); }
    public static void SetSfxVolume(float v) { SfxVolume = Mathf.Clamp01(v); Save(); }
    public static void SetQuality(int index) { Quality = Mathf.Clamp(index, 0, Mathf.Max(0, QualitySettings.names.Length - 1)); Save(); }
    public static void SetFullscreen(bool on) { Fullscreen = on; Save(); }
    public static void SetFourthWall(bool on) { FourthWall = on; Save(); }

    public static string QualityName
    {
        get { var n = QualitySettings.names; return Quality >= 0 && Quality < n.Length ? n[Quality] : "Default"; }
    }

    private static void Save()
    {
        PlayerPrefs.SetFloat(MusicKey, MusicVolume);
        PlayerPrefs.SetFloat(SfxKey, SfxVolume);
        PlayerPrefs.SetInt(QualityKey, Quality);
        PlayerPrefs.SetInt(FullscreenKey, Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt(FourthWallKey, FourthWall ? 1 : 0);
        PlayerPrefs.Save();
        Apply();
        if (Changed != null) Changed();
    }

    private static void Apply()
    {
        if (QualitySettings.GetQualityLevel() != Quality) QualitySettings.SetQualityLevel(Quality, true);
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
    }
}
