using System.Collections.Generic;
using UnityEngine;

/// Black Zone - the fusion of Land Mine's Nuclear Blast and Corrosive Cloud's Corrosion Fog, which it replaces.
/// One zone at a time: it opens on the thickest crowd within reach, stays 'duration' seconds, and the next comes
/// 'rest' seconds after it has closed. Added to the player by SkillUpgradeUI when the fusion is taken.
public class PlayerBlackZone : MonoBehaviour
{
    public float rest = 3f;
    public float duration = 6f;
    public float radius = 12f;
    [Tooltip("Used only when the two skills it is made of cannot be found. Otherwise a tick is the Corrosion Fog's damage + the Nuclear Blast's radiation damage, read from those skills (with whatever has raised them).")]
    public float damagePerTick = 45f;
    public float tickInterval = 0.5f;
    [Tooltip("The zone opens on enemies up to this far from the player.")]
    public float reach = 22f;

    [Header("Radiation (enemies that were in the zone)")]
    public float radiationSeconds = 4f;
    [Tooltip("Used only when Land Mine cannot be found. Otherwise it is the Nuclear Blast's radiation damage.")]
    public float radiationDamage = 20f;
    public float radiationRadius = 3f;

    private float timer = 0.5f;
    private PlayerCloud cloud;
    private PlayerMineDropper mines;

    /// The radiation's tick: Nuclear Blast's own.
    public float RadiationDamage
    {
        get
        {
            if (mines == null) mines = GetComponent<PlayerMineDropper>();
            return mines != null && mines.level > 0 ? mines.RadiationDamage : radiationDamage;
        }
    }

    /// The zone's tick: the Corrosion Fog's damage and the radiation's together.
    public float ZoneDamage
    {
        get
        {
            if (cloud == null) cloud = GetComponent<PlayerCloud>();
            return cloud != null && cloud.level > 0 ? cloud.Damage + RadiationDamage : damagePerTick;
        }
    }
    private BlackZone open;

    private void Update()
    {
        if (open != null && !open.IsGone) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector3 at;
        if (!ThickestCrowd(out at)) { timer = 0.25f; return; }   // nobody near: look again in a moment

        float wide = radius * PlayerStats.AreaOf(this);
        at.y = CorrosiveCloud.GroundY(at, wide, PlayerMove.FeetY(transform));
        open = BlackZone.Create(at, wide);
        open.duration = duration;
        open.damagePerTick = ZoneDamage;
        open.tickInterval = tickInterval;
        open.radiationSeconds = radiationSeconds;
        open.radiationDamage = RadiationDamage;
        open.radiationRadius = radiationRadius;
        AudioManager.Play("NuclearExplode", 0.7f, 0.1f);
        timer = PlayerStats.NextCooldown(this, rest * PlayerStats.CooldownOf(this));
    }

    /// The enemy within reach with the most others inside a zone's width of it: the zone opens on that one.
    private bool ThickestCrowd(out Vector3 at)
    {
        at = transform.position;
        List<GameObject> all = EnemyChase.Tagged();
        var near = new List<Vector3>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == null) continue;
            Vector3 d = all[i].transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude <= reach * reach) near.Add(all[i].transform.position);
        }
        if (near.Count == 0) return false;

        int best = -1, bestCount = -1;
        int step = Mathf.Max(1, near.Count / 40);   // (a big crowd: every few of them is enough to find its middle)
        for (int i = 0; i < near.Count; i += step)
        {
            int count = 0;
            for (int j = 0; j < near.Count; j++)
            {
                Vector3 d = near[j] - near[i];
                d.y = 0f;
                if (d.sqrMagnitude <= radius * radius) count++;
            }
            if (count > bestCount) { bestCount = count; best = i; }
        }
        at = near[best];
        return true;
    }
}
