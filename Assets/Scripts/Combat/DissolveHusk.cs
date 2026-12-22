using System.Collections.Generic;
using UnityEngine;

/// What an enemy killed by the Black Zone leaves: its body, standing as it died, eaten away from the feet up
/// (the TaintedSurge/Dissolve shader, through Resources/Dissolve) - in place of its usual death effect.
public class DissolveHusk : MonoBehaviour
{
    public float seconds = 1.1f;

    private readonly List<Material> looks = new List<Material>();
    private readonly List<Mesh> baked = new List<Mesh>();
    private float age;

    /// Leaves the husk of 'enemy' (which is about to be destroyed). False when there is nothing to make one of
    /// - then the usual death effect should play.
    public static bool Leave(GameObject enemy)
    {
        Material eaten = Resources.Load<Material>("Dissolve");
        if (eaten == null || enemy == null) return false;
        if (enemy.name.StartsWith("Boss")) return false;   // a boss dies its own way

        var root = new GameObject("Husk");
        root.transform.position = enemy.transform.position;
        var husk = root.AddComponent<DissolveHusk>();
        var bounds = new Bounds(enemy.transform.position, Vector3.zero);
        bool any = false;

        foreach (Renderer source in enemy.GetComponentsInChildren<Renderer>())
        {
            if (!source.enabled || source.name == "Outline") continue;
            Mesh mesh = null;
            Vector3 scale = source.transform.lossyScale;
            var skinned = source as SkinnedMeshRenderer;
            if (skinned != null)
            {
                if (skinned.sharedMesh == null) continue;
                mesh = new Mesh { name = "HuskPose" };
                skinned.BakeMesh(mesh, true);   // as it stands now, at the renderer's own place and turn, its size baked in
                husk.baked.Add(mesh);
                scale = Vector3.one;
            }
            else if (source is MeshRenderer)
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter != null) mesh = filter.sharedMesh;
            }
            if (mesh == null) continue;

            var part = new GameObject(source.name);
            part.transform.SetParent(root.transform, true);
            part.transform.position = source.transform.position;
            part.transform.rotation = source.transform.rotation;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = part.AddComponent<MeshRenderer>();
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;

            Material[] theirs = source.sharedMaterials;
            var mine = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < mine.Length; i++)
            {
                var look = new Material(eaten);
                Material from = theirs != null && theirs.Length > 0 ? theirs[Mathf.Min(i, theirs.Length - 1)] : null;
                if (from != null && from.mainTexture != null) look.SetTexture("_BaseMap", from.mainTexture);
                mine[i] = look;
                husk.looks.Add(look);
            }
            drawn.sharedMaterials = mine;

            if (!any) bounds = source.bounds; else bounds.Encapsulate(source.bounds);
            any = true;
        }

        if (!any) { Destroy(root); return false; }
        foreach (Material look in husk.looks)
        {
            look.SetFloat("_FootY", bounds.min.y);
            look.SetFloat("_Height", Mathf.Max(0.2f, bounds.size.y));
            look.SetFloat("_Dissolve", 0f);
        }
        return true;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / Mathf.Max(0.05f, seconds));
        foreach (Material look in looks) if (look != null) look.SetFloat("_Dissolve", k);
        if (k >= 1f) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        foreach (Material look in looks) if (look != null) Destroy(look);
        foreach (Mesh mesh in baked) if (mesh != null) Destroy(mesh);
    }
}
