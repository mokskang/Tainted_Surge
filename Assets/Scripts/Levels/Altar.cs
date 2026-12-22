using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// A ruined altar the player repairs (Level 2 has one in each room). Near
/// it, press the repair key to start; the repair carries on while the
/// player stays within 'interactRadius' and pauses (keeping its progress)
/// when they walk away - press the key again to carry on. It takes
/// 'repairSeconds' in all. Its look goes Heavy -> Light at 'lightAt' and
/// -> Repaired when done. A prompt and a progress bar float above it.
///
/// Set up: an empty object with this on it, the three looks as its
/// children (all at the same spot), dragged into Heavy / Light / Repaired Look.
public class Altar : MonoBehaviour
{
    [Header("Looks (children, one shown at a time)")]
    public GameObject heavyLook;
    public GameObject lightLook;
    public GameObject repairedLook;

    [Header("Repair")]
    public float repairSeconds = 30f;
    [Tooltip("Progress (0-1) at which the Heavy look gives way to the Light one.")]
    [Range(0f, 1f)] public float lightAt = 0.5f;
    [Tooltip("How close (ground distance from its centre) the player must be.")]
    public float interactRadius = 8f;
    public KeyCode repairKey = KeyCode.Space;
    [Tooltip("On: the altar starts activating as soon as the player is in range (and pauses when they leave). Off: Repair Key has to be pressed.")]
    public bool autoActivate = true;
    [Tooltip("Sealed: can't be repaired and shows no prompt (the final level seals its altar until the waves are over).")]
    public bool locked;
    [Tooltip("Only stands there (level 1): it can never be activated, shows no prompt and is no mission of the level.")]
    public bool decorative;

    [Header("Effects (optional)")]
    [Tooltip("Played when the look changes (Heavy -> Light, Light -> Repaired).")]
    public GameObject changeVfx;
    [Tooltip("Played once when the repair is done.")]
    public GameObject repairedVfx;

    [Header("Prompt")]
    [Tooltip("Height above the altar's base where the prompt floats.")]
    public float promptHeight = 9f;

    /// Every altar in the scene, and how many of them are repaired.
    public static readonly List<Altar> All = new List<Altar>();
    public static int RepairedCount { get { int n = 0; foreach (var a in All) if (a.IsRepaired) n++; return n; } }
    /// Raised once for each altar the moment it is repaired.
    public static event System.Action<Altar> AnyRepaired;

    public float Progress { get; private set; }
    public bool Repairing { get; private set; }
    public bool IsRepaired => Progress >= 1f;
    public bool PlayerNear { get; private set; }

    private Transform player;
    private int stage = -1;  // 0 heavy, 1 light, 2 repaired

    // the floating prompt (one shared canvas for all altars)
    private static Canvas promptCanvas;
    private RectTransform promptRoot;
    private TMP_Text promptText;
    private Image barFill;

    private void OnEnable() { if (!decorative && !All.Contains(this)) All.Add(this); }

    /// True when the scene has an altar that can be activated (ones that only stand there don't count).
    public static bool AnyToActivate()
    {
        foreach (Altar altar in FindObjectsOfType<Altar>())
            if (!altar.decorative) return true;
        return false;
    }
    private void OnDisable() { All.Remove(this); }

    private AltarShrine shrine;

    [Header("Range ring")]
    [Tooltip("A ring on the ground showing how near the player has to be (Interact Radius). It goes when the altar is activated.")]
    public bool showRange = true;
    public Color rangeColor = new Color(0.55f, 1f, 0.75f);
    public float rangeWidth = 0.25f;
    [Tooltip("How far above the altar's feet the ring is drawn, in metres.")]
    public float rangeLift = 0.15f;
    private LineRenderer rangeRing;

    private void BuildRange()
    {
        const int Points = 72;
        var go = new GameObject("AltarRange");
        go.transform.SetParent(transform, true);
        go.transform.position = transform.position;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // its Z up: the line lies flat on the ground
        rangeRing = go.AddComponent<LineRenderer>();
        rangeRing.useWorldSpace = true;
        rangeRing.loop = true;
        rangeRing.alignment = LineAlignment.TransformZ;
        rangeRing.positionCount = Points;
        rangeRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rangeRing.receiveShadows = false;
        Vector3 middle = transform.position + Vector3.up * rangeLift;
        for (int i = 0; i < Points; i++)
        {
            float a = Mathf.PI * 2f * i / Points;
            rangeRing.SetPosition(i, middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * interactRadius);
        }
        // A plain colour whatever the light (the sewer is dark), drawn over the pollution's fog like the boss warnings.
        Material plain = Resources.Load<Material>("LoadingUnlit");
        if (plain != null)
        {
            var look = new Material(plain);
            look.name = "AltarRange";
            look.SetTexture("_BaseMap", null);
            look.renderQueue = BossFx.OverAmbience;
            rangeRing.sharedMaterial = look;
        }
    }

    private void UpdateRange()
    {
        bool show = showRange && !IsRepaired && !locked && !decorative && !EndingSequence.Active;
        if (!show) { if (rangeRing != null) rangeRing.gameObject.SetActive(false); return; }
        if (rangeRing == null) BuildRange();
        rangeRing.gameObject.SetActive(true);
        // Dim from far off, bright once the player is inside, and it pulses while the altar is being activated.
        float strength = Repairing ? 0.8f + 0.2f * Mathf.Sin(Time.time * 6f) : PlayerNear ? 0.8f : 0.45f;
        Color c = rangeColor * strength; c.a = 1f;
        float w = rangeWidth * (PlayerNear ? 1.4f : 1f);
        rangeRing.startWidth = w; rangeRing.endWidth = w;
        if (rangeRing.sharedMaterial != null) rangeRing.sharedMaterial.SetColor("_BaseColor", c);
        rangeRing.startColor = c; rangeRing.endColor = c;
    }

    private void Start()
    {
        // The pillars, ring and ball standing in the prefab (under Shrine) take the place of the three old looks.
        shrine = GetComponent<AltarShrine>();
        var level = FindObjectOfType<LevelSettings>();
        if (level != null && level.altarRepairSeconds > 0f && !decorative) repairSeconds = level.altarRepairSeconds;
        if (shrine != null && !shrine.Ready) shrine = null;
        ShowStage(StageFor(Progress), false);
        if (shrine != null && IsRepaired) shrine.Celebrate();
    }

    private int StageFor(float p) => p >= 1f ? 2 : p >= lightAt ? 1 : 0;

    private void Update()
    {
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        PlayerNear = false;
        if (player != null && !IsRepaired && !locked && !decorative)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            PlayerNear = d.magnitude <= interactRadius;
        }

        if (!IsRepaired)
        {
            if (!PlayerNear) Repairing = false;               // walked off: pause, keep the progress
            else if (autoActivate || Input.GetKeyDown(repairKey)) Repairing = true;

            if (Repairing && repairSeconds > 0f)
            {
                Progress = Mathf.Min(1f, Progress + Time.deltaTime / repairSeconds);
                int s = StageFor(Progress);
                if (s != stage) ShowStage(s, true);
                if (IsRepaired) Finish();
            }
        }

        if (shrine != null) shrine.SetRepair(Progress, Repairing);
        UpdatePrompt();
        UpdateRange();
    }

    private void ShowStage(int s, bool withVfx)
    {
        stage = s;
        // (With the new look the three old ones stay hidden: the ring and the ball show how far the repair is.)
        if (heavyLook != null) heavyLook.SetActive(s == 0 && shrine == null);
        if (lightLook != null) lightLook.SetActive(s == 1 && shrine == null);
        if (repairedLook != null) repairedLook.SetActive(s == 2 && shrine == null);
        if (withVfx && changeVfx != null) VfxSpawner.Spawn(changeVfx, transform.position, Quaternion.identity);
    }

    private void Finish()
    {
        AudioManager.Play("AltarRepaired", 1f, 0f);
        Repairing = false;
        if (shrine != null) shrine.Celebrate();
        if (repairedVfx != null) VfxSpawner.Spawn(repairedVfx, transform.position, Quaternion.identity);
        var pm = PollutionManager.Instance;
        if (pm != null) pm.Announce("ALTAR ACTIVATED (" + RepairedCount + "/" + All.Count + ")", new Color(0.55f, 1f, 0.75f));
        var level = FindObjectOfType<LevelSettings>();
        if (level != null) LevelSettings.SendMore(level.moreEnemiesPerAltar);
        AnyRepaired?.Invoke(this);
    }

    // ---------- prompt ----------

    private void BuildPrompt()
    {
        if (promptCanvas == null) promptCanvas = HudBuilder.CreateCanvas(null, "AltarPrompts", 5);
        var root = new GameObject("AltarPrompt", typeof(RectTransform));
        root.transform.SetParent(promptCanvas.transform, false);
        promptRoot = (RectTransform)root.transform;
        HudBuilder.Pin(promptRoot, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(160f, 34f));

        promptText = HudBuilder.CreateText("Text", promptRoot, 14f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.StretchFraction(promptText.rectTransform, 0f, 0.4f, 1f, 1f);
        promptText.enableWordWrapping = false;

        var back = HudBuilder.CreateImage("Bar", promptRoot, new Color(0f, 0f, 0f, 0.6f));
        HudBuilder.StretchFraction(back.rectTransform, 0.1f, 0.05f, 0.9f, 0.3f);
        barFill = HudBuilder.CreateImage("Fill", back.transform, new Color(0.55f, 1f, 0.75f));
        HudBuilder.StretchFraction(barFill.rectTransform, 0f, 0f, 0f, 1f);
    }

    private void UpdatePrompt()
    {
        bool show = !IsRepaired && (PlayerNear || Repairing);
        if (!show) { if (promptRoot != null) promptRoot.gameObject.SetActive(false); return; }

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * promptHeight);
        if (sp.z < 0f) { if (promptRoot != null) promptRoot.gameObject.SetActive(false); return; }

        if (promptRoot == null) BuildPrompt();
        promptRoot.gameObject.SetActive(true);
        float scale = promptCanvas.scaleFactor > 0f ? promptCanvas.scaleFactor : 1f;
        promptRoot.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);

        int pct = Mathf.FloorToInt(Progress * 100f);
        string key = repairKey == KeyCode.Space ? "SPACE" : repairKey.ToString().ToUpper();
        promptText.text = Loc.T(Repairing ? "Activating... " + pct + "%"
                        : Progress > 0f ? "[" + key + "] Continue  " + pct + "%"
                        : "[" + key + "] Activate");
        barFill.rectTransform.anchorMax = new Vector2(Progress, 1f);
    }

    private void OnDestroy()
    {
        if (promptRoot != null) Destroy(promptRoot.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 1f, 0.75f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}
