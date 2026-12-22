using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// What the player sees of the level, built at runtime like PollutionHUD:
///
///  - Mission list under the XP bar: one row per mission (level name + goal on
///    the first), each with a progress bar and a short readout ("2:35 left",
///    "42 m"). A mission shows LOCKED until the one before it is done and DONE
///    after.
///  - A title card when the level starts ("LEVEL 1" and its missions).
///  - Once the exit opens, a marker on it - or an arrow at the screen edge
///    pointing to it - with the distance.
///  - The result screen when the level ends: LEVEL COMPLETE or GAME OVER with
///    the run's stats, the final pollution and a verdict on how the run
///    treated the world, plus what to press next.
///
/// Sizes are in the same 800x600 canvas units as the Editor-built HUD (see
/// HudBuilder). Everything animates on unscaled time, since the game is
/// frozen at Time.timeScale 0 when the result screen is up.
public class LevelHUD : MonoBehaviour
{
    private const float TrackerWidth = 180f; // inside its panel: narrower than the bars above it, to stay clear of a boss's bar in the middle
    private static readonly Vector2 TrackerPosition = new Vector2(28f, -86f); // under the XP bar and the panel's heading
    private const float RowHeight = 26f;
    private const float RowStep = 31f;       // top of one mission row to the top of the next
    private const float TitleLine = 12f;     // one line of a mission's name (a long name takes more lines, and its row is that much taller)
    private const float BarHeight = 8f;
    private const float PanelPad = 8f;       // the panel's edge to the rows
    private const float HeadingHeight = 16f; // the level's name, above the first row
    private static readonly Color PanelColor = new Color(0.03f, 0.04f, 0.05f, 0.45f);
    private const float LockedAlpha = 0.45f;

    private const float IntroDuration = 4f;
    private const float ResultFadeTime = 0.4f;

    // The exit marker stays this far (as a fraction of the screen, measured
    // from its centre) inside the screen edges.
    private const float MarkerEdgeX = 0.44f;
    private const float MarkerEdgeY = 0.36f;
    private const float MarkerLift = 0.07f;  // how far above the exit the on-screen arrow hangs

    // Average pollution over the run -> which "path" the player walked.
    private const float RestorerBelow = 45f;
    private const float BalancerBelow = 70f;

    private static readonly Color TitleText = new Color(0.92f, 0.94f, 0.90f);
    private static readonly Color DimText = new Color(0.78f, 0.80f, 0.76f);
    private static readonly Color BarBg = new Color(0.14f, 0.15f, 0.14f, 0.95f);
    private static readonly Color BarFill = new Color(0.45f, 0.85f, 0.50f);
    private static readonly Color DoneFill = new Color(0.30f, 0.62f, 0.36f);
    private static readonly Color WinColor = new Color(0.55f, 0.95f, 0.60f);
    private static readonly Color LoseColor = new Color(1f, 0.45f, 0.40f);
    private static readonly Color DimOverlay = new Color(0.03f, 0.04f, 0.03f, 0.72f);
    private static readonly Color ExitColor = new Color(0.55f, 0.95f, 0.60f);


    private enum RowState { Locked, Active, Done }

    private class MissionRow
    {
        public CanvasGroup group;
        public Image fill;
        public TMP_Text status;
        public string shownStatus;
        public RowState shownState = (RowState)(-1);
        public float reveal = 1f;      // 0 while its mission is hidden, rising to 1 when it shows
        public float alpha = 1f;       // what its state asks for
    }

    private LevelManager level;

    private MissionRow[] rows;
    private RectTransform trackerPanel;
    /// The mission list's panel (the guide points it out in the first level).
    public RectTransform Tracker { get { return trackerPanel; } }
    private int panelRows = -1;
    private float[] rowBottom;   // how far below the first row's top each row ends

    private TMP_Text introTitle;
    private TMP_Text trackerHeading;   // the level's name over the missions
    private bool headingBroken;
    private TMP_Text introObjective;
    private float introTimer;
    private bool introRetitled;

    private RectTransform markerRoot;
    private RectTransform markerArrow;
    private TMP_Text markerText;
    private int shownMeters = -1;

    private GameObject resultRoot;
    private CanvasGroup resultGroup;
    private TMP_Text resultTitle;
    private TMP_Text resultLevel;
    private TMP_Text resultSub;
    private TMP_Text resultReason;
    private TMP_Text resultVerdict;
    private TMP_Text resultPrompt;
    private Image resultEdge, resultLine;
    private RectTransform resultWindow;
    private readonly TMP_Text[] statValues = new TMP_Text[3];
    private readonly TMP_Text[] meterValues = new TMP_Text[PollutionManager.TypeCount];
    private readonly Image[] meterFills = new Image[PollutionManager.TypeCount];
    private readonly float[] meterShown = new float[PollutionManager.TypeCount];
    private GameObject meterCard;
    private float resultFade;

    public void Init(LevelManager owner)
    {
        level = owner;
        introTimer = IntroDuration;

        Canvas hud = HudBuilder.CreateCanvas(transform, "LevelHUD", 6);
        BuildTracker(hud.transform);
        BuildIntro(hud.transform);
        BuildMarker(hud.transform);

        // Above everything else except the Codex (100).
        Canvas result = HudBuilder.CreateCanvas(transform, "LevelResult", 20);
        BuildResult(result.transform);

        level.Ended += OnEnded;
    }

    private void OnDestroy()
    {
        if (level != null) level.Ended -= OnEnded;
    }

    // ---------- per-frame ----------

    private void Update()
    {
        if (level == null) return;

        float dt = Time.unscaledDeltaTime;
        UpdateTracker();
        UpdateIntro(dt);
        // In the void nothing is whole any more - the level's name over the missions least of all: it breaks up into
        // junk and jumps about, as the menu does once JIM has had his hands on it.
        if (!headingBroken && VoidScene.Entered && trackerHeading != null)
        {
            headingBroken = true;
            var broken = trackerHeading.gameObject.AddComponent<GlitchText>();
            broken.jump = 1.5f;
            broken.junk = 0.75f;
            broken.settles = 0.08f;
        }
        UpdateMarker();

        if (level.Finished && resultFade < 1f)
        {
            resultFade = Mathf.Min(1f, resultFade + dt / ResultFadeTime);
            resultGroup.alpha = resultFade;
            // The window settles into place as it comes, and the four meters fill to where the run left them.
            float k = 1f - (1f - resultFade) * (1f - resultFade);
            if (resultWindow != null) resultWindow.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, k);
            for (int i = 0; i < meterFills.Length; i++)
                if (meterFills[i] != null) meterFills[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(meterShown[i] / PollutionManager.MaxValue) * k, 1f);
        }
    }

    private void UpdateTracker()
    {
        bool finished = level.Finished;
        LevelStats stats = finished ? level.FinalStats : level.CurrentStats;
        int active = finished ? level.FinalObjectiveIndex : level.ActiveObjectiveIndex;
        LevelObjective[] missions = level.Level.objectives;

        // The panel reaches down to the last mission that shows (a hidden one - the hand, before it comes - has no row yet).
        int showing = 0;
        for (int i = 0; i < rows.Length; i++)
            if (!missions[i].Hidden) showing = i + 1;
        if (trackerPanel != null && showing != panelRows)
        {
            panelRows = showing;
            float tall = HeadingHeight + PanelPad * 2f + (showing > 0 ? rowBottom[showing - 1] : 0f);
            trackerPanel.sizeDelta = new Vector2(TrackerWidth + PanelPad * 2f, tall);
        }

        for (int i = 0; i < rows.Length; i++)
        {
            MissionRow row = rows[i];

            RowState state = i < active ? RowState.Done : i > active ? RowState.Locked : RowState.Active;
            float progress = state == RowState.Done ? 1f : state == RowState.Locked ? 0f : missions[i].Progress(stats);
            string status = Loc.T(state == RowState.Done ? "DONE" : state == RowState.Locked ? "LOCKED" : missions[i].ProgressText(stats));

            row.fill.rectTransform.anchorMax = new Vector2(progress, 1f);

            // A hidden mission has no row; it comes up (fading in) the moment it stops being hidden.
            row.reveal = missions[i].Hidden ? 0f : Mathf.MoveTowards(row.reveal, 1f, Time.unscaledDeltaTime / 0.6f);
            row.group.alpha = row.alpha * row.reveal;

            if (status != row.shownStatus)
            {
                row.shownStatus = status;
                row.status.text = status;
            }

            if (state != row.shownState)
            {
                row.shownState = state;
                row.alpha = state == RowState.Locked ? LockedAlpha : 1f;
                row.fill.color = state == RowState.Done ? DoneFill : BarFill;
                row.status.color = state == RowState.Done ? WinColor : DimText;
            }
        }
    }

    private void UpdateIntro(float dt)
    {
        if (introTimer <= 0f) return;
        if (StageTitleCard.Showing) return;     // the level's title card is up: the missions follow it
        if (!introRetitled && StageTitleCard.Shown)
        {
            introRetitled = true;
            introTitle.text = Loc.T("MISSION");          // the card has already given the level's name
        }

        introTimer -= dt;
        float fadeIn = Mathf.Clamp01((IntroDuration - introTimer) / 0.4f);
        float fadeOut = Mathf.Clamp01(introTimer / 1f);
        float alpha = Mathf.Min(fadeIn, fadeOut);

        introTitle.color = new Color(TitleText.r, TitleText.g, TitleText.b, alpha);
        introObjective.color = new Color(DimText.r, DimText.g, DimText.b, alpha);
    }

    /// Once the exit is open: a marker hanging over it while it is on screen,
    /// otherwise an arrow at the screen edge pointing the way. Both show how
    /// far it is.
    private void UpdateMarker()
    {
        LevelExit exit = level.Exit;
        bool show = exit != null && exit.IsOpen && !exit.PlayerEntered && !level.Finished;

        Camera cam = show ? Camera.main : null;
        show = cam != null;

        if (markerRoot.gameObject.activeSelf != show) markerRoot.gameObject.SetActive(show);
        if (!show) return;

        Vector3 viewport = cam.WorldToViewportPoint(exit.transform.position);
        Vector2 offset = new Vector2(viewport.x - 0.5f, viewport.y - 0.5f); // from the screen centre

        float angle;
        if (Mathf.Abs(offset.x) <= MarkerEdgeX && Mathf.Abs(offset.y) <= MarkerEdgeY)
        {
            // On screen: hang over the exit, pointing down at it.
            offset.y = Mathf.Min(offset.y + MarkerLift, MarkerEdgeY);
            angle = 180f;
        }
        else
        {
            // Off screen: sit on the screen edge, pointing toward the exit
            // (the arrow sprite points up, hence the -90).
            angle = Mathf.Atan2(offset.y * Screen.height, offset.x * Screen.width) * Mathf.Rad2Deg - 90f;
            float fit = Mathf.Min(MarkerEdgeX / Mathf.Max(0.0001f, Mathf.Abs(offset.x)),
                                  MarkerEdgeY / Mathf.Max(0.0001f, Mathf.Abs(offset.y)));
            offset *= fit;
        }

        Vector2 anchor = new Vector2(0.5f + offset.x, 0.5f + offset.y);
        markerRoot.anchorMin = anchor;
        markerRoot.anchorMax = anchor;
        markerRoot.anchoredPosition = Vector2.zero;
        markerArrow.localRotation = Quaternion.Euler(0f, 0f, angle);

        float bob = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
        markerArrow.localScale = new Vector3(bob, bob, 1f);

        int meters = Mathf.CeilToInt(Mathf.Max(0f, level.DistanceToExit()));
        if (meters != shownMeters)
        {
            shownMeters = meters;
            markerText.text = meters + " m";
        }
    }

    // ---------- result screen ----------

    private void OnEnded(LevelState state)
    {
        LevelStats stats = level.FinalStats;
        LevelObjective[] missions = level.Level.objectives;
        bool won = state == LevelState.Won;
        Color tone = won ? WinColor : LoseColor;

        resultTitle.text = Loc.T(won ? "LEVEL COMPLETE" : "GAME OVER");
        resultTitle.color = tone;
        resultEdge.color = new Color(tone.r, tone.g, tone.b, 0.55f);
        resultLine.color = new Color(tone.r, tone.g, tone.b, 0.8f);
        resultLevel.text = level.Level.name.ToUpper();

        // Won: everything that was asked. Lost: the mission the player was on.
        if (won)
        {
            var goals = new string[missions.Length];
            for (int i = 0; i < missions.Length; i++) goals[i] = Loc.T(missions[i].Describe());
            resultSub.text = string.Join("   +   ", goals);
            resultReason.text = "";
        }
        else
        {
            LevelObjective failed = missions[Mathf.Min(level.FinalObjectiveIndex, missions.Length - 1)];
            resultSub.text = Loc.T(failed.Describe()) + "   (" + Loc.T(failed.ProgressText(stats)) + ")";
            resultReason.text = string.IsNullOrEmpty(level.LossReason) ? "" : Loc.T(level.LossReason);
        }

        // (a level to survive: the time stops at what had to be survived)
        statValues[0].text = FormatClock(level.ClockTime(stats.time));
        statValues[1].text = stats.kills.ToString();
        statValues[2].text = stats.bossesDefeated.ToString();

        bool meters = PollutionManager.Instance != null;
        meterCard.SetActive(meters);
        if (meters)
        {
            float[] p = level.FinalPollution;
            for (int i = 0; i < meterValues.Length; i++)
            {
                meterShown[i] = p[i];
                meterValues[i].text = Mathf.FloorToInt(p[i]).ToString();
                meterFills[i].rectTransform.anchorMax = new Vector2(0f, 1f);
            }
            resultVerdict.text = Verdict(stats.averagePollution);
        }
        else resultVerdict.text = "";

        string prompt = "<b>[R]</b>  " + Loc.T(won ? "Play again" : "Retry");
        if (won && level.HasNextLevel) prompt += "          <b>[Enter]</b>  " + Loc.T("Next level");
        if (MainMenu.Available) prompt += "          <b>[M]</b>  " + Loc.T("Main menu");
        resultPrompt.text = prompt;

        resultFade = 0f;
        resultGroup.alpha = 0f;
        resultRoot.SetActive(true);
    }

    /// Same three paths and thresholds as the 2D project's end screen.
    private static string Verdict(float averagePollution)
    {
        if (averagePollution < RestorerBelow)
            return Loc.T("<b>RESTORER PATH</b>\nYou chose restraint at the edge of ruin - the world remembers every act of purification.");
        if (averagePollution < BalancerBelow)
            return Loc.T("<b>BALANCER PATH</b>\nYou swung between power and cost, just as we did before the collapse.");
        return Loc.T("<b>SCORCHED EARTH PATH</b>\nYou lasted longer, but the world coughs harder. Power is never free.");
    }

    private static string FormatClock(float seconds)
    {
        int total = Mathf.FloorToInt(Mathf.Max(0f, seconds));
        return string.Format("{0:00}:{1:00}", total / 60, total % 60);
    }

    // ---------- construction ----------

    private void BuildTracker(Transform parent)
    {
        LevelObjective[] missions = level.Level.objectives;
        rows = new MissionRow[missions.Length];

        // A see-through panel behind the missions (as tall as the rows that show), headed by the level's name.
        Image panel = HudBuilder.CreateImage("MissionPanel", parent, PanelColor);
        panel.sprite = FlatCardArt.Panel;
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 1.6f;
        panel.raycastTarget = false;
        trackerPanel = panel.rectTransform;
        HudBuilder.Pin(trackerPanel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(TrackerPosition.x - PanelPad, TrackerPosition.y + HeadingHeight + PanelPad),
            new Vector2(TrackerWidth + PanelPad * 2f, HeadingHeight + PanelPad * 2f));
        TMP_Text heading = HudBuilder.CreateText("Level", panel.transform, 11f, TextAlignmentOptions.TopLeft, TitleText);
        heading.fontStyle = FontStyles.Bold;
        heading.enableWordWrapping = false;
        heading.overflowMode = TextOverflowModes.Ellipsis;
        heading.text = level.Level.name.ToUpper();
        HudBuilder.Stretch(heading.rectTransform, PanelPad, 0f, PanelPad, PanelPad - 2f);
        trackerHeading = heading;

        rowBottom = new float[missions.Length];
        float top = 0f;
        float titleWidth = TrackerWidth * 0.74f;
        for (int i = 0; i < missions.Length; i++)
        {
            var box = new GameObject("Mission" + (i + 1), typeof(RectTransform));
            box.transform.SetParent(parent, false);
            RectTransform boxRect = box.GetComponent<RectTransform>();

            var row = new MissionRow();
            row.group = box.AddComponent<CanvasGroup>();
            row.group.interactable = false;
            row.group.blocksRaycasts = false;

            // Its name: on as many lines as it needs (a long one goes on to the next line, never cut short).
            string goal = Loc.T(missions[i].Describe());
            TMP_Text title = HudBuilder.CreateText("Goal", box.transform, 11f, TextAlignmentOptions.TopLeft, TitleText);
            title.fontStyle = FontStyles.Bold;
            title.fontSize = 10f;
            title.enableWordWrapping = true;
            title.overflowMode = TextOverflowModes.Overflow;
            title.text = goal.ToUpper();   // (the level's name heads the panel)
            int lines = Mathf.Clamp(Mathf.CeilToInt(title.GetPreferredValues(title.text, titleWidth, 0f).y / TitleLine - 0.25f), 1, 4);
            float titleTall = lines * TitleLine;
            float tall = titleTall + 6f + BarHeight;

            HudBuilder.Pin(boxRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(TrackerPosition.x, TrackerPosition.y - top),
                new Vector2(TrackerWidth, tall));
            rowBottom[i] = top + tall;
            top += tall + (RowStep - RowHeight);

            RectTransform tr = title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(0.74f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.offsetMin = new Vector2(0f, -titleTall - 2f); tr.offsetMax = new Vector2(0f, 0f);

            row.status = HudBuilder.CreateText("Progress", box.transform, 10f, TextAlignmentOptions.TopRight, DimText);
            row.status.enableWordWrapping = false;
            RectTransform sr = row.status.rectTransform;
            sr.anchorMin = new Vector2(0.74f, 1f); sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(1f, 1f);
            sr.offsetMin = new Vector2(0f, -TitleLine - 2f); sr.offsetMax = new Vector2(0f, 0f);

            var back = HudBuilder.CreateImage("BarBack", box.transform, BarBg);
            RectTransform br = back.rectTransform;
            br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 0f);
            br.offsetMin = new Vector2(0f, 0f); br.offsetMax = new Vector2(0f, BarHeight);

            row.fill = HudBuilder.CreateImage("BarFill", back.transform, BarFill);
            HudBuilder.Stretch(row.fill.rectTransform, 0f, 0f, 0f, 0f);
            row.fill.rectTransform.anchorMax = new Vector2(0f, 1f);

            rows[i] = row;
        }
    }

    private void BuildIntro(Transform parent)
    {
        // Upper-middle of the screen, clear of the player in the centre.
        introTitle = HudBuilder.CreateText("IntroTitle", parent, 34f, TextAlignmentOptions.Center, Color.clear);
        introTitle.fontStyle = FontStyles.Bold;
        introTitle.text = level.Level.name.ToUpper();
        HudBuilder.Pin(introTitle.rectTransform,
            new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(600f, 48f));

        // Every mission of the level, one per line, hanging below the title.
        LevelObjective[] missions = level.Level.objectives;
        var goals = new System.Collections.Generic.List<string>();
        for (int i = 0; i < missions.Length; i++)
            if (!missions[i].Hidden) goals.Add(Loc.T(missions[i].Describe()));

        introObjective = HudBuilder.CreateText("IntroObjective", parent, 18f, TextAlignmentOptions.Top, Color.clear);
        introObjective.text = string.Join("\n", goals);
        HudBuilder.Pin(introObjective.rectTransform,
            new Vector2(0.5f, 0.74f), new Vector2(0.5f, 1f),
            new Vector2(0f, -28f), new Vector2(600f, 24f * missions.Length + 6f));
    }

    /// The pointer for the exit: an arrow with the distance under it. Hidden
    /// until the exit opens; UpdateMarker positions it.
    private void BuildMarker(Transform parent)
    {
        var root = new GameObject("ExitMarker", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        markerRoot = root.GetComponent<RectTransform>();
        markerRoot.pivot = new Vector2(0.5f, 0.5f);
        markerRoot.sizeDelta = new Vector2(40f, 40f);

        Image arrow = HudBuilder.CreateImage("Arrow", root.transform, ExitColor);
        arrow.sprite = GetArrowSprite();
        markerArrow = arrow.rectTransform;
        HudBuilder.Pin(markerArrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(22f, 22f));

        markerText = HudBuilder.CreateText("Distance", root.transform, 13f, TextAlignmentOptions.Center, ExitColor);
        markerText.fontStyle = FontStyles.Bold;
        HudBuilder.Pin(markerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(80f, 18f));

        root.SetActive(false);
    }

    private void BuildResult(Transform parent)
    {
        resultRoot = new GameObject("ResultScreen", typeof(RectTransform));
        resultRoot.transform.SetParent(parent, false);
        HudBuilder.Stretch(resultRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        resultGroup = resultRoot.AddComponent<CanvasGroup>();
        resultGroup.alpha = 0f;

        HudBuilder.CreateFullscreenImage("Dim", resultRoot.transform, DimOverlay, null);

        // One window in the middle (as the pause screen has): a shadow, the body, an edge in the result's colour.
        const float W = 540f, H = 338f, side = 30f, inner = W - side * 2f;
        var box = new GameObject("Window", typeof(RectTransform));
        box.transform.SetParent(resultRoot.transform, false);
        resultWindow = (RectTransform)box.transform;
        HudBuilder.Pin(resultWindow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        Image shadow = Sliced("Shadow", resultWindow, FlatCardArt.Panel, new Color(0f, 0f, 0f, 0.5f), 1f);
        HudBuilder.Stretch(shadow.rectTransform, -8f, -12f, -8f, -4f);
        Image body = Sliced("Body", resultWindow, FlatCardArt.Panel, new Color(0.06f, 0.07f, 0.09f, 0.97f), 1f);
        HudBuilder.Stretch(body.rectTransform, 0f, 0f, 0f, 0f);
        resultEdge = Sliced("Edge", resultWindow, FlatCardArt.Outline, Color.white, 1f);
        HudBuilder.Stretch(resultEdge.rectTransform, 0f, 0f, 0f, 0f);

        // The level, the verdict in big letters, a line under it, then what was asked (and what went wrong).
        resultLevel = Words("Level", resultWindow, 10f, TextAlignmentOptions.Center, DimText, side, -16f, inner, 14f);
        resultLevel.characterSpacing = 10f;
        resultTitle = Words("Title", resultWindow, 34f, TextAlignmentOptions.Center, WinColor, side, -30f, inner, 42f);
        resultTitle.fontStyle = FontStyles.Bold;
        resultTitle.characterSpacing = 4f;
        resultLine = HudBuilder.CreateImage("Line", resultWindow, Color.white);
        resultLine.raycastTarget = false;
        Put(resultLine.rectTransform, W * 0.5f - 110f, -76f, 220f, 1.5f);
        resultSub = Words("Subtitle", resultWindow, 12f, TextAlignmentOptions.Center, TitleText, side, -84f, inner, 16f);
        resultReason = Words("Reason", resultWindow, 11f, TextAlignmentOptions.Center, LoseColor, side, -101f, inner, 14f);

        // Three numbers of the run, each on its own card.
        string[] names = { "TIME SURVIVED", "KILLS", "BOSSES DEFEATED" };
        const float gap = 12f;
        float cardW = (inner - gap * 2f) / 3f;
        for (int i = 0; i < names.Length; i++)
        {
            RectTransform card = Card("Stat" + i, resultWindow, side + i * (cardW + gap), -122f, cardW, 54f);
            statValues[i] = Words("Value", card, 22f, TextAlignmentOptions.Center, Color.white, 0f, -7f, cardW, 28f);
            statValues[i].fontStyle = FontStyles.Bold;
            TMP_Text label = Words("Name", card, 8.5f, TextAlignmentOptions.Center, DimText, 0f, -36f, cardW, 12f);
            label.text = Loc.T(names[i]);
            label.characterSpacing = 8f;
        }

        // Where the four meters stood at the end: a bar each, in its own colour.
        RectTransform meters = Card("Pollution", resultWindow, side, -186f, inner, 58f);
        meterCard = meters.gameObject;
        TMP_Text heading = Words("Heading", meters, 8.5f, TextAlignmentOptions.TopLeft, DimText, 12f, -8f, 200f, 12f);
        heading.text = Loc.T("FINAL POLLUTION");
        heading.characterSpacing = 8f;
        float colW = (inner - 24f - 10f * 3f) / 4f;
        for (int i = 0; i < PollutionManager.TypeCount; i++)
        {
            var type = (PollutionType)i;
            Color c = PollutionPalette.ColorOf(type);
            float x = 12f + i * (colW + 10f);
            TMP_Text name = Words("Name" + i, meters, 10f, TextAlignmentOptions.TopLeft, c, x, -24f, colW, 13f);
            name.text = Loc.T(type.ToString().ToUpper());
            name.fontStyle = FontStyles.Bold;
            meterValues[i] = Words("Value" + i, meters, 10f, TextAlignmentOptions.TopRight, Color.white, x, -24f, colW, 13f);
            Image back = HudBuilder.CreateImage("Bar" + i, meters, BarBg);
            back.raycastTarget = false;
            Put(back.rectTransform, x, -41f, colW, 6f);
            meterFills[i] = HudBuilder.CreateImage("Fill", back.transform, c);
            meterFills[i].raycastTarget = false;
            HudBuilder.StretchFraction(meterFills[i].rectTransform, 0f, 0f, 0f, 1f);
        }

        // How the run treated the world, and what to press next.
        resultVerdict = Words("Verdict", resultWindow, 10.5f, TextAlignmentOptions.Center, BarFill, side, -254f, inner, 36f);
        resultVerdict.enableWordWrapping = true;
        resultPrompt = Words("Prompt", resultWindow, 11.5f, TextAlignmentOptions.Center, TitleText, side, -304f, inner, 18f);

        resultRoot.SetActive(false);
    }

    // (pieces of the result window; positions are from its top-left corner, y going down as a negative number)
    private static void Put(RectTransform rt, float x, float y, float w, float h)
    {
        HudBuilder.Pin(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h));
    }

    private static Image Sliced(string name, Transform parent, Sprite sprite, Color color, float corners)
    {
        Image image = HudBuilder.CreateImage(name, parent, color);
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = corners;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Card(string name, Transform parent, float x, float y, float w, float h)
    {
        Image card = Sliced(name, parent, FlatCardArt.Panel, new Color(1f, 1f, 1f, 0.045f), 1.6f);
        Put(card.rectTransform, x, y, w, h);
        return card.rectTransform;
    }

    private static TMP_Text Words(string name, Transform parent, float size, TextAlignmentOptions align, Color color, float x, float y, float w, float h)
    {
        TMP_Text text = HudBuilder.CreateText(name, parent, size, align, color);
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        Put(text.rectTransform, x, y, w, h);
        return text;
    }

    /// A white triangle pointing up; the Image colour tints it.
    private static Sprite GetArrowSprite()
    {
        return UiSprites.Get.arrow;
    }
}
