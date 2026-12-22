using UnityEngine;

/// Gives everything drawn under this object one colour without touching
/// its material - so a model that several places share (the white rock
/// masses and peaks) can be purple in one level and grey-green in
/// another. Shows in the Editor too.
[ExecuteAlways]
public class ObjectTint : MonoBehaviour
{
    public Color color = Color.white;

    private MaterialPropertyBlock block;

    private void OnEnable() { Apply(); }
    private void OnValidate() { if (isActiveAndEnabled) Apply(); }

    public void Apply()
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
        }
    }
}
