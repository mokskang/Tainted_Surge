using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SkillUpgradeUI : MonoBehaviour
{
    // Mirrors the 2D project's category system: Fast trades pollution for
    // immediate power, Sustainable reduces pollution (usually for a
    // smaller upside), Neutral has no pollution effect either way.
    public enum Category { Fast, Sustainable, Neutral }

    public class SkillOption
    {
        public string skillName;
        public string description;
        // What the card of a pick after the first says: the numbers that pick adds, and nothing about what the skill
        // is (the description is for the first pick: what the skill is, and nothing about its levels). Given the
        // level the pick takes it to. Null = the description on every card.
        public System.Func<int, string> upgrade;
        public Category category;
        // What picking this skill does to the real pollution meters. The
        // card / Codex text below is generated from this same list, so the
        // text can never disagree with the effect.
        public PollutionChange[] pollution;
        public System.Action apply;

        // Past the level cap only these are offered, as often as they come
        // up: a small boost that leaves the skill's own level alone.
        // Null = not offered past the cap.
        public string smallText;
        public System.Action small;

        // Times picked so far: 0 = not owned yet, MaxLevel = maxed out.
        public int level;
        // What reaching MaxLevel adds on top of the usual upgrade (shown on
        // the card that takes it there). Empty / null = nothing extra yet.
        public string maxBonus;
        public System.Action applyMax;
        // Pollution of the max bonus, e.g. a Flamethrower Lv 5. Null = none.
        public PollutionChange[] maxPollution;
        // True: the pick that reaches MaxLevel gives only the max bonus and
        // its pollution, not the usual per-level effect and pollution too.
        public bool maxOnly;

        // Skills of one group (e.g. "Flamethrower") take one card between
        // them: two of them, drawn at random, as its two halves. Each keeps
        // its own level. Null = not in a group.
        public string group;

        // Only offered while this says yes (e.g. the character carries the
        // weapon it upgrades). Null = always.
        public System.Func<bool> available;

        // Set when this skill is half of a Fast / Sustainable pair.
        public SkillPair pair;

        // Ways the skill can go at MaxLevel, offered right after the pick
        // that maxes it (usually Fast / Neutral / Sustainable). The chosen
        // one is kept in chosenBranch.
        public SkillBranch[] branches;
        public SkillBranch chosenBranch;

        public bool IsMaxed => level >= MaxLevel;
        public string pollutionText => PollutionChange.Describe(pollution);
    }

    /// One of a skill's MaxLevel branches: its own effect and its own
    /// pollution change, applied once when it is chosen.
    public class SkillBranch
    {
        public string branchName;
        public string description;
        public Category category;
        public PollutionChange[] pollution;
        public System.Action apply;

        public string pollutionText => PollutionChange.Describe(pollution);
    }

    /// Two skills that improve the same thing, one the Fast way and one the
    /// Sustainable way. They take one slot on the level-up screen and share
    /// one level: every pick raises both, and the player chooses which one's
    /// effect (and pollution) that level gets. The pick that reaches MaxLevel
    /// decides which of the two max bonuses is unlocked.
    /// (A group's card is shown as a pair too, made up for that card: its
    /// halves are just two skills of the group, top in 'fast' and bottom in
    /// 'sustainable', each with its own level.)
    public class SkillPair
    {
        public string title;
        // What the pair upgrades (e.g. Green Blaster): the header once
        // the halves show their level with balls.
        public string weapon;
        public SkillOption fast;
        public SkillOption sustainable;
        // False for a group's made-up pair: the halves level up on their own.
        public bool sharedLevel = true;
    }

    /// An icon for a skill or branch, matched by its name.
    [System.Serializable]
    public class SkillIcon
    {
        public string name;
        public Sprite icon;
    }

    /// Every skill can be picked this many times; the last pick also gives
    /// its maxBonus.
    public const int MaxLevel = 5;

    [Tooltip("Level-ups up to this player level offer the usual skill cards. Every level-up after it offers only small passive boosts (+2%), which can be taken any number of times.")]
    public int skillCardsUntilLevel = 30;

    [Tooltip("A skill the player already has is this many times as likely to be dealt as one they don't have. 1 = all alike.")]
    public float ownedSkillWeight = 3f;
    [Tooltip("At most this many of the cards dealt at a level-up are skills the player already has (while there are others to deal).")]
    public int ownedCardsAtMost = 1;
    [Tooltip("How many times, at each level-up, the player may have the skill cards dealt again (R).")]
    public int skillRerolls = 1;
    private int rerollsLeft;
    private bool rerollOpen, rerolling;
    private TMPro.TMP_Text rerollHint;
    [Tooltip("Fusions are offered at a level-up when two skills are ready for one (and the cards say which skills fuse). Off: they are still in the game, but never come up.")]
    public bool offerFusions = false;
    private List<StatIcons.Mark>[] cardMarks;

    private static PollutionChange Air(float amount)   { return new PollutionChange(PollutionType.Air, amount); }
    private static PollutionChange Water(float amount) { return new PollutionChange(PollutionType.Water, amount); }
    private static PollutionChange Waste(float amount) { return new PollutionChange(PollutionType.Waste, amount); }
    private static PollutionChange Soil(float amount)  { return new PollutionChange(PollutionType.Soil, amount); }

    private static readonly PollutionChange[] NoPollution = new PollutionChange[0];

    private static readonly Dictionary<Category, Color> CategoryColor = new Dictionary<Category, Color>
    {
        { Category.Fast, new Color(0.85f, 0.2f, 0.2f, 0.9f) },
        { Category.Sustainable, new Color(0.25f, 0.75f, 0.35f, 0.9f) },
        { Category.Neutral, new Color(0.55f, 0.55f, 0.55f, 0.9f) },
    };

    // Skill test: drawn as tick boxes at the top of the Inspector (see
    // Editor/SkillUpgradeUIEditor). Ticked skills are given at Lv 5 the
    // moment Play starts. Editor and development builds only.
    [HideInInspector] public bool testSkills;
    [Header("Testing")]
    [Tooltip("TEST: every level-up's first card is one of this skill's Lv 5 branches (picked at random), next to two ordinary cards, to compare the diamond icon with the round ones. Picking it gives the skill at Lv 5 with that branch. Empty = off.")]
    public string testBranchSkill = "";
    [HideInInspector] public bool testPollution;
    [HideInInspector] public List<string> testPicks = new List<string>();

    public GameObject panel;
    /// The cards of a level-up are up (the game stands still on them).
    public bool CardsOpen { get { return panel != null && panel.activeSelf; } }
    public Button[] cardButtons = new Button[3];
    public TMP_Text[] nameTexts = new TMP_Text[3];
    public TMP_Text[] descTexts = new TMP_Text[3];

    // A card showing a pair hides its own name / description, can't be
    // clicked itself, and switches on its pair object instead: a header
    // and two halves (Fast on top, Sustainable below), each a button.
    // Element i belongs to card i. Without them a pair shows one side.
    [Header("Paired cards")]
    public GameObject[] pairRoots = new GameObject[3];
    public TMP_Text[] pairHeaders = new TMP_Text[3];
    public Button[] topButtons = new Button[3];
    public TMP_Text[] topNames = new TMP_Text[3];
    public TMP_Text[] topDescs = new TMP_Text[3];
    public Button[] bottomButtons = new Button[3];
    public TMP_Text[] bottomNames = new TMP_Text[3];
    public TMP_Text[] bottomDescs = new TMP_Text[3];

    [Header("Card parts (optional: anything left empty goes into the description text)")]
    [Tooltip("Icon for each skill or branch, by its name exactly as on the card (e.g. Rapid Fire, Acid Spikes).")]
    public SkillIcon[] icons;
    [Tooltip("Each card's icon. If it sits inside a slot object (e.g. IconSlot with the hole art), the whole slot is hidden when the skill has no icon.")]
    public Image[] iconImages = new Image[3];
    [Tooltip("Each card's category emblem (the images are set below, under Card art per category).")]
    public Image[] categoryImages = new Image[3];
    public TMP_Text[] categoryTexts = new TMP_Text[3];
    [Tooltip("Off: the category ([FAST] etc.) is left out of the description when there is no category text.")]
    public bool categoryInDescription = true;
    public TMP_Text[] levelTexts = new TMP_Text[3];
    [Tooltip("Each card's row of level balls: the Images directly inside it, in order, one per level.")]
    public Transform[] levelBallRows = new Transform[3];
    [Tooltip("If set, every level ball shows this (e.g. a white dot to colour below). Left empty, the balls show their category's emblem.")]
    public Sprite ballSprite;
    [Tooltip("Colour of the lit balls (owned levels and the one this pick gives) on each category's cards. White keeps the picture's own colours.")]
    public Color fastBallColor = Color.white;
    public Color sustainableBallColor = Color.white;
    public Color neutralBallColor = Color.white;
    [Tooltip("Colour of the balls for levels not reached yet.")]
    public Color ballEmptyColor = new Color(0.25f, 0.25f, 0.25f, 0.6f);
    [Tooltip("Any Image inside a ball is its glow (e.g. SoftGlow): shown only on lit balls, in the ball colour at this opacity.")]
    [Range(0f, 1f)] public float ballGlowAlpha = 0.6f;
    [Tooltip("How much the ball this pick gives grows and shrinks (0.15 = 15%), and how fast.")]
    public float ballPulseSize = 0.15f;
    public float ballPulseSpeed = 6f;
    [Tooltip("Each pollution type in its own colour.")]
    public TMP_Text[] pollutionTexts = new TMP_Text[3];
    [Tooltip("Each card's row of pollution chips: its direct children, one per pollution change. A chip's logo is the first Image inside it (or its own), its amount the first text inside it. Unused chips are hidden.")]
    public Transform[] pollutionRows = new Transform[3];
    public Sprite airLogo;
    public Sprite waterLogo;
    public Sprite wasteLogo;
    public Sprite soilLogo;
    [Tooltip("Amount colour for pollution going up (bad) and going down (good).")]
    public Color pollutionUpColor = new Color(1f, 0.35f, 0.3f);
    public Color pollutionDownColor = new Color(0.35f, 0.9f, 0.4f);
    public Image[] topIcons = new Image[3];
    public Image[] bottomIcons = new Image[3];
    [Tooltip("Level balls and pollution chips on each half of a pair card (they work like the single card's).")]
    public Transform[] topBallRows = new Transform[3];
    public Transform[] bottomBallRows = new Transform[3];
    public Transform[] topPollutionRows = new Transform[3];
    public Transform[] bottomPollutionRows = new Transform[3];
    [Tooltip("Optional: an Image inside each half that wears the pair art instead of the half itself. The code sizes it so the art's board fills the half and anything outside the board (leaves) spills past its edges; the half's own Image turns see-through but still takes the clicks.")]
    public Image[] topArtImages = new Image[3];
    public Image[] bottomArtImages = new Image[3];

    [Header("Level-up: how the cards arrive")]
    [Tooltip("Light wells up from the player, rises, and flies out as a streak for each card, which bursts out of it. Off: the cards are simply there.")]
    public bool levelUpReveal = true;
    [Tooltip("The light's colour for each character, in the order of the Player's PlayerCharacter list (blaster, flamethrower, boomerang).")]
    public Color[] levelUpColors = { new Color(0.3f, 0.65f, 1f), new Color(0.72f, 0.38f, 1f), new Color(1f, 0.8f, 0.25f) };

    [Header("Card under the mouse")]
    [Tooltip("The card the mouse is on lifts a little and breathes.")]
    public bool cardsBreathe = true;
    [Tooltip("Light runs along the frame of the card the mouse is on: from the middle of each side up and round to the middle of the top.")]
    public bool cardEdgeGlow = true;
    [Tooltip("How much bigger it gets (0.03 = 3%), how much it swells and sinks on top of that, and how many breaths a second.")]
    public float cardLift = 0.03f;
    public float cardBreath = 0.018f;
    public float cardBreathRate = 0.9f;

    [Header("Flat cards (drawn in code)")]
    [Tooltip("Every card is the same dark rounded panel, told apart only by its category's colour (the line round it, the level dots, the line under the name). Off: the painted card art below.")]
    public bool flatCards = true;
    public Color flatPanelColor = new Color(0.07f, 0.085f, 0.095f, 0.97f);
    [Tooltip("How much of the category's colour is mixed into the panel.")]
    [Range(0f, 0.5f)] public float flatPanelTint = 0.1f;
    public Color flatFastColor = new Color(1f, 0f, 0.235f);
    public Color flatNeutralColor = new Color(0.52f, 0.52f, 0.55f);
    public Color flatSustainableColor = new Color(0.585f, 0.97f, 0.17f);
    public Color flatNameColor = Color.white;
    public Color flatTextColor = new Color(0.8f, 0.83f, 0.82f);
    [Tooltip("The description's letters are never bigger than this, so a short one doesn't fill the card.")]
    public float flatTextMaxSize = 15f;
    [Tooltip("Lit level dots glow a little in their colour (0 = no glow).")]
    [Range(0f, 1f)] public float flatDotGlow = 0.45f;
    [Tooltip("How far the Neutral cards' lit dots are pushed towards white.")]
    [Range(0f, 1f)] public float neutralDotWhite = 0.7f;
    [Tooltip("The last level's dot is a diamond instead (the level that gives the max bonus), drawn this much bigger so it weighs the same as the round ones.")]
    public bool lastDotDiamond = true;
    public float diamondSize = 1.3f;
    [Tooltip("A Lv 5 branch's icon is a diamond: drawn this much bigger than a round icon, since its four tips take up room without adding weight.")]
    public float branchIconScale = 1.25f;
    [Tooltip("A pair card's own panel is only a quiet tray behind its two halves: how solid the tray and the line round it are (0 = not drawn).")]
    [Range(0f, 1f)] public float pairTrayAlpha = 0.45f;
    [Range(0f, 1f)] public float pairTrayLine = 0.22f;
    [Tooltip("Size of the weapon's icon at the top left of a pair card, and how much of it sticks out above the card's top edge (0.4 = 40%).")]
    public float pairLogoSize = 64f;
    [Range(0f, 1f)] public float pairLogoOut = 0.4f;

    [Header("Card art per category (optional)")]
    [Tooltip("Card background for each category. A category with one shows it in its own colours; one without is tinted its category colour as before.")]
    public Sprite fastCardBase;
    public Sprite sustainableCardBase;
    public Sprite neutralCardBase;
    [Tooltip("Wide art for the halves of a pair card. A category without one uses its card base above.")]
    public Sprite fastPairBase;
    public Sprite sustainablePairBase;
    public Sprite neutralPairBase;
    [Tooltip("Pixels of each pair art that lie outside its board (Left, Bottom, Right, Top), e.g. leaves. Only used with the art images above, which hang that much past the half.")]
    public Vector4 fastPairOverhang = new Vector4(21f, 49f, 19f, 50f);
    public Vector4 sustainablePairOverhang = new Vector4(40f, 52f, 38f, 81f);
    public Vector4 neutralPairOverhang;
    [Tooltip("Emblem for each category (e.g. the tainted ball for Fast). It is shown in categoryImages and is also the picture of that category's level balls.")]
    public Sprite fastEmblem;
    public Sprite sustainableEmblem;
    public Sprite neutralEmblem;
    [Tooltip("The hole art round the icon for each category. It goes on the other Image(s) in the icon's slot (e.g. Hole in IconSlot); a category without one keeps the slot's own art.")]
    public Sprite fastHole;
    public Sprite sustainableHole;
    public Sprite neutralHole;
    private Sprite[] plainCardSprites;
    private readonly Dictionary<Image, Sprite> plainSprites = new Dictionary<Image, Sprite>(); // art as built, for categories without their own
    private readonly Dictionary<Image, float> ballRest = new Dictionary<Image, float>(); // each ball's own size (the diamond is drawn bigger)
    private readonly Dictionary<Transform, Image> pulsingBalls = new Dictionary<Transform, Image>(); // each ball row's ball this pick gives

    public PlayerHealth playerHealth;
    public PlayerMove playerMove;
    public PlayerShoot playerShoot;
    public PlayerOrbShield playerOrbShield;
    public PlayerMineDropper playerMineDropper;
    public PlayerXP playerXP;
    public PlayerCloud playerCloud;
    public PlayerVines playerVines;
    public PlayerPulse playerPulse;
    public PlayerMycelium playerMycelium;
    [Tooltip("Leave empty to have it added to the player when the skill is first picked.")]
    public PlayerDrones playerDrones;
    public PlayerRain playerRain;
    public PlayerShield playerShield;
    [Tooltip("The second character's weapon. Leave empty to find it on the player; its skills are only offered while it is on.")]
    public PlayerFlamethrower playerFlamethrower;

    private SkillOption[] allSkills;

    public SkillOption[] AllSkills => allSkills;
    public static Color GetCategoryColor(Category c) => CategoryColor[c];

    // Level-ups queue up (e.g. a big XP gain crossing two thresholds at
    // once) instead of being lost - the panel just reopens after each pick.
    private int pendingLevelUps;
    private Vector3[] cardRest;
    private LevelUpReveal reveal;
    private float panelDimAlpha;

    // Recycled Rounds Lv 5: every KillsPerRecycle kills lower Waste by 1.
    private const int KillsPerRecycle = 5;
    private bool recyclingKills;
    private int killsCounted;
    // Gliding Leaf Lv 5 (Fallen Leaves): every KillsPerLeaf kills lower every pollution by 1.
    private const int KillsPerLeaf = 10;
    private bool leafKills;
    private int leavesCounted;

    private void Awake()
    {
        // Pressing a card (or a pair half) tints everything on it, not just
        // its background.
        AddTint(cardButtons);
        AddTint(topButtons);
        AddTint(bottomButtons);

        // How dark the panel makes the game behind the cards (the reveal fades it in).
        var dimmer = panel != null ? panel.GetComponent<Graphic>() : null;
        panelDimAlpha = dimmer != null ? dimmer.color.a : 0f;

        // The size each card has in the scene (the reveal grows them from nothing to it).
        cardRest = new Vector3[cardButtons.Length];
        for (int k = 0; k < cardButtons.Length; k++)
            cardRest[k] = cardButtons[k] != null ? cardButtons[k].transform.localScale : Vector3.one;

        // A card under the mouse breathes.
        if (cardsBreathe)
            foreach (Button card in cardButtons)
                if (card != null && card.GetComponent<CardBreathe>() == null)
                {
                    var b = card.gameObject.AddComponent<CardBreathe>();
                    b.lift = cardLift; b.breath = cardBreath; b.rate = cardBreathRate;
                    b.SetRest(card.transform.localScale);
                }
        // Light runs up the frame of the card (or half) the mouse is on.
        if (cardEdgeGlow)
        {
            AddEdgeGlow(cardButtons);
            AddEdgeGlow(topButtons);
            AddEdgeGlow(bottomButtons);
        }
        // On a pair card each half breathes by itself instead (the card stays still).
        if (cardsBreathe)
        {
            AddBreathe(topButtons);
            AddBreathe(bottomButtons);
        }

        BuildSkills();

        if (panel != null) panel.SetActive(false);
    }

    /// Every skill in the game, with what it does. (Also read in the
    /// Editor, outside Play, to list the skills in the Skill test box.)
    [Header("Pollution of the cards")]
    [Tooltip("Every card's pollution, as written in the skill list, is multiplied by this when it raises a meter...")]
    public float pollutionRiseScale = 3f;
    [Tooltip("...and by this when it lowers one. (The cards show the multiplied numbers.)")]
    public float pollutionDropScale = 2f;

    private void BuildSkills()
    {
        BuildSkillList();

        // The cards' pollution, scaled (each list once, even if two cards share it).
        var seen = new HashSet<PollutionChange[]>();
        foreach (SkillOption skill in allSkills)
        {
            ScalePollution(skill.pollution, seen);
            ScalePollution(skill.maxPollution, seen);
            if (skill.branches != null)
                foreach (SkillBranch branch in skill.branches) ScalePollution(branch.pollution, seen);
        }
    }

    private void ScalePollution(PollutionChange[] list, HashSet<PollutionChange[]> seen)
    {
        if (list == null || list.Length == 0 || !seen.Add(list)) return;
        for (int i = 0; i < list.Length; i++)
            list[i].amount *= list[i].amount > 0f ? pollutionRiseScale : pollutionDropScale;
    }

    private void BuildSkillList()
    {
        allSkills = new SkillOption[]
        {
            // ---- neutral: passive boosts, no pollution ----
            new SkillOption {
                skillName = "Light Step",
                description = "Move speed +5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { if (playerMove != null) playerMove.moveSpeed *= 1.05f; },
                smallText = "Move speed +2%.",
                small = () => { if (playerMove != null) playerMove.moveSpeed *= 1.02f; },
                maxBonus = "Every 5 s: Move Speed +50% for 2 s.",
                applyMax = () => { if (playerMove != null) { playerMove.burstEvery = 5f; playerMove.burstBonus = 0.5f; playerMove.burstSeconds = 2f; } }
            },
            new SkillOption {
                skillName = "Excited",
                description = "Skill cooldowns -5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.05f; },
                smallText = "Skill cooldowns -2%.",
                small = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.02f; },
                maxBonus = "Every 5th cast: Cooldown -2 s.",
                applyMax = () => { var st = Stats(); if (st != null) { st.castCut = 2f; st.castsPerCut = 5; } }
            },
            new SkillOption {
                skillName = "Gem Affinity",
                description = "Gem pickup range +33%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { if (playerXP != null) playerXP.pickupRadiusMultiplier += 0.33f; },
                smallText = "Gem pickup range +2%.",
                small = () => { if (playerXP != null) playerXP.pickupRadiusMultiplier += 0.02f; },
                maxBonus = "Level +1. Collect all gems.",
                applyMax = () =>
                {
                    foreach (var gem in FindObjectsOfType<ExpGem>()) gem.Attract();
                    // (JIM's fight taken up again: the level kept already has this one in it)
                    if (playerXP != null && !FourthWall.Regaining) playerXP.AddXp(Mathf.Max(0f, playerXP.XpToNextLevel - playerXP.xp) / Mathf.Max(0.01f, playerXP.xpGainMultiplier));
                }
            },
            new SkillOption {
                skillName = "Clean Pro",
                description = "All damage +5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { var st = Stats(); if (st != null) st.damageBonus += 0.05f; },
                smallText = "All damage +2%.",
                small = () => { var st = Stats(); if (st != null) st.damageBonus += 0.02f; },
                maxBonus = "Damage +15% vs enemies above 50% HP.",
                applyMax = () => { var st = Stats(); if (st != null) st.bonusVsHealthy = 0.15f; }
            },
            new SkillOption {
                skillName = "Agile",
                description = "Dodge chance +5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { var st = Stats(); if (st != null) st.dodgeChance += 0.05f; },
                smallText = "Dodge chance +2%.",
                small = () => { var st = Stats(); if (st != null) st.dodgeChance += 0.02f; },
                maxBonus = "Every 30 s: dodge the next hit.",
                applyMax = () => { var st = Stats(); if (st != null) st.sureDodgeEvery = 30f; }
            },
            new SkillOption {
                skillName = "Regenerate",
                description = "HP Regen +0.5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { if (playerHealth != null) playerHealth.regenPercentPerSecond += 0.005f; },
                smallText = "HP Regen +0.1%.",
                small = () => { if (playerHealth != null) playerHealth.regenPercentPerSecond += 0.001f; },
                maxBonus = "Below 20% HP: HP Regen +8% for 4 s.",
                applyMax = () => { if (playerHealth != null) { playerHealth.lowHpRegenPercent = 0.08f; playerHealth.lowHpThreshold = 0.2f; playerHealth.lowHpRegenSeconds = 4f; } }
            },
            new SkillOption {
                skillName = "Robust",
                description = "Max HP +5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { if (playerHealth != null) playerHealth.ApplyMaxHpBonus(playerHealth.maxHp * 0.05f); },
                smallText = "Max HP +2%.",
                small = () => { if (playerHealth != null) playerHealth.ApplyMaxHpBonus(playerHealth.maxHp * 0.02f); },
                maxBonus = "Level up: heal 30% Max HP.",
                applyMax = () => { if (playerHealth != null) playerHealth.levelUpHeal = 0.3f; }
            },
            new SkillOption {
                skillName = "Resilience",
                description = "Damage taken -5%.",
                category = Category.Neutral,
                pollution = NoPollution,
                apply = () => { if (playerHealth != null) playerHealth.ApplyDamageReduction(0.05f); },
                smallText = "Damage taken -2%.",
                small = () => { if (playerHealth != null) playerHealth.ApplyDamageReduction(0.02f); },
                maxBonus = "When hit: reflect 50% to nearby enemies.",
                applyMax = () => { if (playerHealth != null) { playerHealth.thornsFraction = 0.5f; playerHealth.thornsRadius = 3f; } }
            },
            // ---- auto-shot: fire rate (Fast / Sustainable pair) ----
            new SkillOption {
                skillName = "Rapid Fire",
                available = BlasterOn,
                description = "Fire Rate +25%.",
                category = Category.Fast,
                pollution = new[] { Waste(1f), Water(1f) },     // x Pollution Rise Scale (3): the card says +3 and +3
                apply = () => { if (playerShoot != null) playerShoot.fireRateMultiplier += 0.25f; },
                maxBonus = "Every shot fires twice.",
                applyMax = () => { if (playerShoot != null) playerShoot.burstCount = 2; }
            },
            new SkillOption {
                skillName = "Efficient Loader",
                available = BlasterOn,
                description = "Fire Rate +12%.",
                category = Category.Sustainable,
                pollution = new[] { Waste(-1.5f), Water(-1.5f) },   // x Pollution Drop Scale (2): the card says -3 and -3
                apply = () => { if (playerShoot != null) playerShoot.fireRateMultiplier += 0.12f; },
                maxBonus = "Standing still 2 s: Fire Rate +45%.",
                applyMax = () => { if (playerShoot != null) playerShoot.stillFireRateBonus = 0.45f; }
            },
            // ---- auto-shot: damage (Fast / Sustainable pair) ----
            new SkillOption {
                skillName = "Piercing Rounds",
                available = BlasterOn,
                description = "Shot Damage +20%. Pierce +1.",
                category = Category.Fast,
                pollution = new[] { Soil(4f / 3f), Air(4f / 3f) },   // x3: the card says +4 and +4
                apply = () => { if (playerShoot != null) { playerShoot.damageMultiplier += 0.20f; playerShoot.pierceLevel += 1; } },
                maxBonus = "Pierce all. Damage +10% per pierce (max +50%).",
                applyMax = () => { if (playerShoot != null) playerShoot.pierceAll = true; }
            },
            new SkillOption {
                skillName = "Recycled Rounds",
                available = BlasterOn,
                description = "Shot Damage +15%.",
                category = Category.Sustainable,
                pollution = new[] { Waste(-2.5f), Air(-1f) },    // x2: the card says -5 and -2
                apply = () => { if (playerShoot != null) playerShoot.damageMultiplier += 0.15f; },
                maxBonus = "Every 5 kills: Waste -1.",
                applyMax = () => { recyclingKills = true; }
            },
            new SkillOption {
                skillName = "Floating Shards",
                description = "Shards orbit you and damage enemies they touch.",
                upgrade = next => "Shard +1.",
                category = Category.Fast,
                pollution = new[] { Waste(2) },
                apply = () => { if (playerOrbShield != null) playerOrbShield.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Tainted Core",
                        description = "Shards merge into one. Damage +250%.",
                        category = Category.Fast,
                        pollution = new[] { Waste(4), Soil(3) },
                        apply = () => { if (playerOrbShield != null) { playerOrbShield.merged = true; playerOrbShield.damageMultiplier = 3.5f; } }
                    },
                    new SkillBranch {
                        branchName = "Shard Collector",
                        description = "Shard +1.",
                        category = Category.Neutral,
                        pollution = new[] { Waste(1), Soil(-1) },
                        apply = () => { if (playerOrbShield != null) playerOrbShield.extraShards = 1; }
                    },
                    new SkillBranch {
                        branchName = "Pure Shards",
                        description = "Shard -1. Two counter-spinning rings. Spin Speed +50%.",
                        category = Category.Sustainable,
                        pollution = new[] { Waste(-2) },
                        apply = () => { if (playerOrbShield != null) { playerOrbShield.extraShards = -1; playerOrbShield.twoRings = true; playerOrbShield.speedMultiplier = 1.5f; } }
                    },
                }
            },
            new SkillOption {
                skillName = "Scrap Scatter",
                available = BlasterOn,
                description = "Shot Targets +1.",
                category = Category.Fast,
                pollution = new[] { Waste(4f / 3f), Air(1f) },   // x3: the card says +4 and +3
                apply = () => { if (playerShoot != null) playerShoot.extraTargets += 1; },
                maxBonus = "On hit: split into 3 fragments.",
                applyMax = () => { if (playerShoot != null) playerShoot.fragmentCount = 3; }
            },
            new SkillOption {
                skillName = "Land Mine",
                description = "Mine every 2 s (max 3). Explodes on touch.",
                upgrade = next => "Damage +6. Area +0.4 m.",
                category = Category.Fast,
                pollution = new[] { Soil(4f / 3f), Waste(1) },   // x Pollution Rise Scale (3): the card says +4 and +3
                apply = () => { if (playerMineDropper != null) playerMineDropper.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Nuclear Blast",
                        description = "Max 1 mine, laid half as often. Damage x3, Area x2. Radiation 1.5 s.",
                        category = Category.Fast,
                        pollution = new[] { Air(7f / 3f), Soil(7f / 3f) },   // x3: the card says +7 and +7
                        apply = () =>
                        {
                            if (playerMineDropper == null) return;
                            playerMineDropper.mineCapChange = -2;
                            playerMineDropper.dropEveryMultiplier = 2f;
                            playerMineDropper.mineSizeMultiplier = 2f;
                            playerMineDropper.blastDamageMultiplier = 3f;
                            playerMineDropper.blastRadiusMultiplier = 2f;
                            playerMineDropper.radiationSeconds = 1.5f;
                        }
                    },
                    new SkillBranch {
                        branchName = "Modified Mine",
                        description = "Blast Area x1.3.",
                        category = Category.Neutral,
                        pollution = new[] { Soil(1), Waste(1), Air(1) },
                        apply = () => { if (playerMineDropper != null) playerMineDropper.blastRadiusMultiplier = 1.3f; }
                    },
                    new SkillBranch {
                        branchName = "Purifying Mine",
                        description = "Blast: stun 2 s.",
                        category = Category.Sustainable,
                        pollution = new[] { Air(-2), Soil(-2) },
                        apply = () => { if (playerMineDropper != null) playerMineDropper.stunSeconds = 2f; }
                    },
                }
            },
            new SkillOption {
                skillName = "Corrosive Cloud",
                description = "Releases a toxic cloud that deals damage over time.",
                upgrade = next => next == 3 || next == 5 ? "Cloud +1. Area +0.4 m." : "Damage +20%. Area +0.4 m.",   // (PlayerCloud.cloudsByLevel: 1 / 1 / 2 / 2 / 3)
                category = Category.Fast,
                pollution = new[] { Air(4f / 3f), Soil(1) },   // x3: the card says +4 and +3
                apply = () => { if (playerCloud != null) playerCloud.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Corrosion Fog",
                        description = "Clouds merge into one. Area x1.5, Damage x1.5.",
                        category = Category.Fast,
                        pollution = new[] { Air(4) },
                        apply = () => { if (playerCloud != null) { playerCloud.merged = true; playerCloud.radiusMultiplier = 1.5f; playerCloud.damageMultiplier = 1.5f; } }
                    },
                    new SkillBranch {
                        branchName = "Miasma Zone",
                        description = "Cloud +1.",
                        category = Category.Neutral,
                        pollution = new[] { Air(1) },
                        apply = () => { if (playerCloud != null) playerCloud.extraClouds += 1; }
                    },
                    new SkillBranch {
                        branchName = "Carbon Capture",
                        description = "Cloud Damage -20%. Clouds pull enemies in. Every 3 clouds: Air -1.",
                        category = Category.Sustainable,
                        pollution = new[] { Air(-2) },
                        apply = () => { if (playerCloud != null) { playerCloud.damageMultiplier = 0.8f; playerCloud.pullSpeed = 1.5f; playerCloud.cloudsPerAirRecovery = 3; } }
                    },
                }
            },
            new SkillOption {
                skillName = "Vine Spirit",
                description = "A spirit shoots spikes at the nearest enemy.",
                upgrade = next => "Damage +5. Fire Rate +20%.",
                category = Category.Sustainable,
                pollution = new[] { Air(-1), Water(-1), Waste(-1), Soil(-1) },
                apply = () => { if (playerVines != null) playerVines.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Acid Spikes",
                        description = "Spike Damage +50%. Hits splash the same damage within 3 m.",
                        category = Category.Fast,
                        pollution = new[] { Soil(2), Water(2) },
                        apply = () => { if (playerVines != null) { playerVines.damageMultiplier = 1.5f; playerVines.splashFraction = 1f; playerVines.splashRadius = 3f; } }
                    },
                    new SkillBranch {
                        branchName = "Rapid Growth",
                        description = "Spirit +1. Each aims at a different enemy. Damage 75%.",
                        category = Category.Neutral,
                        pollution = NoPollution,
                        apply = () => { if (playerVines != null) { playerVines.extraPods = 1; playerVines.damageMultiplier = 0.75f; } }
                    },
                    new SkillBranch {
                        branchName = "Healing Bloom",
                        description = "Spike kills drop a flower (6 s): heal 3 HP. Every 5 flowers: Soil -1.",
                        category = Category.Sustainable,
                        pollution = new[] { Water(-2), Soil(-1) },
                        apply = () => { if (playerVines != null) playerVines.healingBloom = true; }
                    },
                }
            },
            new SkillOption {
                skillName = "Air Pulse",
                description = "Releases a blast that knocks enemies back.",
                upgrade = next => "Damage +5. Area +1 m.",
                category = Category.Sustainable,
                pollution = new[] { Air(-3) },
                apply = () => { if (playerPulse != null) playerPulse.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Compressed Air Blades",
                        description = "No knockback. 12 piercing air blades. Range +25%. Damage +200%.",
                        category = Category.Fast,
                        pollution = new[] { Air(2), Soil(2) },
                        apply = () => { if (playerPulse != null) playerPulse.blades = true; }
                    },
                    new SkillBranch {
                        branchName = "Aftershock",
                        description = "Second blast: 60% Area and Damage.",
                        category = Category.Neutral,
                        pollution = NoPollution,
                        apply = () => { if (playerPulse != null) playerPulse.aftershock = true; }
                    },
                    new SkillBranch {
                        branchName = "Tailwind",
                        description = "Each blast: Move Speed +10% for 4 s.",
                        category = Category.Sustainable,
                        pollution = new[] { Air(-3), Soil(-2) },
                        apply = () => { if (playerPulse != null) playerPulse.tailwindBonus = 0.1f; }
                    },
                }
            },
            new SkillOption {
                skillName = "Guardian Drone",
                description = "Launches an exploding drone at enemies at intervals. Pick up its scrap: shorter drone cooldown.",
                upgrade = next => "Damage +6. Drone Cooldown -5%.",
                category = Category.Fast,
                pollution = new[] { Waste(1f), Water(4f / 3f) },   // x Pollution Rise Scale (3): the card says +3 and +4
                apply = () => { var d = Drones(); if (d != null) d.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Scorched Earth Strike",
                        description = "No scrap. Max 8 drones. Build Speed x8. When full: launch all, one per 0.25 s.",
                        category = Category.Fast,
                        pollution = new[] { Waste(4) },
                        apply = () =>
                        {
                            var d = Drones();
                            if (d == null) return;
                            d.noScrap = true;
                            d.salvoWhenFull = true;
                            d.storageMultiplier = 2;
                            d.buildTimeMultiplier = 1f / 8f;
                        }
                    },
                    new SkillBranch {
                        branchName = "Mass Production",
                        description = "Build Time -10%. Max drones +1.",
                        category = Category.Neutral,
                        pollution = NoPollution,
                        apply = () => { var d = Drones(); if (d != null) { d.buildTimeMultiplier = 0.9f; d.extraStorage = 1; } }
                    },
                    new SkillBranch {
                        branchName = "Closed-Loop Recycling",
                        description = "Scrap is recovered automatically. Every 2 recoveries: Waste -1.",
                        category = Category.Sustainable,
                        pollution = NoPollution,
                        apply = () => { var d = Drones(); if (d != null) { d.autoRecover = true; d.recoveriesPerWaste = 2; } }
                    },
                }
            },
            new SkillOption {
                skillName = "Rainfall",
                description = "Rain follows you and slows enemies.",
                upgrade = next => "Damage +3 / s. Area +33%.",
                category = Category.Sustainable,
                pollution = new[] { Air(-1), Soil(-1), Water(-1) },
                apply = () => { var r = Rain(); if (r != null) r.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Sulfur Rain",
                        description = "Rain Damage x1.5. No slow.",
                        category = Category.Fast,
                        pollution = new[] { Air(3), Water(3) },
                        apply = () => { var r = Rain(); if (r != null) { r.damageMultiplier = 1.5f; r.noSlow = true; r.sulfur = true; } }
                    },
                    new SkillBranch {
                        branchName = "Cloud Seeding",
                        description = "Rain Area +55%.",
                        category = Category.Neutral,
                        pollution = new[] { Waste(1), Water(1) },
                        apply = () => { var r = Rain(); if (r != null) r.extraClouds = 4; }
                    },
                    new SkillBranch {
                        branchName = "Blessed Rain",
                        description = "Damage +10%. Every 2 rains: Soil -1, Air -1.",
                        category = Category.Sustainable,
                        pollution = NoPollution,
                        apply = () => { var r = Rain(); if (r != null) { r.Bless(0.1f); r.wavesPerRecovery = 2; } }
                    },
                }
            },
            new SkillOption {
                skillName = "Purifying Shield",
                description = "Blocks 1 hit.",
                upgrade = next => next == 3 ? "Recharge -10%. Shield +1." : "Recharge -10%.",
                category = Category.Sustainable,
                pollution = new[] { Air(-1), Water(-1), Waste(-1), Soil(-1) },
                apply = () => { var sh = Shield(); if (sh != null) sh.level += 1; },
                branches = new[]
                {
                    new SkillBranch {
                        branchName = "Energy Backlash",
                        description = "Shield hit: 50 Damage within 10 m.",
                        category = Category.Fast,
                        pollution = new[] { Air(4) },
                        apply = () => { var sh = Shield(); if (sh != null) { sh.burstDamage = 50f; sh.burstRadius = 10f; } }
                    },
                    new SkillBranch {
                        branchName = "Energy Frame",
                        description = "Shield +1.",
                        category = Category.Neutral,
                        pollution = NoPollution,
                        apply = () => { var sh = Shield(); if (sh != null) sh.extraShields = 1; }
                    },
                    new SkillBranch {
                        branchName = "Energy Feedback",
                        description = "Blocks a lethal hit: heal 50% HP. Ready again when all shields are charged. Next recharge +20%.",
                        category = Category.Sustainable,
                        pollution = new[] { Air(-2) },
                        apply = () => { var sh = Shield(); if (sh != null) sh.lastStand = true; }
                    },
                }
            },
            // ---- Flamethrower (the second character's weapon): all Fast; any two
            //      of the four share a card, drawn at random ----
            new SkillOption {
                skillName = "Pressurized Tank",
                description = "Flame damage +30%.",
                category = Category.Fast,
                group = "Flamethrower",
                available = FlamethrowerOn,
                maxOnly = true,
                pollution = new[] { Air(2f) },                 // x Pollution Rise Scale (3): the card says +6
                apply = () => { var f = Flamethrower(); if (f != null) f.damageMultiplier += 0.3f; },
                maxBonus = "High-Pressure Butane: straight jet. Width -33%, Spray Time -20%, Damage +200%.",
                maxPollution = new[] { Air(10f / 3f) },      // x3: +10
                applyMax = () =>
                {
                    var f = Flamethrower();
                    if (f == null) return;
                    f.jet = true;
                    f.widthMultiplier *= 0.67f;
                    f.durationMultiplier *= 0.8f;
                    f.damageMultiplier += 2f;
                }
            },
            new SkillOption {
                skillName = "Refined Nozzle",
                description = "Flame Range +10%, Width +10%.",
                category = Category.Fast,
                group = "Flamethrower",
                available = FlamethrowerOn,
                maxOnly = true,
                pollution = new[] { Air(2f) },                 // x Pollution Rise Scale (3): the card says +6
                apply = () => { var f = Flamethrower(); if (f != null) { f.lengthMultiplier += 0.1f; f.widthMultiplier += 0.1f; } },
                maxBonus = "Don't Play with Fire!: +2 side flames at 1/3 size.",
                maxPollution = new[] { Air(10f / 3f) },      // x3: +10
                applyMax = () => { var f = Flamethrower(); if (f != null) f.sideFlames = true; }
            },
            new SkillOption {
                skillName = "Accelerant",
                description = "Flame Cooldown -20%, Spray Time +20%.",
                category = Category.Fast,
                group = "Flamethrower",
                available = FlamethrowerOn,
                maxOnly = true,
                pollution = new[] { Air(4f / 3f), Water(1f) },   // x3: +4 and +3
                apply = () => { var f = Flamethrower(); if (f != null) { f.cooldownMultiplier *= 0.8f; f.durationMultiplier += 0.2f; } },
                maxBonus = "Flame Damage rises while spraying (max +50% at 3 s).",
                maxPollution = new[] { Air(2f), Water(2f) },   // x3: +6 and +6
                applyMax = () => { var f = Flamethrower(); if (f != null) { f.rampBonus = 0.5f; f.rampSeconds = 3f; } }
            },
            new SkillOption {
                skillName = "Sticky Fuel",
                description = "Burn 3 s: 50% Flame Damage per second.",
                category = Category.Fast,
                group = "Flamethrower",
                available = FlamethrowerOn,
                maxOnly = true,
                pollution = new[] { Air(2f / 3f), Soil(2f / 3f), Water(2f / 3f) },   // x3: +2, +2 and +2
                apply = () => { var f = Flamethrower(); if (f != null) f.burnFraction += 0.5f; },
                maxBonus = "Overheat Detonation: fire kills explode for 50% Damage nearby.",
                maxPollution = new[] { Air(4f / 3f), Soil(4f / 3f), Waste(4f / 3f) },   // x3: +4, +4 and +4
                applyMax = () => { var f = Flamethrower(); if (f != null) f.blastFraction = 0.5f; }
            },
            // ---- Sapling Boomerang (the third character's weapon): all Sustainable; any two
            //      of the four share a card, drawn at random ----
            new SkillOption {
                skillName = "Second Sprout",
                description = "Sapling Damage +10%.",
                upgrade = next => next == 3 ? "Sapling Damage +10%. Sapling +1." : "Sapling Damage +10%.",
                category = Category.Sustainable,
                group = "Sapling Boomerang",
                available = BoomerangOn,
                maxOnly = true,
                pollution = new[] { Soil(-2) },
                apply = () =>
                {
                    var b = Boomerang();
                    if (b == null) return;
                    b.damageMultiplier += 0.1f;
                    sproutPicks++;
                    if (sproutPicks == 3) b.count += 1;
                },
                maxBonus = "Take Root: saplings whirl 2 s at max range. Damage +10%, Sapling +1.",
                maxPollution = new[] { Soil(-2), Water(-2) },
                applyMax = () =>
                {
                    var b = Boomerang();
                    if (b == null) return;
                    b.damageMultiplier += 0.1f;   // (the fifth level's own share, given here: this pick gives only what is written on it)
                    b.count += 1;
                    b.rootSeconds = 2f;
                }
            },
            new SkillOption {
                skillName = "Quick Regrowth",
                description = "Sapling cooldown -20%.",
                category = Category.Sustainable,
                group = "Sapling Boomerang",
                available = BoomerangOn,
                maxOnly = true,
                pollution = new[] { Air(-1), Water(-1), Waste(-1), Soil(-1) },
                apply = () => { var b = Boomerang(); if (b != null) b.cooldownMultiplier *= 0.8f; },
                maxBonus = "Photosynthesis: each sapling caught heals 1 HP.",
                maxPollution = new[] { Soil(-1), Water(-1), Waste(-1), Air(-3) },
                applyMax = () => { var b = Boomerang(); if (b != null) b.healOnCatch = 1f; }
            },
            new SkillOption {
                skillName = "Thorned Leaves",
                description = "Sapling re-hit delay -25%.",
                category = Category.Sustainable,
                group = "Sapling Boomerang",
                available = BoomerangOn,
                maxOnly = true,
                pollution = new[] { Waste(-2) },
                apply = () => { var b = Boomerang(); if (b != null) b.rehitMultiplier *= 0.75f; },
                maxBonus = "Entangle: hit enemies are slowed 35% for 3 s.",
                maxPollution = new[] { Waste(-3) },
                applyMax = () => { var b = Boomerang(); if (b != null) { b.slowFactor = 0.65f; b.slowSeconds = 3f; } }
            },
            new SkillOption {
                skillName = "Gliding Leaf",
                description = "Sapling Speed +20%, Range +20%.",
                category = Category.Sustainable,
                group = "Sapling Boomerang",
                available = BoomerangOn,
                maxOnly = true,
                pollution = new[] { Air(-1), Water(-1), Waste(-1), Soil(-1) },
                apply = () => { var b = Boomerang(); if (b != null) b.rangeMultiplier += 0.2f; },   // (20% further in the same time: 20% faster too)
                maxBonus = "Fallen Leaves: every 10 kills: All Pollution -1.",
                maxPollution = NoPollution,
                applyMax = () => { leafKills = true; }
            },
        };

        MakePair("Fire Rate", "Rapid Fire", "Efficient Loader");
        MakePair("Damage", "Piercing Rounds", "Recycled Rounds");
    }

    // ---------- skill test (Editor / development builds) ----------

    /// The skill list for the Inspector's Skill test box - built on the
    /// spot when the game isn't running.
    public SkillOption[] SkillListForEditor()
    {
        if (allSkills == null) BuildSkills();
        return allSkills;
    }

    /// The key a skill's max level is ticked under, and a branch's.
    public static string TestKey(SkillOption skill) { return skill.skillName; }
    public static string TestKey(SkillOption skill, SkillBranch branch) { return skill.skillName + "/" + branch.branchName; }

    private readonly HashSet<string> testApplied = new HashSet<string>();

    private void Start()
    {
        ApplyTestPicks();
        if (allSkills == null) BuildSkills();
        FourthWall.LevelBegins(this);
    }

    /// JIM's fight taken up again (FourthWall): one pick of the run that led to it is made once more - "S:skill",
    /// "B:skill|branch" or "M:skill" (a small bonus) - as PickSkill and PickBranch make it, without the cards, the
    /// sounds or the pollution.
    public void Regain(string pick)
    {
        if (allSkills == null || pick == null || pick.Length < 3 || pick[1] != ':') return;
        string what = pick.Substring(2), branchName = null;
        int cut = what.IndexOf('|');
        if (cut >= 0) { branchName = what.Substring(cut + 1); what = what.Substring(0, cut); }

        SkillOption skill = null;
        foreach (SkillOption s in allSkills) if (s.skillName == what) { skill = s; break; }
        if (skill == null) return;

        if (pick[0] == 'S')
        {
            if (skill.IsMaxed) return;
            if (skill.pair != null) { skill.pair.fast.level++; skill.pair.sustainable.level++; }
            else skill.level++;
            if (!(skill.maxOnly && skill.IsMaxed)) skill.apply?.Invoke();
            if (skill.IsMaxed) skill.applyMax?.Invoke();
        }
        else if (pick[0] == 'B' && skill.branches != null && skill.chosenBranch == null)
        {
            foreach (SkillBranch b in skill.branches)
                if (b.branchName == branchName) { skill.chosenBranch = b; b.apply?.Invoke(); break; }
        }
        else if (pick[0] == 'M') skill.small?.Invoke();
    }

    /// Gives every ticked skill at once: the skill goes straight to Lv 5
    /// (each level's effect, then its max bonus) and a ticked branch is
    /// chosen. Runs at the start of Play and again whenever something new
    /// is ticked while playing; what is already given stays (untick and
    /// restart Play to lose it).
    private void ApplyTestPicks()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!testSkills || testPicks == null || allSkills == null) return;

        foreach (SkillOption skill in allSkills)
        {
            SkillBranch branch = null;
            if (skill.branches != null)
                foreach (SkillBranch b in skill.branches)
                    if (testPicks.Contains(TestKey(skill, b))) { branch = b; break; }

            bool wanted = branch != null || testPicks.Contains(TestKey(skill));
            if (!wanted) continue;

            string key = branch != null ? TestKey(skill, branch) : TestKey(skill);
            if (testApplied.Contains(key)) continue;
            testApplied.Add(key);

            if (skill.available != null && !skill.available())
            {
                Debug.LogWarning("Skill test: '" + skill.skillName + "' isn't available to this character - skipped.");
                continue;
            }
            if (branch != null && skill.chosenBranch != null && skill.chosenBranch != branch)
            {
                Debug.LogWarning("Skill test: '" + skill.skillName + "' already has the branch '" + skill.chosenBranch.branchName
                               + "' this run - restart Play to see '" + branch.branchName + "'.");
                continue;
            }

            TestRaiseToMax(skill);
            if (branch != null && skill.chosenBranch == null)
            {
                skill.chosenBranch = branch;
                branch.apply?.Invoke();
                if (testPollution && PollutionManager.Instance != null) PollutionManager.Instance.Apply(branch.pollution);
            }
            Debug.Log("Skill test: " + skill.skillName + " Lv " + MaxLevel + (branch != null ? " - " + branch.branchName : ""));
        }
#endif
    }

    /// Cheat mode (CheatMode, in a build too): 'skill' goes straight to Lv 5 - each level's effect, then its max
    /// bonus - and 'branch', if one is given and the skill has none yet, is chosen. No pollution comes of it.
    /// False if it can't be done (not this character's skill, or it has another branch already).
    public bool CheatGive(SkillOption skill, SkillBranch branch)
    {
        if (skill == null) return false;
        if (skill.available != null && !skill.available()) return false;
        if (branch != null && skill.chosenBranch != null && skill.chosenBranch != branch) return false;

        bool pollutes = testPollution;
        testPollution = false;
        int had = skill.level;
        TestRaiseToMax(skill);
        testPollution = pollutes;
        // (noted like picks made on the cards: JIM's fight taken up again gives them back too)
        for (int i = had; i < skill.level; i++) FourthWall.Note("S:" + skill.skillName);
        if (branch != null && skill.chosenBranch == null)
        {
            FourthWall.Note("B:" + skill.skillName + "|" + branch.branchName);
            skill.chosenBranch = branch;
            branch.apply?.Invoke();
        }
        return true;
    }

    /// The same as picking 'skill' until it is maxed, without the panel.
    private void TestRaiseToMax(SkillOption skill)
    {
        while (!skill.IsMaxed)
        {
            if (skill.pair != null)
            {
                skill.pair.fast.level++;
                skill.pair.sustainable.level++;
            }
            else skill.level++;

            bool usual = !(skill.maxOnly && skill.IsMaxed);
            if (usual) skill.apply?.Invoke();
            if (usual && testPollution && PollutionManager.Instance != null) PollutionManager.Instance.Apply(skill.pollution);

            if (!skill.IsMaxed) continue;
            skill.applyMax?.Invoke();
            if (testPollution && skill.maxPollution != null && PollutionManager.Instance != null)
                PollutionManager.Instance.Apply(skill.maxPollution);
        }
    }

    /// The player's PlayerDrones, added to the player the first time it is
    /// needed if the scene doesn't have one yet.
    private PlayerDrones Drones()
    {
        if (playerDrones != null) return playerDrones;

        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        if (player == null) return null;

        playerDrones = player.GetComponent<PlayerDrones>();
        if (playerDrones == null) playerDrones = player.AddComponent<PlayerDrones>();
        return playerDrones;
    }

    private PlayerRain Rain()
    {
        if (playerRain != null) return playerRain;

        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        if (player == null) return null;

        playerRain = player.GetComponent<PlayerRain>();
        if (playerRain == null) playerRain = player.AddComponent<PlayerRain>();
        return playerRain;
    }

    /// The player's shared stats (added if missing).
    private PlayerStats Stats()
    {
        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        return PlayerStats.For(player);
    }

    /// The Green Blaster is on this character (its skills are offered).
    private bool BlasterOn() => playerShoot != null && playerShoot.isActiveAndEnabled;

    /// The Flamethrower is on this character (its skills are offered).
    private bool FlamethrowerOn()
    {
        var f = Flamethrower();
        return f != null && f.isActiveAndEnabled;
    }

    /// The player's PlayerFlamethrower. It is never added: a character
    /// either carries it or not.
    /// The Sapling Boomerang is on this character (its skills are offered).
    private bool BoomerangOn()
    {
        var b = Boomerang();
        return b != null && b.enabled;
    }

    private PlayerBoomerang playerBoomerang;
    private int sproutPicks;   // times Second Sprout has been taken (one more sapling at the 3rd and the 5th)

    private PlayerBoomerang Boomerang()
    {
        if (playerBoomerang != null) return playerBoomerang;
        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        if (player == null) return null;
        playerBoomerang = player.GetComponent<PlayerBoomerang>();
        return playerBoomerang;
    }

    private PlayerFlamethrower Flamethrower()
    {
        if (playerFlamethrower != null) return playerFlamethrower;

        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        if (player == null) return null;

        playerFlamethrower = player.GetComponent<PlayerFlamethrower>();
        return playerFlamethrower;
    }

    private PlayerShield Shield()
    {
        if (playerShield != null) return playerShield;

        GameObject player = playerXP != null ? playerXP.gameObject : GameObject.FindGameObjectWithTag("Player");
        if (player == null) return null;

        playerShield = player.GetComponent<PlayerShield>();
        if (playerShield == null) playerShield = player.AddComponent<PlayerShield>();
        return playerShield;
    }

    private void MakePair(string title, string fastName, string sustainableName, string weapon = "Green Blaster")
    {
        var pair = new SkillPair { title = title, weapon = weapon, fast = FindSkill(fastName), sustainable = FindSkill(sustainableName) };
        pair.fast.pair = pair;
        pair.sustainable.pair = pair;
    }

    private SkillOption FindSkill(string skillName)
    {
        foreach (var s in allSkills)
            if (s.skillName == skillName) return s;
        throw new System.ArgumentException("No skill called " + skillName);
    }

    private static void AddEdgeGlow(Button[] cards)
    {
        if (cards == null) return;
        foreach (Button card in cards)
            if (card != null && card.GetComponent<CardEdgeGlow>() == null) card.gameObject.AddComponent<CardEdgeGlow>();
    }

    private void AddBreathe(Button[] halves)
    {
        if (halves == null) return;
        foreach (Button half in halves)
            if (half != null && half.GetComponent<CardBreathe>() == null)
            {
                var b = half.gameObject.AddComponent<CardBreathe>();
                b.lift = cardLift; b.breath = cardBreath; b.rate = cardBreathRate;
                b.SetRest(half.transform.localScale);
            }
    }

    private static void AddTint(Button[] buttons)
    {
        if (buttons == null) return;
        foreach (var b in buttons)
            if (b != null && b.GetComponent<TintWithButton>() == null) b.gameObject.AddComponent<TintWithButton>();
    }

    private void OnEnable()
    {
        EnemyChase.Killed += OnEnemyKilled;
    }

    private void OnDisable()
    {
        EnemyChase.Killed -= OnEnemyKilled;
    }

    private void OnEnemyKilled(EnemyChase enemy)
    {
        if (leafKills && PollutionManager.Instance != null)
        {
            leavesCounted++;
            if (leavesCounted % KillsPerLeaf == 0)
                foreach (PollutionType type in System.Enum.GetValues(typeof(PollutionType)))
                    PollutionManager.Instance.Add(type, -1f);
        }
        if (!recyclingKills) return;

        killsCounted++;
        if (killsCounted % KillsPerRecycle == 0 && PollutionManager.Instance != null)
            PollutionManager.Instance.Add(PollutionType.Waste, -1f);
    }

    public void OnPlayerLevelUp()
    {
        // (never over a player who is down)
        var who = GameObject.FindGameObjectWithTag("Player");
        var health = who != null ? who.GetComponent<PlayerHealth>() : null;
        if (health != null && health.IsDead) return;
        pendingLevelUps++;
        if (pendingLevelUps == 1) ShowPanel();
    }

    // ---------- fusions ----------

    /// Two skills both at Lv 5 make a fusion available: a gold card of its
    /// own, offered alone at the next level-up. "Not now" goes back to the
    /// ordinary cards for that level-up (the fusion is offered again at the
    /// next one); taking it is that level-up's pick.
    private class Fusion
    {
        public string fusionName, first, second, description;
        /// Empty: the two skills at Lv 5 are enough. Named: that skill must have taken this Lv 5 branch.
        public string firstBranch, secondBranch;
        public System.Action apply;
        public bool taken;
        /// True for a fusion that turns its two skills into one new skill: once taken, no other fusion can be made
        /// of either of them.
        public bool replaces;

        public string FirstName => string.IsNullOrEmpty(firstBranch) ? first : firstBranch;
        public string SecondName => string.IsNullOrEmpty(secondBranch) ? second : secondBranch;
    }

    /// 'skill' is at Lv 5 and, when the fusion asks for one, took that branch.
    private bool FusionHalf(string skill, string branch)
    {
        SkillOption s = FindSkill(skill);
        if (s == null || !s.IsMaxed) return false;
        return string.IsNullOrEmpty(branch) || (s.chosenBranch != null && s.chosenBranch.branchName == branch);
    }

    [Header("Fusions (two skills at Lv 5)")]
    [Tooltip("Off: no fusion is ever offered.")]
    public bool fusionsOn = true;
    public Color fusionColor = new Color(1f, 0.8f, 0.22f);
    [Tooltip("TEST: fusions are offered without the two skills being at Lv 5 (taking one still only does anything if the player has both skills).")]
    public bool testFusions;

    private Fusion[] fusions;
    private bool fusionDeclined;       // "Not now" was pressed for this level-up
    private Button fusionSkip;

    private void BuildFusions()
    {
        fusions = new[]
        {
            // Two Lv 5 branches made into one new skill (the two skills they came from stop).
            new Fusion {
                fusionName = "Black Zone", replaces = true, first = "Land Mine", firstBranch = "Nuclear Blast", second = "Corrosive Cloud", secondBranch = "Corrosion Fog",
                description = "Your mines and clouds become one skill: a black zone opens on the thickest crowd for 6 s. Enemies inside take the fog's damage and the radiation's together, and are irradiated - for 4 s they go on taking the radiation's damage and deal it to the enemies near them.",
                apply = () =>
                {
                    if (playerMineDropper != null) { playerMineDropper.ClearMines(); playerMineDropper.enabled = false; }
                    if (playerCloud != null) { playerCloud.ClearClouds(); playerCloud.enabled = false; }
                    GameObject p = playerMineDropper != null ? playerMineDropper.gameObject : playerCloud != null ? playerCloud.gameObject : GameObject.FindGameObjectWithTag("Player");
                    if (p != null && p.GetComponent<PlayerBlackZone>() == null) p.AddComponent<PlayerBlackZone>();
                } },
            new Fusion {
                fusionName = "Purifying Vortex", replaces = true, first = "Corrosive Cloud", firstBranch = "Carbon Capture", second = "Land Mine", secondBranch = "Purifying Mine",
                description = "Your clouds and mines become one skill: a whirlpool of clean light that follows you - faster the further you are from it. It draws enemies in to its eye and hurts them, and every few seconds it bursts for a mine's blast and stuns them for 2 s. Every 3 bursts that catch something: Air -1, Soil -1.",
                apply = () =>
                {
                    if (playerMineDropper != null) { playerMineDropper.ClearMines(); playerMineDropper.enabled = false; }
                    if (playerCloud != null) { playerCloud.ClearClouds(); playerCloud.enabled = false; }
                    GameObject p = playerMineDropper != null ? playerMineDropper.gameObject : playerCloud != null ? playerCloud.gameObject : GameObject.FindGameObjectWithTag("Player");
                    if (p != null && p.GetComponent<PlayerVortex>() == null) p.AddComponent<PlayerVortex>();
                } },
            new Fusion {
                fusionName = "Tainted Bulwark", replaces = true, first = "Purifying Shield", firstBranch = "Energy Frame", second = "Floating Shards", secondBranch = "Tainted Core",
                description = "Your shields and your core become one skill: you no longer block hits - a giant shield circles you instead, hitting for 3x the Tainted Core's damage. Each hit starts one of its 3 charges burning for 2 s; when all are spent it breaks and returns 8x sooner than a shield used to recharge.",
                apply = () =>
                {
                    PlayerShield shield = Shield();
                    if (shield != null) shield.StandDown();   // (its numbers are still read for the bulwark's charges and recharge)
                    if (playerOrbShield != null) { playerOrbShield.bulwarkShield = shield; playerOrbShield.merged = true; playerOrbShield.bulwark = true; }
                } },
            new Fusion {
                fusionName = "Needle Storm", replaces = true, first = "Vine Spirit", firstBranch = "Rapid Growth", second = "Guardian Drone", secondBranch = "Scorched Earth Strike",
                description = "Your vine spirits and drones become one skill: a single spirit that throws 20 exploding spikes out every way over 1.5 s, each hitting for a spike's damage and a drone's together, then rests five times as long as it used to between shots.",
                apply = () =>
                {
                    PlayerDrones drones = Drones();
                    if (drones != null) { drones.ClearDrones(); drones.enabled = false; }   // (its numbers are still read for the spikes' damage)
                    if (playerVines != null) { playerVines.barrageDrones = drones; playerVines.barrage = true; playerVines.damageMultiplier = 1f; }   // (one spirit again: Rapid Growth's 75% each is over)
                } },
            new Fusion {
                fusionName = "Sulfur Gale", replaces = true, first = "Air Pulse", firstBranch = "Tailwind", second = "Rainfall", secondBranch = "Sulfur Rain",
                description = "Your air pulse and rain become one skill: every blast hits for the rain's damage as well and rolls out as a ring of sulfur cloud that creeps on past its edge for 2 s, hurting what touches it every 0.25 s for the rain's damage.",
                apply = () =>
                {
                    PlayerRain rain = Rain();
                    if (playerPulse != null) { playerPulse.gale = true; playerPulse.galeRain = rain; }
                    if (rain != null) { rain.StopRain(); rain.enabled = false; }   // (its numbers are still read for the gale's damage)
                } },
        };
    }

    /// A fusion whose two skills are both at Lv 5 and that has not been taken, or null.
    private List<Fusion> FusionsReady()
    {
        var ready = new List<Fusion>();
        if (!fusionsOn) return ready;
        if (fusions == null) BuildFusions();
        foreach (Fusion f in fusions)
        {
            if (f.taken || UsedUp(f.first) || UsedUp(f.second)) continue;
            if (testFusions || (FusionHalf(f.first, f.firstBranch) && FusionHalf(f.second, f.secondBranch))) ready.Add(f);
            if (ready.Count >= cardButtons.Length) break;   // (no more than there are cards to show them on)
        }
        return ready;
    }

    [Tooltip("Cards say when a skill is the fusion partner of one the player has, and which fusion a Lv 5 branch leads to.")]
    public bool fusionHints = true;

    private string FusionMark(string words)
    {
        return "\n\n<color=#" + ColorUtility.ToHtmlStringRGB(fusionColor) + ">" + words + "</color>";
    }

    /// On a skill's card: the skills the player already has that it can be fused with (nothing if there are none).
    private string FusionHint(SkillOption pick)
    {
        if (!fusionHints || !offerFusions || !fusionsOn || pick == null) return "";   // (no fusion is offered: none is spoken of)
        if (fusions == null) BuildFusions();
        var partners = new List<string>();
        foreach (Fusion f in fusions)
        {
            if (f.taken || UsedUp(f.first) || UsedUp(f.second)) continue;
            string other = f.first == pick.skillName ? f.second : f.second == pick.skillName ? f.first : null;
            if (other == null || partners.Contains(other)) continue;
            SkillOption partner = FindSkill(other);
            if (partner != null && partner.level > 0) partners.Add(other);
        }
        return partners.Count == 0 ? "" : FusionMark("<b>FUSION PARTNER</b> of " + string.Join(" and ", partners.ToArray()));
    }

    /// On a Lv 5 branch's card: the fusion this branch leads to and what it needs from the other skill - unless
    /// that skill has already taken a different branch (then there is nothing to say).
    private string FusionHint(SkillOption skill, SkillBranch branch)
    {
        if (!fusionHints || !offerFusions || !fusionsOn || skill == null || branch == null) return "";
        if (fusions == null) BuildFusions();
        foreach (Fusion f in fusions)
        {
            if (f.taken || UsedUp(f.first) || UsedUp(f.second)) continue;
            bool isFirst = f.first == skill.skillName && f.firstBranch == branch.branchName;
            bool isSecond = f.second == skill.skillName && f.secondBranch == branch.branchName;
            if (!isFirst && !isSecond) continue;
            string otherSkill = isFirst ? f.second : f.first, otherBranch = isFirst ? f.secondBranch : f.firstBranch;
            SkillOption partner = FindSkill(otherSkill);
            if (partner != null && partner.chosenBranch != null)
            {
                if (partner.chosenBranch.branchName != otherBranch) continue;   // that way is closed
                return FusionMark("<b>" + Loc.T("FUSION READY: ") + Loc.T(f.fusionName) + "</b>\n" + Loc.T("you have ") + Loc.T(otherSkill) + " - " + Loc.T(otherBranch));
            }
            return FusionMark("<b>" + Loc.T("FUSION: ") + Loc.T(f.fusionName) + "</b>\n" + Loc.T("with ") + Loc.T(otherSkill) + " - " + Loc.T(otherBranch));
        }
        return "";
    }

    /// 'skill' has already been made into something else by a fusion that replaces its skills.
    private bool UsedUp(string skill)
    {
        foreach (Fusion f in fusions)
            if (f.taken && f.replaces && (f.first == skill || f.second == skill)) return true;
        return false;
    }

    /// The gold card, alone in the middle, with "Not now" under it.
    /// Dresses card 'middle' as the gold card of 'fusion'.
    private void FusionCard(int middle, Fusion fusion)
    {
        SetPairLayout(middle, false);
        if (nameTexts[middle] != null) nameTexts[middle].text = Loc.T(fusion.fusionName);
        SetCardIcon(middle, fusion.fusionName, Category.Neutral, true);
        SetShown(At(levelBallRows, middle), false);
        FillParts(middle, Category.Neutral, Loc.T("FUSION"), "<b>" + Loc.T(fusion.FirstName) + "  +  " + Loc.T(fusion.SecondName) + "</b>\n\n" + Loc.T(fusion.description), NoPollution);
        DressCard(middle, Category.Neutral);

        // Gold: the line round it, a warmer panel, its name, and the disc of a card without an icon.
        var card = cardButtons[middle];
        var face = card.GetComponent<Image>();
        if (face != null) { Color fill = Color.Lerp(flatPanelColor, fusionColor, 0.18f); fill.a = flatPanelColor.a; face.color = fill; }
        Transform line = card.transform.Find("FlatBorder");
        var lineImage = line != null ? line.GetComponent<Image>() : null;
        if (lineImage != null) lineImage.color = fusionColor;
        if (nameTexts[middle] != null) nameTexts[middle].color = fusionColor;
        Image icon = At(iconImages, middle);
        if (icon != null && IconFor(fusion.fusionName) == null)
        {
            icon.color = fusionColor;
            var initial = icon.GetComponentInChildren<TMP_Text>(true);
            if (initial != null) initial.color = new Color(0.12f, 0.09f, 0.02f);
        }
        // A fusion is always worth the diamond's size.
        card.transform.localScale = cardRest[middle];

        card.onClick.RemoveAllListeners();
        card.onClick.AddListener(() => PickFusion(fusion));
    }

    /// The gold cards: one alone in the middle, or every fusion that can be made now side by side, with "Not now" under them.
    private void ShowFusions(List<Fusion> ready)
    {
        Time.timeScale = 0f;
        if (panel != null) panel.SetActive(true);

        // One: the middle card. Two: the outer two. Three: all of them.
        int cards = cardButtons.Length, first = ready.Count == 1 ? cards / 2 : 0, step = ready.Count == 2 && cards >= 3 ? cards - 1 : 1;
        for (int i = 0; i < cards; i++) cardButtons[i].gameObject.SetActive(false);
        for (int n = 0; n < ready.Count; n++)
        {
            int at = Mathf.Min(cards - 1, first + n * step);
            cardButtons[at].gameObject.SetActive(true);
            FusionCard(at, ready[n]);
        }

        ShowFusionSkip(true);
        AudioManager.Play("CardAppear", 0.8f, 0f);
    }

    private void PickFusion(Fusion fusion)
    {
        AudioManager.Play("BranchPick");
        fusion.taken = true;
        fusion.apply?.Invoke();
        ShowFusionSkip(false);
        FinishLevelUp();
    }

    /// "Not now": the ordinary cards for this level-up instead.
    private void DeclineFusion()
    {
        ShowFusionSkip(false);
        fusionDeclined = true;
        ShowPanel();
    }

    private void ShowFusionSkip(bool show)
    {
        if (fusionSkip == null)
        {
            if (!show || panel == null) return;
            Image back = HudBuilder.CreateImage("FusionSkip", panel.transform, new Color(0.07f, 0.085f, 0.095f, 0.95f));
            back.sprite = FlatCardArt.Panel;
            back.type = Image.Type.Sliced;
            back.raycastTarget = true;
            HudBuilder.Pin(back.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -212f), new Vector2(230f, 34f));
            fusionSkip = back.gameObject.AddComponent<Button>();
            fusionSkip.targetGraphic = back;
            fusionSkip.onClick.AddListener(AudioManager.Click);
            fusionSkip.onClick.AddListener(DeclineFusion);
            TMP_Text label = HudBuilder.CreateText("Label", back.transform, 14f, TextAlignmentOptions.Center, flatTextColor);
            label.text = Loc.T("Not now  -  choose a skill");
            HudBuilder.Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
        }
        fusionSkip.gameObject.SetActive(show);
    }

    private void ShowPanel()
    {
        // (each level-up has its own swaps; the cards can be swapped only while they are the ordinary skill cards)
        bool dealtAgain = rerolling;   // (cards dealt again come as they are: no flight of light a second time)
        if (!rerolling) rerollsLeft = Mathf.Max(0, skillRerolls);
        rerolling = false;
        rerollOpen = false;
        ShowRerollHint();

        // A fusion comes first, by itself (unless it was just turned down for this level-up).
        List<Fusion> ready = fusionDeclined || !offerFusions ? null : FusionsReady();
        fusionDeclined = false;
        if (ready != null && ready.Count > 0) { ShowFusions(ready); return; }
        ShowFusionSkip(false);

        // The level this card is for (several level-ups can be waiting).
        int reached = playerXP != null ? playerXP.level - pendingLevelUps + 1 : 1;
        if (reached > skillCardsUntilLevel && ShowSmallBoosts()) return;

        // Maxed skills are never offered again. A pair goes in once (as its
        // Fast half) so it takes a single card, and so does a group (as its
        // first skill left; the card draws its two halves later).
        var pool = new List<SkillOption>();
        var groups = new HashSet<string>();
        foreach (var s in allSkills)
        {
            if (!Offerable(s) || (s.pair != null && s.pair.fast != s)) continue;
            if (s.group != null && !groups.Add(s.group)) continue;
            pool.Add(s);
        }

        if (pool.Count == 0)
        {
            // Everything is maxed: nothing to choose, so these level-ups pass
            // (and a panel still open from the previous pick closes).
            pendingLevelUps = 0;
            if (panel != null) panel.SetActive(false);
            Time.timeScale = 1f;
            return;
        }

        Time.timeScale = 0f;
        if (panel != null) panel.SetActive(true);

        var picks = new List<SkillOption>();
        int ownedDealt = 0;

        while (picks.Count < cardButtons.Length && pool.Count > 0)
        {
            // A skill the player already has comes up more often - but only so many of the cards may be such skills
            // (or a player with several would see nothing else), while there are others left to deal.
            bool ownedFull = ownedDealt >= Mathf.Max(0, ownedCardsAtMost);
            bool others = false;
            if (ownedFull) foreach (var s in pool) if (DealWeight(s) <= 1f) { others = true; break; }
            bool skipOwned = ownedFull && others;
            float total = 0f;
            foreach (var s in pool) if (!(skipOwned && DealWeight(s) > 1f)) total += DealWeight(s) * TalentBias(s);
            float roll = Random.value * total;
            int idx = -1;
            for (int k = 0; k < pool.Count; k++)
            {
                if (skipOwned && DealWeight(pool[k]) > 1f) continue;
                idx = k;
                roll -= DealWeight(pool[k]) * TalentBias(pool[k]);
                if (roll < 0f) break;
            }
            if (idx < 0) idx = pool.Count - 1;
            if (DealWeight(pool[idx]) > 1f) ownedDealt++;
            picks.Add(pool[idx]);
            pool.RemoveAt(idx);
        }

        // Fewer skills left than cards: hide the spare cards.
        for (int i = 0; i < cardButtons.Length; i++)
            cardButtons[i].gameObject.SetActive(i < picks.Count);

        for (int i = 0; i < picks.Count; i++)
        {
            SkillOption pick = picks[i];
            SkillPair pair = pick.group != null ? DrawGroupPair(pick.group, At(pairRoots, i) != null) : pick.pair;
            if (pick.group != null && pair == null) pick = OneOfGroup(pick.group); // one left, or no pair layout
            bool showPair = pair != null && At(pairRoots, i) != null;

            // No pair layout on this card yet: offer one side of the pair.
            if (pick.pair != null && !showPair)
                pick = Random.value < 0.5f ? pick.pair.fast : pick.pair.sustainable;

            SetPairLayout(i, showPair);
            if (showPair) FillPairCard(i, pair);
            else FillCard(i, pick);
        }

        ShowTestBranch();

        rerollOpen = true;
        ShowRerollHint();

        if (levelUpReveal && !dealtAgain) RevealCards(picks.Count);
    }

    /// "R - other cards", under the skill cards while they can be dealt again.
    private void ShowRerollHint()
    {
        bool show = rerollOpen && rerollsLeft > 0;
        if (rerollHint == null)
        {
            if (!show || panel == null) return;
            rerollHint = HudBuilder.CreateText("RerollHint", panel.transform, 12f, TMPro.TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f));
            HudBuilder.Pin(rerollHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(520f, 18f));
            rerollHint.characterSpacing = 6f;
        }
        rerollHint.gameObject.SetActive(show);
        if (show) rerollHint.text = Loc.T("R  -  REFRESH") + " (" + rerollsLeft + " " + Loc.T("LEFT") + ")";
    }

    /// The cards arrive as streaks of light flown out of the player (LevelUpReveal).
    private void RevealCards(int count)
    {
        if (panel == null) return;
        var canvas = panel.GetComponentInParent<Canvas>();
        Transform player = playerXP != null ? playerXP.transform : playerMove != null ? playerMove.transform : null;
        if (canvas == null || player == null || Camera.main == null) return;
        var canvasRect = (RectTransform)canvas.rootCanvas.transform;

        if (reveal == null)
        {
            // Its own layer over the game and the dimming, under the cards.
            var go = new GameObject("LevelUpReveal", typeof(RectTransform));
            go.transform.SetParent(panel.transform, false);
            HudBuilder.Stretch((RectTransform)go.transform, 0f, 0f, 0f, 0f);
            go.transform.SetAsFirstSibling();
            reveal = go.AddComponent<LevelUpReveal>();
        }
        var clicks = panel.GetComponent<CanvasGroup>();
        if (clicks == null) clicks = panel.AddComponent<CanvasGroup>();

        var cards = new RectTransform[count];
        var rest = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            cards[i] = (RectTransform)cardButtons[i].transform;
            rest[i] = cardRest[i];
            // A card (or half) still lifted from the last pick would hold its size against the reveal.
            foreach (CardBreathe b in cardButtons[i].GetComponentsInChildren<CardBreathe>(true)) b.Settle();
        }

        var who = player.GetComponent<PlayerCharacter>();
        int c = who != null ? who.current : 0;
        Color color = levelUpColors != null && levelUpColors.Length > 0 ? levelUpColors[Mathf.Clamp(c, 0, levelUpColors.Length - 1)] : Color.white;

        Vector2 from = ((RectTransform)reveal.transform).InverseTransformPoint(
            canvasRect.TransformPoint(LevelUpReveal.OnCanvas(canvasRect, player.position + Vector3.up * 0.6f)));
        reveal.Play(from, cards, rest, color, panel.GetComponent<Graphic>(), panelDimAlpha, clicks);
    }

    /// How likely 'entry' is to be dealt next to the others in the pool:
    /// more when the player has it already (for a group's card, any skill
    /// of the group; a pair shares its level).
    /// The Purifier talent: Sustainable skills are dealt more often.
    private static float TalentBias(SkillOption entry)
    {
        return entry.category == Category.Sustainable ? Mathf.Max(0.01f, Talents.SustainableBias) : 1f;
    }

    private float DealWeight(SkillOption entry)
    {
        bool owned = entry.level > 0;
        if (!owned && entry.group != null)
            foreach (var s in allSkills)
                if (s.group == entry.group && s.level > 0) { owned = true; break; }
        return owned ? Mathf.Max(0.01f, ownedSkillWeight) : 1f;
    }

    /// Past the level cap: three small passive boosts to choose from, which
    /// never run out. False if there is none to offer.
    private bool ShowSmallBoosts()
    {
        var pool = new List<SkillOption>();
        foreach (var s in allSkills)
            if (s.small != null) pool.Add(s);
        if (pool.Count == 0) return false;

        Time.timeScale = 0f;
        if (panel != null) panel.SetActive(true);

        int shown = 0;
        for (int i = 0; i < cardButtons.Length; i++)
        {
            cardButtons[i].gameObject.SetActive(pool.Count > 0);
            if (pool.Count == 0) continue;
            int idx = Random.Range(0, pool.Count);
            SkillOption pick = pool[idx];
            pool.RemoveAt(idx);
            shown++;

            SetPairLayout(i, false);
            if (nameTexts[i] != null) nameTexts[i].text = Loc.T(pick.skillName);
            SetCardIcon(i, pick.skillName, pick.category);
            ShowLevelBalls(i, pick.level, -1, pick.category);   // the skill's own level stays as it is
            FillParts(i, pick.category, "<b>" + Loc.T("BONUS") + "</b>", Loc.T(pick.smallText), NoPollution);
            DressCard(i, pick.category);
            cardButtons[i].onClick.RemoveAllListeners();
            cardButtons[i].onClick.AddListener(() =>
            {
                AudioManager.Play("SkillPick");
                FourthWall.Note("M:" + pick.skillName);
                pick.small.Invoke();
                FinishLevelUp();
            });
        }

        if (levelUpReveal) RevealCards(shown);
        return true;
    }

    private static bool Offerable(SkillOption s) => !s.IsMaxed && (s.available == null || s.available());

    /// Two different skills of the group still to be had, at random, as a
    /// made-up pair (the weapon is the group's name). Null when fewer than
    /// two are left or the card has no pair layout.
    private SkillPair DrawGroupPair(string group, bool hasPairLayout)
    {
        if (!hasPairLayout) return null;
        var left = new List<SkillOption>();
        foreach (var s in allSkills)
            if (s.group == group && Offerable(s)) left.Add(s);
        if (left.Count < 2) return null;

        int a = Random.Range(0, left.Count);
        int b = Random.Range(0, left.Count - 1);
        if (b >= a) b++;
        return new SkillPair { title = group, weapon = group, fast = left[a], sustainable = left[b], sharedLevel = false };
    }

    /// One skill of the group still to be had, at random.
    private SkillOption OneOfGroup(string group)
    {
        var left = new List<SkillOption>();
        foreach (var s in allSkills)
            if (s.group == group && Offerable(s)) left.Add(s);
        return left[Random.Range(0, left.Count)];
    }

    /// Switches card i between its usual single-skill look and the pair
    /// look (header + two clickable halves).
    private void SetPairLayout(int i, bool pair)
    {
        if (nameTexts[i] != null) nameTexts[i].gameObject.SetActive(!pair);
        if (descTexts[i] != null) descTexts[i].gameObject.SetActive(!pair);
        SetShown(IconSlot(i), !pair);
        SetShown(At(categoryTexts, i), !pair);
        SetShown(At(levelBallRows, i), !pair);
        SetShown(At(categoryImages, i), !pair);
        SetShown(At(levelTexts, i), !pair);
        SetShown(At(pollutionTexts, i), !pair);
        SetShown(At(pollutionRows, i), !pair);   // the single card's gem chips would show through between the halves
        cardButtons[i].interactable = !pair;
        // The mouse on a half would otherwise set the whole card breathing.
        var breathe = cardButtons[i].GetComponent<CardBreathe>();
        if (breathe != null) breathe.enabled = !pair;
        var edge = cardButtons[i].GetComponent<CardEdgeGlow>();
        if (edge != null) edge.enabled = !pair;   // on a pair card the light is on the half under the mouse
        if (At(pairRoots, i) != null) pairRoots[i].SetActive(pair);
    }

    private void FillCard(int i, SkillOption pick)
    {
        if (nameTexts[i] != null) nameTexts[i].text = Loc.T(pick.skillName);
        // The pick that takes a skill to Lv 5 wears its diamond icon, if it has one.
        string iconName = IconNameAt(pick, pick.level + 1);
        SetCardIcon(i, iconName, pick.category, iconName != pick.skillName);
        ShowLevelBalls(i, pick.level, pick.level, pick.category); // the next ball is the one this pick gives
        FillParts(i, pick.category, LevelText(pick), DescriptionOnPick(pick) + FusionHint(pick), PollutionOnPick(pick));

        DressCard(i, pick.category);

        cardButtons[i].onClick.RemoveAllListeners();
        cardButtons[i].onClick.AddListener(() => PickSkill(pick));
    }

    private void FillPairCard(int i, SkillPair pair)
    {
        // Both halves share the level, so either gives the header's text;
        // with balls on the halves the header is just what they upgrade.
        bool balls = At(topBallRows, i) != null || At(bottomBallRows, i) != null;
        if (At(pairHeaders, i) != null)
            pairHeaders[i].text = (balls || !pair.sharedLevel) && !string.IsNullOrEmpty(pair.weapon) ? Loc.T(pair.weapon) : Loc.T(pair.title) + "  " + LevelText(pair.fast);

        DressCard(i, Category.Neutral);
        if (flatCards) DressPairTray(i, pair);

        FillHalf(At(topButtons, i), At(topArtImages, i), At(topNames, i), At(topDescs, i), At(topIcons, i), At(topBallRows, i), At(topPollutionRows, i), pair.fast);
        FillHalf(At(bottomButtons, i), At(bottomArtImages, i), At(bottomNames, i), At(bottomDescs, i), At(bottomIcons, i), At(bottomBallRows, i), At(bottomPollutionRows, i), pair.sustainable);
    }

    /// A flat pair card: its own panel fades back to a quiet tray, so the two
    /// halves read as the cards; the weapon's icon sits beside the title
    /// (hidden when it has none).
    private void DressPairTray(int i, SkillPair pair)
    {
        var panelImage = cardButtons[i].GetComponent<Image>();
        if (panelImage != null) { Color c = panelImage.color; c.a *= pairTrayAlpha; panelImage.color = c; }
        Transform line = cardButtons[i].transform.Find("FlatBorder");
        var lineImage = line != null ? line.GetComponent<Image>() : null;
        if (lineImage != null) { Color c = lineImage.color; c.a = pairTrayLine; lineImage.color = c; }

        TMP_Text header = At(pairHeaders, i);
        if (header == null || header.transform.parent == null) return;
        Transform found = header.transform.parent.Find("Logo");
        var logo = found != null ? found.GetComponent<Image>() : null;
        if (logo == null) return;
        Sprite weaponIcon = IconFor(pair.weapon);
        logo.gameObject.SetActive(weaponIcon != null);
        if (weaponIcon == null) return;
        logo.sprite = weaponIcon;
        logo.color = Color.white;
        logo.preserveAspect = true;
        logo.raycastTarget = false;
        // At the card's top left corner, breaking out above its top edge.
        // (Worked out from the layout's own numbers, so it holds while the
        // card is still being grown in by the reveal.)
        var cardRect = (RectTransform)cardButtons[i].transform;
        Vector2 corner = new Vector2(cardRect.rect.xMin, cardRect.rect.yMax);
        for (Transform step = logo.transform.parent; step != null && step != cardRect; step = step.parent)
            corner -= (Vector2)step.localPosition;
        RectTransform r = logo.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(pairLogoSize, pairLogoSize);
        r.localPosition = new Vector3(corner.x + pairLogoSize * 0.5f + 6f, corner.y + pairLogoSize * (pairLogoOut - 0.5f), 0f);
    }

    private void FillHalf(Button button, Image artImage, TMP_Text nameText, TMP_Text descText, Image icon, Transform ballRow, Transform chips, SkillOption skill)
    {
        if (nameText != null) nameText.text = Loc.T(skill.skillName);
        string iconName = IconNameAt(skill, skill.level + 1);
        SetIcon(icon, iconName);
        if (icon != null) icon.rectTransform.localScale = Vector3.one * (iconName != skill.skillName ? branchIconScale : 1f);
        ShowBallRow(ballRow, skill.level, skill.level, skill.category);
        PollutionChange[] pollution = PollutionOnPick(skill);
        if (chips != null) ShowPollutionChips(chips, pollution);
        if (descText != null) descText.text = DescriptionOnPick(skill) + (chips == null ? "\n" + PollutionChange.Describe(pollution) : "");
        if (button == null) return;

        // The half wears its category's wide pair art, else its card base, or
        // is tinted. With an art image the art goes on that instead, and the
        // half's own Image stays only to take the clicks.
        Sprite art = skill.category == Category.Fast ? (fastPairBase != null ? fastPairBase : fastCardBase)
                   : skill.category == Category.Sustainable ? (sustainablePairBase != null ? sustainablePairBase : sustainableCardBase)
                   : (neutralPairBase != null ? neutralPairBase : neutralCardBase);
        var image = button.GetComponent<Image>();
        if (flatCards)
        {
            // The half is its own small flat card in its category's colour.
            Image face = artImage != null ? artImage : image;
            if (artImage != null)
            {
                artImage.raycastTarget = false;
                HangPast(artImage.rectTransform, null, Vector4.zero);
                if (image != null) image.color = Color.clear;   // invisible, still clickable
            }
            if (face != null) FlatPanel(face, button.transform, skill.category, artImage != null ? artImage.transform.GetSiblingIndex() + 1 : 0);
            FlatText(nameText, flatNameColor, 0f);
            FlatText(descText, flatTextColor, flatTextMaxSize);
            if (icon != null && icon.enabled) icon.color = Color.white;
            // The icons carry their own ring: the old disc behind them is not drawn.
            if (icon != null && icon.transform.parent != button.transform)
            {
                var disc = icon.transform.parent.GetComponent<Image>();
                if (disc != null) disc.enabled = false;
            }
        }
        else if (artImage != null)
        {
            SetArt(artImage, art);
            artImage.color = art != null ? Color.white : CategoryColor[skill.category];
            artImage.raycastTarget = false;
            HangPast(artImage.rectTransform, art, art != null ? OverhangFor(skill.category) : Vector4.zero);
            if (image != null) image.color = Color.clear; // invisible, still clickable
        }
        else if (image != null)
        {
            SetArt(image, art);
            image.color = art != null ? Color.white : CategoryColor[skill.category];
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => PickSkill(skill));
    }

    /// Card i's category, level, description and pollution: each into its
    /// own text when the card has one, otherwise folded into the
    /// description (the original single-text card).
    private void FillParts(int i, Category category, string level, string description, PollutionChange[] pollution)
    {
        TMP_Text categoryText = At(categoryTexts, i), levelText = At(levelTexts, i), pollutionText = At(pollutionTexts, i);

        string head = "";
        if (categoryText != null) categoryText.text = Loc.T(category.ToString().ToUpper());
        else if (categoryInDescription) head += "[" + category.ToString().ToUpper() + "]  ";
        if (levelText != null) levelText.text = level;
        else if (At(levelBallRows, i) == null) head += level; // the balls show it otherwise

        Transform chips = At(pollutionRows, i);
        if (chips != null) ShowPollutionChips(chips, pollution);
        if (pollutionText != null)
        {
            // With chips the text only speaks up when nothing changes.
            bool none = pollution == null || pollution.Length == 0;
            pollutionText.text = chips == null ? ColoredPollution(pollution) : none ? Loc.T("No pollution change") : "";
        }

        Image emblem = At(categoryImages, i);
        if (emblem != null)
        {
            Sprite sprite = EmblemFor(category);
            emblem.sprite = sprite;
            emblem.enabled = sprite != null;
        }

        if (descTexts[i] == null) return;
        // A skill that changes one of the player's stats wears that stat's icon before its words.
        StatIcons.Stat stat = StatIcons.Find(description);
        var marks = new List<StatIcons.Mark>();
        if (stat != StatIcons.Stat.None)
        {
            if (head.Length > 0) marks.Add(new StatIcons.Mark(StatIcons.Stat.None, StatIcons.Plain));
            marks.Add(new StatIcons.Mark(stat, Color.white));
            description = StatIcons.Room + description;
        }
        descTexts[i].text = (head.Length > 0 ? head + "\n" : "") + description +
                            (pollutionText == null && chips == null ? "\n\nPollution: " + PollutionChange.Describe(pollution) : ""); // chips or the text show it otherwise
        // (put there now, and again every frame while the cards are up: a card flies in and is laid out after this)
        if (cardMarks == null || cardMarks.Length != descTexts.Length) cardMarks = new List<StatIcons.Mark>[descTexts.Length];
        cardMarks[i] = marks;
        StatIcons.Place(descTexts[i], marks);
    }

    /// Card i's look for a category: its base art in its own colours when
    /// the category has one, otherwise the card's own sprite tinted the
    /// category colour.
    private void DressCard(int i, Category category)
    {
        var image = cardButtons[i].GetComponent<Image>();
        if (image == null) return;

        if (plainCardSprites == null || plainCardSprites.Length != cardButtons.Length)
        {
            plainCardSprites = new Sprite[cardButtons.Length];
            for (int k = 0; k < cardButtons.Length; k++)
            {
                var img = cardButtons[k] != null ? cardButtons[k].GetComponent<Image>() : null;
                plainCardSprites[k] = img != null ? img.sprite : null;
            }
        }

        if (flatCards)
        {
            FlatPanel(image, cardButtons[i].transform, category, 0);
            FlatText(At(nameTexts, i), flatNameColor, 0f);
            FlatText(At(descTexts, i), flatTextColor, flatTextMaxSize);
            FlatText(At(pairHeaders, i), flatNameColor, 0f);
            FlatText(At(categoryTexts, i), FlatColor(category), 0f);
            FlatText(At(levelTexts, i), flatTextColor, 0f);
            FlatText(At(pollutionTexts, i), flatTextColor, 0f);
            return;
        }

        Sprite art = category == Category.Fast ? fastCardBase : category == Category.Sustainable ? sustainableCardBase : neutralCardBase;
        if (art != null)
        {
            image.sprite = art;
            image.color = Color.white;
        }
        else
        {
            image.sprite = plainCardSprites[i];
            image.color = CategoryColor[category];
        }
    }

    /// One chip per pollution change: the type's logo and "+4" / "-4" in
    /// the up or down colour. Chips left over are hidden.
    private void ShowPollutionChips(Transform row, PollutionChange[] changes)
    {
        int count = changes != null ? changes.Length : 0;
        int k = 0;
        foreach (var chip in row.GetComponentsInChildren<Transform>(true))
        {
            if (chip.parent != row) continue; // only the row's own chips
            bool used = k < count;
            chip.gameObject.SetActive(used);
            if (used)
            {
                PollutionChange change = changes[k];
                Image logo = null;
                foreach (var img in chip.GetComponentsInChildren<Image>(true))
                    if (img.transform != chip) { logo = img; break; }
                if (logo == null) logo = chip.GetComponent<Image>();
                if (logo != null) logo.sprite = LogoFor(change.type);

                TMP_Text amount = chip.GetComponentInChildren<TMP_Text>(true);
                if (amount != null)
                {
                    amount.text = (change.amount >= 0f ? "+" : "-") + Mathf.Abs(change.amount).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    amount.color = change.amount > 0f ? pollutionUpColor : pollutionDownColor;
                }
            }
            k++;
        }
    }

    private Sprite LogoFor(PollutionType type)
    {
        switch (type)
        {
            case PollutionType.Air: return airLogo;
            case PollutionType.Water: return waterLogo;
            case PollutionType.Waste: return wasteLogo;
            default: return soilLogo;
        }
    }

    /// "Waste +8  Soil -1", each type in its HUD colour.
    public static string ColoredPollution(PollutionChange[] changes)
    {
        if (changes == null || changes.Length == 0) return Loc.T("No pollution change");
        var parts = new string[changes.Length];
        for (int i = 0; i < changes.Length; i++)
        {
            Color c = PollutionPalette.ColorOf(changes[i].type);
            string hex = ((int)(c.r * 255f)).ToString("X2") + ((int)(c.g * 255f)).ToString("X2") + ((int)(c.b * 255f)).ToString("X2");
            parts[i] = "<color=#" + hex + ">" + PollutionChange.Describe(new[] { changes[i] }) + "</color>";
        }
        return string.Join("  ", parts);
    }

    /// Card i's level balls: the first 'owned' lit, ball 'next' (the level
    /// this pick gives, -1 for none) lit and pulsing, the rest dim.
    private void ShowLevelBalls(int i, int owned, int next, Category category)
    {
        ShowBallRow(At(levelBallRows, i), owned, next, category);
    }

    private void ShowBallRow(Transform row, int owned, int next, Category category)
    {
        if (row == null) return;
        pulsingBalls.Remove(row);

        int count = 0;
        foreach (var each in row.GetComponentsInChildren<Image>())
            if (each.transform.parent == row) count++;

        int k = 0;
        foreach (var ball in row.GetComponentsInChildren<Image>())
        {
            if (ball.transform.parent != row) continue; // only the row's own balls
            bool gem = flatCards && lastDotDiamond && k == count - 1;   // the last level
            SetArt(ball, gem ? FlatCardArt.Diamond : flatCards ? FlatCardArt.Disc : ballSprite != null ? ballSprite : EmblemFor(category));
            Color lit = flatCards ? (category == Category.Neutral ? Color.Lerp(flatNeutralColor, Color.white, neutralDotWhite) : FlatColor(category))
                      : category == Category.Fast ? fastBallColor : category == Category.Sustainable ? sustainableBallColor : neutralBallColor;
            bool on = k < owned || k == next;
            ball.color = on ? lit : flatCards ? new Color(1f, 1f, 1f, 0.16f) : ballEmptyColor;

            // Its glow: only round lit balls, in their colour.
            Color glowColor = lit;
            glowColor.a *= flatCards ? flatDotGlow : ballGlowAlpha;
            foreach (var glow in ball.GetComponentsInChildren<Image>())
            {
                if (glow == ball) continue;
                if (flatCards) SetArt(glow, FlatCardArt.Glow);
                glow.enabled = on && glowColor.a > 0f;
                glow.color = glowColor;
                glow.raycastTarget = false;
            }
            ballRest[ball] = gem ? diamondSize : 1f;
            ball.transform.localScale = Vector3.one * ballRest[ball];
            if (k == next) pulsingBalls[row] = ball;
            k++;
        }
    }

    /// The level-up screen pauses the game, so the pulse runs on real time.
    private void Update()
    {
#if UNITY_EDITOR
        if (testSkills) ApplyTestPicks();   // something ticked while playing
#endif
        if (panel != null && !panel.activeSelf) return;
        if (cardMarks != null)
            for (int i = 0; i < cardMarks.Length && i < descTexts.Length; i++)
                if (cardMarks[i] != null && descTexts[i] != null && descTexts[i].gameObject.activeInHierarchy) StatIcons.Place(descTexts[i], cardMarks[i]);
        // A card is taken by a click only. (A button clicked once stays the 'selected' one, and Unity then presses
        // it again for Space or Enter - the altar's key - so nothing is left selected while the cards are up.)
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (!PauseMenu.Peeking && events != null && events.currentSelectedGameObject != null) events.SetSelectedGameObject(null);
        // The skill cards dealt again, once a level-up.
        if (rerollOpen && rerollsLeft > 0 && !PauseMenu.Peeking && Input.GetKeyDown(KeyCode.R))   // (not while the stats are open over the cards)
        {
            rerollsLeft--;
            rerolling = true;
            AudioManager.Click();
            ShowPanel();
            return;
        }
        float grow = 1f + ballPulseSize * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * ballPulseSpeed));
        foreach (var ball in pulsingBalls.Values)
            if (ball != null) ball.transform.localScale = Vector3.one * (grow * (ballRest.TryGetValue(ball, out float size) ? size : 1f));
    }

    /// Card i's icon; with none for this skill its whole slot (hole art
    /// and all) is hidden.
    /// The colour that stands for a category on the flat cards.
    private Color FlatColor(Category category)
    {
        return category == Category.Fast ? flatFastColor : category == Category.Sustainable ? flatSustainableColor : flatNeutralColor;
    }

    /// Makes 'image' a flat card panel of 'category': the dark rounded
    /// panel, faintly in the category's colour, with a line of that colour
    /// round it (an Image of its own, made once, kept behind the card's
    /// contents - 'behind' is how many things stay behind it).
    private void FlatPanel(Image image, Transform card, Category category, int behind)
    {
        Color accent = FlatColor(category);
        image.sprite = FlatCardArt.Panel;
        image.type = Image.Type.Sliced;
        Color fill = Color.Lerp(flatPanelColor, accent, flatPanelTint);
        fill.a = flatPanelColor.a;
        image.color = fill;

        Transform found = card.Find("FlatBorder");
        Image border = found != null ? found.GetComponent<Image>() : null;
        if (border == null)
        {
            border = HudBuilder.CreateImage("FlatBorder", card, Color.white);
            HudBuilder.Stretch(border.rectTransform, 0f, 0f, 0f, 0f);
            border.sprite = FlatCardArt.Outline;
            border.type = Image.Type.Sliced;
            border.raycastTarget = false;
            // Not laid out with the card's other children, if it has a layout.
            border.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        border.transform.SetSiblingIndex(Mathf.Min(behind, card.childCount - 1));
        border.color = accent;
    }

    /// A text of a flat card: its colour, and (above 0) the biggest its letters may get.
    private static void FlatText(TMP_Text text, Color color, float maxSize)
    {
        if (text == null) return;
        text.color = color;
        if (maxSize <= 0f) return;
        text.enableAutoSizing = true;
        text.fontSizeMax = maxSize;
        text.fontSizeMin = Mathf.Min(text.fontSizeMin, maxSize * 0.5f);
    }

    /// A skill without an icon gets a plain disc in its category's colour
    /// with its first letter on it, so the card is never left with a hole.
    private void FlatIcon(Image icon, string skillName, Category category)
    {
        Transform found = icon.transform.Find("Initial");
        TMP_Text initial = found != null ? found.GetComponent<TMP_Text>() : null;
        bool missing = icon.sprite == null;
        if (missing)
        {
            icon.sprite = FlatCardArt.Disc;
            icon.color = Color.Lerp(flatPanelColor, FlatColor(category), 0.35f);
            if (initial == null)
            {
                initial = HudBuilder.CreateText("Initial", icon.transform, 40f, TextAlignmentOptions.Center, Color.white);
                HudBuilder.StretchFraction(initial.rectTransform, 0.2f, 0.2f, 0.8f, 0.8f);
                initial.enableAutoSizing = true;
                initial.fontSizeMin = 8f; initial.fontSizeMax = 200f;
                initial.fontStyle = FontStyles.Bold;
            }
            initial.text = string.IsNullOrEmpty(skillName) ? "?" : skillName.Substring(0, 1).ToUpper();
            initial.color = FlatColor(category);
        }
        else icon.color = Color.white;
        if (initial != null) initial.gameObject.SetActive(missing);
    }

    private void SetCardIcon(int i, string skillName, Category category, bool branch = false)
    {
        Image icon = At(iconImages, i);
        if (icon == null) return;
        icon.rectTransform.localScale = Vector3.one * (branch ? branchIconScale : 1f);
        Sprite sprite = IconFor(skillName);
        icon.sprite = sprite;
        icon.enabled = true;
        Component slot = IconSlot(i);
        SetShown(slot, sprite != null || flatCards);
        if (flatCards)
        {
            // The icons carry their own ring: nothing else is drawn round them.
            FlatIcon(icon, skillName, category);
            if (slot != null && slot != icon)
                foreach (var extra in slot.GetComponentsInChildren<Image>())
                    if (extra != icon && extra.transform.parent == slot.transform) extra.enabled = false;
            return;
        }

        // The slot's other art (the hole) in this category's style.
        if (slot == null || slot == icon) return;
        Sprite hole = category == Category.Fast ? fastHole : category == Category.Sustainable ? sustainableHole : neutralHole;
        foreach (var art in slot.GetComponentsInChildren<Image>())
            if (art != icon && art.transform.parent == slot.transform) SetArt(art, hole);
    }

    private Sprite EmblemFor(Category category)
    {
        return category == Category.Fast ? fastEmblem : category == Category.Sustainable ? sustainableEmblem : neutralEmblem;
    }

    /// 'image' shows 'sprite', or the art it was built with when that is null.
    private void SetArt(Image image, Sprite sprite)
    {
        if (!plainSprites.ContainsKey(image)) plainSprites[image] = image.sprite;
        image.sprite = sprite != null ? sprite : plainSprites[image];
    }

    private Vector4 OverhangFor(Category category) =>
        category == Category.Fast ? fastPairOverhang
        : category == Category.Sustainable ? sustainablePairOverhang
        : neutralPairOverhang;

    /// Stretches 'rect' over its parent so the art's board (the sprite less
    /// 'overhang' pixels: Left, Bottom, Right, Top) lands exactly on the
    /// parent and the overhang spills past it. Done with anchors, so it keeps
    /// fitting if the half is resized.
    private static void HangPast(RectTransform rect, Sprite art, Vector4 overhang)
    {
        if (rect == null) return;
        float w = art != null ? art.rect.width : 0f, h = art != null ? art.rect.height : 0f;
        float boardW = w - overhang.x - overhang.z, boardH = h - overhang.y - overhang.w;
        if (boardW <= 0f || boardH <= 0f) overhang = Vector4.zero; // no art or a bad overhang: just fill
        else overhang = new Vector4(overhang.x / boardW, overhang.y / boardH, overhang.z / boardW, overhang.w / boardH);

        rect.anchorMin = new Vector2(-overhang.x, -overhang.y);
        rect.anchorMax = new Vector2(1f + overhang.z, 1f + overhang.w);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// What to show or hide for card i's icon: the object it sits in (its
    /// slot) unless that is the card itself, otherwise the icon.
    private Component IconSlot(int i)
    {
        Image icon = At(iconImages, i);
        if (icon == null) return null;
        Transform parent = icon.transform.parent;
        bool inSlot = parent != null && cardButtons[i] != null && parent != cardButtons[i].transform;
        return inSlot ? (Component)parent : icon;
    }

    /// Puts the named skill's icon on 'image', or hides it when there is none.
    private void SetIcon(Image image, string skillName)
    {
        if (image == null) return;
        Sprite sprite = IconFor(skillName);
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    /// The name a skill's icon goes by at 'level': at Lv 5, "<name> Lv5"
    /// (its diamond) when the icon list has one, otherwise the skill's own name.
    public string IconNameAt(SkillOption skill, int level)
    {
        if (level < MaxLevel) return skill.skillName;
        string max = skill.skillName + " Lv5";
        return IconFor(max) != null ? max : skill.skillName;
    }

    public Sprite IconFor(string skillName)
    {
        if (icons == null) return null;
        foreach (var entry in icons)
            if (entry != null && entry.icon != null && string.Equals(entry.name?.Trim(), skillName, System.StringComparison.OrdinalIgnoreCase))
                return entry.icon;
        return null;
    }

    private static void SetShown(Component part, bool shown)
    {
        if (part != null) part.gameObject.SetActive(shown);
    }

    /// Element i of an Inspector array, or null if it is shorter / unset.
    private static T At<T>(T[] array, int i) where T : class
    {
        return array != null && i < array.Length ? array[i] : null;
    }

    /// "NEW" for a skill not owned yet, "Lv 2 -> 3" for an upgrade, and
    /// "Lv 4 -> MAX" for the pick that maxes it out.
    public static string LevelText(SkillOption skill)
    {
        if (skill.level == 0) return "<b>NEW</b>";
        int next = skill.level + 1;
        return "Lv " + skill.level + " -> " + (next >= MaxLevel ? "<b>MAX</b>" : next.ToString());
    }

    /// What the card for picking 'skill' now says it does.
    public static string DescriptionOnPick(SkillOption skill)
    {
        if (skill.maxOnly && skill.level + 1 >= MaxLevel && !string.IsNullOrEmpty(skill.maxBonus))
            return "<b>" + Loc.T("MAX") + ":</b> " + Loc.T(skill.maxBonus);
        string says = skill.level > 0 && skill.upgrade != null ? skill.upgrade(skill.level + 1) : skill.description;
        return Loc.T(says) + MaxBonusText(skill);
    }

    /// What picking 'skill' now does to pollution: its usual change, plus its
    /// max pollution when this pick reaches MaxLevel (same types added up),
    /// or for a maxOnly skill just the max pollution.
    public static PollutionChange[] PollutionOnPick(SkillOption skill)
    {
        bool maxing = skill.level + 1 >= MaxLevel;
        if (maxing && skill.maxOnly) return skill.maxPollution ?? NoPollution;
        if (skill.maxPollution == null || skill.maxPollution.Length == 0 || !maxing) return skill.pollution;
        var sum = new List<PollutionChange>();
        foreach (var list in new[] { skill.pollution, skill.maxPollution })
        {
            if (list == null) continue;
            foreach (var c in list)
            {
                int k = sum.FindIndex(x => x.type == c.type);
                if (k < 0) sum.Add(new PollutionChange(c.type, c.amount));
                else sum[k] = new PollutionChange(c.type, sum[k].amount + c.amount);
            }
        }
        return sum.ToArray();
    }

    /// The maxed-out bonus, on the card that reaches it.
    private static string MaxBonusText(SkillOption skill)
    {
        if (skill.level + 1 < MaxLevel) return "";
        if (skill.branches != null && skill.branches.Length > 0) return "\n<b>" + Loc.T("MAX") + ":</b> " + Loc.T("choose a branch next.");
        if (string.IsNullOrEmpty(skill.maxBonus)) return "";
        return "\n<b>" + Loc.T("MAX") + ":</b> " + Loc.T(skill.maxBonus);
    }

    private void PickSkill(SkillOption skill)
    {
        FourthWall.Note("S:" + skill.skillName);
        rerollOpen = false;
        ShowRerollHint();
        AudioManager.Play("SkillPick");
        // A pair shares its level; only the picked half's effects apply,
        // including the max bonus when this pick reaches MaxLevel.
        if (skill.pair != null)
        {
            skill.pair.fast.level++;
            skill.pair.sustainable.level++;
        }
        else
        {
            skill.level++;
        }

        // A maxOnly skill's last pick gives its max bonus alone (below).
        bool usual = !(skill.maxOnly && skill.IsMaxed);
        if (usual) skill.apply?.Invoke();

        // Fast skills push the meters up, Sustainable ones pull them down.
        if (usual && PollutionManager.Instance != null)
            PollutionManager.Instance.Apply(skill.pollution);

        if (skill.IsMaxed)
        {
            skill.applyMax?.Invoke();
            if (skill.maxPollution != null && PollutionManager.Instance != null)
                PollutionManager.Instance.Apply(skill.maxPollution);

            // The panel stays open for the branch choice; this level-up
            // finishes once a branch is picked.
            if (skill.branches != null && skill.branches.Length > 0)
            {
                ShowBranches(skill);
                return;
            }
        }

        FinishLevelUp();
    }

    /// The three cards turn into the skill's MaxLevel branches.
    private void ShowBranches(SkillOption skill)
    {
        for (int i = 0; i < cardButtons.Length; i++)
        {
            bool used = i < skill.branches.Length;
            cardButtons[i].gameObject.SetActive(used);
            if (!used) continue;

            SkillBranch branch = skill.branches[i];
            FillBranchCard(i, skill, branch);
            cardButtons[i].onClick.AddListener(() => PickBranch(skill, branch));
        }
    }

    /// Card i shows one of a skill's Lv 5 branches (its click is left to the caller).
    private void FillBranchCard(int i, SkillOption skill, SkillBranch branch)
    {
        SetPairLayout(i, false);
        if (nameTexts[i] != null) nameTexts[i].text = Loc.T(branch.branchName);
        SetCardIcon(i, branch.branchName, branch.category, true);
        ShowLevelBalls(i, MaxLevel, MaxLevel - 1, branch.category);   // all lit; the last one (the diamond) is the one this pick stands for, so it pulses
        FillParts(i, branch.category, Loc.T(skill.skillName) + " " + Loc.T("MAX"), Loc.T(branch.description) + FusionHint(skill, branch), branch.pollution);
        DressCard(i, branch.category);
        cardButtons[i].onClick.RemoveAllListeners();
    }

    /// TEST (testBranchSkill): the first card becomes one of that skill's
    /// branches, beside the ordinary cards. Picking it brings the skill
    /// straight to Lv 5 with that branch.
    private void ShowTestBranch()
    {
        if (string.IsNullOrWhiteSpace(testBranchSkill) || cardButtons.Length == 0 || cardButtons[0] == null) return;
        SkillOption skill = null;
        foreach (var s in allSkills)
            if (string.Equals(s.skillName, testBranchSkill.Trim(), System.StringComparison.OrdinalIgnoreCase)) skill = s;
        if (skill == null || skill.branches == null || skill.branches.Length == 0 || skill.chosenBranch != null) return;

        SkillBranch branch = skill.branches[Random.Range(0, skill.branches.Length)];
        cardButtons[0].gameObject.SetActive(true);
        FillBranchCard(0, skill, branch);
        cardButtons[0].onClick.AddListener(() =>
        {
            while (!skill.IsMaxed)
            {
                skill.level++;
                skill.apply?.Invoke();
            }
            skill.applyMax?.Invoke();
            PickBranch(skill, branch);
        });
    }

    private void PickBranch(SkillOption skill, SkillBranch branch)
    {
        AudioManager.Play("BranchPick");
        FourthWall.Note("B:" + skill.skillName + "|" + branch.branchName);
        skill.chosenBranch = branch;
        branch.apply?.Invoke();
        if (PollutionManager.Instance != null)
            PollutionManager.Instance.Apply(branch.pollution);

        FinishLevelUp();
    }

    /// One level-up dealt with: open the next one, or close and resume.
    private void FinishLevelUp()
    {
        pendingLevelUps--;
        if (pendingLevelUps > 0)
        {
            ShowPanel();
        }
        else
        {
            if (panel != null) panel.SetActive(false);
            Time.timeScale = 1f;
        }
    }
}
