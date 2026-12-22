using System.Collections.Generic;
using UnityEngine;

/// Makes a flat crack model read as a real fissure sunk into the ground,
/// without cutting the ground: in Play the model itself becomes an
/// invisible "hole" (a depth mask), and under it this builds the crack's
/// floor (the model's own glowing look, 'depth' lower) and its walls (a
/// dark band running down from the crack's outline). Seen from the
/// camera's angle the near wall hides part of the floor and the far wall
/// shows - the crack has depth.
///
/// How the hole works: the floor and walls are drawn first, then the mask
/// claims the depth at ground level, so the ground - drawn after - is
/// left out exactly where the crack is (see the DepthMask shader).
///
/// Light comes out of it too: a soft band of glow on the ground round the
/// crack's edge and a faint curtain of light rising from it, both fading
/// away from the crack and breathing slowly.
///
/// In the Editor (not playing) the model shows as it is, flat.
///
/// Needs the model's mesh to be readable (Read/Write on in its import
/// settings). Nothing is walkable-into: it is a look, the ground stays flat.
public class SunkenCrack : MonoBehaviour
{
    [Tooltip("Material with the TaintedSurge/DepthMask shader.")]
    public Material maskMaterial;
    [Tooltip("The crack's walls (dark rock).")]
    public Material wallMaterial;
    [Tooltip("The wall material's texture repeats every this many metres.")]
    public float wallTextureSize = 4f;
    [Tooltip("How deep the crack is, in metres.")]
    public float depth = 1.6f;
    [Tooltip("When the level is purified the crack closes (is switched off). Off for something that stays, like a river.")]
    public bool closesWhenPurified = true;
    [Tooltip("What the crack's floor turns into when the level is purified (a river: its clean water). Empty: it stays as it is.")]
    public Material purifiedMaterial;

    [Header("Light coming out of it")]
    [Tooltip("Material with the TaintedSurge/GlowAdditive shader. Empty: no glow.")]
    public Material glowMaterial;
    [ColorUsage(false, true)] public Color glowColor = new Color(0.7f, 1f, 0.2f);
    [Tooltip("How bright the glow is (0 = off).")]
    public float glowStrength = 0.55f;
    [Tooltip("How far the glow spreads over the ground from the crack's edge, in metres.")]
    public float groundGlowWidth = 1.6f;
    [Tooltip("How high the curtain of light rises, in metres (0 = none), and how far it leans outward.")]
    public float shaftHeight = 2.4f;
    public float shaftLean = 0.5f;
    [Tooltip("Height of the glow's foot above the model's origin, in metres. The model's own edge can lie under the ground (it is a slab with a rim), so the glow is laid at this height instead: raise it if the ground still hides it.")]
    public float glowLift = 0.06f;
    [Tooltip("The glow breathes: by this much (0.2 = 20% brighter and dimmer), this many seconds a breath.")]
    [Range(0f, 0.8f)] public float pulse = 0.2f;
    public float pulseSeconds = 3.5f;

    [Header("Finding faults")]
    [Tooltip("Writes what was built to the Console when Play starts (how many outline edges, how big the glow is).")]
    public bool report = true;
    [Tooltip("Shows the glow as solid bright bands that nothing can hide (drawn over everything), to see where it really is.")]
    public bool showGlowOnTop;

    // Before the usual opaque objects (2000) and before the mask (1990).
    private const int InsideQueue = 1980;

    private readonly List<Object> made = new List<Object>();
    private Material glow;        // this crack's own copy, so it can pulse
    private Material floorLook;   // the floor's own copy of the model's material

    /// The floor's look turns into Purified Material over 'seconds'.
    public void BeginPurify(float seconds)
    {
        if (purifiedMaterial == null || !isActiveAndEnabled) return;
        StartCoroutine(TurnClean(Mathf.Max(0.1f, seconds)));
    }

    private System.Collections.IEnumerator TurnClean(float seconds)
    {
        // Not sunk (the model isn't readable, or no mask): the model itself changes.
        Material look = floorLook;
        if (look == null)
        {
            var rend = GetComponentInChildren<MeshRenderer>();
            if (rend == null) yield break;
            look = rend.material;
            made.Add(look);
        }
        int queue = look.renderQueue;
        var before = new Material(look);
        made.Add(before);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            look.Lerp(before, purifiedMaterial, Mathf.SmoothStep(0f, 1f, t / seconds));
            look.renderQueue = queue;
            yield return null;
        }
        look.Lerp(before, purifiedMaterial, 1f);
        look.renderQueue = queue;
    }

    /// One edge of the crack's outline, in the model's own space; 'inside'
    /// is a point of the crack beside it (the third corner of its triangle).
    private struct Edge
    {
        public Vector3 a, b, inside;
    }

    private readonly List<GameObject> pieces = new List<GameObject>();   // the floor, the walls, the mask, the glow
    private MeshRenderer flatModel;                                     // the model's own renderer, switched off while it is sunk

    /// It is sunk right now (its floor, walls and hole are built).
    public bool Built { get; private set; }

    private void Start()
    {
        Build();
    }

    /// Builds the sunk look. Play does this by itself; outside Play it can be asked for (a picture of the level
    /// taken in the Editor) and taken down again with TakeDown - what it builds then is never saved in the scene.
    public void Build()
    {
        if (Built) return;
        var filter = GetComponentInChildren<MeshFilter>();
        var rend = filter != null ? filter.GetComponent<MeshRenderer>() : null;
        if (filter == null || rend == null || filter.sharedMesh == null || maskMaterial == null) return;

        Mesh mesh = filter.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogWarning("SunkenCrack: '" + mesh.name + "' isn't readable - switch on Read/Write in the model's import settings. The crack stays flat.", this);
            return;
        }

        Transform model = filter.transform;
        // 'depth' metres straight down, in the model's own (scaled) space.
        Vector3 down = model.InverseTransformVector(Vector3.down * Mathf.Max(0.05f, depth));

        // The floor: the model's own look, lowered, drawn early.
        Material floorMaterial = new Material(rend.sharedMaterial);
        floorMaterial.renderQueue = InsideQueue;
        made.Add(floorMaterial);
        floorLook = floorMaterial;
        GameObject floor = Child("CrackFloor", model, mesh, floorMaterial);
        floor.transform.localPosition = down;

        // The walls: from the crack's outline down to the floor.
        List<Edge> outline = Outline(mesh, model, Mathf.Max(1, rend.sharedMaterials.Length));
        Mesh wallMesh = BuildWalls(outline, down, model);
        if (wallMesh != null)
        {
            made.Add(wallMesh);
            Material walls = wallMaterial != null ? new Material(wallMaterial) : new Material(rend.sharedMaterial);
            if (wallMaterial == null) walls.color = new Color(0.05f, 0.03f, 0.07f);
            walls.renderQueue = InsideQueue;
            made.Add(walls);
            Child("CrackWalls", model, wallMesh, walls);
        }

        // The hole: the model's own shape, drawing nothing.
        Child("CrackMask", model, mesh, maskMaterial);
        rend.enabled = false;
        flatModel = rend;
        Built = true;

        // The light: on the ground round the edge, and rising from it.
        if (glowMaterial != null && glowStrength > 0f)
        {
            Mesh glowMesh = BuildGlow(outline, model);
            if (glowMesh != null)
            {
                made.Add(glowMesh);
                glow = new Material(glowMaterial);
                made.Add(glow);
                glow.SetColor("_Color", glowColor * glowStrength);
                if (showGlowOnTop)
                {
                    glow.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                    glow.SetColor("_Color", Color.white * 2f);
                }
                GameObject glowObject = Child("CrackGlow", model, glowMesh, glow);
                if (report)
                {
                    Bounds b = glowObject.GetComponent<MeshRenderer>().bounds;
                    Debug.Log("SunkenCrack '" + name + "': glow " + glowMesh.vertexCount + " corners, from " + b.min + " to " + b.max
                            + ", shader " + glow.shader.name + (glow.shader.isSupported ? "" : " (NOT SUPPORTED)"), this);
                }
            }
            else if (report) Debug.LogWarning("SunkenCrack '" + name + "': no glow could be built.", this);
        }
        else if (report) Debug.LogWarning("SunkenCrack '" + name + "': no glow material or strength 0.", this);

        if (report)
            Debug.Log("SunkenCrack '" + name + "': mesh '" + mesh.name + "' " + mesh.vertexCount + " corners, " + (mesh.triangles.Length / 3)
                    + " triangles; outline " + outline.Count + " edges; walls " + (wallMesh != null ? wallMesh.vertexCount : 0)
                    + " corners; model at " + model.position + " scale " + model.lossyScale, this);
    }

    private void Update()
    {
        if (glow == null || pulse <= 0f || showGlowOnTop) return;
        float breath = 1f + pulse * Mathf.Sin(Time.time / Mathf.Max(0.2f, pulseSeconds) * Mathf.PI * 2f);
        glow.SetColor("_Color", glowColor * (glowStrength * breath));
    }

    private void OnDestroy()
    {
        foreach (Object o in made)
            if (o != null) Remove(o);
    }

    /// Back to the flat model, as it is in the Editor.
    public void TakeDown()
    {
        if (!Built) return;
        foreach (GameObject part in pieces) if (part != null) Remove(part);
        pieces.Clear();
        foreach (Object o in made) if (o != null) Remove(o);
        made.Clear();
        glow = null;
        floorLook = null;
        if (flatModel != null) flatModel.enabled = true;
        flatModel = null;
        Built = false;
    }

    private static void Remove(Object o)
    {
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    private GameObject Child(string childName, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(childName);
        if (!Application.isPlaying) go.hideFlags = HideFlags.HideAndDontSave;   // (built for a picture in the Editor: not the scene's)
        pieces.Add(go);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;   // it is under the ground, which would shade all of it
        return go;
    }

    /// The crack's outline: the edges that belong to only one upward-facing
    /// triangle of the model.
    private List<Edge> Outline(Mesh mesh, Transform model, int parts)
    {
        Vector3[] v = mesh.vertices;
        // Only the parts of the model that are drawn (one per material): a
        // road built from a spline also carries lane lines nobody sees.
        var shown = new List<int>();
        for (int part = 0; part < Mathf.Min(parts, mesh.subMeshCount); part++) shown.AddRange(mesh.GetTriangles(part));
        int[] t = shown.ToArray();

        // Corners at the same spot count as one (a model is split along its texture seams).
        float cell = Mathf.Max(mesh.bounds.size.magnitude * 0.00002f, 1e-7f);
        var spots = new Dictionary<Vector3Int, int>();
        var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(v[i].x / cell), Mathf.RoundToInt(v[i].y / cell), Mathf.RoundToInt(v[i].z / cell));
            int first;
            if (!spots.TryGetValue(key, out first))
            {
                first = i;
                spots[key] = i;
            }
            id[i] = first;
        }

        // How many upward-facing triangles use each edge, and the last one that did.
        var uses = new Dictionary<long, int>();
        var last = new Dictionary<long, Edge>();
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Vector3 normal = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            float size = normal.magnitude;
            if (size <= 0f) continue;
            // Scaled to length 1 by hand: the model's own units are tiny (it
            // is shown 1000x), and Unity's 'normalized' gives up on anything
            // shorter than 0.00001 - which is nearly every triangle here.
            normal /= size;
            if (Vector3.Dot(model.TransformDirection(normal), Vector3.up) < 0.5f) continue;

            for (int e = 0; e < 3; e++)
            {
                int p = t[i + e], q = t[i + (e + 1) % 3], r = t[i + (e + 2) % 3];
                int a = Mathf.Min(id[p], id[q]), b = Mathf.Max(id[p], id[q]);
                if (a == b) continue;
                long key = ((long)a << 32) | (uint)b;
                int n;
                uses.TryGetValue(key, out n);
                uses[key] = n + 1;
                last[key] = new Edge { a = v[p], b = v[q], inside = v[r] };
            }
        }

        var outline = new List<Edge>();
        foreach (var use in uses)
            if (use.Value == 1) outline.Add(last[use.Key]);
        return outline;
    }

    /// A band from every outline edge down to the floor.
    private Mesh BuildWalls(List<Edge> outline, Vector3 down, Transform model)
    {
        if (outline.Count == 0) return null;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        float tile = Mathf.Max(0.1f, wallTextureSize);
        float deep = model.TransformVector(down).magnitude / tile;
        foreach (Edge edge in outline)
        {
            int first = vertices.Count;
            vertices.Add(edge.a); vertices.Add(edge.b); vertices.Add(edge.b + down); vertices.Add(edge.a + down);
            // The texture runs along the wall at its real size: measured along whichever way the wall mostly runs,
            // so neighbouring pieces carry on from each other.
            Vector3 wa = model.TransformPoint(edge.a), wb = model.TransformPoint(edge.b);
            bool alongX = Mathf.Abs(wb.x - wa.x) >= Mathf.Abs(wb.z - wa.z);
            float ua = (alongX ? wa.x : wa.z) / tile, ub = (alongX ? wb.x : wb.z) / tile;
            uvs.Add(new Vector2(ua, 0f)); uvs.Add(new Vector2(ub, 0f)); uvs.Add(new Vector2(ub, -deep)); uvs.Add(new Vector2(ua, -deep));
            // Both faces, so the wall shows whichever way the outline runs - the back face on corners
            // of its own, so each face is lit from its own side.
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            int back = vertices.Count;
            for (int k = 0; k < 4; k++) { vertices.Add(vertices[first + k]); uvs.Add(uvs[first + k]); }
            triangles.Add(back + 2); triangles.Add(back + 1); triangles.Add(back);
            triangles.Add(back + 3); triangles.Add(back + 2); triangles.Add(back);
        }

        var walls = new Mesh();
        walls.name = "CrackWalls";
        walls.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        walls.SetVertices(vertices);
        walls.SetUVs(0, uvs);
        walls.SetTriangles(triangles, 0);
        walls.RecalculateNormals();
        walls.RecalculateTangents();
        walls.RecalculateBounds();
        return walls;
    }

    /// From every outline edge: a band lying on the ground, outward, and a
    /// band rising from it, each bright at the crack and gone at its far edge.
    private Mesh BuildGlow(List<Edge> outline, Transform model)
    {
        if (outline.Count == 0) return null;
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        Color bright = Color.white, gone = new Color(1f, 1f, 1f, 0f);

        foreach (Edge edge in outline)
        {
            // Outward: level, square to the edge, away from the crack.
            Vector3 a = model.TransformPoint(edge.a), b = model.TransformPoint(edge.b);
            Vector3 along = b - a;
            along.y = 0f;
            if (along.sqrMagnitude < 1e-8f) continue;
            Vector3 outward = Vector3.Cross(Vector3.up, along.normalized);
            Vector3 toInside = model.TransformPoint(edge.inside) - a;
            toInside.y = 0f;
            if (Vector3.Dot(outward, toInside) > 0f) outward = -outward;

            // The foot of the glow: where the edge is, but at one height just
            // above the ground - the edge itself is often the slab's lower
            // rim, under the ground, where nothing laid on it would show.
            a.y = b.y = model.position.y + glowLift;
            Vector3 footA = model.InverseTransformPoint(a), footB = model.InverseTransformPoint(b);

            if (groundGlowWidth > 0f)
            {
                Vector3 spread = model.InverseTransformVector(outward * groundGlowWidth);
                Band(footA, footB, spread, bright, gone, vertices, colors, triangles);
            }
            if (shaftHeight > 0f)
            {
                Vector3 rise = model.InverseTransformVector(Vector3.up * shaftHeight + outward * shaftLean);
                Band(footA, footB, rise, new Color(1f, 1f, 1f, 0.6f), gone, vertices, colors, triangles);
            }
        }
        if (vertices.Count == 0) return null;

        var mesh = new Mesh();
        mesh.name = "CrackGlow";
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Band(Vector3 a, Vector3 b, Vector3 reach, Color near, Color far,
                             List<Vector3> vertices, List<Color> colors, List<int> triangles)
    {
        int first = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(b + reach); vertices.Add(a + reach);
        colors.Add(near); colors.Add(near); colors.Add(far); colors.Add(far);
        triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
    }
}
