using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    public class EnemyType
    {
        public string name;
        // The pollution meter this family grows out of: the higher that
        // meter, the more often they spawn, the tougher they are and the
        // more of them come out elite.
        public PollutionType pollutionType;
        public float hpMult = 1f;
        public float speedMult = 1f;
        public float damageMult = 1f;
        public float scale = 1f;
        public Color color = Color.white;

        [Tooltip("The enemy's model. Its pivot should be at its feet and it needs a collider. Leave empty for a plain coloured sphere.")]
        public GameObject prefab;

        [Tooltip("How many half-size copies burst out when one dies (0 = none). Bosses don't split, and the copies don't split again.")]
        public int splitInto;

        [Tooltip("Effect played where one dies, e.g. a particle burst. Sized for a regular one; elites, bosses and split copies scale it to their size.")]
        public GameObject deathVfx;

        [Tooltip("Flies straight at the player over buildings instead of walking round them on the NavMesh.")]
        public bool flying;

        [Tooltip("Trail left while it moves (a World-space effect emitting by distance), kept at the middle of its body.")]
        public GameObject trailVfx;
        [Tooltip("Soil: mud patches it leaves along its way (this effect), slowing the player who steps in them.")]
        public GameObject mudPatchVfx;
    }

    /// The kinds of elite with their own behaviour (one per pollution meter).
    public enum EliteKind { BoulderRusher, CanPopper, SludgeSpitter, FumeSpirit }

    /// An elite of its own kind for one pollution meter: it appears instead
    /// of a plain bigger elite of that family once the meter is High
    /// (highFrom). Can Poppers aren't rolled for: packSize of them dart
    /// across the map every packInterval seconds while Waste is High.
    [System.Serializable]
    public class EliteType : EnemyType
    {
        public EliteKind kind;
        [Tooltip("Can Popper: how many are sent at once, each darting its own way across the map (from its own side).")]
        public int packSize = 1;
        [Tooltip("Can Popper: seconds between sends, while the meter is High.")]
        public float packInterval = 3f;
        [Tooltip("Sludge Spitter: the flying blob (empty: a sphere in its colour).")]
        public GameObject projectilePrefab;
        [Tooltip("Sludge Spitter: trail the blob leaves as it flies (e.g. sludge dripping off it).")]
        public GameObject projectileTrailVfx;
        [Tooltip("Sludge Spitter: where its blob lands. Fume Spirit: the fumes it leaves.")]
        public GameObject attackVfx;
    }

    public Transform player;
    [Tooltip("Seconds of play before the first enemy comes (the level's clock runs from the start all the same).")]
    public float startDelay = 3f;
    public float spawnInterval = 4f;
    public float minSpawnInterval = 4f;
    public float spawnDistance = 15f;
    [Tooltip("A level with pollution sources still standing: enemies come out by one of the sources the player has come near enough to wake (its Wake Distance), and set off to find the player; none come while every source is asleep. Spawn Distance is used once no source is left.")]
    public bool spawnAtSources = true;
    public float enemySpeed = 3f;

    // How much harder the run gets per second survived, and a cap so it
    // doesn't spiral into an unplayable bullet-hell.
    public float difficultyPerSecond = 0.02f;
    public float maxDifficultyScale = 5f;
    [Tooltip("Enemies' touch damage stops growing at this many times what it starts as (their health goes on growing to Max Difficulty Scale).")]
    public float maxDamageScale = 2.5f;
    [Tooltip("The same for a pollution boss's damage.")]
    public float bossMaxDamageScale = 1.5f;

    [Tooltip("A walking enemy that has moved less than Stuck Distance in this many seconds, while trying to get to the player, counts as stuck. 0 = never.")]
    public float stuckSeconds = 3f;
    [Tooltip("Metres. (A slowed enemy is judged by half of what its speed allowed, if that is less.)")]
    public float stuckDistance = 3f;
    [Tooltip("A stuck enemy goes straight at the player for this long, through walls and off the walkable ground, then finds its way again.")]
    public float ghostSeconds = 2f;

    // How strongly pollution feeds back into the fight (spawn rate, enemy
    // health/damage, elite chance). 0 switches the effect off, 1 is the
    // report's numbers, higher is harsher.
    public float pollutionDifficulty = 1f;

    // Pollution tiers (report 4.3.2). A family is judged by its OWN meter:
    //   below moderateFrom  Low       the base game
    //   moderateFrom and up Moderate  +10% spawn weight and strength
    //   highFrom and up     High      +20%, and elites ("mutated") start to appear
    //   severeFrom and up   Severe    +30%, and more elites
    // (Critical, 100 by default, summons the boss - see PollutionManager.)
    public float moderateFrom = 30f;
    public float highFrom = 60f;
    public float severeFrom = 70f;
    public float moderateBonus = 0.10f;
    public float highBonus = 0.20f;
    public float severeBonus = 0.30f;

    // Hard cap on live enemies so a heavily polluted late game can't pile
    // up hundreds of them.
    public int maxEnemies = 120;

    [Tooltip("How many enemies come, x this (items lower it: Sample Tube 0.95 = 5% fewer). Stretches the time between spawns and the live-enemy cap alike.")]
    public float spawnRateMultiplier = 1f;

    [Tooltip("Off: ordinary enemies and elites throw no shadow (bosses always do). Shadows cost two more drawings of every enemy.")]
    public bool enemiesCastShadows;

    [Tooltip("How many enemies come each time one is due. (The level of waves raises it as the waves go on: see WaveDirector.)")]
    public int spawnsAtOnce = 3;
    [Tooltip("Every this many seconds of the level, More Each Time more enemies come at a time (60 with 1 = one more every minute). 0 = never.")]
    public float moreEverySeconds = 0f;
    public int moreEachTime = 1;

    [Tooltip("Experience for a kill is multiplied by this (1 = unchanged, 1.25 = 25% more).")]
    public float killXpMultiplier = 1f;
    /// Enemies (and bosses) that come from now on hit this many times as hard (items raise it).
    [System.NonSerialized] public float enemyDamageMultiplier = 1f;

    /// Enemies (not bosses) come with their health multiplied by this. The level of waves raises it wave by wave (WaveDirector).
    [System.NonSerialized] public float lateHealth = 1f;

    // Pollution boss health = bossHp + bossHpPerKill * bosses already beaten,
    // then scaled up by how polluted that meter is.
    [Header("Boss models")]
    [Tooltip("The pollution bosses' own models, in this order: Air, Water, Waste, Soil. An empty one falls back to that family's enemy model, made bigger.")]
    public GameObject[] bossPrefabs = new GameObject[4];
    [Tooltip("Their size, x the size they have in their prefab.")]
    public float bossModelScale = 1f;
    [Tooltip("How high above the ground each carries itself (Air, Water, Waste, Soil), in metres. The air boss hangs out of reach and fights with its attacks alone.")]
    public float[] bossHover = { 4.5f, 0f, 0f, 0f };
    [Tooltip("Degrees each model is turned so that its face looks where it goes (Air, Water, Waste, Soil).")]
    public float[] bossYaw = { 0f, 0f, 0f, 0f };

    public float bossHp = 800f;
    public float bossHpPerKill = 400f;

    // When a boss appears it swallows every enemy still on the field: this
    // share of each one's remaining health is added to the boss, up to
    // bossAbsorbCap times the boss's own base health (so a crowded screen
    // can't make it unkillable).
    public float bossAbsorbFraction = 0.6f;
    public float bossAbsorbCap = 1.2f;

    // Left empty in the Inspector, this fills with the defaults below on
    // Awake so existing scene setups don't need to configure it by hand.
    public EnemyType[] enemyTypes;

    [Tooltip("Elites with their own behaviour, one per pollution meter. Left empty, the defaults are filled in on Awake. A meter without one gets plain bigger elites.")]
    public EliteType[] eliteTypes;
    private float[] packTimers;

    // Elites appear from the High tier (highFrom) and become more common up
    // to this chance at a full meter.
    private const float MaxEliteChance = 0.45f;
    private const float EliteScaleMult = 1.35f;
    private const float EliteHpMult = 2.5f;
    private const float EliteDamageMult = 1.5f;
    private const float EliteXpMult = 3f;

    private const float BossMinScale = 1.5f;
    private const float BossScaleMult = 1.3f;
    private const float BossXp = 40f;

    [Tooltip("Elites come even with every meter below High (the final level switches this on after wave 10).")]
    public bool elitesAlways;
    [Tooltip("With Elites Always: the least chance that a spawn is an elite.")]
    public float minEliteChance = 0.15f;

    private float timer;
    private float runTime;
    private bool halted;

    public float RunTime => runTime;

    /// Testing: the level's clock jumps to 'seconds' (enemies as strong as they are by then).
    public void SkipTo(float seconds)
    {
        runTime = Mathf.Max(runTime, seconds);
    }

    /// Height of the player's feet - the ground the fight happens on. Enemies
    /// spawn standing on it and the boss arena is built on it, so the scene's
    /// ground doesn't have to sit at Y = 0.
    public float GroundY
    {
        get { return player != null ? PlayerMove.FeetY(player) : 0f; }
    }

    /// The level's finale has begun: no more regular waves. Enemies already
    /// on the field keep chasing, and the clock keeps running.
    public void HaltSpawning()
    {
        halted = true;
    }

    /// Regular spawning goes on again (after the pause between two waves).
    public void ResumeSpawning()
    {
        halted = false;
    }

    private void Awake()
    {
        if (enemyTypes == null || enemyTypes.Length == 0) FillDefaultEnemyTypes();
        if (eliteTypes == null || eliteTypes.Length == 0) FillDefaultEliteTypes();
    }

    /// The pollution-60 elites: Boulder Rusher (Soil), Can Popper (Waste),
    /// Sludge Spitter (Water), Fume Spirit (Air). Also on the component's
    /// right-click menu.
    [ContextMenu("Fill Default Elite Types")]
    private void FillDefaultEliteTypes()
    {
        eliteTypes = new EliteType[]
        {
            new EliteType { name = "Boulder Rusher", kind = EliteKind.BoulderRusher, pollutionType = PollutionType.Soil,  hpMult = 4f,   speedMult = 0.9f, damageMult = 2f,   scale = 1.6f, color = Color.Lerp(PollutionPalette.ColorOf(PollutionType.Soil), Color.white, 0.3f) },
            new EliteType { name = "Can Popper",     kind = EliteKind.CanPopper,     pollutionType = PollutionType.Waste, hpMult = 0.2f, speedMult = 4f,   damageMult = 0.8f, scale = 0.5f, color = Color.Lerp(PollutionPalette.ColorOf(PollutionType.Waste), Color.white, 0.3f), packSize = 4, packInterval = 6f },
            new EliteType { name = "Sludge Spitter", kind = EliteKind.SludgeSpitter, pollutionType = PollutionType.Water, hpMult = 2.5f, speedMult = 0.8f, damageMult = 1.5f, scale = 1.3f, color = Color.Lerp(PollutionPalette.ColorOf(PollutionType.Water), Color.white, 0.3f) },
            new EliteType { name = "Fume Spirit",    kind = EliteKind.FumeSpirit,    pollutionType = PollutionType.Air,   hpMult = 1.5f, speedMult = 1.3f, damageMult = 1.2f, scale = 1f,   color = Color.Lerp(PollutionPalette.ColorOf(PollutionType.Air), Color.white, 0.3f), flying = true },
        };
    }

    /// This meter's own elite (rolled one at a time), or null.
    private EliteType RolledEliteFor(PollutionType type)
    {
        if (eliteTypes == null) return null;
        foreach (var e in eliteTypes)
            if (e != null && e.pollutionType == type && e.kind != EliteKind.CanPopper) return e;
        return null;
    }

    /// One of this meter's own elites at 'at' (the Water boss splits them off itself). Null if the meter has none.
    public EnemyChase SpawnEliteOf(PollutionType type, Vector3 at)
    {
        EliteType e = RolledEliteFor(type);
        return e != null ? SpawnElite(e, at) : null;
    }

    /// Can Poppers go out every packInterval while their meter is High.
    private void UpdatePacks()
    {
        if (eliteTypes == null) return;
        if (packTimers == null || packTimers.Length != eliteTypes.Length) packTimers = new float[eliteTypes.Length];
        var pollution = PollutionManager.Instance;

        for (int i = 0; i < eliteTypes.Length; i++)
        {
            EliteType e = eliteTypes[i];
            if (e == null || e.kind != EliteKind.CanPopper) continue;
            bool high = elitesAlways || (pollution != null && pollutionDifficulty > 0f && pollution.Get(e.pollutionType) >= highFrom);
            if (!high) { packTimers[i] = 3f; continue; } // the first one 3 s after the meter turns High
            packTimers[i] -= Time.deltaTime;
            if (packTimers[i] > 0f) continue;
            packTimers[i] = Mathf.Max(1f, e.packInterval);
            SendPack(e);
        }
    }

    /// One regular enemy of 'family' at 'at' (a pollution source sends
    /// these out). Null when the field is full or no enemy type has that family.
    // ---------- cheat mode ----------

    /// Cheat mode: nothing comes by itself any more - not the usual enemies, not the packs, not what the pollution
    /// sources or an ambush send - until it is switched off again. What the cheat screen asks for still comes.
    [System.NonSerialized] public bool cheatHold;
    private bool cheatSpawning;

    /// Cheat mode: one enemy of 'family' at 'at' - the usual kind, or that meter's elite.
    public EnemyChase CheatSpawn(PollutionType family, Vector3 at, bool elite)
    {
        cheatSpawning = true;
        try
        {
            if (!elite) return SpawnAt(family, at);
            if (eliteTypes != null)
                foreach (EliteType e in eliteTypes)
                    if (e != null && e.pollutionType == family) return SpawnElite(e, at);
            return null;
        }
        finally { cheatSpawning = false; }
    }

    public EnemyChase SpawnAt(PollutionType family, Vector3 at)
    {
        if (cheatHold && !cheatSpawning) return null;
        if (player == null || enemyTypes == null) return null;
        if (EnemyChase.AliveCount >= Mathf.CeilToInt(maxEnemies * spawnRateMultiplier)) return null;
        foreach (EnemyType t in enemyTypes)
        {
            if (t == null || t.pollutionType != family) continue;
            EnemyChase c = Spawn(t, false, false, spawnDistance);
            if (c == null) return null;
            c.PlaceAt(at);
            return c;
        }
        return null;
    }

    /// One regular enemy of 'family', appearing where this level's enemies come from (Spawn Distance from the
    /// player, on ground it can walk in from) - whether or not the field is full or the waves have stopped.
    /// An ambush is made of these. Null when no enemy type has that family.
    public EnemyChase SpawnOutside(PollutionType family)
    {
        if (cheatHold) return null;
        if (player == null || enemyTypes == null) return null;
        foreach (EnemyType t in enemyTypes)
            if (t != null && t.pollutionType == family) return Spawn(t, false, false, spawnDistance);
        return null;
    }

    /// 'packSize' Can Poppers, each darting in a straight line across the
    /// map its own way: from spawnDistance out, each from its own side (the
    /// circle round the player shared out between them, with a little
    /// jitter), through a random spot within popperSpread of the player,
    /// and away.
    public void SendPack(EliteType e)
    {
        if (player == null) return;
        int n = Mathf.Max(1, e.packSize);
        float slice = Mathf.PI * 2f / n;
        float first = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < n; i++)
        {
            float angle = first + slice * i + Random.Range(-0.3f, 0.3f) * slice;
            Vector3 start = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnDistance;
            Vector2 near = Random.insideUnitCircle * popperSpread;
            Vector3 dir = player.position + new Vector3(near.x, 0f, near.y) - start;
            dir.y = 0f;
            dir.Normalize();
            EnemyChase c = SpawnElite(e, start);
            var popper = c != null ? c.GetComponent<CanPopper>() : null;
            if (popper != null) { popper.direction = dir; popper.leaveDistance = spawnDistance * 2.5f; }
        }
    }

    [Header("Waste enemies: pieces thrown off as they die")]
    public int wasteShards = 4;
    public float wasteShardSpeed = 9f;
    public float wasteShardRange = 13f;
    [Tooltip("A piece's damage, x the enemy's touch damage.")]
    public float wasteShardDamage = 0.5f;

    [Tooltip("Can Poppers cross within this many metres of the player, each a different way.")]
    public float popperSpread = 8f;

    /// One elite of its own kind: built like any enemy of its family (its
    /// own stats, model and colour), worth elite XP, with its behaviour.
    public EnemyChase SpawnElite(EliteType e, Vector3? at = null)
    {
        EnemyChase c = Spawn(e, false, false, spawnDistance);
        if (c == null) return null;
        if (at.HasValue)
        {
            c.PlaceAt(at.Value);
        }
        c.xpValue *= EliteXpMult;
        c.gameObject.name = e.name;
        // (an elite is likelier to be carrying an item: another roll at its own odds)
        if (ItemSystem.Instance != null && c.GetComponent<ItemCarrier>() == null && ItemSystem.Instance.RollCarrier(true)) ItemCarrier.Mark(c);
        var fallen = c.transform;
        c.onKilled += () => { if (ItemSystem.Instance != null && fallen != null) ItemSystem.Instance.DropAt(fallen.position, false); };

        switch (e.kind)
        {
            case EliteKind.BoulderRusher:
                c.gameObject.AddComponent<BoulderRusher>();
                break;
            case EliteKind.CanPopper:
                c.flying = true; // straight across, over whatever is in the way
                c.knockbackForce = 0f; // hits don't knock it off its line
                c.knockbackDuration = 0f;
                c.gameObject.AddComponent<CanPopper>();
                break;
            case EliteKind.SludgeSpitter:
                var spit = c.gameObject.AddComponent<SludgeSpitter>();
                spit.blobPrefab = e.projectilePrefab;
                spit.blobTrailVfx = e.projectileTrailVfx;
                spit.splashVfxPrefab = e.attackVfx;
                break;
            case EliteKind.FumeSpirit:
                c.gameObject.AddComponent<FumeSpirit>().fumeVfxPrefab = e.attackVfx;
                break;
        }
        return c;
    }


    /// One family per pollution meter, tinted with that meter's HUD colour so
    /// an enemy's colour tells you which bar feeds it. Also on the
    /// component's right-click menu, to get the list into the Inspector and
    /// drag models onto it.
    [ContextMenu("Fill Default Enemy Types")]
    private void FillDefaultEnemyTypes()
    {
        enemyTypes = new EnemyType[]
        {
            new EnemyType { name = "Grunt",   pollutionType = PollutionType.Waste, hpMult = 1f,   speedMult = 1f,   damageMult = 1f,   scale = 1f,   color = PollutionPalette.ColorOf(PollutionType.Waste) },
            new EnemyType { name = "Runner",  pollutionType = PollutionType.Air,   hpMult = 0.5f, speedMult = 1.4f, damageMult = 0.7f, scale = 0.7f, color = PollutionPalette.ColorOf(PollutionType.Air), flying = true },
            new EnemyType { name = "Brute",   pollutionType = PollutionType.Water, hpMult = 3f,   speedMult = 0.6f, damageMult = 2f,   scale = 1.6f, color = PollutionPalette.ColorOf(PollutionType.Water), splitInto = 2 },
            new EnemyType { name = "Crawler", pollutionType = PollutionType.Soil,  hpMult = 1.2f,  speedMult = 0.8f, damageMult = 1.2f, scale = 1.3f, color = PollutionPalette.ColorOf(PollutionType.Soil) },
        };
    }

    private void Update()
    {
        if (player == null) return;

        runTime += Time.deltaTime;
        if (halted || cheatHold) return;
        if (runTime < startDelay) return;   // a breath at the start of the level: nothing comes yet

        // A pollution boss is the whole encounter: regular waves and elites
        // (Can Poppers included) hold off until it is dead.
        var pollution = PollutionManager.Instance;
        bool bossUp = pollution != null && pollution.BossHoldsWaves;

        if (!bossUp) UpdatePacks();

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        float interval = Mathf.Max(minSpawnInterval, spawnInterval - runTime * 0.01f);
        interval *= PollutionIntervalFactor();
        timer = Mathf.Max(minSpawnInterval * 0.5f, interval) / Mathf.Max(0.05f, spawnRateMultiplier);

        if (bossUp) return;

        int atOnce = spawnsAtOnce;
        if (moreEverySeconds > 0f) atOnce += Mathf.FloorToInt(runTime / moreEverySeconds) * moreEachTime;
        for (int i = 0; i < Mathf.Max(1, atOnce); i++) SpawnEnemy();
    }

    // ---------- pollution -> difficulty ----------

    /// The tier bonus for a meter reading: 0 in the Low tier, then
    /// moderateBonus / highBonus / severeBonus.
    private float TierBonus(float meter)
    {
        if (meter >= severeFrom) return severeBonus;
        if (meter >= highFrom) return highBonus;
        if (meter >= moderateFrom) return moderateBonus;
        return 0f;
    }

    /// How boosted a family is right now: 1 in the Low tier, 1.1 / 1.2 / 1.3
    /// above it (more with a higher pollutionDifficulty). Used for how often
    /// the family spawns and how much health and damage it has.
    private float PollutionScale(PollutionType type)
    {
        var pollution = PollutionManager.Instance;
        if (pollution == null) return 1f;

        return 1f + pollutionDifficulty * TierBonus(pollution.Get(type));
    }

    /// Time between waves is divided by the average boost of the families:
    /// every family at +30% means waves come 30% as often again.
    private float PollutionIntervalFactor()
    {
        float sum = 0f;
        for (int i = 0; i < enemyTypes.Length; i++)
            sum += PollutionScale(enemyTypes[i].pollutionType);

        float mean = sum / enemyTypes.Length;
        return 1f / Mathf.Max(0.25f, mean);
    }

    /// 0 until the family's meter reaches the High tier, then rising to
    /// MaxEliteChance at a full meter.
    private float EliteChance(PollutionType type)
    {
        var pollution = PollutionManager.Instance;
        float least = elitesAlways ? minEliteChance : 0f;
        if (pollution == null || pollutionDifficulty <= 0f) return least;

        return Mathf.Max(least, MaxEliteChance * Mathf.InverseLerp(highFrom, 100f, pollution.Get(type)));
    }

    /// Weighted pick: a family's weight is its boost, so with all meters low
    /// the mix is even and a polluted meter makes its own enemies more
    /// common (+10% / +20% / +30% by tier).
    private EnemyType PickType()
    {
        float total = 0f;
        for (int i = 0; i < enemyTypes.Length; i++)
            total += PollutionScale(enemyTypes[i].pollutionType);

        float roll = Random.value * total;
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            roll -= PollutionScale(enemyTypes[i].pollutionType);
            if (roll <= 0f) return enemyTypes[i];
        }
        return enemyTypes[enemyTypes.Length - 1];
    }

    // ---------- spawning ----------

    private void SpawnEnemy()
    {
        if (EnemyChase.AliveCount >= Mathf.CeilToInt(maxEnemies * spawnRateMultiplier)) return;
        // A level whose enemies come out of the pollution sources: none while the player is far from all of them.
        if (spawnAtSources && PollutionSource.All.Count > 0 && player != null && !PollutionSource.AnyAwake(player.position)) return;

        EnemyType t = PickType();
        bool elite = Random.value < EliteChance(t.pollutionType);
        // A meter with an elite of its own sends that; otherwise a bigger,
        // tougher one of the family.
        EliteType own = elite ? RolledEliteFor(t.pollutionType) : null;
        if (own != null) SpawnElite(own);
        else Spawn(t, elite, false, spawnDistance);
    }

    /// Called by PollutionManager when a meter hits critical. The boss is a
    /// big, slow, knockback-proof version of the enemy family tied to that
    /// meter. 'distance' is how far from the player it appears; 'absorbedHp'
    /// and 'absorbedCount' describe the enemies it is swallowing (the
    /// manager removes them) and feed its health and XP reward.
    public EnemyChase SpawnBoss(PollutionType type, float distance, float absorbedHp, int absorbedCount)
    {
        if (player == null || enemyTypes == null || enemyTypes.Length == 0) return null;

        EnemyType t = enemyTypes[0];
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            if (enemyTypes[i].pollutionType == type)
            {
                t = enemyTypes[i];
                break;
            }
        }
        return Spawn(t, false, true, distance, absorbedHp, absorbedCount);
    }

    /// A walker mustn't appear inside a building, or in the air: move the spot to the
    /// nearest walkable ground on the NavMesh, at that ground's own height. Without a
    /// NavMesh, or with nothing walkable near, the spot stays as it is.
    private static Vector3 OnWalkableGround(Vector3 spot)
    {
        if (UnityEngine.AI.NavMesh.SamplePosition(spot, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas))
            spot = hit.position;
        return spot;
    }

    private UnityEngine.AI.NavMeshPath reachPath;

    /// Can something standing at 'spot' walk all the way to the player? (True where there is no NavMesh to ask.)
    private bool Reachable(Vector3 spot)
    {
        if (player == null) return true;
        if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out UnityEngine.AI.NavMeshHit from, 6f, UnityEngine.AI.NavMesh.AllAreas)) return true;
        if (!UnityEngine.AI.NavMesh.SamplePosition(player.position, out UnityEngine.AI.NavMeshHit to, 6f, UnityEngine.AI.NavMesh.AllAreas)) return true;
        if (reachPath == null) reachPath = new UnityEngine.AI.NavMeshPath();
        return UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, reachPath)
               && reachPath.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
    }

    /// Where an enemy coming in from outside appears: out of a spawn gate where the scene has them; by a pollution
    /// source while any stands (Spawn At Sources); otherwise 'distance' from the player, on any side.
    private Vector3 ComingInSpot(float distance)
    {
        Vector3 gateSpot;
        if (SpawnGate.TryPick(player.position, out gateSpot)) return gateSpot;

        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 away = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        if (spawnAtSources && PollutionSource.All.Count > 0)
        {
            // One of the sources the player is near enough to have woken, at random.
            PollutionSource source = null;
            int awake = 0;
            foreach (PollutionSource each in PollutionSource.All)
            {
                if (each == null || !each.AwakeFor(player.position)) continue;
                awake++;
                if (Random.Range(0, awake) == 0) source = each;
            }
            if (source != null) return source.transform.position + away * Mathf.Max(1f, source.spawnRadius);
        }
        return player.position + away * distance;
    }

    private EnemyChase Spawn(EnemyType t, bool elite, bool boss, float distance,
                             float absorbedHp = 0f, int absorbedCount = 0)
    {
        float scale = t.scale;
        if (boss) scale = Mathf.Max(BossMinScale, t.scale * BossScaleMult);
        else if (elite) scale *= EliteScaleMult;

        // (A boss rises 'distance' from the player, on any side; split copies - distance 0 - appear where their parent died.)
        bool comesIn = !boss && distance > 0f;
        float side = Random.Range(0f, Mathf.PI * 2f);
        Vector3 spawnPos = comesIn ? ComingInSpot(distance)
                                   : player.position + new Vector3(Mathf.Cos(side), 0f, Mathf.Sin(side)) * distance;
        spawnPos.y = GroundY; // stands on the player's ground
        if (!t.flying) spawnPos = OnWalkableGround(spawnPos);
        // A walker must be able to walk to the player from there: the NavMesh also covers ground nobody can get to
        // (behind walls, outside the map) - a spot on one of those is thrown again, a few times.
        if (!t.flying && !boss && distance > 0f)
        {
            for (int tries = 0; tries < 8 && !Reachable(spawnPos); tries++)
            {
                spawnPos = ComingInSpot(distance);
                spawnPos.y = GroundY;
                spawnPos = OnWalkableGround(spawnPos);
            }
        }

        GameObject bossModel = null;
        if (boss && bossPrefabs != null && (int)t.pollutionType < bossPrefabs.Length) bossModel = bossPrefabs[(int)t.pollutionType];

        GameObject enemy;
        BossGait gait = null;
        if (bossModel != null) enemy = BuildBoss(bossModel, t.pollutionType, spawnPos, out gait);
        else if (t.prefab != null)
        {
            // A model's pivot is at its feet, so it goes straight on the
            // ground. Its own size in the prefab is kept and scaled up from.
            enemy = Instantiate(t.prefab, spawnPos, t.prefab.transform.rotation);
            enemy.transform.localScale = t.prefab.transform.localScale * scale;
        }
        else
        {
            // A sphere's pivot is its middle: lift it by half its size.
            enemy = Primitives.Create(PrimitiveType.Sphere);
            enemy.transform.position = spawnPos + Vector3.up * (scale * 0.5f);
            enemy.transform.localScale = Vector3.one * scale;
        }
        enemy.name = boss ? "Boss_" + t.pollutionType : "Enemy";
        enemy.tag = "Enemy";

        // Enemies hurt the player by distance (EnemyChase), not by physics;
        // a solid collider would make the player's Character Controller
        // bump into them and get boxed in. Bullets still hit triggers.
        // (every collider of it; a mesh collider has to be made convex to be a trigger at all)
        // An ordinary enemy throws no shadow (a boss does): with shadows every one of them is drawn again for each
        // step of the shadow map - two more times each - and in a crowd that is most of what there is to draw.
        if (!boss && !enemiesCastShadows)
            foreach (Renderer drawn in enemy.GetComponentsInChildren<Renderer>())
                drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        foreach (Collider body in enemy.GetComponentsInChildren<Collider>())
        {
            var mesh = body as MeshCollider;
            if (mesh != null) mesh.convex = true;
            body.isTrigger = true;
        }

        // Only the plain spheres are coloured - a model keeps its texture.
        if (t.prefab == null && bossModel == null)
        {
            // Elites and bosses are their family colour washed toward white.
            Color color = t.color;
            if (boss) color = Color.Lerp(color, Color.white, 0.35f);
            else if (elite) color = Color.Lerp(color, Color.white, 0.3f);

            var rend = enemy.GetComponent<Renderer>();
            if (rend != null) rend.material.color = color;
        }

        float difficulty = Mathf.Min(1f + runTime * difficultyPerSecond, maxDifficultyScale);
        float pollutionScale = PollutionScale(t.pollutionType);

        var chase = enemy.AddComponent<EnemyChase>();
        chase.flying = t.flying;
        chase.followsGround = true;
        chase.groundOffset = t.prefab == null && bossModel == null ? scale * 0.5f : 0f;   // (a ball's position is its middle)
        chase.stuckSeconds = stuckSeconds;
        chase.stuckDistance = stuckDistance;
        chase.ghostSeconds = ghostSeconds;
        chase.family = t.pollutionType;
        chase.HasFamily = true;
        float baseDamage = chase.contactDamage;

        float hp = chase.maxHp * t.hpMult * difficulty * pollutionScale * (boss ? 1f : Mathf.Max(0.01f, lateHealth));
        float damage = baseDamage * t.damageMult * Mathf.Min(difficulty, maxDamageScale) * pollutionScale * enemyDamageMultiplier;
        float speed = enemySpeed * t.speedMult * Mathf.Min(difficulty, 2f);
        float xp = chase.xpValue * t.hpMult * killXpMultiplier; // tankier enemies are worth more

        if (elite)
        {
            hp *= EliteHpMult;
            damage *= EliteDamageMult;
            xp *= EliteXpMult;
            speed *= 0.92f;
        }

        if (boss)
        {
            var pollution = PollutionManager.Instance;
            int bossesBeaten = pollution != null ? pollution.BossKills : 0;

            // Boss health ignores the run-time difficulty ramp - it is
            // tuned as its own fight, then made harder by pollution.
            float baseBossHp = (bossHp + bossHpPerKill * bossesBeaten) * pollutionScale;

            // Plus a share of everything it swallowed, capped.
            float absorbed = Mathf.Min(absorbedHp * bossAbsorbFraction, baseBossHp * bossAbsorbCap);
            hp = baseBossHp + absorbed;

            damage = baseDamage * 2f * t.damageMult * Mathf.Min(difficulty, bossMaxDamageScale);
            speed = enemySpeed * t.speedMult * 0.8f;
            xp = BossXp + 2f * absorbedCount;

            // Knockback-proof, and no stagger either - otherwise a steady
            // stream of hits would pin it in place.
            chase.knockbackForce = 0f;
            chase.knockbackDuration = 0f;

            // Its attacks, by pollution (see Enemies/Bosses).
            switch (t.pollutionType)
            {
                case PollutionType.Air: enemy.AddComponent<AirBoss>(); break;
                case PollutionType.Water: enemy.AddComponent<WaterBoss>(); break;
                case PollutionType.Waste: enemy.AddComponent<WasteBoss>(); break;
                case PollutionType.Soil: enemy.AddComponent<SoilBoss>(); break;
            }
        }

        chase.deathVfx = t.deathVfx;
        chase.deathVfxScale = scale / t.scale;

        chase.maxHp = hp;
        chase.contactDamage = damage;
        chase.moveSpeed = speed;
        chase.xpValue = xp;
        chase.bodyRadius *= scale;
        // Reach grows with the family's own scale as before; any extra size
        // from being elite / a boss only adds the extra sphere radius.
        chase.contactRange = chase.contactRange * t.scale + (scale - t.scale) * 0.5f;

        if (t.prefab != null || bossModel != null)
        {
            // The sums above assume a 1-wide sphere; a model is measured
            // instead. Same margin as the sphere: 0.7 beyond its edge.
            float radius = FootprintRadius(enemy);
            chase.bodyRadius = radius;
            chase.contactRange = radius + 0.7f;
        }

        // A boss that hangs out of reach doesn't hurt by touch: only its attacks do.
        if (gait != null && gait.hover > 2f) chase.contactRange = 0f;

        if (!boss && t.splitInto > 0) chase.onKilled += () => Split(t, chase);

        // Waste, as it dies, throws off a few pieces of itself (its elites have their own tricks; its boss sheds as it is worn down).
        if (!boss && !(t is EliteType) && t.pollutionType == PollutionType.Waste)
        {
            Color scrap = Color.Lerp(t.color, Color.gray, 0.4f);
            chase.onKilled += () =>
            {
                if (chase == null) return;
                WasteShards.Burst(chase.transform.position + Vector3.up * 0.3f, wasteShards, wasteShardSpeed, 0.3f, chase.contactDamage * wasteShardDamage, wasteShardRange, scrap, 0.28f);
            };
        }

        AddTrails(t, enemy, chase);
        if (boss)
        {
            // The Soil boss's mud: wider than its followers' and lying far longer.
            var mud = enemy.GetComponent<MudTrail>();
            if (mud != null)
            {
                mud.radius = Mathf.Max(4.2f, chase.bodyRadius * 1.5f);
                mud.patchLife = 7f;
                mud.spacing = 2.4f;
            }
        }

        // Some enemies carry an item (a golden mark over them): kill one and it drops.
        if (!boss && ItemSystem.Instance != null && ItemSystem.Instance.RollCarrier(elite)) ItemCarrier.Mark(chase);
        return chase;
    }

    /// When a splitting enemy (Water) dies, 'splitInto' half-size copies of
    /// it burst out where it died, spread around that spot. Each has half its
    /// health, damage and XP.
    private void Split(EnemyType t, EnemyChase parent)
    {
        Vector3 at = parent.transform.position;
        // A sphere's position is its middle; a half-size one sits lower.
        if (t.prefab == null) at.y -= parent.transform.localScale.y * 0.25f;

        float start = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < t.splitInto; i++)
        {
            EnemyChase piece = Spawn(t, false, false, 0f);
            piece.onKilled = null; // the copies don't split again

            piece.transform.localScale = parent.transform.localScale * 0.5f;
            piece.groundOffset = parent.groundOffset * 0.5f;
            piece.bodyRadius = parent.bodyRadius * 0.5f;
            piece.contactRange = parent.contactRange - piece.bodyRadius;

            float angle = start + Mathf.PI * 2f * i / t.splitInto;
            piece.transform.position = at + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * piece.bodyRadius;

            piece.maxHp = parent.maxHp * 0.5f;
            piece.contactDamage = parent.contactDamage * 0.5f;
            piece.xpValue = parent.xpValue * 0.5f;
            piece.deathVfxScale = parent.deathVfxScale * 0.5f;
        }
    }

    /// The family's moving trail (kept at the middle of its body) and, for
    /// Soil, the mud it leaves behind.
    private static void AddTrails(EnemyType t, GameObject enemy, EnemyChase chase)
    {
        if (t.trailVfx != null)
        {
            GameObject trail = Instantiate(t.trailVfx, BodyCenter(enemy), Quaternion.identity, enemy.transform);
            trail.name = "Trail";
        }
        if (t.mudPatchVfx != null)
        {
            var mud = enemy.AddComponent<MudTrail>();
            mud.patchVfx = t.mudPatchVfx;
            mud.radius = Mathf.Max(1f, chase.bodyRadius) * 2f;   // (drawn as wide as it slows: MudPatch)
        }
    }

    /// The middle of a model, from its renderers (they are up to date the
    /// moment it is placed; a collider may not be yet).
    private static Vector3 BodyCenter(GameObject model)
    {
        bool any = false;
        Bounds b = new Bounds();
        foreach (var rend in model.GetComponentsInChildren<Renderer>())
        {
            if (rend.bounds.extents.sqrMagnitude <= 0f) continue;
            if (!any) { b = rend.bounds; any = true; }
            else b.Encapsulate(rend.bounds);
        }
        return any ? b.center : model.transform.position;
    }

    /// Half the width of a model seen from above, measured from its
    /// renderers.
    /// A boss with a model of its own: an object that is the enemy (it stands on the ground and turns to face
    /// the player), a pivot at the model's middle for BossGait to move, squash and turn, and under that the
    /// model as its prefab has it - turned, sized and with its collider.
    private GameObject BuildBoss(GameObject prefab, PollutionType type, Vector3 at, out BossGait gait)
    {
        int i = (int)type;
        float hover = bossHover != null && i < bossHover.Length ? bossHover[i] : 0f;
        float yaw = bossYaw != null && i < bossYaw.Length ? bossYaw[i] : 0f;

        var root = new GameObject("Boss");
        root.transform.position = at;

        var pivot = new GameObject("Pivot").transform;
        pivot.SetParent(root.transform, false);

        GameObject model = Instantiate(prefab, pivot);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
        model.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, bossModelScale);

        // Where the model's middle is, and how far that is above its lowest point: the pivot goes to its middle.
        bool any = false;
        Bounds b = new Bounds(at, Vector3.zero);
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        float middle = any ? b.extents.y : 1f;
        if (any) model.transform.position += pivot.position - b.center;   // its middle on the pivot
        pivot.localPosition = new Vector3(0f, hover + middle, 0f);

        gait = root.AddComponent<BossGait>();
        gait.pivot = pivot;
        gait.middle = middle;
        gait.hover = hover;
        gait.Set(type);
        return root;
    }

    private static float FootprintRadius(GameObject model)
    {
        float radius = 0f;
        foreach (var rend in model.GetComponentsInChildren<Renderer>())
            radius = Mathf.Max(radius, Mathf.Max(rend.bounds.extents.x, rend.bounds.extents.z));
        return radius > 0f ? radius : 0.5f;
    }
}
