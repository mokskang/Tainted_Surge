using System.Collections.Generic;
using UnityEngine;

/// The items: passive extras the player picks up from fallen elites (a
/// chance) and pollution bosses (always). Each item is owned at most once;
/// a pickup gives one the player doesn't have yet, at random, and some cost
/// pollution like a Fast skill. The pause screen's Items page lists the ones
/// owned.
///
/// Drop the ItemSystem prefab into a level for the pickup's glow and the
/// Fuel Bottle's flames; a level without one gets a plain one at start.
/// It finds the player itself.
public class ItemSystem : MonoBehaviour
{
    /// How rare an item is: what its card looks like, and how often it is dealt.
    public enum Tier { Common, Rare, Top, Developer }

    public static readonly Color CommonColour = new Color(0.72f, 0.75f, 0.78f);
    public static readonly Color RareColour = new Color(1f, 0.82f, 0.3f);
    public static readonly Color TopColour = new Color(1f, 0.25f, 0.85f);

    /// The colour of a tier (the developer's item has every colour: this is the one that turns with 'clock').
    public static Color ColourOf(Tier tier, float clock = 0f)
    {
        switch (tier)
        {
            case Tier.Rare: return RareColour;
            case Tier.Top: return TopColour;
            case Tier.Developer: return Color.HSVToRGB(Mathf.Repeat(clock * 0.25f, 1f), 0.65f, 1f);
            default: return CommonColour;
        }
    }

    public static string NameOf(Tier tier)
    {
        return Loc.T(tier == Tier.Developer ? "UNIQUE" : tier == Tier.Top ? "EPIC" : tier.ToString().ToUpper());
    }

    [Tooltip("How likely each tier is to be dealt, beside a common item's 1.")]
    public float rareWeight = 0.5f;
    public float topWeight = 0.25f;
    public float developerWeight = 0.1f;
    [Tooltip("FOR TESTING: every item card offers a developer's item the player does not have yet (while any is left). Off for the real game.")]
    [System.NonSerialized] public bool alwaysOfferDeveloper = false;   // (not kept with the scene or the prefab: a value left ticked there would go on offering them)

    private float WeightOf(Item item)
    {
        switch (item.tier)
        {
            case Tier.Rare: return Mathf.Max(0f, rareWeight);
            case Tier.Top: return Mathf.Max(0f, topWeight);
            case Tier.Developer: return Mathf.Max(0f, developerWeight);
            default: return 1f;
        }
    }

    public class Item
    {
        public string name;
        public Tier tier = Tier.Common;
        public string description;
        /// What it does, a thing to a line: what the player gains by it, and what it costs them.
        public string[] gains = new string[0], losses = new string[0];
        public PollutionChange[] pollution;
        /// What its card says of its pollution, where the list above is not the whole of it (some is drawn at random).
        public string pollutionNote;
        /// Never dealt on a card: it comes only by way of another item (Schrodinger's Handkerchief, Useless Scrap).
        public bool hidden;
        /// For each one of it held, this much more chance (0.05 = 5 in 100) that an item card offers it (the Tissue).
        public float offeredMorePerHeld;
        public System.Action apply;

        public const string GainColour = "#2EF5B4", LossColour = "#FF6B6B";

        /// The lines above for a card or a list: gains in cyan, then losses in red, each on a line of its own.
        public string Lines
        {
            get
            {
                if (gains.Length == 0 && losses.Length == 0) return description;
                var sb = new System.Text.StringBuilder();
                foreach (string g in gains) sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=").Append(GainColour).Append('>').Append(Loc.T(g)).Append("</color>");
                foreach (string l in losses) sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=").Append(LossColour).Append('>').Append(Loc.T(l)).Append("</color>");
                return sb.ToString();
            }
        }
        public string pollutionText => !string.IsNullOrEmpty(pollutionNote) ? Loc.T(pollutionNote) : PollutionChange.Describe(pollution);
        /// Does it change the pollution at all?
        public bool HasCost => !string.IsNullOrEmpty(pollutionNote) || (pollution != null && pollution.Length > 0);
    }

    public static ItemSystem Instance { get; private set; }

    [Tooltip("Chance an elite drops an item when it dies (0-1). Pollution bosses always drop one.")]
    [Range(0f, 1f)] public float eliteDropChance = 0f;   // (elites drop nothing now: an item comes every few levels instead - PlayerXP)
    [Tooltip("The item lying on the ground, waiting to be picked up; its own size is kept. Empty: a small golden box.")]
    public GameObject pickupPrefab;
    [Tooltip("A glow on the ground under it (stays still while the item bobs).")]
    public GameObject pickupGlowVfx;
    [Tooltip("How close the player has to come to pick an item up.")]
    public float pickupRadius = 1.8f;

    [Header("Enemies carrying an item (a golden mark over their head; kill them and it drops)")]
    [Tooltip("Chance (0-1) that an enemy carries an item when it appears, right after the last one that did.")]
    [Range(0f, 1f)] public float carrierChance = 0.02f;
    [Tooltip("...and that chance grows by this much for every minute that passes without one.")]
    public float carrierChancePerMinute = 0.05f;
    [Tooltip("An elite is this many times as likely to.")]
    public float eliteCarrierTimes = 3f;
    [Tooltip("No new carrier while this many are still alive.")]
    public int carriersAtOnce = 1;

    [Header("Chests (they appear in the level now and then; walk up to one to open it)")]
    [Tooltip("The chest's model. Empty: a plain golden box.")]
    public GameObject chestPrefab;
    [Tooltip("Every Chest Roll Every seconds a chest may appear: this is the chance (0-1) right after the last one...")]
    [Range(0f, 1f)] public float chestChance = 0.05f;
    [Tooltip("...growing by this much for every minute that passes without one.")]
    public float chestChancePerMinute = 0.1f;
    public float chestRollEvery = 10f;
    [Tooltip("A chest appears between these distances from the player, in metres.")]
    public Vector2 chestDistance = new Vector2(60f, 85f);
    public float chestOpenRadius = 2.6f;
    [Tooltip("No new chest while this many are still standing unopened.")]
    public int chestsAtOnce = 2;

    [Header("The last level (enemies appear far faster there, for twice as long: with the chances above, twice the items)")]
    [Tooltip("In this scene the four chances below take the place of the carriers' and the chests' above.")]
    public string denseScene = "Stage4-Source";
    [Range(0f, 1f)] public float denseCarrierChance = 0.003f;
    public float denseCarrierChancePerMinute = 0.01f;
    [Range(0f, 1f)] public float denseChestChance = 0.03f;
    public float denseChestChancePerMinute = 0.05f;

    private float sinceCarrier, sinceChest, chestRoll;

    /// An enemy has just appeared: does it carry an item? (Called by the spawner for each one.)
    public bool RollCarrier(bool elite)
    {
        if (EndingSequence.Active || ItemCarrier.Alive >= Mathf.Max(1, carriersAtOnce)) return false;
        float chance = (carrierChance + carrierChancePerMinute * sinceCarrier / 60f) * (elite ? Mathf.Max(1f, eliteCarrierTimes) : 1f);
        if (Random.value >= chance) return false;
        sinceCarrier = 0f;
        return true;
    }

    /// May a card offer it? Not the hidden ones; and a developer's item only until the player has it - there is one of each.
    private bool Dealt(Item item)
    {
        return !item.hidden && !(item.tier == Tier.Developer && Count(item) > 0);
    }

    /// 'count' different items, at random (fewer if there are fewer): what an item card offers.
    public Item[] Deal(int count)
    {
        var left = new List<Item>();
        foreach (Item each in items) if (Dealt(each)) left.Add(each);
        var dealt = new List<Item>();
        while (dealt.Count < count && left.Count > 0)
        {
            // (rarer items come up less often: each has its tier's share of the draw)
            float total = 0f;
            foreach (Item each in left) total += WeightOf(each);
            float roll = Random.value * total;
            int i = 0;
            for (; i < left.Count - 1; i++)
            {
                roll -= WeightOf(left[i]);
                if (roll <= 0f) break;
            }
            dealt.Add(left[i]);
            left.RemoveAt(i);
        }

        // (testing) a developer's item on every card, while there is one the player has not got
        if (alwaysOfferDeveloper && dealt.Count > 0)
        {
            var some = new List<Item>();
            foreach (Item each in items) if (each.tier == Tier.Developer && Dealt(each) && !dealt.Contains(each)) some.Add(each);
            bool there = false;
            foreach (Item each in dealt) if (each.tier == Tier.Developer) there = true;
            if (!there && some.Count > 0) dealt[0] = some[Random.Range(0, some.Count)];
        }

        // An item that comes up more often the more of it is held (the Tissue): by that chance it takes one of the
        // places on this card, if the draw has not put it there already.
        foreach (Item each in items)
        {
            if (each.offeredMorePerHeld <= 0f || each.hidden || dealt.Count == 0 || dealt.Contains(each)) continue;
            if (Random.value < each.offeredMorePerHeld * Count(each)) dealt[Random.Range(0, dealt.Count)] = each;
        }
        return dealt.ToArray();
    }

    private void Update()
    {
        sinceCarrier += Time.deltaTime;
        sinceChest += Time.deltaTime;
        chestRoll -= Time.deltaTime;
        if (chestRoll > 0f) return;
        chestRoll = Mathf.Max(1f, chestRollEvery);

        if (EndingSequence.Active || ItemChest.Standing >= Mathf.Max(1, chestsAtOnce) || Player() == null) return;
        var story = StoryDirector.Instance;
        if (story != null && story.InCutscene) return;
        if (HandBoss.Instance != null || FindObjectOfType<VoidScene>() != null) return;   // (not in the void)
        var pollution = PollutionManager.Instance;
        if (pollution != null && pollution.BossActive) return;                              // (the player is shut in the arena)
        if (Random.value >= chestChance + chestChancePerMinute * sinceChest / 60f) return;

        // A free spot on the ground somewhere round the player.
        Transform p = Player().transform;
        float ground = PlayerMove.FeetY(p);
        for (int tries = 0; tries < 30; tries++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(Mathf.Min(chestDistance.x, chestDistance.y), Mathf.Max(chestDistance.x, chestDistance.y));
            var spot = new Vector3(p.position.x + Mathf.Cos(angle) * distance, ground, p.position.z + Mathf.Sin(angle) * distance);
            if (Physics.CheckSphere(spot + Vector3.up * 1.2f, 1f, ~0, QueryTriggerInteraction.Ignore)) continue;   // something stands there
            if (!Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;   // no ground under it
            if (!WalkableGround.Reachable(spot, p.position, 1.2f)) continue;   // in a river, or where the player cannot walk to
            ItemChest.Create(spot, chestPrefab, chestOpenRadius);
            sinceChest = 0f;
            return;
        }
    }

    [System.Serializable]
    public class ItemPicture
    {
        [Tooltip("The item's name, as in the list (\"Fuel Bottle\").")]
        public string item;
        public Texture2D picture;
    }

    [Header("Pictures")]
    [Tooltip("Each item's picture: shown on the item lying on the ground and on the pause screen.")]
    public ItemPicture[] pictures;
    [Tooltip("How tall an item's picture is as it lies waiting to be picked up, in metres.")]
    public float pickupPictureSize = 1.7f;

    [Header("Fuel Bottle")]
    [Tooltip("The burning patch a bottle leaves, built for Fire Radius.")]
    public GameObject fireVfxPrefab;
    [Tooltip("The bottle while it flies (empty: a small sphere).")]
    public GameObject bottlePrefab;
    [Tooltip("The flying bottle's size, x the size it has in its prefab.")]
    public float bottleScale = 0.5f;

    private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    /// An item's picture (null when it has none). Its longer side is one unit long.
    public Sprite PictureOf(string itemName)
    {
        Sprite made;
        if (sprites.TryGetValue(itemName, out made)) return made;
        made = null;
        if (pictures != null)
            foreach (ItemPicture p in pictures)
                if (p != null && p.picture != null && p.item == itemName)
                {
                    Texture2D t = p.picture;
                    made = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), Mathf.Max(t.width, t.height));
                    made.name = itemName;
                    break;
                }
        sprites[itemName] = made;
        return made;
    }

    private readonly List<Item> owned = new List<Item>();
    private Item[] items;
    private GameObject player;

    public Item[] AllItems => items;
    /// Each item the player has, once, in the order they first got it (Count says how many of it).
    public IReadOnlyList<Item> Owned => owned;
    /// Items stack, so there is always another to be had.
    public bool AllOwned => false;

    private readonly Dictionary<Item, int> counts = new Dictionary<Item, int>();
    /// How many of 'item' the player has.
    public int Count(Item item)
    {
        int n;
        return item != null && counts.TryGetValue(item, out n) ? n : 0;
    }

    private static PollutionChange P(PollutionType t, float a) => new PollutionChange(t, a);

    private void Start()
    {
        TalentPicker.Begin();   // (the run's talents: chosen in its first level, put on the player in every one)
    }

    private void Awake()
    {
        Instance = this;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == denseScene)
        {
            carrierChance = denseCarrierChance;
            carrierChancePerMinute = denseCarrierChancePerMinute;
            chestChance = denseChestChance;
            chestChancePerMinute = denseChestChancePerMinute;
        }
        items = new Item[]
        {
            new Item { name = "Vacuum Cleaner", description = "All damage +3%.", pollution = new[] { P(PollutionType.Air, 2) },
                       apply = () => { var st = Stats(); if (st != null) st.damageBonus += 0.03f; } },
            new Item { name = "Fuel Bottle", description = "Every 5 s, throws a fuel bottle at an enemy: the spot burns for 3 s, 20 damage a second. Each one more: 20% more often.",
                       pollution = new[] { P(PollutionType.Air, 2), P(PollutionType.Waste, 1) },
                       apply = () =>
                       {
                           var p = Player(); if (p == null) return;
                           var t = p.GetComponent<FuelBottleThrower>();
                           if (t != null) { t.interval *= 0.8f; return; }   // another of it: bottles 20% more often
                           t = p.AddComponent<FuelBottleThrower>(); t.fireVfxPrefab = fireVfxPrefab; t.bottlePrefab = bottlePrefab; t.bottleScale = bottleScale;
                       } },
            new Item { name = "Face Mask", description = "Pollution creeps up 3% slower.", pollution = new PollutionChange[0],
                       apply = () => { if (PollutionManager.Instance != null) PollutionManager.Instance.riseRateMultiplier *= 0.97f; } },
            new Item { name = "Antibiotics", description = "Damage taken -3%.", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) h.ApplyDamageReduction(0.03f); } },
            new Item { name = "Adrenaline", description = "Invincibility after a hit lasts 0.5 s longer. Max HP -7.", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) { h.invincibleDuration += 0.5f; h.ApplyMaxHpBonus(-7f); } } },
            new Item { name = "Energy Drink", description = "Heal 0.2% of max HP every second.", pollution = new[] { P(PollutionType.Waste, 1) },
                       apply = () => { var h = Health(); if (h != null) h.regenPercentPerSecond += 0.002f; } },
            new Item { name = "Sample Tube", description = "7% fewer enemies.", pollution = new[] { P(PollutionType.Air, 2), P(PollutionType.Water, 2), P(PollutionType.Waste, 2), P(PollutionType.Soil, 2) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.93f; } },
            new Item { name = "Glue Trap", description = "Enemies move 5% slower.", pollution = new[] { P(PollutionType.Soil, 2) },
                       apply = () => { var st = Stats(); if (st != null) st.enemySlow += 0.05f; } },
            new Item { name = "Eco Poster", description = "Gems give +20% XP.", pollution = new PollutionChange[0],
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.gemXpMultiplier += 0.2f; } },

            new Item { name = "Disinfectant", description = "Enemies above 70% health take +15% damage.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.bonusVsFresh += 0.15f; } },
            new Item { name = "Trash Bag", description = "Max HP -10. Every hit deals 2 more damage. All damage -3%.", pollution = new[] { P(PollutionType.Waste, 4) },
                       apply = () => { var h = Health(); if (h != null) h.ApplyMaxHpBonus(-10f); var st = Stats(); if (st != null) { st.flatDamage += 2f; st.damageBonus -= 0.03f; } } },
            new Item { name = "Rusty Nail", description = "Critical chance +3%: a critical hit deals 1.5x damage.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.critChance += 0.03f; } },
            new Item { name = "Megaphone", description = "5% more enemies. All damage +5%.", pollution = new PollutionChange[0],
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 1.05f; var st = Stats(); if (st != null) st.damageBonus += 0.05f; } },
            new Item { name = "Petri Dish", description = "35% more gems appear.", pollution = new[] { P(PollutionType.Air, 1), P(PollutionType.Water, 1), P(PollutionType.Waste, 1), P(PollutionType.Soil, 1) },
                       apply = () => { var gems = FindObjectOfType<ExpCrystalSpawner>(); if (gems != null) gems.countMultiplier *= 1.35f; } },
            new Item { name = "Old Sneakers", description = "Move speed +3%.", pollution = new PollutionChange[0],
                       apply = () => { var move = Player() != null ? Player().GetComponent<PlayerMove>() : null; if (move != null) move.moveSpeed *= 1.03f; } },
            new Item { name = "Used Battery", description = "Skill cooldowns -5%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.05f; } },
            new Item { name = "Spray Can", description = "Skill areas +5%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.areaMultiplier += 0.05f; } },
            new Item { name = "Withered Flower", description = "Experience gained +10%. All damage -2%.", pollution = new[] { P(PollutionType.Soil, 3) },
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.xpGainMultiplier += 0.1f; var st = Stats(); if (st != null) st.damageBonus -= 0.02f; } },
            new Item { name = "Cactus", description = "Damage taken +5%.", pollution = new[] { P(PollutionType.Water, -4), P(PollutionType.Soil, -4) },
                       apply = () => { var h = Health(); if (h != null) h.ApplyDamageReduction(-0.05f); } },
            new Item { name = "Banana Peel", description = "Dodge chance +3%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.dodgeChance += 0.03f; } },
            new Item { name = "Mok's Rotten Egg", description = "10% more enemies, and they deal +10% damage. Experience gained +50%.", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var sp = FindObjectOfType<EnemySpawner>();
                           if (sp != null) { sp.spawnRateMultiplier *= 1.1f; sp.enemyDamageMultiplier *= 1.1f; }
                           var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null;
                           if (xp != null) xp.xpGainMultiplier += 0.5f;
                       } },

            new Item { name = "Tissue", description = "All damage +4%. Every other Tissue you hold makes each of them worth 1% more.", pollution = new[] { P(PollutionType.Waste, 2) },
                       offeredMorePerHeld = 0.05f,
                       // n of them are each worth 4% + 1% for each of the others: n x (n + 3)% together, so the n-th adds (2n + 2)%.
                       apply = () => { var st = Stats(); if (st != null) st.damageBonus += 0.01f * (2 * Mathf.Max(1, CountOf("Tissue")) + 2); } },
            new Item { name = "Expired Perfume", description = "5% fewer enemies. Damage taken +2%.", pollution = new[] { P(PollutionType.Water, 2) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.95f; var h = Health(); if (h != null) h.ApplyDamageReduction(-0.02f); } },
            new Item { name = "Wine Glass", description = "Experience gained +15%. Damage taken +3%.", pollution = new PollutionChange[0],
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.xpGainMultiplier += 0.15f; var h = Health(); if (h != null) h.ApplyDamageReduction(-0.03f); } },
            new Item { name = "Spring", description = "Move speed +20%. Every 30 s it loses 2%, down to +8%.", pollution = new[] { P(PollutionType.Waste, 1) },
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null) fx.AddSpring(); } },
            new Item { name = "Small Hammer", description = "Critical hits deal +5% more (x1.5 becomes x1.55).", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.critMultiplier += 0.05f; } },
            new Item { name = "Sledgehammer", description = "Critical chance +7%, critical hits deal +10% more. Move speed -8%, skill cooldowns +5%.", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var st = Stats();
                           if (st != null) { st.critChance += 0.07f; st.critMultiplier += 0.1f; st.cooldownReduction -= 0.05f; }
                           var move = Player() != null ? Player().GetComponent<PlayerMove>() : null;
                           if (move != null) move.moveSpeed *= 0.92f;
                       } },
            new Item { name = "Power Bank", description = "Skill cooldowns -7%.", pollution = new[] { P(PollutionType.Soil, 2), P(PollutionType.Waste, 2) },
                       apply = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.07f; } },
            new Item { name = "Deodorant", description = "5% fewer enemies. Every hit deals 1 less damage.", pollution = new[] { P(PollutionType.Air, -3) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.95f; var st = Stats(); if (st != null) st.flatDamage -= 1f; } },
            new Item { name = "Mercury", description = "Skill areas +8%.", pollution = new[] { P(PollutionType.Water, 3), P(PollutionType.Soil, 2) },
                       apply = () => { var st = Stats(); if (st != null) st.areaMultiplier += 0.08f; } },
            new Item { name = "Thermometer", description = "While the four pollution meters add up to more than 200: all damage +8%. Otherwise: damage taken -8%.", pollution = new PollutionChange[0],
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null) fx.AddThermometer(); } },

            // ---- the second set ----
            new Item { name = "Cushion", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) h.regenPercentPerSecond += 0.001f; var st = Stats(); if (st != null) st.cooldownReduction += 0.03f; } },
            new Item { name = "Wallet", pollution = new PollutionChange[0],
                       apply = () => { var xp = Xp(); if (xp != null) xp.pickupRadiusMultiplier += 0.3f; } },
            new Item { name = "Cockroach", pollution = Every(2f),
                       apply = () => { var xp = Xp(); if (xp != null) xp.pickupRadiusMultiplier += 0.5f; var gems = FindObjectOfType<ExpCrystalSpawner>(); if (gems != null) gems.countMultiplier *= 1.2f; } },
            new Item { name = "Mosquito", pollution = Every(1f),
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null) fx.AddMosquito(); } },
            new Item { name = "Stray Hair", pollution = new PollutionChange[0], apply = SyncHitSlow },
            new Item { name = "Wig", pollution = new PollutionChange[0],
                       apply = () => { SyncHitSlow(); var st = Stats(); if (st != null) st.flatDamage -= 1f; } },
            new Item { name = "Eco Bag", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) h.ApplyMaxHpBonus(3f); } },
            new Item { name = "Plastic Bag", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) { h.ApplyMaxHpBonus(8f); h.regenPercentPerSecond -= 0.002f; } } },
            new Item { name = "Basket", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var h = Health(); if (h != null) h.storedHpPerGem += 1f;
                           var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 1.08f;
                           var xp = Xp(); if (xp != null) xp.gemXpMultiplier -= 0.3f;
                       } },
            new Item { name = "Mushroom", pollution = new[] { P(PollutionType.Soil, 3) },
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null && !FourthWall.Regaining) fx.OweLevel(); } },   // (given once the game runs again; not when JIM's fight is taken up again: the level kept has it)
            new Item { name = "Bubble Gum", pollution = new[] { P(PollutionType.Waste, 2) },
                       apply = () => { var h = Health(); if (h != null) { h.ApplyDamageReduction(0.05f); h.ApplyMaxHpBonus(3f); } } },
            new Item { name = "Cleaning Brush", pollution = new[] { P(PollutionType.Air, 3) },
                       apply = () => { var st = Stats(); if (st != null) st.flatDamage += 1f; } },
            new Item { name = "Soap", pollution = new[] { P(PollutionType.Water, -2), P(PollutionType.Soil, 2) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.92f; var st = Stats(); if (st != null) st.enemySlow -= 0.05f; } },
            new Item { name = "Potted Plant", pollution = new[] { P(PollutionType.Waste, -3), P(PollutionType.Soil, -3) },
                       apply = () => { var st = Stats(); if (st != null) st.cooldownReduction -= 0.05f; } },
            // The handkerchiefs' worth changes with the meters (ItemEffects): here they are only counted. A Dirty and a
            // Clean one never lie side by side: the second to come makes a Schrodinger's of the pair (Grant).
            new Item { name = "Dirty Handkerchief", pollution = new PollutionChange[0], apply = SyncHandkerchiefs },
            new Item { name = "Clean Handkerchief", pollution = new PollutionChange[0], apply = SyncHandkerchiefs },
            new Item { name = "Schrodinger's Handkerchief", pollution = new PollutionChange[0], apply = SyncHandkerchiefs, hidden = true },
            new Item { name = "Haystack", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.dodgeChance += 0.07f; var h = Health(); if (h != null) h.ApplyMaxHpBonus(-5f); } },
            new Item { name = "Seed Packet", pollution = Every(-2f),
                       apply = () => { var st = Stats(); if (st != null) st.areaMultiplier += 0.05f; } },
            new Item { name = "Boulder", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var h = Health(); if (h != null) h.ApplyDamageReduction(0.07f);
                           var move = Player() != null ? Player().GetComponent<PlayerMove>() : null; if (move != null) move.moveSpeed *= 0.95f;
                           var st = Stats(); if (st != null) st.dodgeChance -= 0.05f;
                       } },
            // (Soil comes down with any other item's pollution; the two others are drawn here, each time one is taken)
            new Item { name = "Earthworm", pollution = new[] { P(PollutionType.Soil, -5) }, pollutionNote = "2 random -4 / Soil -5",
                       apply = () =>
                       {
                           var h = Health(); if (h != null) h.regenPercentPerSecond -= 0.001f;
                           var others = new List<PollutionType> { PollutionType.Air, PollutionType.Water, PollutionType.Waste };
                           others.RemoveAt(Random.Range(0, others.Count));
                           if (PollutionManager.Instance != null) foreach (PollutionType t in others) PollutionManager.Instance.Add(t, -4f);
                       } },
            new Item { name = "Sandpaper", pollution = new[] { P(PollutionType.Waste, 3) },
                       apply = () => { var st = Stats(); if (st != null) st.critMultiplier += 0.07f; } },
            new Item { name = "Clay", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           if (PollutionManager.Instance != null) PollutionManager.Instance.riseRateMultiplier *= 0.92f;
                           var move = Player() != null ? Player().GetComponent<PlayerMove>() : null; if (move != null) move.moveSpeed *= 0.97f;
                       } },
            new Item { name = "Cement Brick", pollution = new[] { P(PollutionType.Waste, 2), P(PollutionType.Air, 2) },
                       apply = () => { var st = Stats(); if (st != null) { st.critChance += 0.06f; st.critMultiplier += 0.02f; } } },
            new Item { name = "Clockwork", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var move = Player() != null ? Player().GetComponent<PlayerMove>() : null; if (move != null) move.moveSpeed *= 1.07f;
                           var st = Stats(); if (st != null) st.critChance -= 0.03f;
                       } },
            // (two more swaps, kept until they are used: on any item card, once that card's own swap is spent)
            new Item { name = "Playing Cards", pollution = new PollutionChange[0], apply = () => { extraSwaps += 2; } },
            // (what is in the pocket is taken out on its card - ItemRewardCard - with TakeFromPocket and ReachIntoPocket)
            new Item { name = "Jonathan's Pocket", pollution = new PollutionChange[0] },
            new Item { name = "Useless Scrap", pollution = new PollutionChange[0], pollutionNote = "Random +1", hidden = true, apply = Scrap },
            new Item { name = "Yuu's Fist", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) { st.critCapLock = 0.35f; st.critMultiplier += 5f; } } },
            new Item { name = "Jeff's Ember Soul", pollution = Every(5f),
                       apply = () =>
                       {
                           var h = Health(); if (h != null) h.ApplyMaxHpBonus(5f);
                           for (int i = 0; i < StatNames.Length; i++) ChangeStat(i, 0.03f);
                           // (past the usual limits too)
                           var st = Stats();
                           if (st != null) { st.maxCooldownReduction += 0.03f; st.maxDodgeChance += 0.03f; st.critCapBonus += 0.03f; }
                           if (h != null) h.maxDamageReduction += 0.03f;
                       } },
        };

        // The rarer ones (every other is common).
        Rank(Tier.Rare, "Sledgehammer", "Disinfectant", "Wine Glass",
             "Cockroach", "Wig", "Plastic Bag", "Mushroom", "Bubble Gum", "Soap", "Dirty Handkerchief", "Clean Handkerchief", "Haystack", "Seed Packet",
             "Clay", "Clockwork", "Playing Cards");
        Rank(Tier.Top, "Spring", "Tissue", "Thermometer", "Mosquito", "Basket", "Schrodinger's Handkerchief", "Earthworm");
        Rank(Tier.Developer, "Mok's Rotten Egg", "Jonathan's Pocket", "Yuu's Fist", "Jeff's Ember Soul");

        // What each one says of itself on a card: gains (cyan) and losses (red), a line each.
        Say("Vacuum Cleaner", new[] { "Damage +3%" }, new string[0]);
        Say("Fuel Bottle", new[] { "Every 5 s a fuel bottle is thrown", "It burns 3 s for 20 damage a second", "Each one more: 20% more often" }, new string[0]);
        Say("Face Mask", new[] { "Pollution Rate -3%" }, new string[0]);
        Say("Antibiotics", new[] { "Damage Taken -3%" }, new string[0]);
        Say("Adrenaline", new[] { "Invincibility +0.5 s" }, new[] { "Max HP -7" });
        Say("Energy Drink", new[] { "HP Regen +0.2%" }, new string[0]);
        Say("Sample Tube", new[] { "Enemies -7%" }, new string[0]);
        Say("Glue Trap", new[] { "Enemy Speed -5%" }, new string[0]);
        Say("Eco Poster", new[] { "Gem XP +20%" }, new string[0]);
        Say("Disinfectant", new[] { "Damage +15% vs enemies above 70% HP" }, new string[0]);
        Say("Trash Bag", new[] { "Attack +2" }, new[] { "Max HP -10", "Damage -3%" });
        Say("Rusty Nail", new[] { "Crit Chance +3%" }, new string[0]);
        Say("Megaphone", new[] { "Damage +5%" }, new[] { "Enemies +5%" });
        Say("Petri Dish", new[] { "Gems +35%" }, new string[0]);
        Say("Old Sneakers", new[] { "Move Speed +3%" }, new string[0]);
        Say("Used Battery", new[] { "Skill Cooldown -5%" }, new string[0]);
        Say("Spray Can", new[] { "Skill Area +5%" }, new string[0]);
        Say("Withered Flower", new[] { "XP Gain +10%" }, new[] { "Damage -2%" });
        Say("Cactus", new string[0], new[] { "Damage Taken +5%" });
        Say("Banana Peel", new[] { "Dodge +3%" }, new string[0]);
        Say("Mok's Rotten Egg", new[] { "XP Gain +50%" }, new[] { "Enemies +10%", "Enemy Damage +10%" });
        Say("Tissue", new[] { "Damage +4%", "+1% per other Tissue", "Offer chance +5% per Tissue" }, new string[0]);
        Say("Expired Perfume", new[] { "Enemies -5%" }, new[] { "Damage Taken +2%" });
        Say("Wine Glass", new[] { "XP Gain +15%" }, new[] { "Damage Taken +3%" });
        Say("Spring", new[] { "Move Speed +20%" }, new[] { "-2% every 30 s (min +8%)" });
        Say("Small Hammer", new[] { "Crit Damage +5%" }, new string[0]);
        Say("Sledgehammer", new[] { "Crit Chance +7%", "Crit Damage +10%" }, new[] { "Move Speed -8%", "Skill Cooldown +5%" });
        Say("Power Bank", new[] { "Skill Cooldown -7%" }, new string[0]);
        Say("Deodorant", new[] { "Enemies -5%" }, new[] { "Attack -1" });
        Say("Mercury", new[] { "Skill Area +8%" }, new string[0]);
        Say("Thermometer", new[] { "Pollution over 200: Damage +8%", "Otherwise: Damage Taken -8%" }, new string[0]);

        Say("Cushion", new[] { "HP Regen +0.1%", "Skill Cooldown -3%" }, new string[0]);
        Say("Wallet", new[] { "Pickup Range +30%" }, new string[0]);
        Say("Cockroach", new[] { "Pickup Range +50%", "Gems +20%" }, new string[0]);
        Say("Mosquito", new[] { "Dodge +5%", "+1% Dodge per 2% Move Speed gained" }, new string[0]);
        Say("Stray Hair", new[] { "On hit: Enemy Speed -5% for 2 s" }, new string[0]);
        Say("Wig", new[] { "On hit: Enemy Speed -8% for 3 s" }, new[] { "Attack -1" });
        Say("Eco Bag", new[] { "Max HP +3" }, new string[0]);
        Say("Plastic Bag", new[] { "Max HP +8" }, new[] { "HP Regen -0.2%" });
        Say("Basket", new[] { "Each Gem stores +1 HP (max 20% HP)", "Stored HP is lost first" }, new[] { "Enemies +8%", "Gem XP -30%" });
        Say("Mushroom", new[] { "Level +1" }, new string[0]);
        Say("Bubble Gum", new[] { "Damage Taken -5%", "Max HP +3" }, new string[0]);
        Say("Cleaning Brush", new[] { "Attack +1" }, new string[0]);
        Say("Soap", new[] { "Enemies -8%" }, new[] { "Enemy Speed +5%" });
        Say("Potted Plant", new string[0], new[] { "Skill Cooldown +5%" });
        Say("Dirty Handkerchief", new[] { "Attack +1 per 15 highest pollution (max +3)", "Pairs with Clean Handkerchief" }, new string[0]);
        Say("Clean Handkerchief", new[] { "Damage Taken -2% per 5 lowest pollution (max -6%)", "Pairs with Dirty Handkerchief" }, new string[0]);
        Say("Schrodinger's Handkerchief", new[] { "Dirty + Clean Handkerchief in one", "Both count double" }, new string[0]);
        Say("Haystack", new[] { "Dodge +7%" }, new[] { "Max HP -5" });
        Say("Seed Packet", new[] { "Skill Area +5%" }, new string[0]);
        Say("Boulder", new[] { "Damage Taken -7%" }, new[] { "Move Speed -5%", "Dodge -5%" });
        Say("Earthworm", new string[0], new[] { "HP Regen -0.1%" });
        Say("Sandpaper", new[] { "Crit Damage +7%" }, new string[0]);
        Say("Clay", new[] { "Pollution Rate -8%" }, new[] { "Move Speed -3%" });
        Say("Cement Brick", new[] { "Crit Chance +6%", "Crit Damage +2%" }, new string[0]);
        Say("Clockwork", new[] { "Move Speed +7%" }, new[] { "Crit Chance -3%" });
        Say("Playing Cards", new[] { "Item swaps +2", "Kept until used" }, new string[0]);
        Say("Jonathan's Pocket", new[] { "Gain 3 items: Common, Rare and Epic", "Then reach in up to 3 more times" }, new[] { "40% of reaches: Useless Scrap" });
        Say("Useless Scrap", new string[0], new[] { "A random stat 8% worse" });
        Say("Yuu's Fist", new[] { "Crit Damage +500%", "Crit Chance over 35% adds to Crit Damage" }, new[] { "Crit Chance locked at 35%" });
        Say("Jeff's Ember Soul", new[] { "Max HP +5", "All stats +3%", "Can exceed limits" }, new string[0]);
    }

    // ---- the second set's workings ----

    private static PollutionChange[] Every(float a)
    {
        return new[] { P(PollutionType.Air, a), P(PollutionType.Water, a), P(PollutionType.Waste, a), P(PollutionType.Soil, a) };
    }

    private PlayerXP Xp() => Player() != null ? Player().GetComponent<PlayerXP>() : null;

    public Item Find(string itemName)
    {
        foreach (Item i in items) if (i.name == itemName) return i;
        return null;
    }

    /// Stray Hair and Wig: a hit slows by all of them together, for as long as the longest of them does.
    private void SyncHitSlow()
    {
        var st = Stats();
        if (st == null) return;
        int hairs = CountOf("Stray Hair"), wigs = CountOf("Wig");
        st.hitSlow = 0.05f * hairs + 0.08f * wigs;
        st.hitSlowSeconds = wigs > 0 ? 3f : hairs > 0 ? 2f : 0f;
    }

    /// The handkerchiefs held, as ItemEffects counts them: a Schrodinger's is a Dirty and a Clean one, each twice over.
    private void SyncHandkerchiefs()
    {
        var fx = ItemEffects.For(Player());
        if (fx == null) return;
        int both = CountOf("Schrodinger's Handkerchief");
        fx.SetHandkerchiefs(CountOf("Dirty Handkerchief") + 2 * both, CountOf("Clean Handkerchief") + 2 * both);
    }

    /// Takes one of 'item' away from the player (only for items whose worth is counted, not added: the handkerchiefs).
    private void TakeAway(Item item)
    {
        int n = Count(item);
        if (n <= 0) return;
        counts[item] = n - 1;
        if (n - 1 <= 0) owned.Remove(item);
    }

    /// The stats "every stat" and "a random stat" mean (Jeff's Ember Soul, Useless Scrap).
    private static readonly string[] StatNames =
    {
        "Damage", "Crit Chance", "Crit Damage", "Move Speed", "Max HP", "HP Regen",
        "Skill Cooldown", "Damage Taken", "Dodge", "Pickup Range", "Skill Area", "XP Gain",
    };
    private const int CooldownStat = 6, DamageTakenStat = 7;

    /// Makes the stat numbered 'which' (StatNames) better by 'by' (0.03 = 3% better; below 0 = worse). For cooldowns
    /// and damage taken, better is less of it.
    private void ChangeStat(int which, float by)
    {
        var st = Stats();
        var h = Health();
        var xp = Xp();
        var move = Player() != null ? Player().GetComponent<PlayerMove>() : null;
        switch (which)
        {
            case 0: if (st != null) st.damageBonus += by; break;
            case 1: if (st != null) st.critChance += by; break;
            case 2: if (st != null) st.critMultiplier += by; break;
            case 3: if (move != null) move.moveSpeed *= 1f + by; break;
            case 4: if (h != null) h.ApplyMaxHpBonus(h.maxHp * by); break;
            case 5: if (h != null) { h.regenPerSecond += Mathf.Abs(h.regenPerSecond) * by; h.regenPercentPerSecond += Mathf.Abs(h.regenPercentPerSecond) * by; } break;
            case CooldownStat: if (st != null) st.cooldownReduction += by; break;
            case DamageTakenStat: if (h != null) h.ApplyDamageReduction(by); break;
            case 8: if (st != null) st.dodgeChance += by; break;
            case 9: if (xp != null) xp.pickupRadiusMultiplier += by; break;
            case 10: if (st != null) st.areaMultiplier += by; break;
            case 11: if (xp != null) xp.xpGainMultiplier += by; break;
        }
    }

    private readonly int[] scrapped = new int[12];
    /// What the last Useless Scrap did ("Move speed -8%"), for whoever shows it.
    public string LastScrap { get; private set; }

    /// Useless Scrap: one stat, drawn at random, 8% worse; and 1 more of one pollution, drawn at random.
    private void Scrap()
    {
        int which = Random.Range(0, StatNames.Length);
        ChangeStat(which, -0.08f);
        scrapped[which]++;
        bool up = which == CooldownStat || which == DamageTakenStat;
        LastScrap = StatNames[which] + (up ? " +8%" : " -8%");
        if (PollutionManager.Instance != null) PollutionManager.Instance.Add((PollutionType)Random.Range(0, PollutionManager.TypeCount), 1f);

        // Its lines on the pause screen: what all the scrap held has cost so far.
        Item scrap = Find("Useless Scrap");
        if (scrap == null) return;
        var lines = new List<string>();
        for (int i = 0; i < scrapped.Length; i++)
            if (scrapped[i] > 0) lines.Add(StatNames[i] + (i == CooldownStat || i == DamageTakenStat ? " +" : " -") + (8 * scrapped[i]) + "%");
        scrap.losses = lines.ToArray();
    }

    [Header("Jonathan's Pocket")]
    [Tooltip("How many times more the player may reach into the pocket after its three items.")]
    public int pocketReaches = 3;
    [Tooltip("What a reach finds: the chance (0-1) of a common, a rare and a top item. The rest is Useless Scrap.")]
    [Range(0f, 1f)] public float pocketCommon = 0.3f;
    [Range(0f, 1f)] public float pocketRare = 0.2f;
    [Range(0f, 1f)] public float pocketTop = 0.1f;

    /// Any item of 'tier' that can be dealt, at random (null if there is none).
    public Item RandomOf(Tier tier)
    {
        var some = new List<Item>();
        foreach (Item i in items) if (i.tier == tier && !i.hidden) some.Add(i);
        return some.Count > 0 ? some[Random.Range(0, some.Count)] : null;
    }

    /// Jonathan's Pocket, just taken: a common, a rare and a top item out of it, all given. Returns them as given.
    public Item[] TakeFromPocket()
    {
        var found = new List<Item>();
        foreach (Tier tier in new[] { Tier.Common, Tier.Rare, Tier.Top })
        {
            Item given = Grant(RandomOf(tier));
            if (given != null) found.Add(given);
        }
        return found.ToArray();
    }

    /// One more reach into the pocket: an item by the odds above, or Useless Scrap. Given, and returned as given.
    public Item ReachIntoPocket()
    {
        float roll = Random.value;
        Item found = roll < pocketCommon ? RandomOf(Tier.Common)
                   : roll < pocketCommon + pocketRare ? RandomOf(Tier.Rare)
                   : roll < pocketCommon + pocketRare + pocketTop ? RandomOf(Tier.Top)
                   : Find("Useless Scrap");
        return Grant(found);
    }

    private void Rank(Tier tier, params string[] itemNames)
    {
        foreach (string itemName in itemNames)
        {
            bool found = false;
            foreach (Item i in items) if (i.name == itemName) { i.tier = tier; found = true; }
            if (!found) Debug.LogWarning("ItemSystem: no item called '" + itemName + "' to rank.");
        }
    }

    private void Say(string itemName, string[] gains, string[] losses)
    {
        foreach (Item i in items)
        {
            if (i.name != itemName) continue;
            i.gains = gains;
            i.losses = losses;
            var all = new List<string>(gains);
            all.AddRange(losses);
            i.description = string.Join(". ", all.ToArray()) + ".";
            return;
        }
        Debug.LogWarning("ItemSystem: no item called '" + itemName + "' to describe.");
    }

    [Tooltip("An item-carrying enemy leaves a chest where it falls (off: the plain pickup, as a boss leaves).")]
    public bool carriersLeaveChests = true;

    /// The item-carrying enemy fell at 'at': what it carried is left there (a chest to open, like any other).
    public void DropFromCarrier(Vector3 at)
    {
        // (one that flew may have fallen over a river, or over a roof: what it leaves lands on the nearest ground the player can walk to)
        if (Player() != null) at = WalkableGround.Nearest(at, Player().transform.position);
        if (!carriersLeaveChests) { DropAt(at, true); return; }
        if (Player() != null) at.y = PlayerMove.FeetY(Player().transform);   // on the floor, even under one that flew
        ItemChest.Create(at, chestPrefab, chestOpenRadius, false).Pop();
    }

    /// Levels without one of their own still get items (a plain golden box,
    /// no glow; the Fuel Bottle's fire an orange disc). Called by SystemsBootstrap.
    public static void EnsureExists()
    {
        if (Instance != null || FindObjectOfType<ItemSystem>() != null) return;
        new GameObject("ItemSystem").AddComponent<ItemSystem>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private GameObject Player()
    {
        if (player == null) player = GameObject.FindGameObjectWithTag("Player");
        return player;
    }
    private PlayerStats Stats() => PlayerStats.For(Player());
    private PlayerHealth Health() => Player() != null ? Player().GetComponent<PlayerHealth>() : null;

    public bool Has(string itemName) => owned.Exists(i => i.name == itemName);

    /// How many of the item called 'itemName' the player has (while one is being granted, that one is counted).
    public int CountOf(string itemName)
    {
        foreach (Item i in items) if (i.name == itemName) return Count(i);
        return 0;
    }

    [Tooltip("How many times, on each item card, the player may turn the item down for another one (R on the card).")]
    public int itemSwaps = 1;
    /// Swaps over and above each card's own (Playing Cards): kept until used, on any item card.
    [System.NonSerialized] public int extraSwaps;

    /// Any item other than 'not', at random - owned already or not: items stack. (Null only if there is no other.)
    public Item AnotherUnowned(Item not)
    {
        var left = new List<Item>();
        foreach (var i in items) if (i != not && Dealt(i)) left.Add(i);
        return left.Count > 0 ? left[Random.Range(0, left.Count)] : null;
    }

    /// Any item, at random - owned already or not: items stack.
    public Item RandomUnowned()
    {
        return items != null && items.Length > 0 ? AnotherUnowned(null) : null;
    }

    /// The player gets 'item': its effect and its pollution, again each time they get another of it (the effects
    /// add up). (What it is, is shown by ItemRewardCard.)
    /// Returns the item as it was given: a Dirty Handkerchief coming to a player who holds a Clean one (or the other
    /// way round) makes a Schrodinger's Handkerchief of the pair - the one held is taken, and that is what they get.
    public Item Grant(Item item)
    {
        if (item == null) return null;
        FourthWall.Note("I:" + item.name);   // (as asked for: made again later, the two handkerchiefs join as they did)
        string partner = item.name == "Dirty Handkerchief" ? "Clean Handkerchief" : item.name == "Clean Handkerchief" ? "Dirty Handkerchief" : null;
        if (partner != null && CountOf(partner) > 0)
        {
            Item both = Find("Schrodinger's Handkerchief");
            if (both != null) { TakeAway(Find(partner)); item = both; }
        }
        if (!owned.Contains(item)) owned.Add(item);
        counts[item] = Count(item) + 1;
        item.apply?.Invoke();
        var pollution = PollutionManager.Instance;
        if (pollution != null && !FourthWall.Regaining) pollution.Apply(item.pollution);
        return item;
    }

    // ---- testing (while playing: right-click the component's title in the Inspector) ----

    [ContextMenu("Test: give Fuel Bottle")]
    private void TestGiveFuelBottle()
    {
        foreach (Item i in items) if (i.name == "Fuel Bottle") Grant(i);
    }

    [ContextMenu("Test: give every item")]
    private void TestGiveAll()
    {
        foreach (Item i in items) Grant(i);
    }

    [ContextMenu("Test: drop an item by the player")]
    private void TestDrop()
    {
        if (Player() != null) DropAt(Player().transform.position + Vector3.forward * 4f, true);
    }

    /// An elite fell at 'at': maybe an item. A boss: always (while any are left).
    public void DropAt(Vector3 at, bool always)
    {
        if (AllOwned) return;
        if (!always && Random.value >= eliteDropChance) return;
        if (Player() != null) at.y = PlayerMove.FeetY(Player().transform); // on the floor, even under a flying boss
        // (which item it is, is chosen from three when it is picked up: it lies there as the plain pickup)
        ItemPickup.Create(at, pickupPrefab, pickupGlowVfx, pickupRadius, null, pickupPictureSize);
    }
}
