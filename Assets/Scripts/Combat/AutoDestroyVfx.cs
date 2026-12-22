using UnityEngine;

/// Puts a one-shot effect away once every particle system in it has finished (so a quick flash doesn't cut off
/// slower smoke beside it), or after maxLifetime at the latest. "Away" is back to VfxSpawner, which keeps it
/// to be played again.
public class AutoDestroyVfx : MonoBehaviour
{
    public float maxLifetime = 5f;
    /// The prefab it was made from (VfxSpawner keeps it under that).
    public GameObject source;

    private ParticleSystem[] systems;
    private TrailRenderer[] trails;
    private float timer;

    private void Start()
    {
        Find();
    }

    private void Find()
    {
        if (systems != null) return;
        systems = GetComponentsInChildren<ParticleSystem>(true);
        trails = GetComponentsInChildren<TrailRenderer>(true);
    }

    /// Played again from the start (taken out of VfxSpawner's keeping).
    public void Restart(float lifetime)
    {
        Find();
        maxLifetime = lifetime;
        timer = 0f;
        foreach (TrailRenderer trail in trails) if (trail != null) trail.Clear();
        foreach (ParticleSystem ps in systems)
        {
            if (ps == null) continue;
            ps.Clear(false);
            // (only those that start by themselves in the prefab: the others are set off by those - sub-emitters)
            if (ps.main.playOnAwake) ps.Play(false);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;

        bool particlesAlive = false;
        foreach (var ps in systems)
            if (ps != null && ps.IsAlive(true)) { particlesAlive = true; break; }

        if (!particlesAlive || timer >= maxLifetime)
            VfxSpawner.Release(gameObject, source);
    }
}
