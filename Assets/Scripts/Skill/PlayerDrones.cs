using UnityEngine;

/// Guardian Drone: the player builds suicide drones one at a time (each
/// takes BuildTime, shorter every level) and keeps up to MaxStored. While
/// any are stored, one is launched every launchEvery seconds at the nearest
/// enemy. Each blast leaves scrap on the ground; picking it up finishes
/// scrapProgress of the drone being built. The Lv 5 branches (set by
/// SkillUpgradeUI) change how drones are built and launched. With a
/// carrierPrefab, a big drone floats beside the player and every drone
/// comes out of its hatch, which opens first.
public class PlayerDrones : MonoBehaviour
{
    public int level;
    public float buildTime = 4f;
    [Tooltip("Build time cut per level after the first (0.05 = 5%).")]
    public float buildTimeCutPerLevel = 0.05f;
    public int maxStored = 4;
    public float launchEvery = 2f;
    [Tooltip("Drones only go for enemies within this many metres of the player (0 = any distance).")]
    public float range = 40f;

    public float baseDamage = 8f;
    public float damagePerLevel = 4f;
    public float explosionRadius = 2f;
    public float droneSpeed = 10f;
    [Tooltip("Share of a drone's build one piece of scrap finishes.")]
    public float scrapProgress = 0.3f;

    [Tooltip("The big drone the small ones come out of (optional). Add DroneCarrier to it to tune it; one is added otherwise.")]
    public GameObject carrierPrefab;
    public float carrierScale = 1f;
    [Tooltip("Optional models; plain shapes are used when empty.")]
    public GameObject droneModelPrefab;
    [Tooltip("Turns the drone model so its nose points the way it flies.")]
    public Vector3 droneModelRotationOffset;
    public GameObject scrapModelPrefab;
    [Tooltip("Played on scrap waiting on the ground (white glow, red sparks rising) so the player notices it.")]
    public GameObject scrapHintVfxPrefab;
    [Tooltip("Trail behind each drone in flight (e.g. white air streaks). It fades on its own after the drone blows up.")]
    public GameObject droneTrailPrefab;
    [Tooltip("Closed-Loop Recycling: an orb with a trail that flies from the blast back to the carrier.")]
    public GameObject recoverOrbPrefab;
    public GameObject explosionVfxPrefab;
    [Tooltip("The blast radius the explosion effect was built for; it is scaled to the real blast.")]
    public float explosionVfxRadius = 3f;
    public float droneScale = 0.4f;
    public float scrapScale = 0.3f;

    [Header("Lv 5 branch (set by the skill)")]
    // Scorched Earth Strike: no scrap; once storage is full the drones go
    // one after another, volleyInterval apart, until the store is empty.
    public bool salvoWhenFull;
    public float volleyInterval = 0.25f;
    public bool noScrap;
    [Tooltip("Carpet Bombing (fusion): every drone that blows up leaves a Land Mine there.")]
    public bool minesOnBlast;
    public float buildTimeMultiplier = 1f;
    public int storageMultiplier = 1;
    // Mass Production: one more stored.
    public int extraStorage;
    // Closed-Loop Recycling: scrap comes back by itself, and every this many
    // recoveries lower Waste pollution by 1 (0 = off).
    public bool autoRecover;
    public int recoveriesPerWaste;

    private const float SalvoFlightTime = 2f;

    private const float CruiseHeight = 0.8f; // above the feet, for drones with no target

    private float launchTimer;
    private int recoveries;
    private int volleyLeft; // drones still to go in this volley
    private DroneCarrier carrier;

    public int Stored { get; private set; }
    /// How far the drone being built is, 0 to 1.
    public float BuildProgress { get; private set; }

    public int MaxStored => maxStored * storageMultiplier + extraStorage;
    public float BuildTime => buildTime * Mathf.Max(0.05f, 1f - buildTimeCutPerLevel * (level - 1)) * buildTimeMultiplier * PlayerStats.CooldownOf(this);
    public float Damage => baseDamage + (level - 1) * damagePerLevel;

    private void Update()
    {
        if (level <= 0)
        {
            if (carrier != null) carrier.gameObject.SetActive(false);
            return;
        }
        DroneHUD.Ensure(this);
        UpdateCarrier();

        AddProgress(Time.deltaTime / BuildTime);

        launchTimer -= Time.deltaTime;

        if (salvoWhenFull)
        {
            // Full: the drones stored now go one by one. The hatch stays
            // open between them and closes after the last.
            if (volleyLeft == 0 && Stored >= MaxStored) { volleyLeft = Stored; launchTimer = 0f; }
            if (volleyLeft == 0 || launchTimer > 0f || !HatchReady()) return;

            Transform volleyTarget = NearestEnemy();
            LaunchOne(volleyTarget, volleyTarget != null ? 3f : SalvoFlightTime);
            volleyLeft = Stored == 0 ? 0 : volleyLeft - 1;
            launchTimer = volleyInterval;
            return;
        }

        if (launchTimer > 0f || Stored == 0) return;

        // With nobody to hit, drones stay stored until an enemy shows up.
        Transform target = NearestEnemy();
        if (target == null || !HatchReady()) return;

        LaunchOne(target, 3f);
        launchTimer = PlayerStats.NextCooldown(this, launchEvery * PlayerStats.CooldownOf(this));
    }

    /// One stored drone goes: at 'target', or with nobody to chase straight
    /// out of the hatch (without a carrier, round the player in turn).
    private void LaunchOne(Transform target, float flightTime)
    {
        Vector3 dir;
        if (target != null) dir = target.position - LaunchFrom;
        else if (carrier != null && carrier.gameObject.activeSelf) dir = carrier.LaunchPoint - carrier.transform.position;
        else
        {
            float a = Stored * Mathf.PI * 2f / Mathf.Max(1, MaxStored);
            dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
        dir.y = 0f;

        Launch(dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward, target, flightTime);
        Stored--;
    }

    /// Where drones start: the carrier's hatch, or the player.
    private Vector3 LaunchFrom => carrier != null && carrier.gameObject.activeSelf ? carrier.LaunchPoint : transform.position;

    /// Without a carrier drones can always go; with one, its hatch opens
    /// first and they go once it is open.
    private bool HatchReady()
    {
        if (carrier == null || !carrier.gameObject.activeSelf) return true;
        carrier.OpenDoor();
        return carrier.DoorOpen;
    }

    private void UpdateCarrier()
    {
        if (carrierPrefab == null) return;
        if (carrier == null)
        {
            GameObject go = Instantiate(carrierPrefab, transform.position + Vector3.up * 2.5f, Quaternion.identity);
            go.name = "DroneCarrier";
            go.transform.localScale *= carrierScale; // on top of the prefab's own scale
            carrier = go.GetComponent<DroneCarrier>();
            if (carrier == null) carrier = go.AddComponent<DroneCarrier>();
            carrier.player = transform;
            carrier.Build();
        }
        if (!carrier.gameObject.activeSelf) carrier.gameObject.SetActive(true);
    }

    private void OnDestroy()
    {
        if (carrier != null) Destroy(carrier.gameObject);
    }

    /// The carrier, the drones in store and the scrap lying about all go (the skill has been made into something else).
    public void ClearDrones()
    {
        if (carrier != null) Destroy(carrier.gameObject);
        carrier = null;
        Stored = 0;
        BuildProgress = 0f;
        volleyLeft = 0;
        foreach (DroneScrap scrap in FindObjectsOfType<DroneScrap>()) Destroy(scrap.gameObject);
    }

    /// Scrap picked up (or recovered): the drone being built gets further.
    public void CollectScrap()
    {
        AddProgress(scrapProgress);
    }

    private void AddProgress(float amount)
    {
        if (Stored >= MaxStored) { BuildProgress = 0f; return; }

        BuildProgress += amount;
        while (BuildProgress >= 1f && Stored < MaxStored)
        {
            BuildProgress -= 1f;
            Stored++;
        }
        if (Stored >= MaxStored) BuildProgress = 0f;
    }

    private void Launch(Vector3 direction, Transform target, float flightTime)
    {
        AudioManager.Play("DroneLaunch", 0.5f, 0.1f);
        // The root flies and faces its way; the model inside is only
        // turned so its nose points forward.
        GameObject go;
        if (droneModelPrefab != null)
        {
            go = new GameObject();
            GameObject model = Instantiate(droneModelPrefab, go.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(droneModelRotationOffset);
        }
        else
        {
            go = Primitives.Create(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.55f, 0.75f, 0.95f);
        }
        go.name = "Drone";
        go.transform.position = LaunchFrom;
        go.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        go.transform.localScale = Vector3.one * droneScale;

        var drone = go.AddComponent<Drone>();
        drone.target = target;
        drone.direction = direction;
        drone.speed = droneSpeed;
        drone.lifetime = flightTime;
        drone.cruiseY = PlayerMove.FeetY(transform) + CruiseHeight;
        drone.damage = Damage;
        drone.explosionRadius = explosionRadius * PlayerStats.AreaOf(this);
        drone.explosionVfxPrefab = explosionVfxPrefab;
        drone.vfxScale = drone.explosionRadius / Mathf.Max(0.01f, explosionVfxRadius);
        drone.exploded = OnDroneExploded;
        TrailFollow.Attach(droneTrailPrefab, go.transform);
    }

    private void OnDroneExploded(Vector3 at)
    {
        AudioManager.Play("DroneExplode", 0.7f, 0.1f);
        // Carpet Bombing (the fusion with Land Mine): a mine is left where the drone burst.
        if (minesOnBlast)
        {
            var miner = GetComponent<PlayerMineDropper>();
            if (miner != null) miner.DropMineAt(at);
        }
        if (noScrap) return;

        if (autoRecover)
        {
            Transform home = carrier != null && carrier.gameObject.activeInHierarchy ? carrier.transform : transform;
            RecoverOrb.Launch(recoverOrbPrefab, at, home);
            CollectScrap();
            recoveries++;
            if (recoveriesPerWaste > 0 && recoveries % recoveriesPerWaste == 0 && PollutionManager.Instance != null)
                PollutionManager.Instance.Add(PollutionType.Waste, -1f);
            return;
        }

        DropScrap(new Vector3(at.x, PlayerMove.FeetY(transform), at.z));
    }

    private void DropScrap(Vector3 at)
    {
        GameObject go;
        if (scrapModelPrefab != null)
        {
            go = Instantiate(scrapModelPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        }
        else
        {
            go = Primitives.Create(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.35f, 0.4f, 0.45f);
        }
        go.name = "DroneScrap";
        go.transform.position = at;
        go.transform.localScale = Vector3.one * scrapScale;
        var scrap = go.AddComponent<DroneScrap>();
        scrap.owner = this;
        scrap.hintVfxPrefab = scrapHintVfxPrefab;
    }

    private Transform NearestEnemy()
    {
        Transform nearest = null;
        float reach = range > 0f ? range * PlayerStats.AreaOf(this) : float.MaxValue;
        float best = reach < float.MaxValue ? reach * reach : float.MaxValue;
        foreach (var e in EnemyChase.Tagged())
        {
            float d = (e.transform.position - transform.position).sqrMagnitude;
            if (d <= best) { best = d; nearest = e.transform; }
        }
        return nearest;
    }
}
