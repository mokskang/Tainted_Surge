using System.Collections.Generic;
using UnityEngine;

/// What the ending's wave of energy does to a level as it passes: every
/// "target" is a spot on the map and something that happens there once
/// the wave's front has gone over it.
///
/// Collect() looks through the scene that is open and makes the targets
/// from what it finds there, by name:
///
///   Level 4 (the pollution source land)
///     Mountain, MountainSharp, Rock1, Rock2, CaveModel   turn earth brown
///     PillarLong, PillarShort     turn grey-white; their black gas is blown away
///     ToxicPools / PurifiedPools  each toxic pool gives way to its purified twin
///     PoolLight                   goes out
///     CrystalCluster              gives way to a bush: a copy of one of the objects
///                                 kept (switched off) under PurifyTemplates, turn
///                                 and turn about, sized to the crystal
///     open ground                 more bushes of every size sprout where nothing
///                                 stands (LevelSettings: Extra Plants)
///     the fissure (SunkenCrack)   closes (is switched off)
///     SourceCore                  is gone
///     the ground                  LevelSettings' Purified Ground material spreads
///                                 out under the wave, over the old ground
///   and the level's mood follows the wave: the purple fog thins, the
///   light turns to plain daylight.
///
///   Level 3 (the forest)
///     every tree (ForestTree)     starts the flight withered and comes back to
///                                 life as the wave reaches it
///     the tumours (PollutionSource)  give way to their destroyed look
///   and the forest starts under a sickly, dim light that clears to the
///   level's own daylight.
///
/// Nothing just pops: where something changes, a burst of green sparkles
/// goes up (PurifySparkle), sized to the thing; colours change over a
/// moment; what appears swells into place.
///
/// A level with none of these is simply flown over.
public class LevelPurify
{
    private struct Target
    {
        public Vector3 at;
        public System.Action<Vector3> purify;   // given the way the wave is travelling there
    }

    private static readonly Color Earth = new Color(0.44f, 0.32f, 0.21f);
    private static readonly Color PaleStone = new Color(0.80f, 0.79f, 0.76f);

    private readonly List<Target> waiting = new List<Target>();

    // the clean ground that spreads under the wave
    private Material groundMaterial;
    private Renderer oldGround;
    private PurifiedGround ground;

    // the mood, as it was and as it ends
    private bool moodChanges;
    private Color fogFrom, ambientFrom, skyFrom, sunFrom;
    private Color fogTo, ambientTo, skyTo, sunTo;
    private float fogStartFrom, fogEndFrom, sunIntensityFrom;
    private float fogStartTo, fogEndTo, sunIntensityTo;
    private float skyLightFrom = 1f, skyLightTo = 1f;   // strength of the light from the sky (levels lit by their skybox)
    private Light sun;
    private Camera view;

    /// True when this level has anything the wave changes.
    public bool Any { get { return waiting.Count > 0 || moodChanges || groundMaterial != null || rivers.Count > 0 || bigWaters.Count > 0; } }

    // Rivers whose water turns clean as the wave sets out (it runs the whole map: it changes as one).
    private readonly List<SunkenCrack> rivers = new List<SunkenCrack>();
    private readonly List<Renderer> bigWaters = new List<Renderer>();
    private const float RiverSeconds = 7f;

    /// The middle of what is drawn under 'root', worked out from its meshes (so it is right for an object that is
    /// switched off, too); its own position if it has none.
    private static Vector3 MiddleOf(Transform root)
    {
        bool any = false;
        var all = new Bounds(root.position, Vector3.zero);
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Vector3 middle = filter.transform.TransformPoint(filter.sharedMesh.bounds.center);
            if (!any) { all = new Bounds(middle, Vector3.zero); any = true; }
            else all.Encapsulate(middle);
        }
        return all.center;
    }

    public static LevelPurify Collect()
    {
        var p = new LevelPurify();
        var rnd = new System.Random(7);

        // What crystals turn into: the (switched-off) children of PurifyTemplates.
        var templates = new List<GameObject>();
        GameObject templateRoot = GameObject.Find("PurifyTemplates");
        if (templateRoot != null)
            foreach (Transform child in templateRoot.transform) templates.Add(child.gameObject);
        GameObject floorObject = GameObject.Find("Ground");
        Renderer floorRenderer = floorObject != null ? floorObject.GetComponent<Renderer>() : null;
        int crystals = 0;

        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            string n = t.name;
            switch (n)
            {
                case "CrystalCluster":
                    if (templates.Count > 0)
                    {
                        float groundY = floorRenderer != null ? floorRenderer.bounds.max.y : t.position.y;
                        p.AddReplace(t, templates[crystals % templates.Count], groundY, (float)rnd.NextDouble() * 360f);
                        crystals++;
                    }
                    break;
                case "Mountain":
                case "Rock1":
                case "Rock2":
                case "CaveModel":
                    p.AddTint(t, Shade(Earth, rnd, 0.07f));
                    break;
                case "MountainSharp":
                    p.AddTint(t, Shade(Earth * 0.82f, rnd, 0.06f));
                    break;
                case "PillarLong":
                case "PillarShort":
                    p.AddPillar(t, Shade(PaleStone, rnd, 0.04f));
                    break;
                case "PoolLight":
                case "SourceCore":
                case "SourceCoreBall":
                case "SourceCoreBase":
                    p.AddHide(t.gameObject);
                    break;
            }
        }

        foreach (SunkenCrack crack in Object.FindObjectsOfType<SunkenCrack>())
        {
            if (crack.closesWhenPurified) p.AddHide(crack.gameObject);
            else if (crack.purifiedMaterial != null) p.rivers.Add(crack);   // a river: its water turns clean
        }

        // Toxic water (anything drawn with the water shader: the city's and the sewer's water, the water
        // under the grates) turns clean. A small one as the wave reaches it; a big body of water - which
        // the wave would only "reach" at its middle - from the moment the wave sets out, like the rivers.
        foreach (Renderer water in Object.FindObjectsOfType<Renderer>())
        {
            if (!water.enabled || water.sharedMaterial == null || !water.sharedMaterial.HasProperty("_Highight")) continue;
            if (water.GetComponentInParent<SunkenCrack>() != null) continue;   // a river: see above
            Renderer one = water;
            if (Mathf.Max(one.bounds.size.x, one.bounds.size.z) > 60f) p.bigWaters.Add(one);
            else
                p.waiting.Add(new Target
                {
                    at = one.bounds.center,
                    purify = dir => WaterClear.Begin(one, 2.5f)
                });
        }

        // Altars wake as the wave passes: the ring turns, the ball takes up its orbit, the light comes on
        // (every altar - the ones never activated in play, and the one that only stands in level 1).
        foreach (AltarShrine shrine in Object.FindObjectsOfType<AltarShrine>())
        {
            AltarShrine one = shrine;
            p.waiting.Add(new Target
            {
                at = one.transform.position,
                purify = dir =>
                {
                    if (one == null) return;
                    one.Drain(0f);
                    one.Celebrate();
                    PurifySparkle.Burst(one.transform.position + Vector3.up * 8f, 9f, 14f);
                }
            });
        }

        // Puddles of toxic water shrink away as the wave reaches them.
        foreach (ToxicPuddle puddle in Object.FindObjectsOfType<ToxicPuddle>())
        {
            ToxicPuddle one = puddle;
            p.waiting.Add(new Target
            {
                at = one.transform.position,
                purify = dir =>
                {
                    if (one == null) return;
                    PurifySparkle.Burst(one.transform.position + Vector3.up * 0.8f, Mathf.Abs(one.transform.lossyScale.x) * 1.4f, 1.5f);
                    one.Purify();
                }
            });
        }

        // Rubbish (anything in the scene with Trash in its name, enemies apart) is cleared away.
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name.IndexOf("Trash", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            // Only the topmost object of a heap: its parts go with it.
            Transform up = t.parent;
            bool part = false;
            while (up != null && !part)
            {
                part = up.name.IndexOf("Trash", System.StringComparison.OrdinalIgnoreCase) >= 0;
                up = up.parent;
            }
            if (part || t.GetComponentInParent<EnemyChase>() != null || t.GetComponentInChildren<Renderer>() == null) continue;
            p.AddHide(t.gameObject);
        }

        // Dead trees that have a living one waiting for them: an object named HealthTree... (switched off in the
        // scene) stands where the dead tree nearest to it stands, and takes its place as the wave passes. Every
        // other dead tree of that same name gets a copy of it, stood on that tree the way the first stands on its own.
        var deadTrees = new List<Transform>();
        var livingTrees = new List<Transform>();
        foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name.StartsWith("HealthTree") && !t.gameObject.activeSelf && (t.parent == null || !t.parent.name.StartsWith("HealthTree"))) livingTrees.Add(t);
            else if (t.name.StartsWith("DeadTree") && t.gameObject.activeInHierarchy && (t.parent == null || !t.parent.name.StartsWith("DeadTree"))) deadTrees.Add(t);
        }
        // First every living tree takes the dead tree nearest to it; then any dead tree of the same name still
        // without one gets a copy.
        var taken = new Dictionary<Transform, GameObject>();   // dead tree -> the living one that takes its place
        var firstOf = new Dictionary<string, Transform>();      // a dead tree's name -> the first of that name with a living tree of its own
        foreach (Transform living in livingTrees)
        {
            Transform own = null;
            float nearest = float.MaxValue;
            foreach (Transform dead in deadTrees)
            {
                if (taken.ContainsKey(dead)) continue;
                // (by where the trees are seen to stand, not by their pivots: a model's pivot can be well off its trunk)
                Vector3 apart = MiddleOf(dead) - MiddleOf(living);
                apart.y = 0f;
                float d = apart.sqrMagnitude;
                if (d < nearest) { nearest = d; own = dead; }
            }
            if (own == null) continue;
            taken[own] = living.gameObject;
            if (!firstOf.ContainsKey(own.name)) firstOf[own.name] = own;
        }
        foreach (Transform dead in deadTrees)
        {
            Transform own;
            if (taken.ContainsKey(dead) || !firstOf.TryGetValue(dead.name, out own)) continue;
            // As far from this tree as the first stands from its own, turned the same way.
            GameObject living = taken[own];
            Vector3 shift = MiddleOf(dead) - MiddleOf(own);
            shift.y = dead.position.y - own.position.y;
            GameObject copy = Object.Instantiate(living, living.transform.position + shift, living.transform.rotation);
            copy.name = living.name;
            copy.SetActive(false);
            taken[dead] = copy;
        }
        foreach (var pair in taken)
        {
            GameObject was = pair.Key.gameObject, now = pair.Value;
            p.waiting.Add(new Target
            {
                at = was.transform.position,
                purify = dir =>
                {
                    if (was == null || now == null) return;
                    PurifySparkle.Over(was);
                    was.SetActive(false);
                    now.SetActive(true);
                    PurifyPop.Begin(now.transform);
                }
            });
        }

        // The forest: withered to begin with, healed tree by tree.
        foreach (ForestTree tree in Object.FindObjectsOfType<ForestTree>())
        {
            ForestTree one = tree;
            one.Force(true);
            p.waiting.Add(new Target
            {
                at = one.transform.position,
                purify = dir =>
                {
                    if (one == null) return;
                    PurifySparkle.Over(one.gameObject);
                    one.Force(false);
                    if (one.healthyLook != null) PurifyPop.Begin(one.healthyLook.transform);
                }
            });
        }
        // The forest's pollution sources are simply not there in the flight (the ones left standing would
        // only be in the way of the picture: the level is shown as it is once they are all gone).
        foreach (PollutionSource source in Object.FindObjectsOfType<PollutionSource>(true))
            source.gameObject.SetActive(false);

        p.AddPools();

        LevelSettings settings = Object.FindObjectOfType<LevelSettings>();
        if (templates.Count > 0 && settings != null && settings.extraPlants > 0)
            p.AddSprouts(templates, settings, floorRenderer, rnd);

        GameObject floor = GameObject.Find("Ground");
        if (settings != null && settings.purifiedGround != null && floor != null)
        {
            p.oldGround = floor.GetComponent<Renderer>();
            if (p.oldGround != null) p.groundMaterial = settings.purifiedGround;
        }

        if (p.waiting.Count > 0 || p.groundMaterial != null) p.RememberMood();
        return p;
    }

    private static Color Shade(Color c, System.Random rnd, float spread)
    {
        float k = 1f + ((float)rnd.NextDouble() * 2f - 1f) * spread;
        return new Color(c.r * k, c.g * k, c.b * k, 1f);
    }

    // ---------- the kinds of target ----------

    private void AddTint(Transform t, Color to)
    {
        waiting.Add(new Target
        {
            at = t.position,
            purify = dir =>
            {
                PurifySparkle.Over(t.gameObject);
                PurifyTint.Begin(t.gameObject, to, 1.6f);
            }
        });
    }

    private void AddPillar(Transform t, Color to)
    {
        waiting.Add(new Target
        {
            at = t.position,
            purify = dir =>
            {
                PurifySparkle.Over(t.gameObject);
                PurifyTint.Begin(t.gameObject, to, 1.2f);
                foreach (ParticleSystem gas in t.GetComponentsInChildren<ParticleSystem>()) BlowAway(gas, dir);
            }
        });
    }

    /// 't' goes and a copy of 'template' stands in its place, turned 'yaw'
    /// and sized to it (the crystals come in several sizes; 80 is the usual).
    private void AddReplace(Transform t, GameObject template, float groundY, float yaw)
    {
        waiting.Add(new Target
        {
            at = t.position,
            purify = dir =>
            {
                if (t == null || template == null) return;
                Plant(template, t.position.x, t.position.z, groundY, yaw, Mathf.Clamp(t.lossyScale.x / 80f, 0.5f, 1.15f));

                PurifySparkle.Over(t.gameObject);
                t.gameObject.SetActive(false);
            }
        });
    }

    /// A copy of 'template' at (x, z), turned 'yaw' and 'size' times as big,
    /// swelling into place.
    private static GameObject Plant(GameObject template, float x, float z, float groundY, float yaw, float size)
    {
        Transform from = template.transform;
        // The template stands on the ground where it was put: the copy keeps that footing, scaled.
        float lift = (from.position.y - groundY) * size;
        GameObject copy = Object.Instantiate(template, new Vector3(x, groundY + lift, z), Quaternion.Euler(0f, yaw, 0f) * from.rotation, from.parent);
        copy.name = template.name;
        copy.transform.localScale = from.localScale * size;
        copy.SetActive(true);
        PurifyPop.Begin(copy.transform);
        return copy;
    }

    /// More plants on open ground: spots picked across the part of the map
    /// where things stand, clear of everything already there and of each
    /// other, each a bush of its own size that sprouts when the wave reaches it.
    private void AddSprouts(List<GameObject> templates, LevelSettings settings, Renderer floor, System.Random rnd)
    {
        // Where things are: the pools, pillars, crystals... (not the mountains round the edge).
        var taken = new List<Vector3>();
        bool any = false;
        float minX = 0f, maxX = 0f, minZ = 0f, maxZ = 0f;
        foreach (Target target in waiting)
        {
            taken.Add(target.at);
        }
        foreach (string groupName in new[] { "ToxicPools", "Rocks", "Crystals" })
        {
            GameObject group = GameObject.Find(groupName);
            if (group == null) continue;
            foreach (Transform child in group.transform)
            {
                Vector3 at = child.position;
                if (!any) { minX = maxX = at.x; minZ = maxZ = at.z; any = true; }
                minX = Mathf.Min(minX, at.x); maxX = Mathf.Max(maxX, at.x);
                minZ = Mathf.Min(minZ, at.z); maxZ = Mathf.Max(maxZ, at.z);
            }
        }
        // A level without those (the forest): wherever the wave has something to change - its trees.
        if (!any)
            foreach (Vector3 at in taken)
            {
                if (!any) { minX = maxX = at.x; minZ = maxZ = at.z; any = true; }
                minX = Mathf.Min(minX, at.x); maxX = Mathf.Max(maxX, at.x);
                minZ = Mathf.Min(minZ, at.z); maxZ = Mathf.Max(maxZ, at.z);
            }
        if (!any) return;
        float spacing = Mathf.Max(0.05f, settings.extraPlantSpacing);

        float groundY = floor != null ? floor.bounds.max.y : 0f;
        float small = Mathf.Min(settings.extraPlantSize.x, settings.extraPlantSize.y);
        float large = Mathf.Max(settings.extraPlantSize.x, settings.extraPlantSize.y);
        var planted = new List<Vector3>();

        for (int tries = 0; tries < settings.extraPlants * 40 && planted.Count < settings.extraPlants; tries++)
        {
            float x = Mathf.Lerp(minX, maxX, (float)rnd.NextDouble());
            float z = Mathf.Lerp(minZ, maxZ, (float)rnd.NextDouble());
            // Most of them small, a few big.
            float roll = (float)rnd.NextDouble();
            float size = Mathf.Lerp(small, large, roll * roll);
            float room = (4f + 5f * size) * spacing;

            bool clear = true;
            foreach (Vector3 other in taken)
                if ((other.x - x) * (other.x - x) + (other.z - z) * (other.z - z) < (room + 4f * spacing) * (room + 4f * spacing)) { clear = false; break; }
            if (clear)
                foreach (Vector3 other in planted)
                    if ((other.x - x) * (other.x - x) + (other.z - z) * (other.z - z) < (room + other.y) * (room + other.y)) { clear = false; break; }
            if (!clear || RiverBarrier.Inside(x, z)) continue;

            planted.Add(new Vector3(x, room, z));   // y carries the room it takes
            GameObject template = templates[rnd.Next(templates.Count)];
            float yaw = (float)rnd.NextDouble() * 360f;
            Vector3 spot = new Vector3(x, groundY, z);
            waiting.Add(new Target
            {
                at = spot,
                purify = dir =>
                {
                    if (template == null) return;
                    Plant(template, spot.x, spot.z, groundY, yaw, size);
                    PurifySparkle.Burst(spot + Vector3.up * (1.5f * size), 3f * size + 1f, 3f * size + 1f);
                }
            });
        }
    }

    private void AddHide(GameObject go)
    {
        waiting.Add(new Target
        {
            at = go.transform.position,
            purify = dir =>
            {
                if (go == null) return;
                PurifySparkle.Over(go);
                go.SetActive(false);
            }
        });
    }

    /// Each child of ToxicPools called ToxicPool is paired, in order, with a
    /// child of PurifiedPools (which waits switched off): the purified one
    /// takes the toxic one's place.
    private void AddPools()
    {
        GameObject toxicRoot = GameObject.Find("ToxicPools");
        Transform pureRoot = null;
        if (toxicRoot != null && toxicRoot.transform.parent != null) pureRoot = toxicRoot.transform.parent.Find("PurifiedPools");
        if (toxicRoot == null || pureRoot == null) return;

        var toxic = new List<Transform>();
        foreach (Transform child in toxicRoot.transform)
            if (child.name == "ToxicPool") toxic.Add(child);

        // The purified pools show one by one: the group on, every pool in it off for now.
        foreach (Transform child in pureRoot) child.gameObject.SetActive(false);
        pureRoot.gameObject.SetActive(true);

        for (int i = 0; i < toxic.Count; i++)
        {
            Transform bad = toxic[i];
            Transform good = i < pureRoot.childCount ? pureRoot.GetChild(i) : null;
            waiting.Add(new Target
            {
                at = bad.position,
                purify = dir =>
                {
                    if (good != null)
                    {
                        // Where its toxic twin stands now (it may have been moved since they were placed).
                        Vector3 spot = good.position;
                        spot.x = bad.position.x;
                        spot.z = bad.position.z;
                        good.position = spot;
                        good.gameObject.SetActive(true);
                        PurifyPop.Begin(good);
                    }
                    PurifySparkle.Over(bad.gameObject);
                    bad.gameObject.SetActive(false);
                }
            });
        }
    }

    /// The gas stops coming, and what is in the air is thrown along the
    /// wave's way and upward, thinning out fast.
    private static void BlowAway(ParticleSystem gas, Vector3 dir)
    {
        if (gas == null) return;
        gas.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        var particles = new ParticleSystem.Particle[gas.particleCount];
        int n = gas.GetParticles(particles);
        for (int i = 0; i < n; i++)
        {
            Vector3 side = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 3f;
            particles[i].velocity = dir * Random.Range(12f, 22f) + Vector3.up * Random.Range(1.5f, 5f) + side;
            particles[i].remainingLifetime = Mathf.Min(particles[i].remainingLifetime, Random.Range(0.5f, 1.3f));
        }
        gas.SetParticles(particles, n);
    }

    // ---------- the wave ----------

    private static float Flat(Vector3 v) { return Mathf.Sqrt(v.x * v.x + v.z * v.z); }

    /// The wave's front is 'radius' out from 'origin': everything it has reached is purified.
    public void Sweep(Vector3 origin, float radius)
    {
        // A big body of water turns clean as the wave crosses it: still as it was when the front reaches its near
        // shore, clean when the front has passed its far one (so it is seen changing, whenever the wave gets there).
        foreach (Renderer water in bigWaters)
        {
            if (water == null) continue;
            Bounds b = water.bounds;
            Vector3 nearest = b.ClosestPoint(new Vector3(origin.x, b.center.y, origin.z));
            float near = Flat(nearest - origin), far = near;
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, b.center.y, (c & 2) == 0 ? b.min.z : b.max.z);
                far = Mathf.Max(far, Flat(corner - origin));
            }
            WaterClear.Follow(water).Set(Mathf.InverseLerp(near, Mathf.Max(near + 1f, far), radius));
        }
        if (rivers.Count > 0 && radius > 0f)
        {
            foreach (SunkenCrack river in rivers)
                if (river != null) river.BeginPurify(RiverSeconds);
            rivers.Clear();
        }

        // The clean ground reaches as far as the front (a touch short, under its glow).
        if (groundMaterial != null)
        {
            if (ground == null) ground = PurifiedGround.Create(groundMaterial, oldGround, origin);
            ground.radius = Mathf.Min(radius - 1f, 3000f);
        }

        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            Vector3 d = waiting[i].at - origin;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Target target = waiting[i];
            waiting.RemoveAt(i);
            target.purify(d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward);
        }
    }

    /// Whatever the wave hasn't reached (things far off to the side or behind) is purified now.
    public void Finish(Vector3 origin)
    {
        Sweep(origin, float.MaxValue);
    }

    // ---------- the mood ----------

    private void RememberMood()
    {
        moodChanges = true;
        view = Camera.main;
        foreach (Light l in Object.FindObjectsOfType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            sun = l;
            break;
        }

        Color haze = new Color(0.74f, 0.80f, 0.86f);
        Color daylight = new Color(1f, 0.96f, 0.88f);
        skyLightFrom = skyLightTo = RenderSettings.ambientIntensity;

        if (RenderSettings.fog)
        {
            // A level that looks polluted as it stands (Level 4): from how it is, to clear daylight.
            fogFrom = RenderSettings.fogColor; fogTo = haze;
            fogStartFrom = RenderSettings.fogStartDistance; fogStartTo = fogStartFrom + 120f;
            fogEndFrom = RenderSettings.fogEndDistance; fogEndTo = fogEndFrom + 400f;
            ambientFrom = RenderSettings.ambientLight; ambientTo = new Color(0.60f, 0.60f, 0.58f);
            if (view != null) { skyFrom = view.backgroundColor; skyTo = haze; }
            if (sun != null)
            {
                sunFrom = sun.color; sunTo = daylight;
                sunIntensityFrom = sun.intensity; sunIntensityTo = 1.05f;
            }
        }
        else
        {
            // A level in plain daylight (the forest): it starts the flight dim and sickly, and clears to how it is.
            fogFrom = fogTo = RenderSettings.fogColor;
            fogStartFrom = fogStartTo = RenderSettings.fogStartDistance;
            fogEndFrom = fogEndTo = RenderSettings.fogEndDistance;
            ambientTo = RenderSettings.ambientLight;
            ambientFrom = new Color(ambientTo.r * 0.50f, ambientTo.g * 0.52f, ambientTo.b * 0.40f);
            skyLightFrom = skyLightTo * 0.45f;
            if (view != null) skyFrom = skyTo = view.backgroundColor;
            if (sun != null)
            {
                sunTo = sun.color; sunFrom = new Color(sunTo.r * 0.80f, sunTo.g * 0.84f, sunTo.b * 0.55f);
                sunIntensityTo = sun.intensity; sunIntensityFrom = sunIntensityTo * 0.65f;
            }
        }
        Mood(0f);
    }

    /// 'k' from 0 (polluted) to 1 (clean).
    public void Mood(float k)
    {
        if (!moodChanges) return;
        k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));

        RenderSettings.fogColor = Color.Lerp(fogFrom, fogTo, k);
        RenderSettings.fogStartDistance = Mathf.Lerp(fogStartFrom, fogStartTo, k);
        RenderSettings.fogEndDistance = Mathf.Lerp(fogEndFrom, fogEndTo, k);
        RenderSettings.ambientLight = Color.Lerp(ambientFrom, ambientTo, k);
        RenderSettings.ambientIntensity = Mathf.Lerp(skyLightFrom, skyLightTo, k);
        if (view != null) view.backgroundColor = Color.Lerp(skyFrom, skyTo, k);
        if (sun != null)
        {
            sun.color = Color.Lerp(sunFrom, sunTo, k);
            sun.intensity = Mathf.Lerp(sunIntensityFrom, sunIntensityTo, k);
        }
    }
}

/// Toxic water turning clean: the two colours of the water shader (its body and its highlights) go
/// from what they are to clear blue over 'seconds'. On the renderer's own copy of the material.
public class WaterClear : MonoBehaviour
{
    private static readonly Color CleanBody = new Color(0.076f, 0.46f, 0.464f, 0f);
    private static readonly Color CleanLight = new Color(0.402f, 0.605f, 0.668f, 0f);

    private Material look;
    private Color bodyFrom, lightFrom;
    private float seconds, t;

    private bool led;   // its change is set from outside (Set), not run on the clock

    /// The water's change, to be set step by step with Set (0 = as it was, 1 = clean).
    public static WaterClear Follow(Renderer water)
    {
        var clear = water.GetComponent<WaterClear>();
        if (clear != null) return clear;
        clear = water.gameObject.AddComponent<WaterClear>();
        clear.look = water.material;
        clear.bodyFrom = clear.look.GetColor("_Color");
        clear.lightFrom = clear.look.GetColor("_Highight");
        clear.led = true;
        clear.enabled = false;
        return clear;
    }

    public void Set(float k)
    {
        if (look == null) return;
        k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        look.SetColor("_Color", Color.Lerp(bodyFrom, CleanBody, k));
        look.SetColor("_Highight", Color.Lerp(lightFrom, CleanLight, k));
    }

    public static void Begin(Renderer water, float seconds)
    {
        if (water == null || water.GetComponent<WaterClear>() != null) return;
        var clear = water.gameObject.AddComponent<WaterClear>();
        clear.look = water.material;
        clear.bodyFrom = clear.look.GetColor("_Color");
        clear.lightFrom = clear.look.GetColor("_Highight");
        clear.seconds = Mathf.Max(0.05f, seconds);
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
        if (look != null)
        {
            look.SetColor("_Color", Color.Lerp(bodyFrom, CleanBody, k));
            look.SetColor("_Highight", Color.Lerp(lightFrom, CleanLight, k));
        }
        if (k >= 1f) enabled = false;
    }

    private void OnDestroy()
    {
        if (look != null) Destroy(look);
    }
}

/// Turns everything drawn under an object to one colour over a moment
/// (the ending: purple rock to earth, dark pillars to pale stone). The
/// colour is laid over each renderer; the shared materials aren't touched.
public class PurifyTint : MonoBehaviour
{
    private Renderer[] renderers;
    private Color[] from;
    private Color to;
    private float seconds, t;
    private MaterialPropertyBlock block;

    public static void Begin(GameObject go, Color to, float seconds)
    {
        if (go == null || go.GetComponent<PurifyTint>() != null) return;
        var tint = go.AddComponent<PurifyTint>();
        tint.to = to;
        tint.seconds = Mathf.Max(0.05f, seconds);
    }

    private void Start()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) list.Add(r);
        renderers = list.ToArray();
        from = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) from[i] = renderers[i].sharedMaterial.GetColor("_BaseColor");
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].GetPropertyBlock(block);
            block.SetColor("_BaseColor", Color.Lerp(from[i], to, k));
            renderers[i].SetPropertyBlock(block);
        }
        if (k >= 1f) enabled = false;
    }
}

/// A burst of green sparkles over something as it is purified, so the
/// change doesn't just pop: little lights that appear all through its
/// shape, drift up, twinkle and fade. Bigger things get more and bigger
/// ones. The material is Resources/PurifySparkle.
public static class PurifySparkle
{
    /// Over everything drawn under 'go' (its size and middle are measured from its renderers).
    public static void Over(GameObject go)
    {
        if (go == null) return;
        bool any = false;
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        float radius = any ? Mathf.Max(b.extents.x, b.extents.z) : 2f;
        float height = any ? b.size.y : 2f;
        Burst(b.center, Mathf.Clamp(radius, 1.5f, 60f), Mathf.Clamp(height, 1f, 60f));
    }

    public static void Burst(Vector3 at, float radius, float height)
    {
        var go = new GameObject("PurifySparkle");
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // Scaled to the thing: a pool gets a few dozen small ones, a mountain a cloud of big ones.
        float big = Mathf.InverseLerp(2f, 50f, radius);
        int count = Mathf.RoundToInt(Mathf.Lerp(36f, 170f, big));

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, Mathf.Lerp(1.5f, 6f, big));
        main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.45f, 3f, big), Mathf.Lerp(1.3f, 7f, big));
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 1f, 0.5f), new Color(0.9f, 1f, 0.75f));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.06f;
        main.maxParticles = count + 10;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.enabled = false;   // only the burst below

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1f;
        shape.scale = new Vector3(radius * 0.8f, Mathf.Max(1f, height * 0.5f), radius * 0.8f);

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        // Twinkle: each one swells, dips and swells again as it goes.
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.1f), new Keyframe(0.18f, 1f), new Keyframe(0.42f, 0.45f), new Keyframe(0.66f, 0.95f), new Keyframe(1f, 0f)));

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(count);
        ps.Play();
        Object.Destroy(go, 4f);
    }
}

/// Something that has just appeared swells into place (a little too big, then settles).
public class PurifyPop : MonoBehaviour
{
    private Vector3 full;
    private float t;
    private const float Seconds = 0.5f;

    public static void Begin(Transform what)
    {
        if (what == null || what.GetComponent<PurifyPop>() != null) return;
        var pop = what.gameObject.AddComponent<PurifyPop>();
        pop.full = what.localScale;
        what.localScale = pop.full * 0.6f;
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Seconds);
        // 0.6 -> 1.08 -> 1
        float s = k < 0.7f ? Mathf.Lerp(0.6f, 1.08f, Mathf.SmoothStep(0f, 1f, k / 0.7f)) : Mathf.Lerp(1.08f, 1f, (k - 0.7f) / 0.3f);
        transform.localScale = full * s;
        if (k >= 1f) Destroy(this);
    }
}

/// The purified ground: a disc of the clean ground's material lying just
/// over the old ground, as wide as the wave has come ('radius' out from
/// where the wave started). It is drawn with the old ground's own texture
/// layout, so the pattern is the size it would be on the ground itself.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PurifiedGround : MonoBehaviour
{
    public float radius;

    private const int Segments = 120;
    private const float Lift = 0.05f;

    private Mesh mesh;
    private Bounds old;
    private float built = -1f;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector4> tangents = new List<Vector4>();
    private readonly List<int> triangles = new List<int>();

    public static PurifiedGround Create(Material material, Renderer oldGround, Vector3 origin)
    {
        var go = new GameObject("PurifiedGround");
        Bounds b = oldGround.bounds;
        go.transform.position = new Vector3(origin.x, b.max.y + Lift, origin.z);
        var ground = go.AddComponent<PurifiedGround>();
        ground.old = b;
        var rend = go.GetComponent<MeshRenderer>();
        rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ground;
    }

    private void Awake()
    {
        mesh = new Mesh();
        mesh.name = "PurifiedGround";
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void LateUpdate()
    {
        float r = Mathf.Max(0f, radius);
        if (Mathf.Approximately(r, built)) return;
        built = r;

        vertices.Clear(); uvs.Clear(); normals.Clear(); tangents.Clear(); triangles.Clear();
        Add(Vector3.zero);
        for (int i = 0; i <= Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
        }
        for (int i = 1; i <= Segments; i++)
        {
            triangles.Add(0); triangles.Add(i + 1); triangles.Add(i);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(r * 2f + 2f, 1f, r * 2f + 2f));
    }

    private void Add(Vector3 local)
    {
        vertices.Add(local);
        Vector3 world = transform.position + local;
        // Where this spot is across the old ground, 0-1 each way: the material's own tiling does the rest.
        uvs.Add(new Vector2(old.size.x > 0f ? (world.x - old.min.x) / old.size.x : 0f,
                            old.size.z > 0f ? (world.z - old.min.z) / old.size.z : 0f));
        normals.Add(Vector3.up);
        tangents.Add(new Vector4(1f, 0f, 0f, -1f));
    }
}
