using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Going from one scene to another without the picture freezing on the old one: the screen fades to black, a
/// bar fills while the next scene is read in - the character being played hopping along at its front, seen
/// from the side - and the black lifts off the new scene. (Reading a scene in stops everything for a moment
/// now and then; a bar that stands still for a moment is only a bar that is loading.)
/// Use LoadingScreen.Load in place of SceneManager.LoadScene.
public class LoadingScreen : MonoBehaviour
{
    private const float FadeIn = 0.25f, FadeOut = 0.35f, Least = 0.45f;

    private static readonly string[] Tips =
    {
        "Fast upgrades are strong - and they feed the meters",
        "Sustainable upgrades are gentler, and they bring the meters down",
        "A full meter gives the pollution a body. Keep an eye on them",
        "Q and E turn the view",
        "Altars and sources are marked by the arrow at the edge of the screen",
    };

    private static bool busy;

    public static bool Busy { get { return busy; } }

    public static void Load(string scene)
    {
        if (busy) return;
        if (!Application.CanStreamedLevelBeLoaded(scene)) { SceneManager.LoadScene(scene); return; }
        Begin().StartCoroutine(Begin_(scene, -1));
    }

    public static void Load(int buildIndex)
    {
        if (busy) return;
        Begin().StartCoroutine(Begin_(null, buildIndex));
    }

    private const float OpeningSeconds = 3.0f;

    /// When the game is started, the menu comes up from behind the same screen - without a tip under the bar,
    /// since nobody has played yet. (Only when the game starts on the menu: a level played straight from the
    /// Editor starts at once.)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Opening()
    {
        if (busy || SceneManager.GetActiveScene().buildIndex != 0) return;
        busy = true;
        var go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        made = go.AddComponent<LoadingScreen>();
        made.Build(false);
        made.group.alpha = 1f;
        made.StartCoroutine(Opening_());
    }

    private static IEnumerator Opening_()
    {
        LoadingScreen self = made;
        // (the first frames of a game are long ones: each counts for little, so the bar is seen filling)
        for (float t = 0f; t < OpeningSeconds; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            self.wanted = t / OpeningSeconds;
            self.Turn();
            yield return null;
        }
        self.wanted = 1f;
        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            self.group.alpha = 1f - t / FadeOut;
            self.Turn();
            yield return null;
        }
        busy = false;
        Destroy(self.gameObject);
    }

    private static LoadingScreen made;
    private CanvasGroup group;
    private TMP_Text words;
    private RectTransform fill, runner;
    private float progress, wanted;
    private const float BarWidth = 360f, RunnerSize = 92f;

    // The character that hops along the bar: a copy of its model, filmed from the side into a small picture.
    private Transform model;
    private Vector3 modelRest, modelScale;
    private float modelHeight = 1f;
    private RenderTexture picture;

    private static LoadingScreen Begin()
    {
        busy = true;
        var go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        made = go.AddComponent<LoadingScreen>();
        made.Build(true);
        return made;
    }

    private static IEnumerator Begin_(string scene, int buildIndex)
    {
        LoadingScreen self = made;
        // Everything stands still behind the black while it comes down and the next scene is read.
        Time.timeScale = 0f;
        for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
        {
            self.group.alpha = t / FadeIn;
            self.Turn();
            yield return null;
        }
        self.group.alpha = 1f;

        AsyncOperation load = scene != null ? SceneManager.LoadSceneAsync(scene) : SceneManager.LoadSceneAsync(buildIndex);
        if (load != null) load.completed += done => { Time.timeScale = 1f; };
        float shown = 0f;
        while ((load != null && !load.isDone) || shown < Least)
        {
            shown += Time.unscaledDeltaTime;
            // (a scene is "0.9 read" until it is switched on; the last of the bar is kept for that)
            float read = load != null ? Mathf.Clamp01(load.progress / 0.9f) * 0.92f : 1f;
            self.wanted = Mathf.Max(self.wanted, Mathf.Min(read, shown / Least));
            self.Turn();
            yield return null;
        }
        self.wanted = 1f;
        if (load == null) Time.timeScale = 1f;

        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            self.group.alpha = 1f - t / FadeOut;
            self.Turn();
            yield return null;
        }
        busy = false;
        Destroy(self.gameObject);
    }

    private void OnDestroy()
    {
        if (made == this) { made = null; busy = false; }
    }

    private void Build(bool withTip)
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "LoadingCanvas", 31000);   // over everything but the pointer
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;   // nothing underneath can be clicked meanwhile
        canvas.gameObject.AddComponent<GraphicRaycaster>();

        Image black = HudBuilder.CreateImage("Black", canvas.transform, Color.black);
        HudBuilder.Stretch(black.rectTransform, 0f, 0f, 0f, 0f);

        // The bar, low in the middle: a dark track, the fill, and at the fill's front the character hopping.
        Image track = HudBuilder.CreateImage("Track", canvas.transform, new Color(1f, 1f, 1f, 0.14f));
        track.sprite = FlatCardArt.Panel;
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 4f;
        HudBuilder.Pin(track.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(BarWidth, 7f));
        Image bar = HudBuilder.CreateImage("Fill", track.transform, new Color(0.6f, 1f, 0.55f, 1f));
        bar.sprite = FlatCardArt.Panel;
        bar.type = Image.Type.Sliced;
        bar.pixelsPerUnitMultiplier = 4f;
        fill = bar.rectTransform;
        fill.anchorMin = new Vector2(0f, 0f); fill.anchorMax = new Vector2(0f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;

        var holder = new GameObject("Runner", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(track.transform, false);
        holder.anchorMin = holder.anchorMax = new Vector2(0f, 1f);
        holder.pivot = new Vector2(0.5f, 0f);
        holder.sizeDelta = new Vector2(RunnerSize, RunnerSize);
        runner = holder;
        if (Film())
        {
            RawImage shot = holder.gameObject.AddComponent<RawImage>();
            shot.texture = picture;
            shot.raycastTarget = false;
        }
        else
        {
            // (no model to be had: a plain dot hops in its place)
            Image dot = HudBuilder.CreateImage("Dot", holder, new Color(0.6f, 1f, 0.55f, 1f));
            dot.sprite = FlatCardArt.Disc;
            HudBuilder.Pin(dot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(14f, 14f));
        }

        words = HudBuilder.CreateText("Loading", canvas.transform, 13f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.85f));
        words.characterSpacing = 12f;
        words.text = Loc.T("LOADING");
        HudBuilder.Pin(words.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -66f), new Vector2(400f, 22f));

        if (!withTip) return;
        TMP_Text tip = HudBuilder.CreateText("Tip", canvas.transform, 11f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.5f));
        tip.fontStyle = FontStyles.Italic;
        tip.text = Loc.T(Tips[Random.Range(0, Tips.Length)]);
        HudBuilder.Pin(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(640f, 22f));
    }

    /// The model of the character being played (in a level: the player's; on the menu: the one picked), copied,
    /// stood far away from everything facing along the bar, and filmed from the side into 'picture'. False if
    /// there is none to copy.
    private bool Film()
    {
        Transform source = null;
        var playing = FindObjectOfType<PlayerCharacter>();
        if (playing != null && playing.Current != null) source = playing.Current.model;
        if (source == null)
        {
            var page = FindObjectOfType<CharacterSelect>(true);
            int pick = Mathf.Max(0, PlayerCharacter.chosen);
            if (page != null && page.characters != null && pick < page.characters.Length) source = page.characters[pick].body;
        }
        Material plain = Resources.Load<Material>("LoadingUnlit");
        if (source == null || plain == null) return false;

        var rig = new GameObject("LoadingModel").transform;
        rig.SetParent(transform, false);
        rig.position = new Vector3(0f, -6000f, 0f);

        GameObject copy = Instantiate(source.gameObject, rig);
        copy.SetActive(true);
        TalentProps.Strip(copy.transform);   // (the runner goes bare: what the talents put on is for the level)
        model = copy.transform;
        model.localPosition = Vector3.zero;
        model.rotation = Quaternion.identity;      // facing +Z: to the right in the camera below
        model.localScale = source.lossyScale;
        // Only its looks are wanted: nothing on it may run, and it wears its textures with no lighting.
        foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
        foreach (Animator animator in copy.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (Collider col in copy.GetComponentsInChildren<Collider>(true)) Destroy(col);
        foreach (ParticleSystem ps in copy.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
        foreach (Light lamp in copy.GetComponentsInChildren<Light>(true)) lamp.enabled = false;

        bool any = false;
        var bounds = new Bounds(rig.position, Vector3.zero);
        foreach (Renderer rend in copy.GetComponentsInChildren<Renderer>())
        {
            if (rend is ParticleSystemRenderer || rend is TrailRenderer || rend is LineRenderer) { rend.enabled = false; continue; }
            Material[] worn = rend.sharedMaterials, flat = new Material[worn.Length];
            for (int i = 0; i < worn.Length; i++)
            {
                flat[i] = new Material(plain);
                if (worn[i] == null) continue;
                Texture tex = worn[i].HasProperty("_BaseMap") ? worn[i].GetTexture("_BaseMap") : worn[i].HasProperty("_MainTex") ? worn[i].GetTexture("_MainTex") : null;
                flat[i].SetTexture("_BaseMap", tex);
                if (worn[i].HasProperty("_BaseColor")) flat[i].SetColor("_BaseColor", worn[i].GetColor("_BaseColor"));
                else if (worn[i].HasProperty("_Color")) flat[i].SetColor("_BaseColor", worn[i].GetColor("_Color"));
            }
            rend.sharedMaterials = flat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!any) bounds = rend.bounds; else bounds.Encapsulate(rend.bounds);
            any = true;
        }
        if (!any) { Destroy(rig.gameObject); model = null; return false; }

        // Its feet on the rig's floor, whatever its own origin is.
        model.position += Vector3.up * (rig.position.y - bounds.min.y);
        modelRest = model.localPosition;
        modelScale = model.localScale;
        modelHeight = Mathf.Max(0.01f, bounds.size.y);
        float reach = Mathf.Max(bounds.size.y, bounds.size.z) * 0.5f;

        picture = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
        picture.antiAliasing = 4;
        picture.name = "LoadingRunner";
        var cam = new GameObject("LoadingCamera").AddComponent<Camera>();
        cam.transform.SetParent(rig, false);
        // From its side (+X), level with its middle; the picture's foot is the floor, with room above for the hop.
        float half = reach * 1.9f;
        cam.transform.position = new Vector3(rig.position.x + 50f, rig.position.y + half * 0.96f, bounds.center.z);
        cam.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
        cam.orthographic = true;
        cam.orthographicSize = half;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.allowHDR = false;
        cam.depth = -20f;
        cam.targetTexture = picture;
        return true;
    }

    private void OnDisable()
    {
        if (picture != null) { picture.Release(); Destroy(picture); picture = null; }
    }

    /// The bar creeps up to what has been read; the character hops along at its front.
    private void Turn()
    {
        float dt = Time.unscaledDeltaTime;
        progress = Mathf.MoveTowards(progress, wanted, dt * 1.6f);
        fill.sizeDelta = new Vector2(BarWidth * progress, 0f);

        // A hop every 0.42 s: up and down, a squash as it lands.
        float beat = Mathf.Repeat(Time.unscaledTime / 0.42f, 1f);
        float up = Mathf.Sin(beat * Mathf.PI);
        float squash = Mathf.Clamp01(1f - beat / 0.18f) * 0.16f;
        if (model != null)
        {
            runner.anchoredPosition = new Vector2(BarWidth * progress, -2f);
            model.localPosition = modelRest + Vector3.up * (up * modelHeight * 0.42f);
            model.localScale = Vector3.Scale(modelScale, new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f));
        }
        else runner.anchoredPosition = new Vector2(BarWidth * progress, 2f + up * 16f);
    }
}
