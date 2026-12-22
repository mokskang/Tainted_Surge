using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// All of the game's sound. It makes itself when the game starts and lives
/// through every scene, so nothing has to be placed or wired up: sounds
/// are found by file name.
///
///  - Sound effects: audio files in Assets/Resources/Audio/Sfx. The code
///    asks for a sound by name - AudioManager.Play("Shoot") - and the file
///    Shoot.wav (or .mp3 / .ogg) is played. Several takes of one sound,
///    named Shoot_1, Shoot_2 ..., are picked from at random.
///  - Music: audio files in Assets/Resources/Audio/Music. Each scene plays
///    the file with the scene's own name (MainMenu, Stage1-City ...), or
///    the file called Stage when it has none of its own. Boss, FinalBoss
///    and Ending take over during those moments. Music fades across.
///
/// A sound with no file is simply silent (its name is listed once in the
/// Console, so you can see what is still missing). Volumes follow the
/// Music and Sound sliders of the settings page (GameSettings).
public class AudioManager : MonoBehaviour
{
    public const string SfxFolder = "Audio/Sfx", MusicFolder = "Audio/Music";

    [Tooltip("How loud music is next to sound effects (both then follow the sliders).")]
    public float musicLevel = 0.6f;
    public float sfxLevel = 1f;
    [Tooltip("Seconds one piece of music takes to fade into the next.")]
    public float musicFade = 1.2f;
    [Tooltip("How many sound effects can be heard at once.")]
    public int voices = 24;
    [Tooltip("The same sound is not started again within this many seconds (stops a crowd of enemies becoming one roar).")]
    public float repeatGap = 0.06f;

    private static AudioManager instance;

    private readonly Dictionary<string, List<AudioClip>> sounds = new Dictionary<string, List<AudioClip>>();
    private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    private readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>();
    private readonly Dictionary<string, float> fading = new Dictionary<string, float>();   // loops dying away: volume lost per second
    private readonly List<string> faded = new List<string>();
    private readonly HashSet<string> missing = new HashSet<string>();
    private readonly HashSet<Button> wired = new HashSet<Button>();
    private AudioSource[] pool;
    private int nextVoice;

    private AudioSource musicA, musicB;     // A is the one heard (or fading in)
    private float musicBlend = 1f;          // 0 = all B (the old piece), 1 = all A
    private string musicName = "";
    private string override_ = "";          // Boss, FinalBoss ...: instead of the scene's own

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        if (instance != null) return;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        foreach (AudioClip clip in Resources.LoadAll<AudioClip>(SfxFolder))
        {
            // Shoot_2 and Shoot 2 are takes of Shoot.
            string key = clip.name;
            int cut = key.LastIndexOfAny(new[] { '_', ' ' });
            int n;
            if (cut > 0 && int.TryParse(key.Substring(cut + 1), out n)) key = key.Substring(0, cut);
            if (!sounds.ContainsKey(key)) sounds[key] = new List<AudioClip>();
            sounds[key].Add(clip);
        }

        pool = new AudioSource[Mathf.Max(4, voices)];
        for (int i = 0; i < pool.Length; i++) pool[i] = Source("Voice", false);
        musicA = Source("Music", true);
        musicB = Source("Music", true);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private AudioSource Source(string name, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;                // heard the same wherever it happens
        s.ignoreListenerPause = true;
        return s;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A new scene starts clean: no boss music, no flame left roaring.
        override_ = "";
        foreach (AudioSource loop in loops.Values) if (loop != null) loop.Stop();
        fading.Clear();
        // Nothing is left ringing from the scene before (a flame still roaring over the next level's title card).
        foreach (AudioSource voice in pool) if (voice != null) voice.Stop();
        // (no music in the menu JIM has broken: it stays silent until he is beaten)
        bool silenced = FourthWall.MenuBroken && scene.name == MainMenu.SceneName;
        if (!EndingSequence.Active && !silenced) StartSceneMusic(scene.name);
        WireButtons();
    }

    // ---- sound effects -------------------------------------------------

    /// Plays the sound called 'name' once. 'volume' 0-1; 'pitchSpread'
    /// makes each play a touch higher or lower so repeats don't sound
    /// mechanical (0 = always the same).
    public static void Play(string name, float volume = 1f, float pitchSpread = 0.06f)
    {
        if (instance != null) instance.PlayNow(name, volume, pitchSpread);
    }

    /// Starts a sound that goes on until StopLoop (the flamethrower's roar).
    public static void PlayLoop(string name, float volume = 1f)
    {
        if (instance != null) instance.Loop(name, volume, true);
    }

    public static void StopLoop(string name)
    {
        if (instance != null) instance.Loop(name, 0f, false);
    }

    /// Stops a loop by fading it out over 'seconds' (the rain dying away).
    public static void StopLoop(string name, float seconds)
    {
        if (instance == null) return;
        AudioSource s;
        if (!instance.loops.TryGetValue(name, out s) || s == null || !s.isPlaying) return;
        if (seconds <= 0f) { s.Stop(); return; }
        instance.fading[name] = s.volume / seconds;
    }

    private AudioClip Find(string name)
    {
        List<AudioClip> takes;
        if (sounds.TryGetValue(name, out takes) && takes.Count > 0) return takes[Random.Range(0, takes.Count)];
        if (missing.Add(name))
            Debug.Log("Audio: no sound '" + name + "' yet - put " + name + ".wav in Assets/Resources/" + SfxFolder + ".");
        return null;
    }

    /// The game is showing something that is not play - a level's title
    /// card, the ending - and nothing from the level itself may be heard
    /// (a weapon firing on a level's very first frame, a flame's roar). Only
    /// the sounds that belong to those moments still play.
    public static bool Quiet { get { return StageTitleCard.Showing || EndingSequence.Active; } }
    private static readonly HashSet<string> heardWhenQuiet = new HashSet<string> { "StageTitle", "EnergyBurst", "EnergyWave", "Click", "Glitch", "Pause" };

    private void PlayNow(string name, float volume, float pitchSpread)
    {
        if (Quiet && !heardWhenQuiet.Contains(name)) return;
        float now = Time.unscaledTime, last;
        if (lastPlayed.TryGetValue(name, out last) && now - last < repeatGap) return;
        AudioClip clip = Find(name);
        if (clip == null) return;
        lastPlayed[name] = now;

        // A voice that has finished, or else the one that has been going longest.
        AudioSource voice = null;
        for (int i = 0; i < pool.Length; i++)
        {
            AudioSource candidate = pool[(nextVoice + i) % pool.Length];
            if (!candidate.isPlaying) { voice = candidate; nextVoice = (nextVoice + i + 1) % pool.Length; break; }
        }
        if (voice == null) { voice = pool[nextVoice]; nextVoice = (nextVoice + 1) % pool.Length; }

        voice.clip = clip;
        voice.volume = Mathf.Clamp01(volume) * sfxLevel * GameSettings.SfxVolume;
        voice.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
        voice.Play();
    }

    private void Loop(string name, float volume, bool on)
    {
        AudioSource s;
        loops.TryGetValue(name, out s);
        fading.Remove(name);
        if (!on) { if (s != null) s.Stop(); return; }
        if (Quiet) return;

        if (s == null)
        {
            AudioClip clip = Find(name);
            if (clip == null) return;
            s = Source("Loop " + name, true);
            s.clip = clip;
            loops[name] = s;
        }
        // Still dying away from the last time: begin again from the start.
        if (s.isPlaying && s.volume < Mathf.Clamp01(volume) * sfxLevel * GameSettings.SfxVolume * 0.99f) s.Stop();
        s.volume = Mathf.Clamp01(volume) * sfxLevel * GameSettings.SfxVolume;
        if (!s.isPlaying) s.Play();
    }

    // ---- music ---------------------------------------------------------

    /// Plays this piece instead of the scene's own (e.g. "Boss") until
    /// SceneMusic is called or another scene loads.
    public static void PlayMusic(string name)
    {
        if (instance == null) return;
        instance.override_ = name;
        instance.FadeTo(name);
    }

    /// Back to the piece that belongs to the scene.
    public static void SceneMusic()
    {
        if (instance == null) return;
        instance.override_ = "";
        instance.StartSceneMusic(SceneManager.GetActiveScene().name);
    }

    /// Fades the music out (the ending plays its own).
    public static void StopMusic()
    {
        if (instance != null) instance.FadeTo("");
    }

    private void StartSceneMusic(string scene)
    {
        if (override_ != "") return;
        if (Resources.Load<AudioClip>(MusicFolder + "/" + scene) != null) FadeTo(scene);
        else FadeTo(scene == MainMenu.SceneName ? "" : "Stage", scene);
    }

    private void FadeTo(string name, string wanted = null)
    {
        if (name == musicName) return;
        AudioClip clip = name != "" ? Resources.Load<AudioClip>(MusicFolder + "/" + name) : null;
        if (name != "" && clip == null)
        {
            if (missing.Add("music:" + (wanted ?? name)))
                Debug.Log("Audio: no music '" + (wanted ?? name) + "' yet - put " + (wanted ?? name) + ".mp3 in Assets/Resources/" + MusicFolder
                          + (wanted != null ? " (or one called Stage for every level without its own)." : "."));
            // Nothing to change to: whatever is playing carries on, unless it was only for a boss.
            if (wanted == null) return;
            name = "";
        }
        if (name == musicName) return;
        musicName = name;

        // The piece playing becomes B and fades out; the new one fades in on A.
        AudioSource swap = musicB; musicB = musicA; musicA = swap;
        musicA.clip = clip;
        musicA.volume = 0f;
        if (clip != null) musicA.Play(); else musicA.Stop();
        musicBlend = 0f;
    }

    private bool loopsHeld;

    private void Update()
    {
        if (musicBlend < 1f) musicBlend = Mathf.Min(1f, musicBlend + Time.unscaledDeltaTime / Mathf.Max(0.05f, musicFade));
        float level = musicLevel * GameSettings.MusicVolume;
        musicA.volume = level * musicBlend;
        musicB.volume = level * (1f - musicBlend);
        if (musicBlend >= 1f && musicB.isPlaying) musicB.Stop();

        // Sounds that go on and on (the boomerang's whirr, the rain) hold their breath while the game stands still -
        // the pause screen, a level-up's cards, an item's - and go on from where they were.
        bool still = Time.timeScale == 0f;
        if (still != loopsHeld)
        {
            loopsHeld = still;
            foreach (var loop in loops)
            {
                if (loop.Value == null) continue;
                if (still) loop.Value.Pause(); else loop.Value.UnPause();
            }
        }

        if (fading.Count == 0) return;
        faded.Clear();
        foreach (var fade in fading)
        {
            AudioSource s;
            if (!loops.TryGetValue(fade.Key, out s) || s == null) { faded.Add(fade.Key); continue; }
            s.volume -= fade.Value * Time.unscaledDeltaTime;
            if (s.volume > 0.001f) continue;
            s.Stop();
            faded.Add(fade.Key);
        }
        foreach (string done in faded) fading.Remove(done);
    }

    // ---- buttons -------------------------------------------------------

    /// Every button in the scene clicks. (Buttons made later by code call
    /// Click themselves - see MenuBuilder.)
    private void WireButtons()
    {
        wired.RemoveWhere(b => b == null);
        foreach (Button b in FindObjectsOfType<Button>(true))
        {
            if (!wired.Add(b)) continue;
            b.onClick.AddListener(Click);
        }
    }

    public static void Click() { Play("Click", 0.8f, 0.02f); }
}
