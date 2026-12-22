using System.Collections.Generic;
using UnityEngine;

/// Plays a one-shot VFX prefab (e.g. from an imported particle pack) and sees to it that it is put away - when
/// its particle systems report they are done, or after maxLifetime as a safety cap for prefabs that loop or
/// don't report correctly.
///
/// The effects are kept and used again rather than made and destroyed every time (a crowded fight asks for the
/// same few effects over and over): one that has finished is switched off and waits; the next call for its
/// prefab takes it, sets it back to the prefab's size and plays it from the start.
public static class VfxSpawner
{
    private const int KeptPerPrefab = 24;
    private static readonly Dictionary<GameObject, Stack<GameObject>> waiting = new Dictionary<GameObject, Stack<GameObject>>();

    public static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rotation, float maxLifetime = 5f)
    {
        if (prefab == null) return null;

        Stack<GameObject> kept;
        if (waiting.TryGetValue(prefab, out kept))
        {
            while (kept.Count > 0)
            {
                GameObject old = kept.Pop();
                if (old == null) continue;   // (gone with the scene it was made in)
                Transform t = old.transform;
                t.SetParent(null, false);
                t.SetPositionAndRotation(pos, rotation);
                t.localScale = prefab.transform.localScale;
                old.SetActive(true);
                var again = old.GetComponent<AutoDestroyVfx>();
                if (again != null) again.Restart(maxLifetime);
                return old;
            }
        }

        GameObject instance = Object.Instantiate(prefab, pos, rotation);
        LightParticleMeshes.Lighten(instance);   // (puffs that are whole models: a light copy of the model, see there)
        var cleanup = instance.AddComponent<AutoDestroyVfx>();
        cleanup.maxLifetime = maxLifetime;
        cleanup.source = prefab;
        return instance;
    }

    /// An effect that has finished: kept for the next call for its prefab (or destroyed when enough are kept already).
    public static void Release(GameObject instance, GameObject prefab)
    {
        if (instance == null) return;
        if (prefab == null) { Object.Destroy(instance); return; }
        Stack<GameObject> kept;
        if (!waiting.TryGetValue(prefab, out kept)) waiting[prefab] = kept = new Stack<GameObject>();
        if (kept.Count >= KeptPerPrefab) { Object.Destroy(instance); return; }
        instance.transform.SetParent(null, true);   // (not left under something that may be destroyed)
        instance.SetActive(false);
        kept.Push(instance);
    }
}
