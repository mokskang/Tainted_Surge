using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The talents a run is played with: three, chosen once when the first level begins, kept from level to level and
/// let go when the game is back at the main menu. Each is a way of playing - something gained, something paid - made
/// of the same stats the items change. They are put on the player again at the start of every level (a level's
/// player is a new one).
public static class Talents
{
    public const int Count = 3;

    public class Talent
    {
        public string name;
        public string[] gains, losses;
        public System.Action<GameObject> apply;
    }

    /// The talents chosen for this run (empty until they are chosen).
    public static readonly List<Talent> Chosen = new List<Talent>();
    public static bool Picked { get; private set; }
    /// Purifier: how many times as likely a Sustainable skill is to be dealt at a level-up.
    public static float SustainableBias = 1f;

    private static Talent[] all;
    public static Talent[] All { get { if (all == null) all = Build(); return all; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (scene, mode) => { if (scene.name == MainMenu.SceneName) Clear(); };
    }

    public static void Clear()
    {
        Chosen.Clear();
        Picked = false;
        SustainableBias = 1f;
    }

    public static void Choose(IEnumerable<Talent> talents)
    {
        Chosen.Clear();
        Chosen.AddRange(talents);
        Picked = true;
    }

    /// Puts the chosen talents on this level's player.
    public static void Apply(GameObject player)
    {
        SustainableBias = 1f;
        if (player == null) return;
        foreach (Talent t in Chosen) if (t.apply != null) t.apply(player);
        TalentProps.Wear(player);
    }

    private static Talent T(string name, string[] gains, string[] losses, System.Action<GameObject> apply)
    {
        return new Talent { name = name, gains = gains, losses = losses, apply = apply };
    }

    private static Talent[] Build()
    {
        System.Func<GameObject, PlayerStats> St = p => PlayerStats.For(p);
        System.Func<GameObject, PlayerHealth> Hp = p => p.GetComponent<PlayerHealth>();
        System.Action<GameObject, float> Speed = (p, by) => { var m = p.GetComponent<PlayerMove>(); if (m != null) m.moveSpeed *= by; };
        System.Action<float> Enemies = by => { var sp = Object.FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= by; };
        System.Action<float> Pollution = by => { if (PollutionManager.Instance != null) PollutionManager.Instance.riseRateMultiplier *= by; };
        string[] none = new string[0];
        return new[]
        {
            T("Cowboy", new[] { "Crit Chance +10%", "Crit Damage +20%" }, new[] { "Damage -5%" },
              p => { var s = St(p); s.critChance += 0.10f; s.critMultiplier += 0.2f; s.damageBonus -= 0.05f; }),
            T("Juggernaut", new[] { "Max HP +30", "Damage Taken -5%" }, new[] { "Move Speed -8%" },
              p => { var h = Hp(p); if (h != null) { h.ApplyMaxHpBonus(30f); h.ApplyDamageReduction(0.05f); } Speed(p, 0.92f); }),
            T("Windrunner", new[] { "Move Speed +10%", "Dodge +5%" }, new[] { "Max HP -15" },
              p => { Speed(p, 1.10f); St(p).dodgeChance += 0.05f; var h = Hp(p); if (h != null) h.ApplyMaxHpBonus(-15f); }),
            T("Purifier", new[] { "Pollution Rate -20%", "Sustainable skills offered more" }, new[] { "Damage -5%" },
              p => { Pollution(0.8f); SustainableBias *= 2f; St(p).damageBonus -= 0.05f; }),
            T("Overclocker", new[] { "Damage +10%", "Skill Cooldown -8%" }, new[] { "Pollution Rate +20%" },
              p => { var s = St(p); s.damageBonus += 0.10f; s.cooldownReduction += 0.08f; Pollution(1.2f); }),
            T("Scavenger", new[] { "Start with a random item", "Item swaps +1 on every card", "Pickup Range +30%" }, new[] { "Enemies +8%" },
              p =>
              {
                  var items = ItemSystem.Instance;
                  // (JIM's fight taken up again: the item this level began with is among those kept - not another one)
                  if (items != null) { items.itemSwaps += 1; if (!FourthWall.TakenUp) { ItemSystem.Item[] one = items.Deal(1); if (one.Length > 0) items.Grant(one[0]); } }
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.pickupRadiusMultiplier += 0.3f;
                  Enemies(1.08f);
              }),
            T("Scholar", new[] { "XP Gain +15%", "Skill card swaps +1" }, new[] { "Max HP -10" },
              p =>
              {
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.xpGainMultiplier += 0.15f;
                  var ui = Object.FindObjectOfType<SkillUpgradeUI>(); if (ui != null) ui.skillRerolls += 1;
                  var h = Hp(p); if (h != null) h.ApplyMaxHpBonus(-10f);
              }),
            T("Brawler", new[] { "Attack +2" }, new[] { "Skill Cooldown +8%" },
              p => { var s = St(p); s.flatDamage += 2f; s.cooldownReduction -= 0.08f; }),
            T("Medic", new[] { "HP Regen +0.3%", "Level up: heal 10% of Max HP" }, new[] { "Damage -5%" },
              p => { var h = Hp(p); if (h != null) { h.regenPercentPerSecond += 0.003f; h.levelUpHeal += 0.1f; } St(p).damageBonus -= 0.05f; }),
            T("Giant Slayer", new[] { "Damage +20% vs enemies above 70% HP" }, new[] { "Attack -1" },
              p => { var s = St(p); s.bonusVsFresh += 0.2f; s.flatDamage -= 1f; }),
            T("Wide Reach", new[] { "Skill Area +15%" }, new[] { "Skill Cooldown +5%" },
              p => { var s = St(p); s.areaMultiplier += 0.15f; s.cooldownReduction -= 0.05f; }),
            T("Trapper", new[] { "Enemy Speed -8%" }, new[] { "Enemies +5%" },
              p => { St(p).enemySlow += 0.08f; Enemies(1.05f); }),
            T("Glass Cannon", new[] { "Damage +20%" }, new[] { "Max HP -30", "Damage Taken +10%" },
              p => { St(p).damageBonus += 0.20f; var h = Hp(p); if (h != null) { h.ApplyMaxHpBonus(-30f); h.ApplyDamageReduction(-0.10f); } }),
            T("Lucky", new[] { "Rare and Epic items twice as likely", "Chests appear more often" }, new[] { "XP Gain -10%" },
              p =>
              {
                  var items = ItemSystem.Instance;
                  if (items != null) { items.rareWeight *= 2f; items.topWeight *= 2f; items.chestChancePerMinute *= 1.5f; }
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.xpGainMultiplier -= 0.10f;
              }),
            T("Iron Will", new[] { "Invincibility +0.4 s", "Damage Taken -3%" }, new[] { "Dodge -5%" },
              p => { var h = Hp(p); if (h != null) { h.invincibleDuration += 0.4f; h.ApplyDamageReduction(0.03f); } St(p).dodgeChance -= 0.05f; }),
        };
    }
}

/// The talents' own screen, when the run's first level begins: their names in a list on the left; the one under the
/// pointer written out on the right, its object turning above the words; the chosen ones (up to three) in the slots
/// along the bottom. In the levels after it, the chosen ones are only put on the new player.
public class TalentPicker : MonoBehaviour
{
    private const float Wide = 720f, High = 346f, Pad = 12f;
    private const float ListW = 416f, PlateW = 130f, PlateH = 32f, PlateGapX = 13f, PlateGapY = 10f;
    private const float PanelW = 250f, PanelH = 300f, ViewH = 120f;
    private const int Columns = 3;
    private static readonly Color Dim = new Color(0.04f, 0.06f, 0.07f, 0.96f);
    // A chosen talent: light blue, apart from the green of the numbers.
    private static readonly Color Picked = new Color(0.45f, 0.72f, 1f, 1f);
    // Behind the object shown.
    private static readonly Color Backdrop = new Color(0.07f, 0.11f, 0.15f, 1f);
    // Where the object shown is made: far under the level, out of every other camera's sight.
    private static readonly Vector3 Stage = new Vector3(0f, -2000f, 0f);

    private class Plate
    {
        public RectTransform root;
        public Image fill, edge, dot;
        public TMP_Text name;
    }

    /// Called at the start of every level (ItemSystem): chooses, or puts on what was chosen.
    public static void Begin()
    {
        TalentProps.ClearPlaced();
        // (no choosing in the ending, nor in the void - but talents already chosen are put on there too: JIM's fight taken up again)
        if (EndingSequence.Active || (FindObjectOfType<VoidScene>() != null && !Talents.Picked)) return;
        Choosing = !Talents.Picked;
        var go = new GameObject("TalentPicker");
        go.AddComponent<TalentPicker>().StartCoroutine("Run");
    }

    /// The talents are still to be chosen in this level: their screen is up, or about to be (the story waits for it).
    public static bool Choosing { get; private set; }

    private bool mine;
    private Camera cam;
    private RenderTexture texture;
    private Transform table;
    private GameObject model;
    private Light lamp;
    private float pop = 1f, unit = 1f;

    private void OnDestroy()
    {
        Choosing = false;
        if (mine && Time.timeScale == 0f) Time.timeScale = 1f;
        if (texture != null) { if (cam != null) cam.targetTexture = null; texture.Release(); Destroy(texture); }
    }

    private static Plate MakePlate(Transform parent, Vector2 at, Vector2 size, float letters)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f), leftMid = new Vector2(0f, 0.5f);
        var p = new Plate();
        p.fill = HudBuilder.CreateImage("Plate", parent, Dim);
        p.fill.sprite = FlatCardArt.Panel;
        p.fill.type = Image.Type.Sliced;
        p.root = p.fill.rectTransform;
        HudBuilder.Pin(p.root, mid, mid, at, size);
        p.edge = HudBuilder.CreateImage("Edge", p.root, new Color(1f, 1f, 1f, 0.2f));
        p.edge.sprite = FlatCardArt.Outline;
        p.edge.type = Image.Type.Sliced;
        HudBuilder.Stretch(p.edge.rectTransform, 0f, 0f, 0f, 0f);
        p.dot = HudBuilder.CreateImage("Dot", p.root, Color.white);
        p.dot.sprite = FlatCardArt.Diamond;
        HudBuilder.Pin(p.dot.rectTransform, leftMid, mid, new Vector2(15f, 0f), new Vector2(9f, 9f));
        p.name = HudBuilder.CreateText("Name", p.root, letters, TextAlignmentOptions.Left, Color.white);
        HudBuilder.Pin(p.name.rectTransform, leftMid, leftMid, new Vector2(28f, 0f), new Vector2(size.x - 36f, size.y - 8f));
        p.name.fontStyle = FontStyles.Bold;
        p.name.enableWordWrapping = false;
        p.name.enableAutoSizing = true;
        p.name.fontSizeMin = 7f;
        p.name.fontSizeMax = letters;
        return p;
    }

    private static Image Rule(Transform parent, Vector2 at, Vector2 size, Color colour)
    {
        Image rule = HudBuilder.CreateImage("Rule", parent, colour);
        HudBuilder.Pin(rule.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), at, size);
        return rule;
    }

    /// The little stage under the level, its camera and its lamp: what the picture on the right is taken of.
    private void BuildStage(RawImage picture)
    {
        texture = new RenderTexture(702, 360, 24, RenderTextureFormat.ARGB32);
        texture.antiAliasing = 4;
        texture.name = "TalentStage";

        table = new GameObject("TalentStage").transform;
        table.SetParent(transform, false);
        table.position = Stage;

        var camObject = new GameObject("TalentStageCamera");
        camObject.transform.SetParent(transform, false);
        cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Backdrop;
        cam.allowHDR = false;
        cam.fieldOfView = 28f;
        cam.depth = -10f;
        cam.targetTexture = texture;
        cam.transform.position = Stage + new Vector3(0f, 1f, -6f);
        cam.transform.LookAt(Stage);

        var lampObject = new GameObject("TalentStageLamp");
        lampObject.transform.SetParent(transform, false);
        lamp = lampObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.enabled = false;

        picture.texture = texture;
    }

    /// Puts a talent's object on the stage, in the middle of the picture and filling it.
    private void Show(Talents.Talent talent)
    {
        if (model != null) { model.SetActive(false); Destroy(model); }
        model = null;
        lamp.enabled = false;
        TalentProps.Prop prop = TalentProps.Of(talent.name, PlayerCharacter.chosen);
        if (prop == null) return;

        table.rotation = Quaternion.identity;
        table.localScale = Vector3.one;
        model = Instantiate(prop.model, table);
        model.name = "Shown - " + talent.name;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = prop.rotation;
        model.transform.localScale = prop.scale;
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);

        bool any = false;
        Bounds all = new Bounds(Stage, Vector3.zero);
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (!any) { all = r.bounds; any = true; } else all.Encapsulate(r.bounds);
        }
        if (any) model.transform.position += Stage - all.center;
        // Whatever its size, it is shown a metre in radius (close to the camera: no fog, the same light on each).
        unit = any ? 1f / Mathf.Max(0.02f, all.extents.magnitude) : 1f;
        const float radius = 1f;

        // Far enough back for all of it to be in the picture, from a little above.
        float away = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
        cam.transform.position = Stage + Quaternion.Euler(14f, 0f, 0f) * new Vector3(0f, 0f, -away);
        cam.transform.LookAt(Stage);
        cam.nearClipPlane = Mathf.Max(0.01f, away - radius * 1.6f);
        cam.farClipPlane = away + radius * 3f;

        lamp.transform.position = cam.transform.position + Vector3.up + Vector3.right;
        lamp.range = away * 4f;
        lamp.intensity = 0.6f * away * away;
        lamp.enabled = true;

        table.rotation = Quaternion.Euler(0f, 180f, 0f);   // (its front to the camera, to begin with)
        pop = 0f;
    }

    private IEnumerator Run()
    {
        // The player, once it has had its own start (its health filled, its starting speed remembered).
        GameObject player = null;
        while (player == null) { player = GameObject.FindGameObjectWithTag("Player"); yield return null; }
        yield return null;

        if (Talents.Picked) { Talents.Apply(player); Destroy(gameObject); yield break; }

        // Its turn: nothing else is holding the game still (the level's title card, the weapon's card).
        while (Time.timeScale == 0f || StageTitleCard.Showing || WeaponIntroCard.Waiting) yield return null;
        mine = true;
        Time.timeScale = 0f;

        Canvas canvas = HudBuilder.CreateCanvas(transform, "Talents", 72);
        var group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image dim = HudBuilder.CreateImage("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.78f));
        HudBuilder.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

        Talents.Talent[] all = Talents.All;
        Vector2 mid = new Vector2(0.5f, 0.5f), topLeft = new Vector2(0f, 1f), topMid = new Vector2(0.5f, 1f);
        float left = -Wide * 0.5f + Pad, top = High * 0.5f - Pad;

        // Everything hangs from one point in the middle, sized to the screen (the canvas is 800 wide: on a 16:9
        // screen only 450 high).
        var fit = new GameObject("Fit", typeof(RectTransform)).GetComponent<RectTransform>();
        fit.SetParent(canvas.transform, false);
        HudBuilder.Pin(fit, mid, mid, Vector2.zero, Vector2.zero);
        float room = HudBuilder.ReferenceResolution.x * Screen.height / Mathf.Max(1f, Screen.width);
        float size = Mathf.Min(1.1f, (room - 20f) / High, (HudBuilder.ReferenceResolution.x - 20f) / Wide);
        fit.localScale = new Vector3(size, size, 1f);

        // On the left, on a panel of their own (the level's own words show through the dimming behind): from the
        // top, the heading, the names, the slots.
        Image back = HudBuilder.CreateImage("List", fit, Dim);
        back.sprite = FlatCardArt.Panel;
        back.type = Image.Type.Sliced;
        HudBuilder.Pin(back.rectTransform, mid, topLeft, new Vector2(-Wide * 0.5f, High * 0.5f), new Vector2(ListW + Pad * 2f, High));
        Image backEdge = HudBuilder.CreateImage("Edge", back.transform, new Color(1f, 1f, 1f, 0.25f));
        backEdge.sprite = FlatCardArt.Outline;
        backEdge.type = Image.Type.Sliced;
        HudBuilder.Stretch(backEdge.rectTransform, 0f, 0f, 0f, 0f);

        TMP_Text title = HudBuilder.CreateText("Title", fit, 22f, TextAlignmentOptions.TopLeft, Color.white);
        HudBuilder.Pin(title.rectTransform, mid, topLeft, new Vector2(left, top), new Vector2(300f, 28f));
        title.characterSpacing = 10f;
        title.fontStyle = FontStyles.Bold;
        title.text = Loc.Chinese ? Loc.T("TALENT") : "TALENTS";

        TMP_Text sub = HudBuilder.CreateText("Sub", fit, 9.5f, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 1f, 0.6f));
        HudBuilder.Pin(sub.rectTransform, mid, topLeft, new Vector2(left, top - 31f), new Vector2(300f, 16f));
        sub.text = Loc.T("CHOOSE UP TO") + " " + Talents.Count + " " + Loc.T("TALENTS");

        TMP_Text count = HudBuilder.CreateText("Count", fit, 18f, TextAlignmentOptions.BottomRight, Color.white);
        HudBuilder.Pin(count.rectTransform, mid, new Vector2(1f, 1f), new Vector2(left + ListW, top - 18f), new Vector2(120f, 28f));
        count.fontStyle = FontStyles.Bold;

        Rule(fit, new Vector2(left, top - 52f), new Vector2(ListW, 1f), new Color(1f, 1f, 1f, 0.18f));

        var plates = new List<Plate>();
        float listTop = top - 66f;
        for (int i = 0; i < all.Length; i++)
        {
            int col = i % Columns, row = i / Columns;
            Plate p = MakePlate(fit, new Vector2(left + PlateW * 0.5f + col * (PlateW + PlateGapX), listTop - PlateH * 0.5f - row * (PlateH + PlateGapY)),
                                new Vector2(PlateW, PlateH), 10.5f);
            p.name.text = Loc.T(all[i].name).ToUpper();
            plates.Add(p);
        }
        int rows = (all.Length + Columns - 1) / Columns;
        float listBottom = listTop - rows * PlateH - (rows - 1) * PlateGapY;

        Rule(fit, new Vector2(left, listBottom - 11f), new Vector2(ListW, 1f), new Color(1f, 1f, 1f, 0.18f));
        float slotY = listBottom - 39f;
        var slots = new List<Plate>();
        for (int s = 0; s < Talents.Count; s++)
        {
            Plate p = MakePlate(fit, new Vector2(left + PlateW * 0.5f + s * (PlateW + PlateGapX), slotY), new Vector2(PlateW, 34f), 10.5f);
            p.name.alignment = TextAlignmentOptions.Center;
            HudBuilder.Stretch(p.name.rectTransform, 8f, 4f, 8f, 4f);
            p.dot.gameObject.SetActive(false);
            slots.Add(p);
        }

        // On the right: the talent under the pointer - its object, its name, what it gives and what it costs.
        Image panel = HudBuilder.CreateImage("Shown", fit, Dim);
        panel.sprite = FlatCardArt.Panel;
        panel.type = Image.Type.Sliced;
        HudBuilder.Pin(panel.rectTransform, mid, topMid, new Vector2(Wide * 0.5f - PanelW * 0.5f, High * 0.5f), new Vector2(PanelW, PanelH));
        Image panelEdge = HudBuilder.CreateImage("Edge", panel.transform, new Color(1f, 1f, 1f, 0.25f));
        panelEdge.sprite = FlatCardArt.Outline;
        panelEdge.type = Image.Type.Sliced;
        HudBuilder.Stretch(panelEdge.rectTransform, 0f, 0f, 0f, 0f);

        Image view = HudBuilder.CreateImage("View", panel.transform, Backdrop);
        view.sprite = FlatCardArt.Panel;
        view.type = Image.Type.Sliced;
        HudBuilder.Pin(view.rectTransform, topMid, topMid, new Vector2(0f, -8f), new Vector2(PanelW - 16f, ViewH));
        view.gameObject.AddComponent<Mask>().showMaskGraphic = true;   // (the picture keeps to its rounded corners)
        var pictureObject = new GameObject("Picture", typeof(RectTransform));
        pictureObject.transform.SetParent(view.transform, false);
        RawImage picture = pictureObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        HudBuilder.Stretch(picture.rectTransform, 0f, 0f, 0f, 0f);
        BuildStage(picture);

        TMP_Text shownName = HudBuilder.CreateText("Name", panel.transform, 15f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.Pin(shownName.rectTransform, topMid, topMid, new Vector2(0f, -ViewH - 16f), new Vector2(PanelW - 20f, 22f));
        shownName.fontStyle = FontStyles.Bold;
        shownName.characterSpacing = 4f;
        Image accent = HudBuilder.CreateImage("Accent", panel.transform, Picked);
        HudBuilder.Pin(accent.rectTransform, topMid, topMid, new Vector2(0f, -ViewH - 42f), new Vector2(36f, 2f));
        var marks = new List<StatIcons.Mark>();
        TMP_Text lines = HudBuilder.CreateText("Lines", panel.transform, 10f, TextAlignmentOptions.Top, Color.white);
        HudBuilder.Pin(lines.rectTransform, topMid, topMid, new Vector2(0f, -ViewH - 52f), new Vector2(PanelW - 24f, PanelH - ViewH - 60f));
        lines.enableWordWrapping = true;
        lines.overflowMode = TextOverflowModes.Truncate;

        Image go = HudBuilder.CreateImage("Start", fit, Dim);
        go.sprite = FlatCardArt.Panel;
        go.type = Image.Type.Sliced;
        HudBuilder.Pin(go.rectTransform, mid, mid, new Vector2(Wide * 0.5f - PanelW * 0.5f, -High * 0.5f + 17f), new Vector2(PanelW, 34f));
        TMP_Text goText = HudBuilder.CreateText("Text", go.transform, 12f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.Stretch(goText.rectTransform, 0f, 0f, 0f, 0f);
        goText.characterSpacing = 6f;
        goText.fontStyle = FontStyles.Bold;
        goText.text = Loc.T("ENTER");

        var chosen = new List<int>();
        int shown = -1, want = 0;
        float up = 0f;
        bool done = false;
        while (!done)
        {
            Time.timeScale = 0f;   // (held still under it)
            float dt = Time.unscaledDeltaTime;
            up += dt;
            float ease = 1f - Mathf.Exp(-18f * dt);
            group.alpha = Mathf.Max(group.alpha, Mathf.Clamp01(up / 0.3f));
            bool click = up > 0.35f && Input.GetMouseButtonDown(0);

            bool ready = chosen.Count >= 1;   // (one is enough: up to Talents.Count may be taken)
            count.text = chosen.Count + " / " + Talents.Count;
            count.color = ready ? Picked : new Color(1f, 1f, 1f, 0.45f);
            bool overGo = RectTransformUtility.RectangleContainsScreenPoint(go.rectTransform, Input.mousePosition, null);
            go.color = ready ? Color.Lerp(Dim, Picked, overGo ? 0.6f : 0.4f) : Dim;
            goText.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.45f);

            for (int i = 0; i < plates.Count; i++)
            {
                Plate p = plates[i];
                bool over = RectTransformUtility.RectangleContainsScreenPoint(p.root, Input.mousePosition, null);
                bool on = chosen.Contains(i);
                if (over) want = i;
                p.edge.color = on ? Picked : new Color(1f, 1f, 1f, over ? 0.75f : (i == shown ? 0.45f : 0.12f));
                p.fill.color = on ? Color.Lerp(Dim, Picked, 0.32f) : new Color(1f, 1f, 1f, over ? 0.13f : (i == shown ? 0.09f : 0.05f));   // (a shade lighter than the panel under them)
                p.dot.color = on ? Picked : new Color(1f, 1f, 1f, i == shown ? 0.8f : 0.3f);
                p.name.color = new Color(1f, 1f, 1f, on || over || i == shown ? 1f : 0.82f);
                p.root.localScale = Vector3.Lerp(p.root.localScale, Vector3.one * (over ? 1.04f : 1f), ease);
                if (click && over)
                {
                    if (on) chosen.Remove(i);
                    else if (chosen.Count < Talents.Count) chosen.Add(i);
                    AudioManager.Click();
                }
            }

            // The slots: the chosen ones in the order they were taken (a click on one puts it back).
            for (int s = 0; s < slots.Count; s++)
            {
                Plate p = slots[s];
                bool filled = s < chosen.Count;
                bool over = filled && RectTransformUtility.RectangleContainsScreenPoint(p.root, Input.mousePosition, null);
                if (over) want = chosen[s];
                p.name.text = filled ? Loc.T(all[chosen[s]].name).ToUpper() : (s + 1).ToString();
                p.name.color = new Color(1f, 1f, 1f, filled ? 1f : 0.3f);
                p.fill.color = filled ? Color.Lerp(Dim, Picked, over ? 0.5f : 0.32f) : new Color(1f, 1f, 1f, 0.03f);
                p.edge.color = filled ? Picked : new Color(1f, 1f, 1f, 0.16f);
                p.root.localScale = Vector3.Lerp(p.root.localScale, Vector3.one * (over ? 1.04f : 1f), ease);
                if (click && over) { chosen.RemoveAt(s); AudioManager.Click(); break; }
            }

            if (want != shown)
            {
                shown = want;
                shownName.text = Loc.T(all[shown].name).ToUpper();
                lines.text = StatIcons.Lines(all[shown].gains, all[shown].losses, marks);
                StatIcons.Place(lines, marks, 1f);
                Show(all[shown]);
            }
            panelEdge.color = chosen.Contains(shown) ? Picked : new Color(1f, 1f, 1f, 0.25f);
            accent.color = chosen.Contains(shown) ? Picked : new Color(1f, 1f, 1f, 0.35f);

            // The object shown: it grows into its place, and keeps turning.
            pop = Mathf.MoveTowards(pop, 1f, dt / 0.18f);
            table.localScale = Vector3.one * unit * Mathf.Lerp(0.8f, 1f, 1f - (1f - pop) * (1f - pop));
            table.Rotate(0f, 40f * dt, 0f, Space.World);

            if (ready && click && overGo) { done = true; AudioManager.Click(); }   // (by a click only: no key starts the run)
            yield return null;
        }

        var picked = new List<Talents.Talent>();
        foreach (int i in chosen) picked.Add(all[i]);
        Talents.Choose(picked);

        float out_ = 0f;
        while (out_ < 0.2f) { out_ += Time.unscaledDeltaTime; group.alpha = 1f - Mathf.Clamp01(out_ / 0.2f); yield return null; }
        mine = false;
        Time.timeScale = 1f;
        Talents.Apply(player);
        Destroy(gameObject);
    }
}
