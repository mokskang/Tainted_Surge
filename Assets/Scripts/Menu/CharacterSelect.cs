using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The character page of the main menu. The characters are real models
/// standing on a little stage far below the menu (the CharacterStage
/// object); a camera of their own films them into the page's Display
/// rectangle. Each time a character is shown it makes an entrance:
///
///  - Drop Bounce (JIJI): falls out of the sky face down and bounces;
///    while it is still down its weapon lands on its head and bounces
///    off onto the ground. It shivers, gets up, and the weapon floats up.
///  - Weapon First (GAGA): the flamethrower bursts in on its own, out of
///    control and spitting fire; the character hops in after it, wrestles
///    it still and the fire goes out.
///  - Copter (GAGA): it comes down out of the air hanging under its sapling, which whirls on its head like
///    a bamboo-copter; it hangs a moment just off the ground, drops the last of the way, and the sapling
///    flies off (and, a boomerang, comes round again to float beside it).
///
/// Once arrived a character breathes and its weapon floats a little and
/// has a coloured line round it (and a faint glow). Dragging the mouse across the picture turns the character round.
///
/// Everything is moved by this script (no animation clips), so the poses
/// set in the scene are simply where each part comes to rest - move the
/// Body and Weapon objects to restage a character, and Camera Point to
/// reframe the shot.
public class CharacterSelect : MonoBehaviour
{
    public enum Intro { DropBounce, WeaponFirst, Copter }

    [System.Serializable]
    public class Entry
    {
        public string name;
        [TextArea] public string description;
        [Tooltip("Shown only while this character is the one picked.")]
        public GameObject root;
        [Tooltip("Moved and squashed for the entrance. Its origin should be at the feet.")]
        public Transform body;
        [Tooltip("The weapon, moved on its own.")]
        public Transform weapon;
        public Intro intro;
        [Tooltip("The glow coming off the weapon (the game's own aura effect). Empty: none.")]
        public GameObject glow;
        [Tooltip("The spotlight's colour while this character is on.")]
        public Color light = Color.white;
        [Tooltip("The coloured line drawn round the weapon.")]
        public Color outline = Color.white;
    }

    [Tooltip("In the order of the Player's PlayerCharacter list.")]
    public Entry[] characters;
    public int index;

    [Header("Page")]
    [Tooltip("The rectangle the characters are drawn in.")]
    public RectTransform display;
    public TMP_Text nameLabel;
    public TMP_Text infoLabel;
    public Button nextButton;
    public Button previousButton;

    [Header("Stage")]
    [Tooltip("Holds the characters; switched off while the page is closed.")]
    public GameObject stage;
    [Tooltip("Where the stage camera stands and looks from.")]
    public Transform cameraPoint;
    public float fieldOfView = 30f;
    [Tooltip("The scene's own sky behind the stage. Off: the Backdrop colour instead.")]
    public bool sky = true;
    [Tooltip("Objects of the stage with these names are switched off (the pillars' black gas).")]
    public string[] hidden = { "Gas" };
    [Tooltip("Behind the characters when Sky is off. Leave the alpha at 0 to see the menu's own background.")]
    public Color backdrop = new Color(0f, 0f, 0f, 0f);
    [Tooltip("A light from the camera's side, so faces aren't in shadow (0 = none).")]
    public float frontLight = 0.9f;

    [Header("Spotlight")]
    [Tooltip("The lamp over the stage; it takes each character's Light colour.")]
    public Light spotlight;
    [Tooltip("How bright the beam of light hanging in the air is (0 = no beam).")]
    public float beam = 0.16f;
    [Tooltip("How fast the lamp changes colour between characters.")]
    public float lightChange = 4f;

    [Header("Entrance: Drop Bounce")]
    public float dropHeight = 9f;
    [Tooltip("How high each bounce goes after the landing.")]
    public float[] bounces = { 0.7f, 0.25f };
    public float gravity = 45f;
    [Tooltip("How flat a landing squashes the body (0 = not at all).")]
    public float squash = 0.4f;

    [Tooltip("How long it lies face down before the weapon lands on it.")]
    public float lieTime = 0.6f;
    [Tooltip("How long it lies stunned after that, before it starts to shiver.")]
    public float stunTime = 0.5f;
    [Tooltip("How long it shivers before getting up, and by how many degrees.")]
    public float shakeTime = 0.6f;
    public float shake = 7f;
    public float riseTime = 0.45f;
    [Tooltip("The weapon's hop from the head down to the ground.")]
    public float weaponBounceTime = 0.55f;
    public float weaponBounceHeight = 1.3f;
    [Tooltip("Its second, small hop on the ground.")]
    public float weaponHopTime = 0.25f;
    [Tooltip("How high above the floor the weapon lies (so it rests on the ground, not in it).")]
    public float weaponGroundHeight = 0.2f;
    [Tooltip("The wait between standing up and the weapon floating up to its side.")]
    public float weaponDelay = 0.2f;
    public float weaponRiseTime = 0.5f;
    [Tooltip("The body's size, for lying flat and for finding the top of the head.")]
    public float bodyHeight = 1.9f;
    public float bodyDepth = 1.45f;

    [Header("Entrance: Weapon First")]
    [Tooltip("How far to the side the weapon and the character come in from.")]
    public float sideDistance = 9f;
    public float weaponFlyTime = 0.45f;
    [Tooltip("How long the weapon runs wild on its own before the character follows.")]
    public float followDelay = 0.7f;
    public int hops = 3;
    public float hopHeight = 1.1f;
    public float hopTime = 1.35f;
    [Tooltip("How long the character takes to wrestle the weapon still once it is there.")]
    public float struggleTime = 0.8f;
    [Tooltip("How far the wild weapon swings about (sideways, up and down).")]
    public Vector2 wildRange = new Vector2(1.9f, 0.9f);
    [Tooltip("How fast it whirls, degrees a second.")]
    public float wildSpin = 520f;
    [Tooltip("The fire it spits while out of control (the game's own flame effect).")]
    public GameObject flamePrefab;
    [Tooltip("Where the fire comes out, measured from the Weapon object.")]
    public Vector3 flameOffset = new Vector3(0.08f, 0.18f, 0.84f);
    public float flameSize = 0.3f;

    [Header("Turning with the mouse")]
    [Tooltip("Degrees turned by a drag right across the picture (0 = can't be turned).")]
    public float turnPerDrag = 360f;
    [Tooltip("The weapon goes round with the character. Off: only the body turns.")]
    public bool weaponTurnsToo = true;

    [Header("Weapon glow and outline")]
    [Tooltip("How much of the game's glow effect the weapon gives off here (1 = as in the game, 0 = none).")]
    [Range(0f, 1f)] public float glowStrength = 0.25f;
    [Tooltip("Thickness of the coloured line round the weapon, as a share of the picture's height (0 = no line).")]
    public float outlineWidth = 0.004f;
    [Tooltip("How bright the line is (above 1 it blooms).")]
    public float outlineBrightness = 1.4f;

    [Header("Copter (GAGA)")]
    [Tooltip("How high up it starts, in metres.")]
    public float copterHeight = 4.5f;
    [Tooltip("Seconds it takes to float down.")]
    public float copterDescend = 2.8f;
    [Tooltip("How far off the ground it stops and hangs, and for how long.")]
    public float copterHover = 0.45f;
    public float copterPause = 0.7f;
    [Tooltip("How far above the top of its head (Body Height) the leaf whirls; below 0 = lower.")]
    public float copterGap = -0.3f;
    [Tooltip("Degrees a second the sapling whirls.")]
    public float copterSpin = 1300f;
    [Tooltip("Seconds the sapling takes to fly off (and round again).")]
    public float copterFly = 1.5f;
    [Tooltip("The sapling comes round again and floats where its Weapon object stands. Off: it flies off and is gone.")]
    public bool copterReturns = true;
    [Tooltip("Degrees a second it goes on turning once it is back.")]
    public float copterRestSpin = 40f;

    [Header("Standing")]
    [Tooltip("How much the body swells and sinks as it breathes (0 = none).")]
    public float breathe = 0.025f;
    [Tooltip("How far the weapon floats up and down (0 = none).")]
    public float weaponFloat = 0.07f;
    [Tooltip("Off: the models stand still once they have arrived (their own idle animation is not played).")]
    public bool playIdleAnimation = false;

    private struct Pose { public Vector3 position; public Quaternion rotation; public Vector3 scale; }

    private Pose[] bodyRest, weaponRest;
    private Camera cam;
    private Light fill;
    private RenderTexture texture;
    private RawImage image;
    private float clock;
    private bool wired;
    private ParticleSystem[] flames;
    private bool burning;
    private GameObject[] glows;
    private GameObject[][] outlines;
    private Material beamMaterial;
    private float turned;
    private bool dragging;
    private Vector3 lastMouse;

    private void OnEnable()
    {
        Remember();
        if (!wired)
        {
            wired = true;
            if (nextButton != null) nextButton.onClick.AddListener(Next);
            if (previousButton != null) previousButton.onClick.AddListener(Previous);
        }
        linedUp = false;        // this page stages the characters now
        PrepareStage();
        Film();
        opening = true;         // (the first entrance waits a moment: the page has only just come up)
        Play(index);
        opening = false;
        Spot(1f);
    }

    /// Switches the stage on, with its models still and its unwanted parts off.
    private void PrepareStage()
    {
        if (stage == null) return;
        stage.SetActive(true);
        foreach (Animator a in stage.GetComponentsInChildren<Animator>(true)) a.enabled = playIdleAnimation;
        if (hidden != null)
            foreach (Transform t in stage.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.activeSelf && System.Array.IndexOf(hidden, t.name) >= 0) t.gameObject.SetActive(false);
    }

    private bool linedUp;

    /// For the main menu's backdrop (MenuBackdrop), called every frame
    /// while this page is closed: every character at once, standing in a
    /// row 'spacing' apart across the middle of the stage, breathing, its
    /// weapon floating beside it.
    public void Lineup(float spacing, float time) { Lineup(spacing, time, Vector3.zero, false); }

    /// The same, with the row's middle moved by 'centre' (metres on the
    /// stage). 'flank': the first character's weapon is put on its other
    /// side, so the weapons stand outside the group instead of between.
    public void Lineup(float spacing, float time, Vector3 centre, bool flank)
    {
        if (characters == null || stage == null || isActiveAndEnabled) return;
        Remember();
        if (!linedUp || !stage.activeSelf)
        {
            linedUp = true;
            PrepareStage();
            // Whatever an entrance left behind: fire still burning, a turn by the mouse.
            if (flames != null)
                foreach (ParticleSystem p in flames) if (p != null) p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            burning = false;
            turned = 0f;
            foreach (Entry e in characters) if (e.root != null) e.root.SetActive(true);
            if (spotlight != null) spotlight.color = Color.white;
        }

        int keep = index;
        for (int i = 0; i < characters.Length; i++)
        {
            Entry e = characters[i];
            Vector3 offset = centre + Vector3.right * ((i - (characters.Length - 1) * 0.5f) * spacing);
            float standing = time + i * 1.3f;     // not breathing in step
            Place(e.body, bodyRest[i], offset, Quaternion.identity, new Vector3(1f, Breath(standing + 1f), 1f));
            Vector3 beside = offset + Vector3.up * Float(standing + 1f);
            if (flank && i == 0) beside += Vector3.left * (2f * (weaponRest[i].position.x - bodyRest[i].position.x));
            Place(e.weapon, weaponRest[i], beside, Quaternion.identity, Vector3.one);
            index = i; Glow(e);                    // its outline and glow, as on the character page
        }
        index = keep;
    }

    private void OnDisable()
    {
        QuietLoops();
        if (cam != null) cam.enabled = false;
        if (fill != null) fill.enabled = false;
        if (stage != null) stage.SetActive(false);
    }

    private void OnDestroy()
    {
        if (texture != null) { texture.Release(); Destroy(texture); }
    }

    public void Next() { Play(index + 1); }
    public void Previous() { Play(index - 1); }

    /// Shows character i (wrapping round) and starts its entrance.
    public void Play(int i)
    {
        if (characters == null || characters.Length == 0) return;
        index = ((i % characters.Length) + characters.Length) % characters.Length;
        for (int c = 0; c < characters.Length; c++)
            if (characters[c].root != null) characters[c].root.SetActive(c == index);

        Entry e = characters[index];
        if (nameLabel != null) nameLabel.text = e.name;
        if (infoLabel != null) Loc.Set(infoLabel, e.description);
        AudioManager.Play("CharacterSwitch", 0.8f, 0f);
        clock = opening ? -Mathf.Max(0f, openDelay) : 0f;
        heard = clock - 1f;
        QuietLoops();
        turned = 0f;
        dragging = false;
        if (flames != null)
        {
            foreach (ParticleSystem p in flames) if (p != null) p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            burning = false;
        }
        Animate();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Next();
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Previous();

        Drag();
        Spot(Time.unscaledDeltaTime * lightChange);
        clock += Time.unscaledDeltaTime;
        Animate();
    }

    /// Holding the mouse down on the picture and dragging turns the character.
    private void Drag()
    {
        if (turnPerDrag == 0f || display == null) return;
        if (Input.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(display, Input.mousePosition, null))
        {
            dragging = true;
            lastMouse = Input.mousePosition;
        }
        if (!Input.GetMouseButton(0)) dragging = false;
        if (!dragging) return;

        var corners = new Vector3[4];
        display.GetWorldCorners(corners);
        float width = Mathf.Max(1f, corners[2].x - corners[0].x);
        turned -= (Input.mousePosition.x - lastMouse.x) / width * turnPerDrag;
        lastMouse = Input.mousePosition;
    }

    // ---- the entrances -------------------------------------------------

    // ---- the entrances' sounds (Resources/Audio/Sfx; a missing one is simply silent) ----
    //   IntroFall    JIJI coming down out of the sky        IntroThud   it hits the ground (and GAGA's last little drop)
    //   IntroBonk    the gun landing on its head            IntroFlame  the flamethrower out of control (a loop)
    //   LeafCopter   GAGA's leaf whirling (a loop; the same sound its boomerang makes in the game)

    [Tooltip("Seconds the stage stays empty when the page opens, before the first character makes its entrance.")]
    public float openDelay = 1f;
    [Tooltip("JIJI's falling whistle on its way down (off: only the landing and the gun on its head are heard).")]
    public bool fallSound = false;
    private bool opening;
    private float heard = -1f;      // the entrance's clock when its sounds were last looked at
    private bool flameSound, copterSound;

    /// True on the frame the entrance's clock passes 'at'.
    private bool Passing(float at) { return heard < at && clock >= at; }

    private void Loop(string name, ref bool playing, bool on, float volume)
    {
        if (playing == on) return;
        playing = on;
        if (on) AudioManager.PlayLoop(name, volume); else AudioManager.StopLoop(name, 0.35f);
    }

    private void QuietLoops()
    {
        Loop("IntroFlame", ref flameSound, false, 0f);
        Loop("LeafCopter", ref copterSound, false, 0f);
    }

    private void Animate()
    {
        if (characters == null || index < 0 || index >= characters.Length || bodyRest == null) return;
        Entry e = characters[index];
        // Not yet: the stage stands empty for the first moment after the page opens.
        if (clock < 0f) { Hide(e.body); Hide(e.weapon); heard = clock; return; }
        if (e.intro == Intro.DropBounce) DropBounce(e, clock);
        else if (e.intro == Intro.Copter) Copter(e, clock);
        else WeaponFirst(e, clock);

        // Turned by the mouse: round the spot the body stands on.
        if (turned != 0f)
        {
            Quaternion round = Quaternion.AngleAxis(turned, Vector3.up);
            Vector3 spot = bodyRest[index].position;
            Turn(e.body, spot, round);
            if (weaponTurnsToo) Turn(e.weapon, spot, round);
        }
        Glow(e);
        heard = clock;
    }

    private static void Turn(Transform part, Vector3 spot, Quaternion round)
    {
        if (part == null) return;
        part.position = spot + round * (part.position - spot);
        part.rotation = round * part.rotation;
    }

    /// The weapon's glow and outline: made the first time, shown whenever
    /// the weapon is.
    private void Glow(Entry e)
    {
        if (e.weapon == null) return;
        if (glows == null) { glows = new GameObject[characters.Length]; outlines = new GameObject[characters.Length][]; }
        bool shown = e.weapon.localScale != Vector3.zero;
        if (!shown && outlines[index] == null) return;

        if (outlines[index] == null)
        {
            outlines[index] = MakeOutline(e);
            if (e.glow != null && glowStrength > 0f) glows[index] = MakeGlow(e);
        }
        if (glows[index] != null && glows[index].activeSelf != shown) glows[index].SetActive(shown);
    }

    private GameObject MakeGlow(Entry e)
    {
        var model = e.weapon.GetComponentInChildren<MeshRenderer>(true);
        // Beside the model under an unscaled parent, as in the game: the
        // effect ignores its parents' scale, so inside the (much
        // enlarged) model it would shrink away to nothing.
        GameObject glow = Instantiate(e.glow, e.weapon);
        foreach (ParticleSystem p in glow.GetComponentsInChildren<ParticleSystem>(true))
        {
            // It glows off the weapon's own shape.
            ParticleSystem.ShapeModule shape = p.shape;
            if (model != null && shape.shapeType == ParticleSystemShapeType.MeshRenderer && shape.meshRenderer == null)
                shape.meshRenderer = model;
            ParticleSystem.MainModule main = p.main;
            main.useUnscaledTime = true;

            // Weaker than in the game: fewer puffs, and each one fainter.
            ParticleSystem.EmissionModule emission = p.emission;
            emission.rateOverTimeMultiplier *= Mathf.Lerp(0.4f, 1f, glowStrength);
            ParticleSystem.MinMaxGradient tint = main.startColor;
            if (tint.mode == ParticleSystemGradientMode.Color)
            {
                Color c = tint.color; c.a *= glowStrength;
                main.startColor = c;
            }
            else if (tint.mode == ParticleSystemGradientMode.TwoColors)
            {
                Color c1 = tint.colorMin, c2 = tint.colorMax; c1.a *= glowStrength; c2.a *= glowStrength;
                main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            }
            else
            {
                var r = p.GetComponent<ParticleSystemRenderer>();
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_TintColor"))
                {
                    r.material.SetColor("_TintColor", r.sharedMaterial.GetColor("_TintColor") * new Color(1f, 1f, 1f, glowStrength));
                }
                else main.startSizeMultiplier *= Mathf.Lerp(0.6f, 1f, glowStrength);
            }
        }
        return glow;
    }

    /// The line round the weapon: each of its meshes drawn once more, a
    /// little fatter and inside out, in the character's outline colour.
    private GameObject[] MakeOutline(Entry e)
    {
        Material look = outlineWidth > 0f ? Resources.Load<Material>("StageOutline") : null;
        if (look == null) return new GameObject[0];
        var material = new Material(look);
        material.SetColor("_Color", e.outline * outlineBrightness);
        material.SetFloat("_Width", outlineWidth);

        var made = new System.Collections.Generic.List<GameObject>();
        foreach (MeshFilter filter in e.weapon.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null) continue;
            var go = new GameObject("Outline");
            go.transform.SetParent(filter.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var all = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < all.Length; i++) all[i] = material;
            r.sharedMaterials = all;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            made.Add(go);
        }
        return made.ToArray();
    }

    /// Falls face down and bounces where it lies; while it is still
    /// down the weapon lands on it and bounces off onto the ground. It
    /// shivers, gets up, and the weapon floats up to its side.
    private void DropBounce(Entry e, float t)
    {
        Pose rest = bodyRest[index];
        Pose gun = weaponRest[index];
        float fall = Mathf.Sqrt(2f * dropHeight / gravity);

        // Height above the ground, and how long since the last landing.
        float height = 0f, sinceHit = -1f, hit = 1f, landed = fall;
        if (t < fall) height = dropHeight - 0.5f * gravity * t * t;
        else
        {
            float left = t - fall;
            sinceHit = left;
            for (int i = 0; bounces != null && i < bounces.Length; i++)
            {
                float air = 2f * Mathf.Sqrt(2f * bounces[i] / gravity);
                landed += air;
                if (left < air)
                {
                    height = Mathf.Sqrt(2f * gravity * bounces[i]) * left - 0.5f * gravity * left * left;
                    break;
                }
                left -= air; sinceHit = left; hit *= 0.6f;
            }
        }

        // When things happen, counted from the start.
        float bonkAt = landed + lieTime;                    // the weapon lands on it
        if (fallSound && Passing(0f)) AudioManager.Play("IntroFall", 0.9f, 0f);
        if (Passing(fall)) AudioManager.Play("IntroThud", 1f, 0.04f);
        if (Passing(bonkAt)) AudioManager.Play("IntroBonk", 1f, 0f);
        float shiverAt = bonkAt + stunTime;                 // it starts to shiver
        float riseAt = shiverAt + shakeTime;                // it starts to get up
        float upAt = riseAt + riseTime;                     // it is standing
        float floatAt = upAt + weaponDelay;                 // the weapon starts to float up
        float settled = t - floatAt - weaponRiseTime;       // everything is in place

        // Face down until then; getting up it leans back a little too far,
        // with a small hop.
        float rising = Mathf.Clamp01((t - riseAt) / Mathf.Max(0.01f, riseTime));
        float tilt = 90f * (1f - EaseOutBack(rising));
        if (rising > 0f && rising < 1f) height += Mathf.Sin(rising * Mathf.PI) * 0.35f;
        if (t < fall) tilt += Mathf.Sin(t * 30f) * 6f;      // flailing on the way down

        // Shivering where it lies, a little into getting up as well.
        float shivering = t - shiverAt;
        float shiver = shivering > 0f && t < riseAt + riseTime * 0.3f
            ? Mathf.Sin(shivering * 40f) * shake * Mathf.Clamp01(shivering / 0.15f) : 0f;

        // Flattened again when the weapon lands on it.
        float bonk = t - bonkAt;
        if (bonk >= 0f && bonk < sinceHit) { sinceHit = bonk; hit = 1.2f; }

        // Lying: turned about the middle of the body, which rests half
        // its depth above the ground instead of half its height.
        float lying = Mathf.Clamp01(Mathf.Sin(tilt * Mathf.Deg2Rad));
        Vector3 squashed = Squash(tilt > 45f ? sinceHit : -1f, hit);    // flat against the ground
        Vector3 pressed = Squash(tilt > 45f ? -1f : sinceHit, hit);     // pushed down from above
        pressed.y *= Breath(settled);
        Quaternion turn = Quaternion.AngleAxis(shiver, Vector3.up) * rest.rotation * Quaternion.Euler(tilt, 0f, 0f);
        Vector3 scale = new Vector3(squashed.x * pressed.x, squashed.x * pressed.y, squashed.y * pressed.z);
        float middle = Mathf.Lerp(bodyHeight * 0.5f * pressed.y, bodyDepth * 0.5f * squashed.y, lying);
        if (e.body != null)
        {
            e.body.rotation = turn;
            e.body.localScale = Vector3.Scale(rest.scale, scale);
            // The Body's origin is at the feet; put the middle where it should be.
            e.body.position = rest.position + Vector3.up * (height + middle) - turn * Vector3.up * (bodyHeight * 0.5f * scale.y);
        }

        if (e.weapon == null) return;
        float wFall = Mathf.Sqrt(2f * dropHeight / gravity);
        float w = t - (bonkAt - wFall);                     // since the weapon came into sight
        if (w < 0f) { Hide(e.weapon); return; }
        e.weapon.localScale = gun.scale;

        // It lands on the back of the head: the body lies along the way
        // it faces, its back uppermost.
        Vector3 target = rest.position + Vector3.up * (bodyDepth + 0.1f) + rest.rotation * Vector3.forward * (bodyHeight * 0.25f);
        Vector3 ground = new Vector3(gun.position.x, rest.position.y + weaponGroundHeight, gun.position.z);
        Quaternion flat = gun.rotation * Quaternion.Euler(0f, 0f, 80f);
        if (bonk < 0f)
        {
            e.weapon.position = target + Vector3.up * (dropHeight - 0.5f * gravity * w * w);
            e.weapon.rotation = Quaternion.Euler(-400f * (wFall - w), 0f, 0f) * gun.rotation;
        }
        else if (bonk < weaponBounceTime)
        {
            // Off the head and down onto the ground beside the body.
            float u = bonk / Mathf.Max(0.01f, weaponBounceTime);
            e.weapon.position = Vector3.Lerp(target, ground, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * weaponBounceHeight;
            e.weapon.rotation = Quaternion.Euler(540f * (1f - u), 0f, 0f) * Quaternion.Slerp(gun.rotation, flat, u);
        }
        else if (bonk < weaponBounceTime + weaponHopTime)
        {
            // One more little hop where it fell.
            float u = (bonk - weaponBounceTime) / Mathf.Max(0.01f, weaponHopTime);
            e.weapon.position = ground + Vector3.up * Mathf.Sin(u * Mathf.PI) * weaponBounceHeight * 0.2f;
            e.weapon.rotation = flat;
        }
        else
        {
            // It lies there until the body is up, then floats to its side.
            float lift = EaseOutBack(Mathf.Clamp01((t - floatAt) / Mathf.Max(0.01f, weaponRiseTime)));
            e.weapon.position = Vector3.LerpUnclamped(ground, gun.position, lift) + Vector3.up * Float(settled);
            e.weapon.rotation = Quaternion.SlerpUnclamped(flat, gun.rotation, lift);
        }
    }

    /// The flamethrower bursts in whirling and spitting fire; the
    /// character hops in after it and wrestles it still.
    private void WeaponFirst(Entry e, float t)
    {
        Vector3 side = cameraPoint != null ? cameraPoint.right : Vector3.right;
        Vector3 into = cameraPoint != null ? cameraPoint.forward : Vector3.forward;
        Pose rest = bodyRest[index], gun = weaponRest[index];

        float arrive = followDelay + hopTime;                       // the character is there
        float held = Mathf.Clamp01((t - arrive) / Mathf.Max(0.01f, struggleTime));
        float wild = 1f - held * held * (3f - 2f * held);           // 1 = out of control, 0 = held still
        float calm = t - arrive - struggleTime;                     // time since it was brought under control

        // The weapon: in from the side, then whirling about over the
        // spot where the character will stand, until it is caught.
        if (e.weapon != null)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, weaponFlyTime));
            float entered = 1f - (1f - u) * (1f - u) * (1f - u);
            Vector3 middle = rest.position + Vector3.up * (bodyHeight * 0.5f + 0.9f);
            middle += into * Vector3.Dot(gun.position - middle, into);  // as near the camera as it ends up
            Vector3 loose = middle
                + side * (Mathf.PerlinNoise(t * 1.9f, 3.1f) - 0.5f) * 2f * wildRange.x
                + Vector3.up * (Mathf.PerlinNoise(7.7f, t * 2.3f) - 0.5f) * 2f * wildRange.y;
            float whirl = (t * wildSpin + Mathf.Sin(t * 9f) * 70f) * wild;
            e.weapon.position = Vector3.Lerp(gun.position, loose, wild) + side * sideDistance * (1f - entered) + Vector3.up * Float(calm);
            e.weapon.rotation = Quaternion.AngleAxis(whirl, into) * gun.rotation;
            e.weapon.localScale = gun.scale;
        }
        // The fire dies a little before the weapon is quite still.
        Burn(e, t < arrive + struggleTime * 0.65f);
        Loop("IntroFlame", ref flameSound, t < arrive + struggleTime * 0.65f, 0.8f);

        // The character: hops in, then shakes with the effort of holding it.
        float b = t - followDelay;
        if (b < 0f) { Hide(e.body); return; }
        float v = Mathf.Clamp01(b / Mathf.Max(0.01f, hopTime));
        float hop = Mathf.Abs(Mathf.Sin(v * Mathf.PI * Mathf.Max(1, hops))) * hopHeight * (1f - 0.5f * v);
        Vector3 offset = side * sideDistance * (1f - v) + Vector3.up * hop;
        if (t > arrive) offset += side * Mathf.Sin(t * 48f) * 0.07f * wild;
        // A squash at each landing; the last one is the biggest.
        float perHop = hopTime / Mathf.Max(1, hops);
        float sinceHit = b < perHop ? -1f : (b >= hopTime ? b - hopTime : b % perHop);
        Vector3 stretch = Squash(sinceHit, b >= hopTime ? 0.8f : 0.4f);
        stretch.y *= Breath(calm);
        Place(e.body, rest, offset, Quaternion.identity, stretch);
    }

    /// Down out of the air under its whirling sapling, a moment hanging, the last drop, and the sapling flies off.
    private void Copter(Entry e, float t)
    {
        Vector3 side = cameraPoint != null ? cameraPoint.right : Vector3.right;
        Vector3 into = cameraPoint != null ? cameraPoint.forward : Vector3.forward;
        Pose rest = bodyRest[index], gun = weaponRest[index];

        const float drop = 0.16f;
        float hangAt = copterDescend, dropAt = hangAt + copterPause, landAt = dropAt + drop;
        // The leaf is heard for as long as it whirls: down, away and round again.
        Loop("LeafCopter", ref copterSound, t < landAt + 0.25f + (copterReturns ? copterFly * 0.85f : copterFly * 0.5f), 0.4f);
        if (Passing(landAt)) AudioManager.Play("IntroThud", 0.5f, 0.04f);

        // How high the feet are.
        float height;
        if (t < hangAt)
        {
            float u = t / Mathf.Max(0.01f, copterDescend);
            height = Mathf.Lerp(copterHeight, copterHover, 1f - (1f - u) * (1f - u));   // slower and slower as it nears the ground
        }
        else if (t < dropAt) height = copterHover + Mathf.Sin((t - hangAt) * 7f) * 0.03f;
        else if (t < landAt) { float u = (t - dropAt) / drop; height = copterHover * (1f - u * u); }
        else height = 0f;

        // Hanging, it swings a little from side to side; none of that once it stands.
        float hung = t < dropAt ? 1f : 0f;
        Vector3 sway = side * Mathf.Sin(t * 2.3f) * 0.14f * hung;
        Quaternion swing = Quaternion.AngleAxis(Mathf.Sin(t * 2.3f + 0.6f) * 7f * hung, into);
        Vector3 stretch = t < landAt ? new Vector3(0.97f, 1.05f, 0.97f) : Squash(t - landAt, 1f);
        stretch.y *= Breath(t - landAt - 0.3f);
        Place(e.body, rest, Vector3.up * height + sway, swing, stretch);

        if (e.weapon == null) return;
        // The sapling: on its head, whirling, until a moment after it has landed.
        float leaveAt = landAt + 0.25f;
        Vector3 head = rest.position + Vector3.up * (height + bodyHeight + copterGap) + sway;
        float whirled = Mathf.Min(t, leaveAt) * copterSpin;
        if (t < leaveAt)
        {
            e.weapon.position = head;
            e.weapon.rotation = Quaternion.AngleAxis(whirled, Vector3.up) * gun.rotation;
            e.weapon.localScale = gun.scale;
            return;
        }

        float v = (t - leaveAt) / Mathf.Max(0.01f, copterFly);
        if (!copterReturns)
        {
            // Up and away out of the picture.
            if (v >= 1f) { Hide(e.weapon); return; }
            e.weapon.position = head + (Vector3.up * 3.5f - side * (sideDistance + 2f)) * (v * v);
            e.weapon.rotation = Quaternion.AngleAxis(whirled + (t - leaveAt) * copterSpin, Vector3.up) * gun.rotation;
            e.weapon.localScale = gun.scale;
            return;
        }
        if (v >= 1f)
        {
            float calm = t - leaveAt - copterFly;
            // Home again it still turns, slowly.
            e.weapon.position = gun.position + Vector3.up * Float(calm);
            e.weapon.rotation = Quaternion.AngleAxis(calm * copterRestSpin, Vector3.up) * gun.rotation;
            e.weapon.localScale = gun.scale;
            return;
        }
        // Off one side and up, round behind, and home from the other side to where it floats: a boomerang's curve.
        float k = v * v * (3f - 2f * v);
        Vector3 a = head, d = gun.position;
        Vector3 b = a + Vector3.up * 2.2f - side * (sideDistance * 0.9f) + into * 2f;
        Vector3 c = d + Vector3.up * 1.2f + side * (sideDistance * 0.9f) + into * 2f;
        float w = 1f - k;
        e.weapon.position = w * w * w * a + 3f * w * w * k * b + 3f * w * k * k * c + k * k * k * d;
        // Still whirling as it goes, winding down into how it rests.
        float turning = whirled + (t - leaveAt) * copterSpin * (1f - 0.5f * v);
        Quaternion spun = Quaternion.AngleAxis(turning, Vector3.up) * gun.rotation;
        e.weapon.rotation = Quaternion.Slerp(spun, gun.rotation, Mathf.Clamp01((v - 0.75f) / 0.25f));
        e.weapon.localScale = gun.scale;
    }

    /// Switches the weapon's fire on or off (made the first time it is needed).
    private void Burn(Entry e, bool on)
    {
        if (flames == null)
        {
            if (!on || flamePrefab == null || e.weapon == null) return;
            GameObject fx = Instantiate(flamePrefab, e.weapon);
            fx.transform.localPosition = flameOffset;
            fx.transform.localRotation = Quaternion.identity;
            fx.transform.localScale = Vector3.one * flameSize;
            flames = fx.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem p in flames)
            {
                // Left behind as the weapon whirls, and not slowed by a paused game.
                ParticleSystem.MainModule main = p.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.useUnscaledTime = true;
            }
            burning = !on;
        }
        if (burning == on) return;
        burning = on;
        foreach (ParticleSystem p in flames)
        {
            if (p == null) continue;
            if (on) p.Play(false); else p.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// 1 with a slow swell, starting gently once the character has arrived.
    private float Breath(float standing)
    {
        return standing > 0f ? 1f + Mathf.Sin(standing * 2.4f) * breathe * Mathf.Clamp01(standing) : 1f;
    }

    private float Float(float standing)
    {
        return standing > 0f ? Mathf.Sin(standing * 1.8f) * weaponFloat * Mathf.Clamp01(standing) : 0f;
    }

    /// Wide and flat just after a landing, back to normal a moment later.
    private Vector3 Squash(float sinceHit, float strength)
    {
        if (sinceHit < 0f) return Vector3.one;
        float s = squash * strength * Mathf.Clamp01(1f - sinceHit / 0.16f);
        return new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f);
    }

    private static float EaseOutBack(float u)
    {
        const float c = 1.70158f;
        float k = u - 1f;
        return 1f + (c + 1f) * k * k * k + c * k * k;
    }

    private void Place(Transform part, Pose rest, Vector3 offset, Quaternion turn, Vector3 stretch)
    {
        if (part == null) return;
        part.position = rest.position + offset;
        part.rotation = turn * rest.rotation;
        part.localScale = Vector3.Scale(rest.scale, stretch);
    }

    private static void Hide(Transform part)
    {
        if (part != null) part.localScale = Vector3.zero;
    }

    /// Eases the lamp (and its beam) to the current character's colour.
    private void Spot(float step)
    {
        if (spotlight == null || characters == null || index >= characters.Length) return;
        spotlight.color = Color.Lerp(spotlight.color, characters[index].light, Mathf.Clamp01(step));
        if (beam > 0f && beamMaterial == null) MakeBeam();
        if (beamMaterial != null) beamMaterial.SetColor("_Color", spotlight.color * beam);
    }

    /// The light hanging in the air under the lamp: a cone from the lamp
    /// to the floor, bright at the top and fading out on the way down.
    private void MakeBeam()
    {
        Material look = Resources.Load<Material>("StageBeam");
        if (look == null) { beam = 0f; return; }
        beamMaterial = new Material(look);

        Transform lamp = spotlight.transform;
        float floor = stage != null ? stage.transform.position.y : lamp.position.y - 8f;
        float length = (lamp.position.y - floor) / Mathf.Max(0.2f, Vector3.Dot(lamp.forward, Vector3.down));
        float wide = Mathf.Tan(spotlight.spotAngle * 0.5f * Mathf.Deg2Rad) * length;

        const int sides = 40;
        var points = new Vector3[sides * 2 + 2];
        var colors = new Color[points.Length];
        var triangles = new int[sides * 6];
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            var round = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            points[i * 2] = round * 0.15f;
            points[i * 2 + 1] = round * wide + Vector3.forward * length;
            colors[i * 2] = Color.white;
            colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
            if (i == sides) break;
            int t = i * 6, p = i * 2;
            triangles[t] = p; triangles[t + 1] = p + 1; triangles[t + 2] = p + 2;
            triangles[t + 3] = p + 2; triangles[t + 4] = p + 1; triangles[t + 5] = p + 3;
        }
        var mesh = new Mesh { name = "Beam" };
        mesh.vertices = points; mesh.colors = colors; mesh.triangles = triangles;
        mesh.RecalculateBounds();

        var go = new GameObject("Beam");
        go.transform.SetParent(lamp, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = beamMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ---- setting up ----------------------------------------------------

    /// Where every part stands in the scene is where it comes to rest.
    private void Remember()
    {
        if (bodyRest != null || characters == null) return;
        bodyRest = new Pose[characters.Length];
        weaponRest = new Pose[characters.Length];
        for (int i = 0; i < characters.Length; i++)
        {
            bodyRest[i] = PoseOf(characters[i].body);
            weaponRest[i] = PoseOf(characters[i].weapon);
        }
    }

    private static Pose PoseOf(Transform t)
    {
        var p = new Pose { rotation = Quaternion.identity, scale = Vector3.one };
        if (t != null) { p.position = t.position; p.rotation = t.rotation; p.scale = t.localScale; }
        return p;
    }

    /// The stage camera, the picture it films into and the image showing it.
    private void Film()
    {
        if (display == null || cameraPoint == null) return;

        if (image == null)
        {
            var go = new GameObject("StageImage", typeof(RectTransform));
            go.transform.SetParent(display, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
            // Laid over the menu so that fire shows as well as the models.
            var over = Resources.Load<Material>("StageImage");
            if (over != null && !sky && backdrop.a < 1f) image.material = over;
        }

        // As many pixels as the rectangle covers on this screen.
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        display.GetWorldCorners(corners);
        int width = Mathf.Clamp(Mathf.RoundToInt(corners[2].x - corners[0].x), 0, 4096);
        int height = Mathf.Clamp(Mathf.RoundToInt(corners[2].y - corners[0].y), 0, 4096);
        if (width < 16 || height < 16) { width = 1024; height = 768; }

        if (texture == null || texture.width != width || texture.height != height)
        {
            if (texture != null) { if (cam != null) cam.targetTexture = null; texture.Release(); Destroy(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            texture.antiAliasing = 4;
            texture.name = "CharacterStage";
        }

        if (cam == null)
        {
            var go = new GameObject("StageCamera");
            go.transform.SetParent(cameraPoint, false);
            cam = go.AddComponent<Camera>();
            cam.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 800f;
            cam.depth = -10f;

            if (frontLight > 0f)
            {
                var lightObject = new GameObject("StageLight");
                lightObject.transform.SetParent(cameraPoint, false);
                lightObject.transform.localRotation = Quaternion.Euler(20f, -25f, 0f);
                fill = lightObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.shadows = LightShadows.None;
            }
        }
        cam.backgroundColor = backdrop;
        cam.fieldOfView = fieldOfView;
        cam.targetTexture = texture;
        cam.enabled = true;
        if (fill != null) { fill.intensity = frontLight; fill.enabled = true; }
        image.texture = texture;
    }
}
