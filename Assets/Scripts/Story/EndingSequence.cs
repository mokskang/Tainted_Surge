using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The game's ending, after the hand falls: it lets go of the energy it
/// took, and that energy sweeps over every level in turn while the music
/// plays and the credits run.
///
///   1. Where the hand died: a burst of light spreads out, the screen
///      goes white.
///   2. For each level in StoryScript.EndingScenes: the level is loaded
///      with nobody in it (no player to see, no enemies, no HUD), the
///      camera flies across it, and a wave of energy runs ahead of the
///      camera over the ground. One line of StoryScript.Ending is shown
///      per level; white between levels.
///   3. "The end", then back to the main menu.
///
/// This object survives the scene loads (it carries the screen fade, the
/// captions, the credits and the music). While it runs, 'Active' is true:
/// the story, the guide and the enemy sources of the levels stay quiet.
///
/// Music: an audio clip called EndingMusic in a Resources folder (none:
/// it plays silent). Credits: StoryScript.Credits.
///
/// (What the wave does to the level - purifying it - is not in yet: this
/// is the flight and the timing.)
public class EndingSequence : MonoBehaviour
{
    /// The ending is playing (set before the first level loads, cleared when it is over).
    public static bool Active { get; private set; }

    [Header("Timing (seconds)")]
    [Tooltip("The burst where the hand died: how long the light takes to spread out.")]
    public float burstSeconds = 4.5f;
    [Tooltip("The flight over one level, when there is no music to fit (see below) - and never shorter than this.")]
    public float shotSeconds = 13f;
    public float fadeSeconds = 1f;
    [Tooltip("How long \"Thank you for playing\" stays.")]
    public float endHoldSeconds = 8f;
    [Tooltip("The flights are stretched so the music's own ending lands on \"Thank you for playing\": each level gets an equal share of what is left of the music (worked out afresh before each level, so loading pauses don't throw it off). The music then plays once instead of looping.")]
    public bool fitToMusic = true;
    [Tooltip("With Fit To Music: \"Thank you for playing\" starts to appear at this moment of the music (seconds from its start; 108 = 1:48) and stays until the music ends. 0 = it is timed from the music's end instead (the title's fade-in and hold end with the music).")]
    public float titleAtMusicTime = 108f;
    [Tooltip("How loud the first version of the music is next to the second (0.8 = a fifth quieter).")]
    public float firstMusicLoudness = 0.8f;
    private float musicLoudness = 1f;
    [Tooltip("With Fit To Music: a level's flight is never longer than this.")]
    public float longestShot = 40f;

    [Header("Camera")]
    [Tooltip("How high above the ground the camera flies, and how far behind the point it looks at.")]
    public float cameraHeight = 52f;
    public float cameraBack = 50f;
    [Tooltip("The camera swings this many degrees round the point it looks at over one level (half to each side).")]
    public float cameraSwing = 50f;
    [Tooltip("How far across a level the camera flies, at least and at most (metres).")]
    public Vector2 travel = new Vector2(90f, 200f);
    [Tooltip("The wave's front runs this far ahead of the point the camera looks at.")]
    public float waveLead = 22f;
    [Tooltip("The wave pulls further and further ahead of the view as the flight goes on: by its end it is this many metres beyond where it would be, so it is seen to sweep the whole level and not stop short.")]
    public float waveRunsOn = 100f;

    private Canvas canvas;
    private Image fade;
    private TMP_Text caption, credits, theEnd;
    private AudioSource music;

    /// Starts the ending. 'burstAt' is where the energy comes from (where the hand died).
    /// Testing: only this scene is flown over (empty = all of StoryScript.EndingScenes).
    private static string onlyScene = "";

    /// Starts the ending. With 'only', that one scene is the whole flight (for testing a level's part).
    public static void Begin(Vector3 burstAt, string only)
    {
        onlyScene = only ?? "";
        Begin(burstAt);
    }

    public static void Begin(Vector3 burstAt)
    {
        if (Active) return;
        Active = true;
        var go = new GameObject("EndingSequence");
        DontDestroyOnLoad(go);
        go.AddComponent<EndingSequence>().StartCoroutine("Run", burstAt);
    }

    private void Awake()
    {
        canvas = HudBuilder.CreateCanvas(transform, "EndingCanvas", 200);

        credits = HudBuilder.CreateText("Credits", canvas.transform, 13f, TextAlignmentOptions.Top, Color.white);
        HudBuilder.Pin(credits.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-24f, 0f), new Vector2(250f, 900f));
        credits.text = string.Join("\n", System.Array.ConvertAll(StoryScript.Credits, new System.Converter<string, string>(Loc.T)));
        credits.gameObject.SetActive(false);

        caption = HudBuilder.CreateText("Caption", canvas.transform, 18f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0f));
        HudBuilder.StretchFraction(caption.rectTransform, 0.12f, 0.07f, 0.88f, 0.17f);
        caption.fontStyle = FontStyles.Italic;

        fade = HudBuilder.CreateImage("Fade", canvas.transform, Color.clear);
        HudBuilder.Stretch(fade.rectTransform, 0f, 0f, 0f, 0f);
        fade.raycastTarget = false;

        theEnd = HudBuilder.CreateText("TheEnd", canvas.transform, 30f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0f));
        HudBuilder.StretchFraction(theEnd.rectTransform, 0.1f, 0.35f, 0.9f, 0.65f);
        theEnd.text = Loc.Chinese ? StoryScript.EndingTitle.Replace("Thank you for playing", Loc.T("Thank you for playing")) : StoryScript.EndingTitle;

        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.ignoreListenerPause = true;
    }

    private void OnDestroy()
    {
        Active = false;
        onlyScene = "";
        FarShadows(false);
        ShowHiddenCanvases();
    }

    // In play the shadows reach only as far as the game's camera sees (cheap). The ending flies high over the
    // levels: for as long as it lasts they reach as far as it sees, and are put back as they were when it is over.
    [Tooltip("How far shadows are drawn while the ending flies over the levels (metres), and in how many steps of sharpness (1-4).")]
    public float endingShadowDistance = 150f;
    public int endingShadowCascades = 4;
    private UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset shadowsOf;
    private float shadowsWere;
    private int cascadesWere;

    private void FarShadows(bool far)
    {
        if (far)
        {
            if (shadowsOf != null) return;
            shadowsOf = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (shadowsOf == null) return;
            shadowsWere = shadowsOf.shadowDistance;
            cascadesWere = shadowsOf.shadowCascadeCount;
            shadowsOf.shadowDistance = Mathf.Max(shadowsWere, endingShadowDistance);
            shadowsOf.shadowCascadeCount = Mathf.Clamp(Mathf.Max(cascadesWere, endingShadowCascades), 1, 4);
        }
        else if (shadowsOf != null)
        {
            shadowsOf.shadowDistance = shadowsWere;
            shadowsOf.shadowCascadeCount = cascadesWere;
            shadowsOf = null;
        }
    }

    private void SetFade(Color color, float alpha)
    {
        color.a = Mathf.Clamp01(alpha);
        fade.color = color;
    }

    private IEnumerator FadeTo(Color color, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetFade(color, Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetFade(color, to);
    }

    // ---------- the whole of it ----------

    private IEnumerator Run(Vector3 burstAt)
    {
        Time.timeScale = 1f;

        // The level's music gives way to the ending's own.
        AudioManager.StopMusic();
        // (LevelSettings > Ending First Music: the first version of the music, with its own timing and loudness.)
        var chosen = FindObjectOfType<LevelSettings>();
        bool first = chosen != null && chosen.endingFirstMusic;
        AudioClip clip = Resources.Load<AudioClip>(AudioManager.MusicFolder + (first ? "/Ending1" : "/Ending"));
        if (clip == null) clip = Resources.Load<AudioClip>(AudioManager.MusicFolder + "/Ending");
        if (clip == null) clip = Resources.Load<AudioClip>("EndingMusic");
        if (first)
        {
            titleAtMusicTime = 0f;   // timed from the music's end: the title's fade-in and hold finish with it
            musicLoudness = firstMusicLoudness;
        }
        if (clip != null)
        {
            music.clip = clip;
            music.volume = Mathf.Clamp01(GameSettings.MusicVolume * 0.66f * musicLoudness);   // 10% louder than it was (0.6)
            music.loop = !fitToMusic;
            music.Play();
        }
        else Debug.Log("Ending: no music 'Ending' in Assets/Resources/Audio/Music - it plays without music.");

        // The levels to fly over. Each is loaded in the background while the
        // one before is on screen, and switched in behind the white - so the
        // music and the credits don't stall on a load.
        var scenes = new System.Collections.Generic.List<string>();
        foreach (string scene in StoryScript.EndingScenes)
        {
            if (onlyScene.Length > 0 && scene != onlyScene) continue;
            if (Application.CanStreamedLevelBeLoaded(scene)) scenes.Add(scene);
            else Debug.LogWarning("Ending: scene '" + scene + "' isn't in Build Settings - skipped.");
        }
        // (the first may have been started early - see Warm; a load started for another level has to be
        // let through first, as loads wait in line)
        AsyncOperation next = null;
        if (warmed != null && scenes.Count > 0 && warmedScene == scenes[0]) next = warmed;
        else
        {
            if (warmed != null) Debug.LogWarning("Ending: '" + warmedScene + "' was loading ahead of time but the ending starts with another level.");
            next = scenes.Count > 0 ? Preload(scenes[0]) : null;
        }
        warmed = null;
        warmedScene = "";

        // 1. The burst, where the hand died.
        SilencePlayer();
        HideOtherCanvases();
        EnergyWave burst = EnergyWave.Create(burstAt);
        AudioManager.Play("EnergyBurst", 1f, 0f);
        burst.trail = 40f;
        for (float t = 0f; t < burstSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / burstSeconds;
            burst.radius = Mathf.Lerp(0f, 90f, k * k);
            CameraFollow.Shake(Mathf.Lerp(0.5f, 0f, k), 0.2f);
            SetFade(Color.white, Mathf.InverseLerp(0.45f, 1f, k));
            HideOtherCanvases();
            yield return null;
        }
        SetFade(Color.white, 1f);

        // 2. Level by level. The credits roll through all of it.
        FarShadows(true);
        float total = scenes.Count * ShotLength(scenes.Count) + TitleHold();
        credits.gameObject.SetActive(true);
        StartCoroutine(RollCredits(total));

        for (int i = 0; i < scenes.Count; i++)
        {
            // Switch the waiting level in (the screen is white).
            if (next != null)
            {
                next.allowSceneActivation = true;
                while (!next.isDone) yield return null;
            }
            yield return null;   // its objects have started
            next = i + 1 < scenes.Count ? Preload(scenes[i + 1]) : null;
            // After the last level, what is loaded behind the flight is the menu the ending leaves for.
            if (next == null && menuLoad == null)
                menuLoad = MainMenu.Available ? Preload(MainMenu.SceneName) : SceneManager.LoadSceneAsync(0);
            if (next == null && menuLoad != null) menuLoad.allowSceneActivation = false;

            string line = i < StoryScript.Ending.Length ? Loc.T(StoryScript.Ending[i]) : "";
            yield return Shot(line, ShotLength(scenes.Count - i));
        }

        // 3. The end.
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            fade.color = Color.Lerp(Color.white, Color.black, t / 1.5f);
            yield return null;
        }
        fade.color = Color.black;
        FarShadows(false);   // (nothing of the level is seen any more)
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            theEnd.color = new Color(1f, 1f, 1f, t / 1.5f);
            yield return null;
        }
        theEnd.color = Color.white;

        float held = 0f, hold = TitleHold();
        while (held < hold && !(held > 1.5f && Input.anyKeyDown))
        {
            held += Time.unscaledDeltaTime;
            yield return null;
        }

        float volume = music.volume;
        for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            music.volume = Mathf.Lerp(volume, 0f, t / 1.5f);
            yield return null;
        }

        // Off to the menu. The black screen (this object) stays up until the
        // menu has really arrived - taken away at once, the last level would
        // show for a moment while the menu loads.
        Time.timeScale = 1f;
        string leaving = SceneManager.GetActiveScene().name;
        if (menuLoad != null) menuLoad.allowSceneActivation = true;   // already loaded behind the flight: only switched in
        else if (MainMenu.Available) MainMenu.Load();
        else SceneManager.LoadScene(0);
        float waited = 0f;
        while (SceneManager.GetActiveScene().name == leaving && waited < 10f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null;   // the menu has drawn its first frame

        Active = false;
        AudioManager.SceneMusic();   // the menu's own music (held back while the ending was still on)
        Destroy(gameObject);
    }

    private AsyncOperation menuLoad;
    private static AsyncOperation warmed;
    private static string warmedScene = "";

    /// Starts loading the ending's first level ahead of time (while the last scene before it still plays),
    /// so the ending doesn't sit waiting for it. Begin picks the load up.
    public static void Warm()
    {
        if (Active || warmed != null) return;
        foreach (string scene in StoryScript.EndingScenes)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) continue;
            warmedScene = scene;
            warmed = Preload(scene);
            return;
        }
    }

    /// Starts loading a level without showing it yet.
    private static AsyncOperation Preload(string scene)
    {
        AsyncOperation load = SceneManager.LoadSceneAsync(scene);
        if (load != null) load.allowSceneActivation = false;
        return load;
    }

    private IEnumerator RollCredits(float seconds)
    {
        // From below the screen to above it (the canvas is 600 high; the block hangs down from its top edge).
        RectTransform rt = credits.rectTransform;
        credits.ForceMeshUpdate();
        float from = -40f, to = 600f + credits.preferredHeight + 40f;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
    }

    // ---------- one level ----------

    /// How long the next level's flight is, with 'shotsLeft' still to
    /// come (this one included): its share of what is left of the music
    /// once the closing title has had its time, or shotSeconds without music.
    private float ShotLength(int shotsLeft)
    {
        if (!fitToMusic || music == null || music.clip == null || !music.isPlaying || shotsLeft <= 0) return shotSeconds;
        // After the last flight: white to black, the title fading in (3 s), then the title held.
        // (or, with a set moment for the title: up to 1.5 s before it, the time the white takes to turn black)
        float left = titleAtMusicTime > 0f ? titleAtMusicTime - music.time - 1.5f
                                           : music.clip.length - music.time - 3f - endHoldSeconds;
        return Mathf.Clamp(left / shotsLeft, shotSeconds, Mathf.Max(shotSeconds, longestShot));
    }

    /// How long the closing title stays: to the end of the music when the
    /// flights are fitted to it (never less than endHoldSeconds, never more
    /// than half a minute), otherwise endHoldSeconds.
    private float TitleHold()
    {
        if (!fitToMusic || music == null || music.clip == null || !music.isPlaying) return endHoldSeconds;
        float end = music.clip.length - music.time;
        // Asked before the last flights: the title's own time is what follows the moment it appears.
        if (titleAtMusicTime > 0f && music.time < titleAtMusicTime) end = music.clip.length - titleAtMusicTime;
        return Mathf.Clamp(end, endHoldSeconds, 30f);
    }

    /// The player's weapons and skills stop (nothing fires during the
    /// ending). Everything on the player named Player... except what moves
    /// it and keeps it alive.
    /// Returns what it switched off, for a scene that hands them back afterwards.
    public static System.Collections.Generic.List<MonoBehaviour> SilencePlayer()
    {
        var silenced = new System.Collections.Generic.List<MonoBehaviour>();
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return silenced;
        foreach (MonoBehaviour part in p.GetComponents<MonoBehaviour>())
        {
            if (part == null || !part.enabled) continue;
            string kind = part.GetType().Name;
            bool weapon = kind == "FuelBottleThrower" || (kind.StartsWith("Player") && kind != "PlayerMove" && kind != "PlayerHealth"
                          && kind != "PlayerXP" && kind != "PlayerStats" && kind != "PlayerCharacter");
            if (weapon) { part.enabled = false; silenced.Add(part); }
        }
        // What was already in the air goes too.
        foreach (Bullet shot in FindObjectsOfType<Bullet>()) Destroy(shot.gameObject);
        AudioManager.StopLoop("Rain", 0.3f);
        return silenced;
    }

    private IEnumerator Shot(string line, float seconds)
    {
        Time.timeScale = 1f;
        SilencePlayer();

        // Nobody home: the player unseen and out of harm, nothing spawning, no HUD.
        Transform player = null;
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            foreach (Renderer r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var move = p.GetComponent<PlayerMove>();
            if (move != null) move.held = true;
            var health = p.GetComponent<PlayerHealth>();
            if (health != null) health.GrantInvincibility(600f);
        }
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.HaltSpawning();
        if (PollutionManager.Instance != null) PollutionManager.Instance.SetPaused(true);
        HideOtherCanvases();

        Camera cam = Camera.main;
        if (cam != null)
        {
            var follow = cam.GetComponent<CameraFollow>();
            if (follow != null) follow.enabled = false;
            var fader = cam.GetComponent<OccluderFader>();
            if (fader != null) fader.enabled = false;
        }

        // The flight: from where the level starts, across its middle and on.
        Vector3 start = player != null ? player.position : Vector3.zero;
        if (player != null) start.y = PlayerMove.FeetY(player);
        // (a level may give the flight a start of its own, apart from where the player starts it)
        LevelSettings flightSettings = FindObjectOfType<LevelSettings>();
        if (flightSettings != null && flightSettings.endingFlightStartSet)
        {
            start.x = flightSettings.endingFlightStart.x;
            start.z = flightSettings.endingFlightStart.y;
        }
        Vector3 way = MiddleOfLevel(start) - start;
        way.y = 0f;
        float length = Mathf.Clamp(way.magnitude * 2f, travel.x, travel.y);
        Vector3 dir = way.magnitude > 15f ? way.normalized : Vector3.forward;
        Vector3 end = start + dir * length;

        // The wave comes in from behind the start, so its front is already a line when it is first seen.
        Vector3 origin = start - dir * 60f + Vector3.up * 0.2f;
        EnergyWave wave = EnergyWave.Create(origin);
        AudioManager.Play("EnergyWave", 0.9f, 0.03f);

        // What the wave changes in this level as it passes.
        LevelPurify purify = LevelPurify.Collect();

        caption.text = line;
        float clock = 0f;
        while (clock < seconds)
        {
            clock += Time.unscaledDeltaTime;
            Time.timeScale = 1f;
            float k = Mathf.Clamp01(clock / seconds);
            float eased = Mathf.SmoothStep(0f, 1f, k);

            Vector3 look = Vector3.Lerp(start, end, eased);
            if (cam != null)
            {
                Vector3 behind = Quaternion.Euler(0f, Mathf.Lerp(-cameraSwing * 0.5f, cameraSwing * 0.5f, k), 0f) * -dir;
                cam.transform.position = look + behind * cameraBack + Vector3.up * cameraHeight;
                cam.transform.rotation = Quaternion.LookRotation(look + Vector3.up * 2f - cam.transform.position, Vector3.up);
            }
            float reach = Vector3.Distance(origin, look) + waveLead + waveRunsOn * k * k * k;   // beside the view at first, racing off ahead later
            if (wave != null) wave.radius = reach;

            // Everything the front has passed is purified; near the end, whatever is left as well.
            purify.Sweep(origin, reach);
            if (clock > seconds - fadeSeconds - 1.5f) purify.Finish(origin);
            purify.Mood(Mathf.InverseLerp(0.15f, 0.85f, k));

            // White at both ends, the line of text in between.
            float white = Mathf.Max(1f - clock / fadeSeconds, (clock - (seconds - fadeSeconds)) / fadeSeconds);
            SetFade(Color.white, white);
            float show = Mathf.Min(Mathf.InverseLerp(1.2f, 2.4f, clock), Mathf.InverseLerp(seconds - 1.2f, seconds - 2.4f, clock));
            caption.color = new Color(1f, 1f, 1f, Mathf.Clamp01(show));

            if (clock < 3f || Time.frameCount % 30 == 0) HideOtherCanvases();
            yield return null;
        }
        SetFade(Color.white, 1f);
        caption.color = new Color(1f, 1f, 1f, 0f);
    }

    /// The middle of what stands in the level round 'from' (the ground and
    /// anything else bigger than 200 m left out), on the ground.
    private static Vector3 MiddleOfLevel(Vector3 from)
    {
        bool any = false;
        Bounds b = new Bounds(from, Vector3.zero);
        foreach (MeshRenderer r in FindObjectsOfType<MeshRenderer>())
        {
            Bounds rb = r.bounds;
            if (rb.size.x > 200f || rb.size.z > 200f) continue;
            Vector3 d = rb.center - from;
            d.y = 0f;
            if (d.magnitude > 320f) continue;
            if (!any) { b = rb; any = true; }
            else b.Encapsulate(rb);
        }
        Vector3 middle = any ? b.center : from + Vector3.forward * 60f;
        middle.y = from.y;
        return middle;
    }

    /// Every canvas but the ending's own goes dark (HUDs are built as their levels start).
    private readonly System.Collections.Generic.List<Canvas> hidden = new System.Collections.Generic.List<Canvas>();

    private void HideOtherCanvases()
    {
        foreach (Canvas c in FindObjectsOfType<Canvas>())
            if (c != canvas && c.enabled) { c.enabled = false; hidden.Add(c); }
    }

    /// What was hidden and is still there when the ending is over comes back: the levels' own screens went with
    /// their levels, but the mouse pointer (GlowCursor) lives through every scene - left hidden, the menu the
    /// ending returns to had no pointer to be seen.
    private void ShowHiddenCanvases()
    {
        foreach (Canvas c in hidden)
            if (c != null) c.enabled = true;
        hidden.Clear();
        // The pointer above all: the scene before the ending (the hand's fall) had hidden it already, so it was
        // never on this list - and it is the one screen that outlives the level.
        GlowCursor pointer = FindObjectOfType<GlowCursor>(true);
        Canvas pointerCanvas = pointer != null ? pointer.GetComponent<Canvas>() : null;
        if (pointerCanvas != null) pointerCanvas.enabled = true;
    }
}
