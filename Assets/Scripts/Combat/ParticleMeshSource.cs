using UnityEngine;

/// For an aura that glows off a weapon model (its particles' Shape set to
/// Mesh Renderer): when it starts, any of its particle systems still
/// without a renderer to emit from get 'source', or if that is empty the
/// first Mesh Renderer next to this object under the same parent (the
/// weapon model it sits beside). So the aura prefab can just be dropped
/// beside a model, even one inside another prefab.
public class ParticleMeshSource : MonoBehaviour
{
    [Tooltip("The model to glow off. Empty: the first Mesh Renderer beside this object.")]
    public MeshRenderer source;

    private void Awake()
    {
        if (source == null) source = FindBeside();
        if (source == null) return;

        foreach (var ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            var shape = ps.shape;
            if (shape.shapeType == ParticleSystemShapeType.MeshRenderer && shape.meshRenderer == null)
                shape.meshRenderer = source;
        }
    }

    private MeshRenderer FindBeside()
    {
        if (transform.parent == null) return null;
        foreach (var r in transform.parent.GetComponentsInChildren<MeshRenderer>(true))
            if (!r.transform.IsChildOf(transform)) return r;
        return null;
    }
}
