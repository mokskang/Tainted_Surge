using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Fades out whatever stands between the camera and the player (buildings,
/// tall walls, big containers) so the player is never hidden, and fades it
/// back in once the player has moved on.
///
/// Every frame a fat ray (a sphere cast) goes from the camera to the
/// player. Anything it touches whose collider reaches higher than
/// 'minHeight' above the player's feet counts as blocking - so the ground,
/// pavements and low props never fade. Blocking objects get see-through
/// copies of their URP Lit materials while they fade; when they are fully
/// solid again their own materials go back on.
///
/// Narrow things (lamp posts, poles: under 'minWidth' across the screen) never
/// fade either: they cannot hide the player, and flickered as the player walked past.
///
/// Needs colliders on the things that should fade (it finds them with
/// physics). SystemsBootstrap puts one on the main camera automatically.
public class OccluderFader : MonoBehaviour
{
    [Tooltip("How see-through a blocking object becomes (0 = invisible, 1 = solid).")]
    [Range(0f, 1f)] public float fadedAlpha = 0.2f;

    [Tooltip("How quickly objects fade out and back in.")]
    public float fadeSpeed = 6f;

    [Tooltip("Radius of the ray from the camera to the player, in metres. Bigger also fades things just beside the player.")]
    public float castRadius = 0.8f;

    [Tooltip("Only objects whose top is at least this far above the player's feet fade.")]
    public float minHeight = 1.5f;

    [Tooltip("Only objects at least this wide across the screen fade (the whole model is measured, so a tree counts by its crown). Lamp posts, poles and thin trunks are narrower than the player and cannot hide them: they stay solid. 0 = no check.")]
    public float minWidth = 1.6f;

    [Tooltip("Things that never fade, as 'Scene:Parent': everything under an object of that name in that scene stays solid.")]
    public string[] alwaysSolid = { "Stage3-Forest:Trees", "Stage3-Forest:Rocks", "Stage3-Forest:Bridges" };

    [Tooltip("Layers that can fade.")]
    public LayerMask layers = ~0;

    private Transform player;
    private readonly Dictionary<GameObject, Faded> faded = new Dictionary<GameObject, Faded>();
    private readonly HashSet<GameObject> blocking = new HashSet<GameObject>();
    private readonly List<GameObject> finished = new List<GameObject>();
    // How big each thing met so far is (its renderers' bounds), measured once.
    private readonly Dictionary<GameObject, Bounds> sizes = new Dictionary<GameObject, Bounds>();
    // Whether each thing met so far is under one of this scene's 'alwaysSolid' parents.
    private readonly Dictionary<GameObject, bool> solid = new Dictionary<GameObject, bool>();

    /// One faded object: its renderers, their own materials and the
    /// see-through copies used while fading.
    private class Faded
    {
        public Renderer[] renderers;
        public Material[][] originals;
        public Material[][] copies;
        public float alpha = 1f;
    }

    /// Adds the fader to the main camera if it doesn't have one yet.
    public static void EnsureOnMainCamera()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<OccluderFader>() == null)
            cam.gameObject.AddComponent<OccluderFader>();
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }

        FindBlocking();

        // Fade blocking objects out, everything else back in.
        foreach (GameObject go in blocking)
            if (!faded.ContainsKey(go)) Begin(go);

        finished.Clear();
        foreach (var pair in faded)
        {
            Faded f = pair.Value;
            float target = blocking.Contains(pair.Key) ? fadedAlpha : 1f;
            f.alpha = Mathf.MoveTowards(f.alpha, target, fadeSpeed * Time.unscaledDeltaTime);
            SetAlpha(f, f.alpha);
            if (f.alpha >= 1f) finished.Add(pair.Key);
        }

        foreach (GameObject go in finished) End(go);
    }

    private void OnDisable()
    {
        foreach (var go in new List<GameObject>(faded.Keys)) End(go);
    }

    // ---------- what is in the way ----------

    private void FindBlocking()
    {
        blocking.Clear();

        float feet = player.position.y - 1f;
        var cc = player.GetComponent<Collider>();
        if (cc != null && cc.enabled) feet = cc.bounds.min.y;

        // Aim at the middle of the player and just above the head, so a
        // building that hides only their top still fades.
        Vector3[] targets = { player.position, player.position + Vector3.up * 1.2f };
        foreach (Vector3 target in targets)
        {
            Vector3 from = transform.position;
            Vector3 toTarget = target - from;
            float distance = toTarget.magnitude - castRadius; // stop short of the player
            if (distance <= 0f) continue;

            RaycastHit[] hits = Physics.SphereCastAll(from, castRadius, toTarget / toTarget.magnitude,
                                                      distance, layers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                Collider col = hit.collider;
                if (col == null || col.transform.IsChildOf(player)) continue;
                if (col.bounds.max.y < feet + minHeight) continue; // ground, pavements, low props

                GameObject owner = Owner(col);
                if (owner != null && !AlwaysSolid(owner) && WideEnough(owner)) blocking.Add(owner);
            }
        }
    }

    /// True if 'owner' is under one of this scene's 'alwaysSolid' parents.
    private bool AlwaysSolid(GameObject owner)
    {
        bool known;
        if (solid.TryGetValue(owner, out known)) return known;
        string scene = owner.scene.name + ":";
        if (alwaysSolid != null)
            for (Transform t = owner.transform; t != null && !known; t = t.parent)
                foreach (string entry in alwaysSolid)
                    if (entry != null && entry.StartsWith(scene) && entry.Substring(scene.Length) == t.name) { known = true; break; }
        solid[owner] = known;
        return known;
    }

    /// True if 'owner' is wide enough, seen from the camera, to hide the player.
    private bool WideEnough(GameObject owner)
    {
        if (minWidth <= 0f) return true;
        Bounds size;
        if (!sizes.TryGetValue(owner, out size))
        {
            bool any = false;
            foreach (Renderer r in owner.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (any) size.Encapsulate(r.bounds); else { size = r.bounds; any = true; }
            }
            if (!any) size = new Bounds(owner.transform.position, Vector3.zero);
            sizes[owner] = size;
        }
        // Its box, laid across the view (left to right on the screen).
        Vector3 across = transform.right;
        float wide = Mathf.Abs(across.x) * size.size.x + Mathf.Abs(across.y) * size.size.y + Mathf.Abs(across.z) * size.size.z;
        return wide >= minWidth;
    }

    /// The object whose renderers belong to this collider: the collider's
    /// own object, or the nearest parent that has renderers (colliders often
    /// sit on an empty child of the model).
    private static GameObject Owner(Collider col)
    {
        Transform t = col.transform;
        for (int up = 0; up < 3 && t != null; up++, t = t.parent)
            if (t.GetComponentInChildren<MeshRenderer>() != null || t.GetComponentInChildren<SkinnedMeshRenderer>() != null)
                return t.gameObject;
        return null;
    }

    // ---------- fading ----------

    private void Begin(GameObject go)
    {
        var renderers = new List<Renderer>();
        renderers.AddRange(go.GetComponentsInChildren<MeshRenderer>());
        renderers.AddRange(go.GetComponentsInChildren<SkinnedMeshRenderer>());

        var f = new Faded
        {
            renderers = renderers.ToArray(),
            originals = new Material[renderers.Count][],
            copies = new Material[renderers.Count][],
        };

        for (int i = 0; i < f.renderers.Length; i++)
        {
            Material[] own = f.renderers[i].sharedMaterials;
            f.originals[i] = own;
            f.copies[i] = new Material[own.Length];
            for (int m = 0; m < own.Length; m++)
                f.copies[i][m] = own[m] != null ? SeeThroughCopy(own[m]) : null;
            f.renderers[i].sharedMaterials = f.copies[i];
        }
        faded[go] = f;
    }

    private void End(GameObject go)
    {
        Faded f = faded[go];
        for (int i = 0; i < f.renderers.Length; i++)
        {
            if (f.renderers[i] != null) f.renderers[i].sharedMaterials = f.originals[i];
            foreach (Material copy in f.copies[i])
                if (copy != null) Destroy(copy);
        }
        faded.Remove(go);
    }

    private static void SetAlpha(Faded f, float alpha)
    {
        foreach (Material[] set in f.copies)
            foreach (Material m in set)
            {
                if (m == null || !m.HasProperty("_BaseColor")) continue;
                Color c = m.GetColor("_BaseColor");
                c.a = alpha;
                m.SetColor("_BaseColor", c);
            }
    }

    /// A copy of a URP Lit material switched to Transparent. Depth writing
    /// stays on, so the building doesn't show its own back walls through
    /// itself - it reads as a clean ghost of the building.
    private static Material SeeThroughCopy(Material source)
    {
        var m = new Material(source) { name = source.name + " (faded)" };
        if (!m.HasProperty("_Surface")) return m; // not URP Lit: leave as it is

        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 1f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }
}
