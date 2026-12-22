using UnityEngine;

/// GameObject.CreatePrimitive, with a material that is sure to draw.
/// A primitive made while the game runs wears the engine's own default material. In the Editor that is the render
/// pipeline's (URP Lit); in a build it is the built-in one, whose shader this pipeline cannot draw - so in a build
/// everything made of plain primitives (the bosses' marks on the ground, the arena's fence, the exit's beacon...)
/// was not to be seen, or was the wrong colour. Made here, it wears Resources/PrimitiveLit instead: a plain white
/// URP Lit material, there in a build because it is in Resources. Colour it as before (renderer.material.color).
public static class Primitives
{
    private static Material look;

    public static GameObject Create(PrimitiveType type)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        if (look == null) look = Resources.Load<Material>("PrimitiveLit");
        var rend = go.GetComponent<Renderer>();
        if (look != null && rend != null) rend.sharedMaterial = look;
        return go;
    }
}
