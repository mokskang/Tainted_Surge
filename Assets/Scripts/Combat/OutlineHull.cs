using UnityEngine;

/// Draws a coloured line round a model: every mesh under it is drawn once
/// more, a little fatter and inside out, in one flat colour (the
/// TaintedSurge/Outline shader, through the StageOutline material in
/// Resources). The line keeps its thickness on screen whatever the size
/// of the model.
public static class OutlineHull
{
    /// 'width' is a share of the screen's height (0.004 = a thin line).
    /// Returns the material, so the colour can be changed later.
    public static Material Add(GameObject model, Color color, float width)
    {
        Material look = model != null && width > 0f ? Resources.Load<Material>("StageOutline") : null;
        if (look == null) return null;
        var material = new Material(look);
        material.SetColor("_Color", color);
        material.SetFloat("_Width", width);
        material.SetShaderPassEnabled(MaskPass, false);
        Hang(model, material);
        return material;
    }

    private const string MaskPass = "UniversalForward", LinePass = "SRPDefaultUnlit";

    /// The same, but the line goes round the whole model only - not round each of its parts. A model made of
    /// several meshes (a body, eyes, a mouth) otherwise gets a line round every one of them, over whatever
    /// lines the face already has. Every mesh is first drawn into the stencil alone (the shader's Mask pass, a
    /// queue earlier), and the fat copies are then drawn only where none of them showed.
    public static Material AddAround(GameObject model, Color color, float width)
    {
        Material look = model != null && width > 0f ? Resources.Load<Material>("StageOutline") : null;
        if (look == null) return null;

        var mask = new Material(look) { name = "OutlineMask" };
        mask.SetShaderPassEnabled(LinePass, false);
        mask.renderQueue = look.shader.renderQueue - 1;
        var hide = new System.Collections.Generic.List<MeshFilter>();
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
            if (filter.name != "Outline") hide.Add(filter);
        Hang(model, mask);

        var material = new Material(look);
        material.SetColor("_Color", color);
        material.SetFloat("_Width", width);
        material.SetFloat("_StencilComp", 6f);   // NotEqual
        material.SetShaderPassEnabled(MaskPass, false);
        // (on the model's own meshes only: not on the masks just hung, nor on a line it already wears)
        foreach (MeshFilter filter in hide) Hang(filter, material);
        return material;
    }

    private static void Hang(GameObject model, Material material)
    {
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true)) Hang(filter, material);
    }

    private static void Hang(MeshFilter filter, Material material)
    {
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null || filter.name == "Outline") return;
            var go = new GameObject("Outline");
            go.transform.SetParent(filter.transform, false);
            go.layer = filter.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            var all = new Material[filter.sharedMesh.subMeshCount];
            for (int i = 0; i < all.Length; i++) all[i] = material;
            r.sharedMaterials = all;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
