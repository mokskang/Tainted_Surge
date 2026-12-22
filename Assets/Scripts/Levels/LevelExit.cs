using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The way out of a level - in Level 1, the manhole.
///
/// Put this on the exit object in the scene (e.g. the manhole model). It
/// stays sealed until the level's survive time is up; then LevelManager opens
/// it and the player has to run to it. Walking into it plays a short descent
/// (the player sinks into the hole) and wins the level.
///
/// All the visuals are optional. If 'openVisual' is empty a simple glowing
/// ring and beam are built from primitives so the exit can be spotted from
/// far away - assign your own steam / glow object to replace them.
public class LevelExit : MonoBehaviour
{
    [Tooltip("Shown in the mission list: 'Reach the <label>'.")]
    public string label = "manhole";

    [Tooltip("How close (measured along the ground) the player has to get.")]
    public float triggerRadius = 1.5f;

    [Tooltip("Seconds the player has to stand on it before going down (0 = at once).")]
    public float enterSeconds;

    [Header("Appearing when it opens (set by LevelSettings: Exit Appears)")]
    [Tooltip("It is put down on open ground this far from the player the moment it opens.")]
    public bool appears;
    public float appearDistance = 20f;
    [Tooltip("Its model, stood on the ground there (empty: only the marker).")]
    public GameObject modelPrefab;
    [Tooltip("Coming this close springs an ambush of Ambush Count enemies from where the level's enemies come from (0 = none).")]
    public float ambushDistance;
    public int ambushCount = 30;

    [Header("Optional visuals")]
    [Tooltip("Hidden when the exit opens, e.g. the closed cover. Leave empty to keep the model as it is.")]
    public GameObject closedVisual;

    [Tooltip("Switched on when the exit opens, e.g. steam, a glow or a light (keep it disabled in the scene). Leave empty to get the simple built-in beacon.")]
    public GameObject openVisual;

    private const float DescentTime = 0.7f;
    private static readonly Color BeaconColor = new Color(0.45f, 0.95f, 0.55f);

    /// True once LevelManager has unlocked the exit.
    public bool IsOpen { get; private set; }
    /// True from the moment the player steps in until the level is won.
    public bool PlayerEntered { get; private set; }
    /// True when the descent has finished and the level has been told.
    public bool Reached { get; private set; }

    private Transform player;
    private Vector3 descentStart;
    private Vector3 playerScale;
    private float descentProgress;

    private RectTransform promptRoot;      // "Going down... 60%" and a bar, over the exit while the player is on or near it
    private TMP_Text promptText;
    private Image promptFill;
    private float entering;        // 0-1: how long the player has stood on it, of enterSeconds
    private bool ambushed;
    private GameObject progressDisc;

    /// The way out of a level that has none in its scene: made at the start, put down and shown when it opens.
    public static LevelExit CreateWaiting(LevelSettings settings)
    {
        var exit = new GameObject("LevelExit").AddComponent<LevelExit>();
        exit.appears = true;
        exit.label = string.IsNullOrEmpty(settings.exitLabel) ? "exit" : settings.exitLabel;
        exit.appearDistance = settings.exitDistance;
        exit.modelPrefab = settings.exitPrefab;
        exit.enterSeconds = settings.exitEnterSeconds;
        exit.ambushDistance = settings.exitAmbushDistance;
        exit.ambushCount = settings.exitAmbushCount;
        return exit;
    }

    /// Finds open ground 'appearDistance' from the player - walkable, reachable on foot, with room round it and
    /// nothing standing over it - and puts the exit (and its model) there. The guide is already waiting over it.
    private void PutDown()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        Vector3 feet = p.transform.position;
        feet.y = PlayerMove.FeetY(p.transform);

        Vector3 best = feet + Vector3.forward * appearDistance;
        float bestRoom = -1f;
        var path = new UnityEngine.AI.NavMeshPath();
        UnityEngine.AI.NavMeshHit from;
        bool onGround = UnityEngine.AI.NavMesh.SamplePosition(feet, out from, 3f, UnityEngine.AI.NavMesh.AllAreas);
        float first = Random.Range(0f, Mathf.PI * 2f);
        const int tries = 24;
        for (int i = 0; i < tries; i++)
        {
            float a = first + Mathf.PI * 2f * i / tries;
            Vector3 spot = feet + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * appearDistance;
            UnityEngine.AI.NavMeshHit hit, edge;
            if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            if (onGround && !(UnityEngine.AI.NavMesh.CalculatePath(from.position, hit.position, UnityEngine.AI.NavMesh.AllAreas, path)
                              && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)) continue;
            // (how far it is from the nearest wall, kerb or parked car; and whether anything hangs over it)
            float room = UnityEngine.AI.NavMesh.FindClosestEdge(hit.position, out edge, UnityEngine.AI.NavMesh.AllAreas) ? edge.distance : 0f;
            if (Physics.CheckSphere(hit.position + Vector3.up * 2.4f, 1.6f, ~0, QueryTriggerInteraction.Ignore)) room *= 0.2f;
            if (room > bestRoom) { bestRoom = room; best = hit.position; }
            if (room >= 3.5f) break;
        }
        transform.position = best;

        if (modelPrefab != null)
        {
            // Its model as its prefab has it (turned, sized), its lowest point on the ground and its middle on the spot.
            GameObject model = Instantiate(modelPrefab, best, modelPrefab.transform.rotation, transform);
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;   // (walked onto, not into)
            bool any = false;
            Bounds b = new Bounds(best, Vector3.zero);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (any)
            {
                model.transform.position += new Vector3(best.x - b.center.x, best.y + 0.02f - b.min.y, best.z - b.center.z);
                triggerRadius = Mathf.Max(1f, Mathf.Min(b.extents.x, b.extents.z) * 0.75f);
            }
        }

        if (StoryDirector.Instance != null) StoryDirector.Instance.GuideWaitsAt(best + Vector3.up * 2.6f);
    }

    private GameObject beaconRing;
    private GameObject beaconBeam;
    private Material beaconMaterial;

    /// Called by LevelManager when the survive time is up.
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (appears) PutDown();

        if (closedVisual != null) closedVisual.SetActive(false);
        if (openVisual != null) openVisual.SetActive(true);
        else BuildBeacon();

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    private void Update()
    {
        PulseBeacon();

        if (!IsOpen || player == null) return;

        if (PlayerEntered)
        {
            Descend();
            return;
        }

        // A dead player, or a level that has already ended, can't use it.
        var level = LevelManager.Instance;
        if (level != null && level.Finished) return;

        float away = GroundDistance(player.position, transform.position);

        // Coming near springs the ambush: enemies from every side, from where this level's enemies always come.
        if (!ambushed && ambushDistance > 0f && ambushCount > 0 && away <= ambushDistance)
        {
            ambushed = true;
            var spawner = FindObjectOfType<EnemySpawner>();
            if (spawner != null)
                for (int i = 0; i < ambushCount; i++) spawner.SpawnOutside((PollutionType)(i % PollutionManager.TypeCount));
            var pollution = PollutionManager.Instance;
            if (pollution != null) pollution.Announce("AMBUSH! HOLD THE " + label.ToUpper() + " FOR " + Mathf.CeilToInt(enterSeconds) + " SECONDS", new Color(1f, 0.35f, 0.45f));
        }

        // Standing on it: down after enterSeconds (stepping off loses the time twice as fast as it came).
        bool on = away <= triggerRadius;
        if (enterSeconds <= 0f) entering = on ? 1f : 0f;
        else entering = Mathf.Clamp01(entering + (on ? Time.deltaTime / enterSeconds : -2f * Time.deltaTime / enterSeconds));
        ShowEntering();
        ShowPrompt(on, away <= triggerRadius + 4f);
        if (entering >= 1f) { if (promptRoot != null) promptRoot.gameObject.SetActive(false); StartDescent(); }
    }

    private void OnDestroy()
    {
        if (progressDisc != null) Destroy(progressDisc);
        if (beaconRing != null) Destroy(beaconRing);
        if (beaconBeam != null) Destroy(beaconBeam);
        if (beaconMaterial != null) Destroy(beaconMaterial);
    }

    // ---------- descent ----------

    private void StartDescent()
    {
        PlayerEntered = true;
        descentStart = player.position;
        playerScale = player.localScale;

        // The player is now in the hole's hands: no walking, no shooting,
        // and nothing can hurt them on the way down.
        var move = player.GetComponent<PlayerMove>();
        if (move != null) move.enabled = false;
        var shoot = player.GetComponent<PlayerShoot>();
        if (shoot != null) shoot.enabled = false;
        // The drop moves the player through the ground, which a Character
        // Controller would stop.
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.GrantInvincibility(DescentTime + 2f);
    }

    private void Descend()
    {
        if (Reached) return;

        descentProgress = Mathf.Min(1f, descentProgress + Time.deltaTime / DescentTime);
        float fall = descentProgress * descentProgress; // speeds up as it drops

        Vector3 bottom = new Vector3(transform.position.x, descentStart.y - 1.6f, transform.position.z);
        player.position = Vector3.Lerp(descentStart, bottom, fall);
        player.localScale = Vector3.Lerp(playerScale, playerScale * 0.35f, fall);

        if (descentProgress < 1f) return;

        Reached = true;
        if (LevelManager.Instance != null) LevelManager.Instance.ExitReached();
    }

    private static float GroundDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------- built-in beacon ----------

    private void BuildBeacon()
    {
        // Borrow the default primitive material and tint a copy of it.
        GameObject probe = Primitives.Create(PrimitiveType.Cylinder);
        beaconMaterial = new Material(probe.GetComponent<Renderer>().sharedMaterial);
        beaconMaterial.color = BeaconColor;
        Destroy(probe);

        Vector3 origin = transform.position;
        float diameter = triggerRadius * 2f;

        // A flat disc on the ground marking the trigger area...
        beaconRing = CreatePart("ExitRing", origin + new Vector3(0f, 0.03f, 0f),
                                new Vector3(diameter, 0.015f, diameter));
        // ...and a tall thin column so it can be seen from across the map.
        beaconBeam = CreatePart("ExitBeam", origin + new Vector3(0f, 4f, 0f),
                                new Vector3(0.4f, 4f, 0.4f));
    }

    /// Over the exit, as over an altar: what to do, and a bar filling while the player stands on it.
    private void ShowPrompt(bool on, bool near)
    {
        bool show = enterSeconds > 0f && (on || near || entering > 0f);
        Camera cam = show ? Camera.main : null;
        Vector3 sp = cam != null ? cam.WorldToScreenPoint(transform.position + Vector3.up * 3f) : Vector3.zero;
        if (cam == null || sp.z < 0f) { if (promptRoot != null) promptRoot.gameObject.SetActive(false); return; }

        if (promptRoot == null)
        {
            Canvas canvas = HudBuilder.CreateCanvas(transform, "ExitPrompt", 5);
            var root = new GameObject("Prompt", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            promptRoot = (RectTransform)root.transform;
            HudBuilder.Pin(promptRoot, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(170f, 34f));
            promptText = HudBuilder.CreateText("Text", promptRoot, 14f, TextAlignmentOptions.Center, Color.white);
            HudBuilder.StretchFraction(promptText.rectTransform, 0f, 0.4f, 1f, 1f);
            promptText.enableWordWrapping = false;
            Image back = HudBuilder.CreateImage("Bar", promptRoot, new Color(0f, 0f, 0f, 0.6f));
            HudBuilder.StretchFraction(back.rectTransform, 0.1f, 0.05f, 0.9f, 0.3f);
            promptFill = HudBuilder.CreateImage("Fill", back.transform, BeaconColor);
            HudBuilder.StretchFraction(promptFill.rectTransform, 0f, 0f, 0f, 1f);
        }
        promptRoot.gameObject.SetActive(true);
        Canvas own = promptRoot.GetComponentInParent<Canvas>();
        float scale = own != null && own.scaleFactor > 0f ? own.scaleFactor : 1f;
        promptRoot.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
        promptText.text = Loc.T(on ? "Going down... " + Mathf.FloorToInt(entering * 100f) + "%"
                        : entering > 0f ? "Stand on the " + label + "  " + Mathf.FloorToInt(entering * 100f) + "%"
                        : "Stand on the " + label);
        promptFill.rectTransform.anchorMax = new Vector2(entering, 1f);
    }

    /// A disc growing from the middle of the ring to its edge as the player stands there.
    private void ShowEntering()
    {
        if (beaconMaterial == null || enterSeconds <= 0f) return;
        if (progressDisc == null)
        {
            progressDisc = CreatePart("ExitEntering", transform.position + new Vector3(0f, 0.06f, 0f), Vector3.zero);
            var own = new Material(beaconMaterial);
            own.color = Color.white;
            progressDisc.GetComponent<Renderer>().sharedMaterial = own;
        }
        float wide = triggerRadius * 2f * entering;
        progressDisc.transform.localScale = new Vector3(wide, 0.02f, wide);
        progressDisc.SetActive(entering > 0.001f);
    }

    private GameObject CreatePart(string partName, Vector3 position, Vector3 scale)
    {
        GameObject go = Primitives.Create(PrimitiveType.Cylinder);
        go.name = partName;
        Destroy(go.GetComponent<Collider>());
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = beaconMaterial;
        return go;
    }

    private void PulseBeacon()
    {
        if (beaconRing == null) return;

        float diameter = triggerRadius * 2f;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 5f);
        beaconRing.transform.localScale = new Vector3(diameter * pulse, 0.015f, diameter * pulse);
    }
}
