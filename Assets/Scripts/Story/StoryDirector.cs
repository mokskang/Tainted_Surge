using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Tells the story of the level it is in: the lines come from StoryScript
/// (by scene name), are shown by StoryUI, and are set off by what happens
/// in the level - it only watches the other systems, none of them knows
/// about it.
///
///   start of the level          intro   (Level 1 also gets the opening pages first)
///   first pollution boss        boss
///   the exit opens              exit
///   altars (Level 2)            altar_first, altar_last
///   sources (Level 3)           source_first, source_last
///   waves (Level 4)             wave_half, altar_open, ambush
///   Level 4's altar repaired    betrayal, hand - the guide's turn, then into the void
///   the hand (in the void)      void, hand_half, hand_dead - then the ending pages
///   the level is won            won
///
/// SystemsBootstrap makes one in every scene with a Player.
public class StoryDirector : MonoBehaviour
{
    public static StoryDirector Instance { get; private set; }

    /// The game's ending has played out (the level may now be won).
    public bool EndingDone { get; private set; }

    private static bool openingShown;      // once each time the game is started

    private StoryScript.Level story;
    private StoryUI ui;
    private GuideSpirit guide;

    /// The guide leaves the player's side and waits, floating, at 'point' (over the way out of a level).
    public void GuideWaitsAt(Vector3 point)
    {
        if (guide != null) guide.Place(point);
    }
    private Transform player;
    private PlayerMove playerMove;
    private PlayerHealth playerHealth;

    private bool started;
    private bool skipToVoid;
    private bool skipIntro;
    private bool handSeen;    // the hand boss has appeared in this scene
    private bool saidBoss, saidExit, saidWon, saidHalf, saidAltarOpen, saidAmbush, saidHandHalf, endingBegun;
    private int altarsSeen, sourcesSeen;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<StoryDirector>() != null) return;
        new GameObject("StoryDirector").AddComponent<StoryDirector>();
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // The ending is flying over this level: nothing to tell here.
        if (EndingSequence.Active)
        {
            EndingDone = true;
            return;
        }

        string scene = SceneManager.GetActiveScene().name;
        story = StoryScript.For(scene);

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerMove = p.GetComponent<PlayerMove>();
            playerHealth = p.GetComponent<PlayerHealth>();
        }

        if (story == null)
        {
            // A scene without a story (a test scene): nothing to play or wait for.
            EndingDone = true;
            return;
        }

        ui = StoryUI.Instance;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Testing (LevelSettings' Test Play Ending): straight to the ending.
        var settings = FindObjectOfType<LevelSettings>();
        if (settings != null && settings.testPlayEnding)
        {
            endingBegun = true;
            EndingSequence.Begin(player != null ? player.position : Vector3.zero, settings.testEndingThisLevelOnly ? scene : "");
            return;
        }
#endif

        // Testing (LevelSettings' Test Start In Void): straight to the hand - no guide, no lines on the way.
        var waves = WaveDirector.Instance;
        skipToVoid = waves != null && waves.StartInVoid;
        if (skipToVoid) saidHalf = saidAltarOpen = saidAmbush = true;
        skipIntro = waves != null && waves.StartAtAltar;   // testing: straight to the altar
        if (skipIntro) saidHalf = true;

        if (story.guide && player != null && !skipToVoid) guide = GuideSpirit.Create(player);
        StartCoroutine(Begin(scene));
    }

    private static bool toured;   // the guide's tour of the screen has been given (once each time the game is started)

    private IEnumerator Begin(string scene)
    {
        // The level opens on its title card (black from the first frame; not when a test starts part-way in).
        StageTitleCard card = skipToVoid || skipIntro ? null : StageTitleCard.Cover(scene);

        if (scene == "Stage1-City" && !openingShown)
        {
            openingShown = true;
            Time.timeScale = 0f;
            yield return ui.Pages(StoryScript.Opening, false);
            Time.timeScale = 1f;
        }

        if (card != null) yield return card.Run();
        // (nothing is said until the weapon's card, if one came up, has been clicked away: the level has not begun before that)
        while (WeaponIntroCard.Waiting) yield return null;
        // (nor before the talents have been chosen: their screen comes up as soon as the card is gone)
        yield return null;
        while (TalentPicker.Choosing) yield return null;

        yield return new WaitForSecondsRealtime(1.5f);
        if (skipToVoid && WaveDirector.Instance != null && WaveDirector.Instance.FellHand)
        {
            // Testing: straight to the scene after the fight.
            for (float t = 0f; t < 5f && (HandBoss.Instance == null || !HandBoss.Instance.InFight); t += Time.unscaledDeltaTime) yield return null;
            if (HandBoss.Instance != null)
            {
                // (seen here and now: the watch in Update only starts after this, when the hand is already gone)
                handSeen = true;
                HandBoss.Instance.Fell();
            }
            else Debug.LogWarning("Test Jim Defeated: no hand in the void to beat.");
        }
        else if (skipToVoid) Say("void");
        else if (!skipIntro)
        {
            ui.Say(story.intro);
            if (scene == "Stage1-City" && guide != null && !toured) { toured = true; StartCoroutine(Tour()); }
        }
        started = true;
    }

    /// The first level, the first time it is played after the game is started: as the guide says its first
    /// lines it drifts over to what each is about and waits there - by its own words (so the light beside the
    /// player is known for the one talking), the mission list, the pollution meters - then goes back to the
    /// player; and the first time the skill cards come up, it goes and waits over them for a moment.
    private IEnumerator Tour()
    {
        string[] intro = story.intro;
        GuideTour tour = null;
        for (int i = 0; i < intro.Length && i < 3; i++)
        {
            for (float t = 0f; t < 40f && ui.Line != intro[i]; t += Time.unscaledDeltaTime) yield return null;
            if (ui.Line != intro[i] || guide == null) break;
            yield return new WaitForSecondsRealtime(0.3f);

            RectTransform about = null;
            if (i == 0) about = ui.Bar;
            else if (i == 1) { var hud = FindObjectOfType<LevelHUD>(); about = hud != null ? hud.Tracker : null; }
            else { GameObject meters = GameObject.Find("PollutionPanel"); about = meters != null ? meters.transform as RectTransform : null; }
            if (about == null) continue;
            if (tour == null) tour = GuideTour.Begin(guide);
            if (tour != null) tour.Go(about);
        }
        // It stays by the last one until the guide has finished speaking.
        for (float t = 0f; t < 12f && ui.Talking; t += Time.unscaledDeltaTime) yield return null;
        if (tour != null) tour.End();

        var skills = FindObjectOfType<SkillUpgradeUI>(true);
        if (skills == null || skills.panel == null) yield break;
        while (skills != null && !skills.panel.activeInHierarchy) yield return null;
        if (skills == null || guide == null) yield break;
        yield return new WaitForSecondsRealtime(0.7f);   // (the cards have come in)
        if (!skills.panel.activeInHierarchy || guide == null) yield break;
        var cards = new System.Collections.Generic.List<RectTransform>();
        foreach (UnityEngine.UI.Button card in skills.cardButtons)
            if (card != null) cards.Add(card.transform as RectTransform);
        tour = GuideTour.Begin(guide);
        if (tour == null) yield break;
        if (tour.Go(cards.ToArray()))
            for (float t = 0f; t < 3.5f && skills != null && skills.panel.activeInHierarchy; t += Time.unscaledDeltaTime) yield return null;
        if (tour != null) tour.End();
    }

    private void Say(string key)
    {
        string[] lines;
        if (story != null && story.events.TryGetValue(key, out lines)) ui.Say(lines);
    }

    private void Update()
    {
        if (!started || endingBegun) return;

        var level = LevelManager.Instance;
        var pollution = PollutionManager.Instance;

        if (!saidBoss && pollution != null && pollution.BossActive) { saidBoss = true; Say("boss"); }
        if (!saidExit && level != null && level.FinaleStarted && level.Exit != null) { saidExit = true; Say("exit"); }

        // Altars (Level 2; Level 4's single altar has its own ending).
        if (WaveDirector.Instance == null && Altar.All.Count > 0 && Altar.RepairedCount != altarsSeen)
        {
            altarsSeen = Altar.RepairedCount;
            if (altarsSeen == 1) Say("altar_first");
            if (altarsSeen == Altar.All.Count) Say("altar_last");
        }

        // Sources (Level 3).
        if (PollutionSource.Total > 0 && PollutionSource.Purified != sourcesSeen)
        {
            sourcesSeen = PollutionSource.Purified;
            if (sourcesSeen == 1) Say("source_first");
            if (sourcesSeen == PollutionSource.Total) Say("source_last");
        }

        // Waves (Level 4).
        var waves = WaveDirector.Instance;
        if (waves != null)
        {
            if (!saidHalf && waves.Wave > waves.totalWaves / 2) { saidHalf = true; Say("wave_half"); }
            if (!saidAltarOpen && waves.AltarOpen) { saidAltarOpen = true; Say("altar_open"); }
            if (!saidAmbush && waves.AmbushSprung) { saidAmbush = true; Say("ambush"); }
        }

        // The hand. (Its 'Defeated' is only trusted once it has been seen
        // here: the flag outlives the scene of an earlier run.)
        if (HandBoss.Instance != null)
        {
            handSeen = true;
            if (!saidHandHalf && HandBoss.Instance.HpRatio <= HandBoss.Instance.rageBelow) { saidHandHalf = true; Say("hand_half"); }
        }
        if (handSeen && HandBoss.Defeated)
        {
            endingBegun = true;
            StartCoroutine(FinalEnding());
            return;
        }

        if (!saidWon && level != null && level.State == LevelState.Won) { saidWon = true; Say("won"); }
    }

    // ---------- Level 4: the guide's turn ----------

    /// Level 4's altar has just been activated: the guide takes its power,
    /// the world goes dark, and in the void (VoidScene, waiting switched
    /// off in this scene) it becomes the hand, which is fought there.
    /// False when this scene has no void (the caller then ends the level
    /// its usual way); otherwise 'done' is called once the hand stands.
    /// One of the story's own scenes is playing (the guide's turn, or the hand's fall and the ending after it).
    public bool InCutscene { get { return endingBegun; } }

    public bool PlaySourceEnding(Altar altar, System.Action done)
    {
        if (story == null || endingBegun) return false;
        VoidScene theVoid = FindObjectOfType<VoidScene>(true);
        if (theVoid == null) return false;

        endingBegun = true;
        StartCoroutine(SourceEnding(altar, theVoid, done));
        return true;
    }

    /// 1. Over the altar the guide drinks its power: motes stream out of
    ///    the altar into it, it swells and turns the hand's colour, the
    ///    altar's light goes out. Seen from low behind the player, looking
    ///    up: their back, the cave, and none of the ground.
    /// 2. The world goes dark: everything is taken to the void, where for
    ///    now there is nothing at all - only the player and the guide.
    /// 3. There, with nothing in the way, it becomes the hand, takes the
    ///    player in its grip - and the dark closes. When it lifts, the
    ///    floor of static is on and the fight begins.
    private IEnumerator SourceEnding(Altar altar, VoidScene theVoid, System.Action done)
    {
        // The player can only watch.
        if (playerMove != null) playerMove.held = true;
        if (playerHealth != null) playerHealth.GrantInvincibility(180f);
        ui.Hush();
        // Their weapons and skills stop for the whole scene (handed back when the fight begins).
        var silenced = EndingSequence.SilencePlayer();
        // ... and the game's screens are put away until then.
        var screens = HideHud();

        // Its own music from here to the fight (the level's fades out under it).
        AudioManager.PlayMusic("JimAbsorb");

        yield return new WaitForSecondsRealtime(1.2f);

        // ---- 1. the altar's power ----
        Vector3 altarAt = altar != null ? altar.transform.position : (player != null ? player.position : Vector3.zero);
        var shrine = altar != null ? altar.GetComponent<AltarShrine>() : null;
        Vector3 heart = shrine != null && shrine.Ready ? shrine.ball.position : altarAt + Vector3.up * 8f;

        // The view: low behind the player, tilted up at the altar - so low and so tilted that the ground is out of the picture.
        Camera cam = Camera.main;
        CameraFollow follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
        Vector3 feet = player != null ? player.position : altarAt;
        if (player != null) feet.y = PlayerMove.FeetY(player);
        Vector3 ahead = altarAt - feet;
        ahead.y = 0f;
        float far = ahead.magnitude;
        ahead = far > 0.5f ? ahead / far : Vector3.forward;

        float tall = 2f;
        if (player != null)
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (!(r is ParticleSystemRenderer)) tall = Mathf.Max(tall, r.bounds.max.y - feet.y);
        tall = Mathf.Min(tall, 6f);

        float fov = cam != null ? cam.fieldOfView : 60f;
        float back = Mathf.Max(5f, tall * 2.6f);
        float eye = feet.y + tall * 0.55f;
        float highest = fov - 2f - 12f;                 // the guide stays this far (degrees) inside the picture's top edge
        // Over the altar - but no higher than the view can take in; if that would push it down into the altar, the view backs off instead.
        float hoverY = heart.y + 3.5f;
        float allowed = eye + (far + back) * Mathf.Tan(highest * Mathf.Deg2Rad);
        if (hoverY > allowed)
        {
            float need = (hoverY - eye) / Mathf.Tan(highest * Mathf.Deg2Rad) - far;
            back = Mathf.Clamp(need, back, 22f);
            hoverY = Mathf.Min(hoverY, eye + (far + back) * Mathf.Tan(highest * Mathf.Deg2Rad));
        }
        Vector3 hover = new Vector3(altarAt.x, hoverY, altarAt.z);
        Vector3 viewAt = feet - ahead * back + Vector3.up * (eye - feet.y);
        // Its bottom edge points 2 degrees below level: the player's back from about the waist up, no ground.
        Quaternion viewTurn = Quaternion.LookRotation(Quaternion.AngleAxis(-(fov * 0.5f - 2f), Vector3.Cross(Vector3.up, ahead)) * ahead, Vector3.up);

        Color own = guide != null ? guide.glow : new Color(0.55f, 0.95f, 1f);
        Color taken = HandBoss.EnergyColor;
        if (guide != null) guide.FlyTo(hover, 12f);

        // The camera glides there.
        if (cam != null)
        {
            if (follow != null) follow.enabled = false;
            Vector3 fromAt = cam.transform.position;
            Quaternion fromTurn = cam.transform.rotation;
            const float glide = 1.6f;
            for (float t = 0f; t < glide; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / glide);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(fromAt, viewAt, k), Quaternion.Slerp(fromTurn, viewTurn, k));
                yield return null;
            }
            cam.transform.SetPositionAndRotation(viewAt, viewTurn);
        }
        if (guide != null)
            for (float t = 0f; t < 3f && Vector3.Distance(guide.transform.position, hover) > 0.3f; t += Time.unscaledDeltaTime) yield return null;

        PowerStream stream = null;
        if (guide != null)
        {
            // The altar's own green, deeper, and kept most of the way: it only turns the hand's colour as it is swallowed.
            stream = PowerStream.Create(heart, guide.transform, new Color(0.15f, 1f, 0.3f), taken);
            AudioManager.Play("EnergyWave", 0.6f, 0.03f);
        }

        Say("betrayal");
        float grown = 1f;
        while (ui.Talking || grown < 3.9f)
        {
            grown = Mathf.MoveTowards(grown, 4f, Time.unscaledDeltaTime * 0.35f);
            float k = Mathf.InverseLerp(1f, 4f, grown);
            if (guide != null)
            {
                guide.Swell(grown);
                guide.Tint(Color.Lerp(own, taken, k));
            }
            if (shrine != null) shrine.Drain(k);
            // The cave trembles harder as it fills (the view is held by hand here, so it is shaken by hand too).
            if (cam != null)
            {
                float jolt = 0.02f + 0.1f * k;
                cam.transform.position = viewAt + cam.transform.right * Random.Range(-jolt, jolt) + cam.transform.up * Random.Range(-jolt, jolt);
            }
            yield return null;
        }
        if (stream != null) stream.Stop();
        if (shrine != null) shrine.Drain(1f);
        yield return new WaitForSecondsRealtime(0.6f);

        // ---- 2. into the dark ----
        const float dusk = 1.1f;
        for (float t = 0f; t < dusk; t += Time.unscaledDeltaTime)
        {
            ui.SetFade(Color.black, t / dusk);
            if (cam != null) cam.transform.position = viewAt + cam.transform.right * Random.Range(-0.25f, 0.25f) + cam.transform.up * Random.Range(-0.25f, 0.25f);
            yield return null;
        }
        ui.SetFade(Color.black, 1f);

        // The hand that is fought waits (switched off) in the void: it must not begin before all this is over.
        HandBoss boss = FindObjectOfType<HandBoss>(true);
        if (boss != null) boss.gameObject.SetActive(false);
        theVoid.Enter(player, false);   // (the scene's music carries on; the fight's comes when it begins)
        theVoid.ShowFloor(false);
        CameraFollow.Release();

        Vector3 ground = player != null ? player.position : Vector3.zero;
        if (player != null) ground.y = PlayerMove.FeetY(player);
        Vector3 toward = Vector3.forward;                       // up the screen from the player
        Vector3 floatAt = ground + toward * 10f + Vector3.up * 6f;   // (the view below is laid out round these two numbers)
        if (guide != null) guide.Place(floatAt);

        // Nothing shows in the dark but the player's own body and the guide: whatever a skill left
        // round the player (shards, a shield, drones, clouds) is hidden until the fight.
        var hidden = HideAllButPlayer();
        screens.AddRange(HideHud());   // (anything that came up since)

        // From behind the player, as in the cave - but here there is no ground to keep out of the picture: the view
        // dips until the player's feet are in it, a little black under them. The guide, at its biggest (just before
        // it bursts), must stay inside the top edge: where both do not fit, the view stands further back.
        const float guideAhead = 10f, guideUp = 6f;   // (where the guide floats: see floatAt)
        float eyeUp = eye - feet.y, under = tall * 0.12f;
        float darkBack = back, dip = 2f;
        for (int i = 0; i < 12; i++)
        {
            float need = Mathf.Atan2(eyeUp + under, darkBack) * Mathf.Rad2Deg;
            float most = fov - 3f - Mathf.Atan2(guideUp + 3f - eyeUp, guideAhead + darkBack) * Mathf.Rad2Deg;
            dip = Mathf.Max(2f, Mathf.Min(need, most));
            if (need <= most) break;
            darkBack += back * 0.15f;
        }
        Vector3 darkAt = ground - toward * darkBack + Vector3.up * eyeUp;
        Quaternion darkTurn = Quaternion.LookRotation(Quaternion.AngleAxis(-(fov * 0.5f - dip), Vector3.Cross(Vector3.up, toward)) * toward, Vector3.up);
        if (cam != null) cam.transform.SetPositionAndRotation(darkAt, darkTurn);
        yield return new WaitForSecondsRealtime(0.8f);
        yield return ui.Fade(Color.black, 1f, 0f, 1.4f);

        Say("hand");
        while (ui.Talking)
        {
            if (guide != null) guide.Swell(4f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f));
            yield return null;
        }

        // ---- 3. the hand ----
        // It strains, bigger and wilder...
        const float strain = 1.8f;
        for (float t = 0f; t < strain; t += Time.unscaledDeltaTime)
        {
            float k = t / strain;
            if (guide != null)
            {
                guide.Swell(Mathf.Lerp(4f, 9f, k * k) + Random.Range(-0.4f, 0.4f) * k);
                guide.Place(floatAt + Random.insideUnitSphere * (0.5f * k));
            }
            if (cam != null)
            {
                float jolt = 0.03f + 0.22f * k;
                cam.transform.position = darkAt + cam.transform.right * Random.Range(-jolt, jolt) + cam.transform.up * Random.Range(-jolt, jolt);
            }
            yield return null;
        }

        // ... and bursts: in the white, the hand stands over the player.
        yield return ui.Fade(Color.white, 0f, 1f, 0.2f);
        AudioManager.Play("NuclearExplode", 0.7f, 0.02f);
        if (guide != null) { guide.Vanish(); guide = null; }

        // The hand is big: from here on the view stands further back (the white hides the step).
        darkAt = ground - toward * (back * 2.6f) + Vector3.up * (eye - feet.y + 0.6f);
        // ... and dips, from there, as far as the player's feet (less, below, if the hand's top would leave the picture).
        float handDip = Mathf.Max(2f, Mathf.Atan2(eyeUp + 0.6f + under, back * 2.6f) * Mathf.Rad2Deg);
        System.Func<float, Quaternion> dipped = by =>
            Quaternion.LookRotation(Quaternion.AngleAxis(-(fov * 0.5f - by), Vector3.Cross(Vector3.up, toward)) * toward, Vector3.up);
        if (cam != null) cam.transform.SetPositionAndRotation(darkAt, dipped(handDip));

        EndingHand hand = FindObjectOfType<EndingHand>(true);
        float restY = player != null ? player.position.y : 0f;
        if (hand != null)
        {
            Transform h = hand.transform;
            Vector3 full = h.localScale;
            h.rotation = Quaternion.LookRotation(-toward, Vector3.up) * Quaternion.Euler(0f, hand.faceYaw, 0f);
            h.position = ground + toward * hand.distance;
            hand.gameObject.SetActive(true);

            // Exactly as far off as the grab reaches, so the fingers close on the player.
            var animator = hand.GetComponentInChildren<Animator>();
            Transform wrist = HandRig.Find(h, HandRig.WristBone);
            Transform knuckle = HandRig.Find(h, HandRig.KnuckleBone);
            // (measured on the model: where its palm is when the fingers close - sideways as well as in front)
            Vector3 palmFromRoot;
            if (HandRig.PalmOffsetAt(animator, h, wrist, knuckle, "Hand_Grab", hand.grabCloseAt, out palmFromRoot))
            {
                // Sideways and in front: the palm over the spot the player stands on. Up and down: the palm at the
                // player's middle, however short they are - the hand's root sinks below the (unseen) ground for that.
                Vector3 flat = palmFromRoot;
                flat.y = 0f;
                Vector3 at = ground - flat + toward * hand.grabForward + Vector3.Cross(Vector3.up, toward) * hand.grabRight;
                at.y = ground.y + tall * 0.5f - palmFromRoot.y - hand.grabDown;
                h.position = at;
            }
            else
            {
                float reach = HandRig.ReachAt(animator, h, wrist, knuckle, "Hand_Grab", hand.grabCloseAt, -toward, hand.distance);
                h.position = ground + toward * reach + Vector3.Cross(Vector3.up, toward) * hand.grabRight;
            }

            // The whole hand stays in the picture: the view dips no further than its top allows (still under the white).
            float handTop = float.MinValue;
            foreach (Renderer r in hand.GetComponentsInChildren<Renderer>())
                if (!(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) handTop = Mathf.Max(handTop, r.bounds.max.y);
            if (cam != null && handTop > darkAt.y)
            {
                float most = fov - 2f - Mathf.Atan2(handTop - darkAt.y, back * 2.6f) * Mathf.Rad2Deg;
                cam.transform.rotation = dipped(Mathf.Max(2f, Mathf.Min(handDip, most)));
            }

            // It swells out of the burst, a little past its size and back.
            StartCoroutine(ui.Fade(Color.white, 1f, 0f, 0.9f));
            const float swell = 0.7f;
            for (float t = 0f; t < swell; t += Time.unscaledDeltaTime)
            {
                float k = t / swell;
                h.localScale = full * (k < 0.7f ? Mathf.SmoothStep(0.15f, 1.12f, k / 0.7f) : Mathf.SmoothStep(1.12f, 1f, (k - 0.7f) / 0.3f));
                if (cam != null)
                {
                    float jolt = 0.35f * (1f - k);
                    cam.transform.position = darkAt + cam.transform.right * Random.Range(-jolt, jolt) + cam.transform.up * Random.Range(-jolt, jolt);
                }
                yield return null;
            }
            h.localScale = full;
            if (cam != null) cam.transform.position = darkAt;
            yield return new WaitForSecondsRealtime(1.1f);

            // It closes on the player, and everything goes dark.
            if (animator != null) animator.SetTrigger("Grab");
            yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, hand.grabCloseAt));

            const float held = 1.1f, darkFrom = 0.45f;
            for (float t = 0f; t < held; t += Time.unscaledDeltaTime)
            {
                if (cam != null)
                {
                    float jolt = hand.grabShake * 0.4f * Mathf.Clamp01(1f - t / Mathf.Max(0.1f, hand.grabShakeSeconds));
                    cam.transform.position = darkAt + cam.transform.right * Random.Range(-jolt, jolt) + cam.transform.up * Random.Range(-jolt, jolt);
                }
                Vector3 palm;
                if (player != null && HandRig.Palm(wrist, knuckle, out palm))
                {
                    palm.y = Mathf.Max(restY, palm.y - 0.5f);
                    PlayerMove.Teleport(player, palm);
                }
                if (t >= darkFrom) ui.SetFade(Color.black, Mathf.Clamp01((t - darkFrom) / (held - darkFrom)));
                yield return null;
            }
            ui.SetFade(Color.black, 1f);
            yield return new WaitForSecondsRealtime(0.6f);
            hand.gameObject.SetActive(false);
        }
        else
        {
            // No hand to do the grabbing in this scene: straight from the burst to the dark.
            yield return ui.Fade(Color.black, 0f, 1f, 0.5f);
        }

        // The usual view from above comes back for the fight.
        if (follow != null) follow.enabled = true;
        CameraFollow.Release();
        // In the dark: the player back on their feet, the floor of static on, the hand that is fought in its place.
        if (player != null) PlayerMove.Teleport(player, new Vector3(ground.x, restY, ground.z));
        theVoid.ShowFloor(true);
        AudioManager.PlayMusic("FinalBoss");
        foreach (Renderer r in hidden)
            if (r != null) r.enabled = true;
        foreach (MonoBehaviour part in silenced)
            if (part != null) part.enabled = true;
        foreach (Canvas screen in screens)
            if (screen != null) screen.enabled = true;
        if (boss != null) boss.gameObject.SetActive(true);
        if (playerMove != null) playerMove.held = false;
        if (playerHealth != null)
        {
            playerHealth.EndInvincibility();
            playerHealth.Heal(playerHealth.maxHp);   // the fight is begun on full health
        }
        if (done != null) done();
        yield return new WaitForSecondsRealtime(0.4f);
        yield return ui.Fade(Color.black, 1f, 0f, 1.2f);
        Say("void");

        endingBegun = false;   // back to watching: the hand's lines and its fall
    }

    // ---------- the end ----------

    /// The game's own screens (meters, missions, health, damage numbers...) off for a story scene: every
    /// canvas but the story's (its subtitles and fades). Returns what it switched off, to be switched on again.
    private System.Collections.Generic.List<Canvas> HideHud()
    {
        var off = new System.Collections.Generic.List<Canvas>();
        Canvas own = ui != null ? ui.GetComponentInChildren<Canvas>(true) : null;
        foreach (Canvas c in FindObjectsOfType<Canvas>())
        {
            if (c == null || !c.enabled || c == own || (own != null && c.transform.IsChildOf(own.transform))) continue;
            if (c.renderMode == RenderMode.WorldSpace) continue;   // things standing in the world, not screens
            c.enabled = false;
            off.Add(c);
        }
        return off;
    }

    /// Switches off everything that is drawn except the player's own body (and what it carries) and
    /// the guide - for a scene in the dark, where whatever a skill left round the player would show.
    /// Returns what it switched off, to be switched on again.
    private System.Collections.Generic.List<Renderer> HideAllButPlayer()
    {
        var hidden = new System.Collections.Generic.List<Renderer>();
        var character = player != null ? player.GetComponent<PlayerCharacter>() : null;
        Transform body = character != null && character.Current != null ? character.Current.model : null;
        foreach (Renderer r in FindObjectsOfType<Renderer>())
        {
            if (r == null || !r.enabled) continue;
            Transform tr = r.transform;
            if (guide != null && tr.IsChildOf(guide.transform)) continue;
            if (body != null ? tr.IsChildOf(body) : (player != null && tr.IsChildOf(player) && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer))) continue;
            if (body != null && character.Current.shown != null)
            {
                bool theirs = false;
                foreach (GameObject part in character.Current.shown)
                    if (part != null && tr.IsChildOf(part.transform)) theirs = true;
                if (theirs) continue;
            }
            r.enabled = false;
            hidden.Add(r);
        }
        return hidden;
    }

    /// The hand is beaten.
    /// 1. A slow moment; the floor of static flickers out, and in the
    ///    dark the hand shudders, sinks and shrinks.
    /// 2. In a flash it is the little spirit again - small, dim, grey.
    ///    Seen from low behind the player.
    /// 3. Its last words, one at a time, each waiting for the player's
    ///    key; with each, a wisp of what it took leaves it and it fades.
    /// 4. It gathers the last of its own power, rises, and lets it go:
    ///    the burst that washes over the world (EndingSequence).
    /// The player's model turns, over 'seconds' (of real time: the scene may be running slow), to face 'point'.
    private IEnumerator TurnPlayerTo(Vector3 point, float seconds)
    {
        Transform model = playerMove != null ? playerMove.model : null;
        if (model == null) yield break;
        Vector3 way = point - model.position;
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f) yield break;
        Quaternion from = model.rotation, to = Quaternion.LookRotation(way.normalized, Vector3.up);
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            if (model == null) yield break;
            model.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        if (model != null) model.rotation = to;
    }

    private IEnumerator FinalEnding()
    {
        if (playerHealth != null) playerHealth.GrantInvincibility(600f);
        if (playerMove != null) playerMove.held = true;

        // Nothing else is left to fight.
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.HaltSpawning();
        foreach (var go in EnemyChase.Tagged()) Destroy(go);
        EndingSequence.SilencePlayer();   // nothing fires from here on
        HideHud();   // the game's screens are done with: nothing but the scene from here
        // No experience from here on either: a level-up card would freeze the game over the scene.
        foreach (ExpGem gem in FindObjectsOfType<ExpGem>()) Destroy(gem.gameObject);
        ui.Hush();

        Vector3 fell = HandBoss.LastPosition;
        // The player turns to watch it go, whichever way they were running when it fell.
        StartCoroutine(TurnPlayerTo(fell, 0.45f));
        VoidScene theVoid = FindObjectOfType<VoidScene>();
        Camera cam = Camera.main;
        CameraFollow follow = cam != null ? cam.GetComponent<CameraFollow>() : null;

        // ---- 1. it falls ----
        // The body that falls: the same model, waiting switched off in the scene (the one that was fought is gone).
        EndingHand husk = FindObjectOfType<EndingHand>(true);
        Vector3 huskSize = Vector3.one;
        if (husk != null)
        {
            huskSize = husk.transform.localScale;
            husk.transform.SetPositionAndRotation(fell, HandBoss.LastRotation);
            husk.gameObject.SetActive(true);
        }
        // In the dark only the player and the falling hand show (whatever skills left about is hidden; the husk is switched back on).
        HideAllButPlayer();
        if (husk != null)
            foreach (Renderer r in husk.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        CameraFollow.Shake(0.8f, 0.9f);
        Time.timeScale = 0.3f;
        // First it only shakes where it is, harder and harder: something in it is giving way.
        const float shake = 2.2f;
        float flick = 0f;
        for (float t = 0f; t < shake; t += Time.unscaledDeltaTime)
        {
            float k = t / shake;
            if (t > 0.9f) Time.timeScale = 1f;
            if (husk != null)
            {
                float shudder = Mathf.Lerp(0.15f, 0.7f, k);
                husk.transform.position = fell + new Vector3(Random.Range(-shudder, shudder), Random.Range(-shudder, shudder) * 0.3f, Random.Range(-shudder, shudder));
            }
            yield return null;
        }
        Time.timeScale = 1f;
        CameraFollow.Shake(0.5f, 0.6f);

        // Then it goes down, slowly, growing small - still trembling, less and less.
        const float fall = 4.2f;
        bool sung = false;
        for (float t = 0f; t < fall; t += Time.unscaledDeltaTime)
        {
            float k = t / fall;
            // The static stutters, more off than on, and is gone by half-way.
            flick -= Time.unscaledDeltaTime;
            if (theVoid != null && flick <= 0f)
            {
                flick = Random.Range(0.04f, 0.14f);
                theVoid.ShowFloor(k < 0.5f && Random.value > 0.35f + k);
            }
            if (husk != null)
            {
                Transform h = husk.transform;
                float shudder = 0.6f * (1f - k);
                float eased = k * k * (3f - 2f * k);
                h.position = fell + new Vector3(Random.Range(-shudder, shudder), -6f * eased, Random.Range(-shudder, shudder));
                h.localScale = huskSize * Mathf.Lerp(1f, 0.3f, eased);
            }
            // Its last words' music comes in only as the light is about to take everything.
            if (!sung && k > 0.85f) { sung = true; AudioManager.PlayMusic("JimDefeated"); }
            yield return null;
        }
        if (!sung) AudioManager.PlayMusic("JimDefeated");
        if (theVoid != null) theVoid.ShowFloor(false);

        // ---- 2. the spirit again ----
        yield return ui.Fade(Color.white, 0f, 1f, 0.7f);
        yield return new WaitForSecondsRealtime(1.3f);   // the white stays a while
        // The ending's first level starts loading now, behind the last words, so nothing waits for it later.
        EndingSequence.Warm();
        HideHud();   // (the hand's "has fallen" and the like, come up since)
        if (husk != null)
        {
            husk.gameObject.SetActive(false);
            husk.transform.localScale = huskSize;
        }

        Vector3 ground = fell;
        if (player != null) ground.y = PlayerMove.FeetY(player);
        Vector3 restAt = ground + Vector3.up * 2f;

        // The player a few steps from it, facing it (moved there behind the white if they stood too near or too far).
        Vector3 feet = player != null ? player.position : ground - Vector3.forward * 11f;
        if (player != null) feet.y = ground.y;
        Vector3 ahead = ground - feet;
        ahead.y = 0f;
        float apart = ahead.magnitude;
        ahead = apart > 0.5f ? ahead / apart : Vector3.forward;
        if (player != null && (apart < 14f || apart > 19f))
        {
            apart = 16f;
            feet = ground - ahead * apart;
            PlayerMove.Teleport(player, new Vector3(feet.x, player.position.y, feet.z));
        }

        Color faded = new Color(0.62f, 0.55f, 0.72f);
        Color alive = new Color(0.4f, 1f, 0.55f);
        if (player != null)
        {
            guide = GuideSpirit.Create(player);
            guide.Place(restAt);
            guide.Tint(faded);
            guide.Swell(2.4f);
        }

        // The view: low behind the player, on the little light.
        float tall = 2f;
        if (player != null)
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) tall = Mathf.Max(tall, r.bounds.max.y - ground.y);
        tall = Mathf.Min(tall, 6f);
        // Over the player's shoulder and well back: the player small at one side, the little light and the dark beyond it.
        float back = Mathf.Max(9f, tall * 5f);
        Vector3 side = Vector3.Cross(Vector3.up, ahead);
        Vector3 viewAt = feet - ahead * back + side * (back * 0.3f) + Vector3.up * (tall * 1.1f + 1f);
        if (cam != null)
        {
            if (follow != null) follow.enabled = false;
            CameraFollow.Release();
            cam.transform.SetPositionAndRotation(viewAt, Quaternion.LookRotation(restAt + Vector3.up * (tall * 0.35f) - viewAt, Vector3.up));
        }
        yield return new WaitForSecondsRealtime(0.3f);
        yield return ui.Fade(Color.white, 1f, 0f, 1.2f);
        yield return new WaitForSecondsRealtime(0.8f);

        // ---- 3. its last words ----
        // Somewhere far overhead for the wisps to leave to.
        var sky = new GameObject("WispsLeaveTo").transform;
        sky.position = restAt + Vector3.up * 40f;

        string[] lines;
        if (story == null || !story.events.TryGetValue("hand_dead", out lines)) lines = new string[0];
        ui.WaitForKey = true;
        float size = 2.4f;
        for (int i = 0; i < lines.Length; i++)
        {
            ui.Say(lines[i]);
            yield return null;
            while (ui.Talking)
            {
                if (guide != null) guide.Swell(size * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 3f)));
                yield return null;
            }
            // With each thing said, some of what it took goes back up - and there is less of it.
            if (i < lines.Length - 1 && guide != null)
            {
                PowerStream wisp = PowerStream.Create(restAt, sky, alive, alive);
                wisp.spread = 0.5f;
                wisp.perSecond = 30f;
                float smaller = Mathf.Max(1.7f, size - 0.15f);   // a little less of it each time, never small
                for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
                {
                    guide.Swell(Mathf.Lerp(size, smaller, t / 1.1f));
                    yield return null;
                }
                size = smaller;
                wisp.Stop();
            }
        }
        ui.WaitForKey = false;

        // ---- 4. the last of its power ----
        Vector3 burstAt = restAt;
        if (guide != null)
        {
            AudioManager.Play("EnergyWave", 0.7f, 0.03f);
            const float gather = 2.4f;
            for (float t = 0f; t < gather; t += Time.unscaledDeltaTime)
            {
                float k = t / gather;
                // It turns from grey to the green of what it gives, swells and lifts off the ground.
                guide.Tint(Color.Lerp(faded, alive, Mathf.SmoothStep(0f, 1f, k)));
                guide.Swell(Mathf.Lerp(size, 5.5f, k * k));
                burstAt = restAt + Vector3.up * (4f * Mathf.SmoothStep(0f, 1f, k));
                guide.Place(burstAt + Random.insideUnitSphere * (0.15f * k));
                if (cam != null) cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(restAt, burstAt, 0.7f) + Vector3.up * (tall * 0.35f) - viewAt, Vector3.up);
                yield return null;
            }
            guide.Vanish();
            guide = null;
        }
        Destroy(sky.gameObject);

        // What it lets go washes over the world: the ending (EndingSequence) takes over from here -
        // the burst, the flight over every level, the credits - and leaves for the main menu by itself.
        // All of it at once: motes thrown out everywhere, and wave after wave along the ground.
        PowerStream.Burst(burstAt, alive, new Color(0.8f, 1f, 0.85f));
        burstAt.y = ground.y;
        StartCoroutine(BurstWaves(burstAt, cam, viewAt));
        EndingSequence.Begin(burstAt);
    }

    /// Rings of light racing out from the burst one after another (beside the ending's own, slower one),
    /// and the view shaken by them.
    private IEnumerator BurstWaves(Vector3 at, Camera cam, Vector3 viewAt)
    {
        const int rings = 4;
        const float every = 0.3f, life = 2.2f, reach = 130f;
        var waves = new EnergyWave[rings];
        var born = new float[rings];
        float clock = 0f;
        int made = 0;
        while (clock < every * rings + life)
        {
            clock += Time.unscaledDeltaTime;
            if (made < rings && clock >= made * every)
            {
                waves[made] = EnergyWave.Create(at + Vector3.up * 0.15f);
                waves[made].trail = 12f;
                waves[made].height = 9f;
                waves[made].motesPerSecond = 90f;
                born[made] = clock;
                made++;
            }
            for (int i = 0; i < made; i++)
            {
                if (waves[i] == null) continue;
                float k = (clock - born[i]) / life;
                if (k >= 1f) { Destroy(waves[i].gameObject); waves[i] = null; continue; }
                waves[i].radius = Mathf.Lerp(0.5f, reach, 1f - (1f - k) * (1f - k));   // fast at first, easing out
            }
            if (cam != null)
            {
                float jolt = 0.6f * Mathf.Clamp01(1f - clock / 1.6f);
                cam.transform.position = viewAt + cam.transform.right * Random.Range(-jolt, jolt) + cam.transform.up * Random.Range(-jolt, jolt);
            }
            yield return null;
        }
    }
}
