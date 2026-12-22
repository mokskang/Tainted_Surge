using UnityEngine;

/// Sludge Spitter (Water elite): walks toward the player until they are
/// within sightRange, then stands and lobs a blob of sludge at the spot
/// they stand on every spitInterval seconds. The blob splashes on landing,
/// hurting the player if they are still within splashRadius.
public class SludgeSpitter : EliteMover
{
    [Tooltip("Spits the Water boss's own beads of water (off: the blob prefab and effects below).")]
    public bool bossWater = true;
    public float sightRange = 18f;
    public float spitInterval = 3f;
    [Tooltip("Seconds after first seeing the player before the first spit.")]
    public float firstSpitDelay = 0.6f;
    public float flightTime = 0.9f;
    public float arcHeight = 3f;
    public float splashRadius = 2.4f;
    [Tooltip("The splash's damage, times its touch damage.")]
    public float splashDamageMult = 1f;
    [Tooltip("The flying blob (empty: a small sphere in its colour).")]
    public GameObject blobPrefab;
    public Color blobColor = new Color(0.3f, 0.68f, 0.66f); // the Spitter's blue-green
    [Tooltip("Trail the blob leaves as it flies (e.g. sludge dripping off it).")]
    public GameObject blobTrailVfx;
    [Tooltip("Played where the blob lands, built for a splash of Splash Vfx Radius and scaled to the real one.")]
    public GameObject splashVfxPrefab;
    public float splashVfxRadius = 1.6f;
    [Tooltip("Seconds from the start of the spit (its Animator's Spit trigger: swell, look up) to the blob flying out.")]
    public float spitWindUp = 0.5f;

    private float timer = -1f;
    private float launchIn = -1f;
    private Animator anim;

    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        if (distance > sightRange || self.Target == null)
        {
            timer = -1f; // lost sight: the next sighting waits again
            return false;
        }

        self.TurnToward(toPlayer);
        if (launchIn >= 0f)
        {
            launchIn -= Time.deltaTime;
            if (launchIn < 0f) Spit(self);
        }
        if (timer < 0f) timer = firstSpitDelay;
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = spitInterval;
            // The spit animation first (swell up, look up); the blob comes out at its peak.
            if (anim == null) anim = GetComponentInChildren<Animator>();
            if (anim != null && spitWindUp > 0f) { anim.SetTrigger("Spit"); launchIn = spitWindUp; }
            else Spit(self);
        }
        return true;
    }

    private void Spit(EnemyChase self)
    {
        Vector3 from = EnemyChase.AimPoint(gameObject);
        Vector3 to = self.Target.position;
        to.y = PlayerMove.FeetY(self.Target);
        if (bossWater)
        {
            // The same bead of water its boss's bubbles throw, bigger; where it will land is marked while it flies.
            WaterBoss.Drop(from, to, flightTime, arcHeight, splashRadius, self.contactDamage * splashDamageMult, WaterBoss.Mist, 0.9f);
            Destroy(BossFx.Disc(to, splashRadius, BossFx.WarningRed, "SpitWarning", 0.04f), flightTime);
            return;
        }
        SludgeBlob.Launch(from, to, flightTime, arcHeight, splashRadius, self.contactDamage * splashDamageMult,
                          blobPrefab, blobColor, splashVfxPrefab, blobTrailVfx, splashVfxRadius);
    }
}
