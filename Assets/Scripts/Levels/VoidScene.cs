using UnityEngine;

/// The endless void at the end of Level 4, where the hand is fought: a
/// floor of black-and-white static, like a television with no signal.
/// It waits switched off in the level's scene, far from the map;
/// Enter() (called by StoryDirector after the hand has grabbed the
/// player) switches it on, hides the map, changes the light and the
/// camera, and puts the player in it - with the level and skills they
/// have, since nothing is reloaded.
///
///  - Endless: 'ground' (a big slab with a collider) is kept under the
///    player, moved in steps of 'groundStep', so there is never an edge
///    to reach. The static jumps about anyway, so the move never shows.
///  - Static: a texture of random black and white dots is made when the
///    level starts and put on the ground; 'flickersPerSecond' times a
///    second it is shifted to a random place, which reads as new noise.
///    The camera's background flickers between dark greys with it, for
///    whatever of the sky is in view.
///
/// Set up: on any object in the scene; drag the ground slab into Ground.
public class VoidScene : MonoBehaviour
{
    [Header("Endless ground")]
    public Transform ground;
    [Tooltip("The ground jumps under the player in steps of this many metres.")]
    public float groundStep = 50f;

    [Header("Static")]
    [Tooltip("Metres one dot of the static covers on the ground.")]
    public float dotSize = 0.35f;
    [Tooltip("How many times a second the static changes.")]
    public float flickersPerSecond = 8f;
    [Tooltip("The darkest and the brightest a dot can be (0 = black, 1 = white). A lower top keeps enemies and shots easy to see.")]
    [Range(0f, 1f)] public float darkest = 0f;
    [Range(0f, 1f)] public float brightest = 0.22f;
    [Tooltip("Share of the dots that are dark (the rest are spread between dark and bright).")]
    [Range(0f, 1f)] public float darkShare = 0.65f;
    [Tooltip("The camera's background flickers between black and this grey.")]
    [Range(0f, 1f)] public float skyFlicker = 0.04f;

    [Header("Entering (from the map of Level 4)")]
    [Tooltip("Switched off when the void is entered: the level's map and anything else that belongs to it.")]
    public GameObject[] hideOnEnter;
    [Tooltip("The camera's offset from the player in here (further back than on the map).")]
    public Vector3 cameraOffset = new Vector3(0f, 56f, -56f);
    public Color ambientLight = new Color(0.55f, 0.55f, 0.6f);
    public Color sunColor = Color.white;
    public float sunIntensity = 0.9f;

    private const int Size = 256;

    private Transform player;
    private Material material;
    private Texture2D noise;
    private Camera cam;
    private float timer;

    /// The player has been taken into the void (in this level, until it is left).
    public static bool Entered { get; private set; }

    private void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        cam = Camera.main;
        BuildStatic();
    }

    /// Takes the player out of the map and into the void.
    /// ('music' off: the fight's music is left to whoever calls - the story starts it when its scene there is over)
    public void Enter(Transform who, bool music = true)
    {
        Entered = true;
        if (music) AudioManager.PlayMusic("FinalBoss");
        if (hideOnEnter != null)
            foreach (GameObject go in hideOnEnter)
                if (go != null) go.SetActive(false);

        gameObject.SetActive(true);

        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientLight;
        foreach (Light l in FindObjectsOfType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            l.color = sunColor;
            l.intensity = sunIntensity;
        }

        Camera view = Camera.main;
        if (view != null)
        {
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Color.black;
            var follow = view.GetComponent<CameraFollow>();
            if (follow != null) follow.offset = cameraOffset;
        }

        // Onto the middle of the slab, at the height they already stand at
        // (the slab's top is level with the map's ground).
        if (who != null && ground != null)
        {
            Vector3 at = ground.position;
            at.y = who.position.y;
            PlayerMove.Teleport(who, at);
        }
    }

    /// The floor of static shown or not (off: nothing but black - the collider stays, so there is still ground to stand on).
    public void ShowFloor(bool on)
    {
        if (ground == null) return;
        var rend = ground.GetComponent<Renderer>();
        if (rend != null) rend.enabled = on;
    }

    private void OnDestroy()
    {
        Entered = false;
        if (material != null) Destroy(material);
        if (noise != null) Destroy(noise);
    }

    private void BuildStatic()
    {
        if (ground == null) return;
        var rend = ground.GetComponent<Renderer>();
        if (rend == null) return;

        noise = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        noise.filterMode = FilterMode.Point;
        noise.wrapMode = TextureWrapMode.Repeat;
        var pixels = new Color32[Size * Size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float v = Random.value < darkShare ? darkest : Random.Range(darkest, brightest);
            byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
            pixels[i] = new Color32(b, b, b, 255);
        }
        noise.SetPixels32(pixels);
        noise.Apply(false);

        // The static glows by itself (emission), so the scene's lights
        // don't wash it out; the surface under it stays black.
        material = rend.material;
        material.SetColor("_BaseColor", Color.black);
        material.SetTexture("_BaseMap", noise);
        material.SetTexture("_EmissionMap", noise);
        material.SetColor("_EmissionColor", Color.white);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        // So many repeats that one dot is 'dotSize' metres on the slab.
        Vector3 size = ground.lossyScale;
        float dot = Mathf.Max(0.02f, dotSize);
        material.SetTextureScale("_BaseMap", new Vector2(size.x / (Size * dot), size.z / (Size * dot)));
    }

    private void Update()
    {
        if (player != null && ground != null && groundStep > 0f)
        {
            Vector3 g = ground.position;
            g.x = Mathf.Round(player.position.x / groundStep) * groundStep;
            g.z = Mathf.Round(player.position.z / groundStep) * groundStep;
            if (g != ground.position) ground.position = g;
        }

        // Unscaled: the static keeps going while the game is frozen.
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 1f / Mathf.Max(1f, flickersPerSecond);

        if (material != null) material.SetTextureOffset("_BaseMap", new Vector2(Random.value, Random.value));
        if (cam != null)
        {
            float grey = Random.value * skyFlicker;
            cam.backgroundColor = new Color(grey, grey, grey, 1f);
        }
    }
}
