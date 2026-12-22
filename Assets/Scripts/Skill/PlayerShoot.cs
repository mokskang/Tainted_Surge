using System.Collections.Generic;
using UnityEngine;

public class PlayerShoot : MonoBehaviour
{
    public float fireRate = 2f; // shots per second
    [Tooltip("The gun only aims and fires at enemies within this many metres (to the edge of their body, along the ground). 0 = however far.")]
    public float aimRange = 25f;
    public float bulletSpeed = 12f;
    public float bulletLife = 3f;
    public float bulletDamage = 10f;
    public int chainLevel;
    public Material zapMaterial;
    public GameObject chainVfxPrefab;
    public GameObject impactVfxPrefab;
    public GameObject muzzleVfxPrefab;

    [Header("Bullet look (optional)")]
    [Tooltip("Model shown for each bullet instead of the plain sphere (its forward, Z, points the way it flies). Its colliders are switched off.")]
    public GameObject bulletModelPrefab;
    [Tooltip("Multiplies the model's own prefab size.")]
    public float bulletModelScale = 1f;
    [Tooltip("Trail behind bullets that pierce (Piercing Rounds): a prefab with a Trail Renderer and/or Particle Systems. It fades out on its own after the bullet is gone.")]
    public GameObject pierceTrailPrefab;
    [Tooltip("Trail once bullets pierce everything (Piercing Rounds Lv 5). Empty: the pierce trail above.")]
    public GameObject pierceAllTrailPrefab;
    public int pierceLevel;
    public int extraTargets; // fires at (1 + extraTargets) nearest enemies per shot

    // Skill bonuses on top of fireRate and bulletDamage. They add up rather
    // than multiply (two +30% cards make +60%), so each card is worth the
    // same however many have been picked.
    public float fireRateMultiplier = 1f;
    public float damageMultiplier = 1f;

    // Volleys per shot: 2 = every shot is a quick double (Rapid Fire Lv 5).
    // The extra volleys follow burstGap seconds apart.
    public int burstCount = 1;
    public float burstGap = 0.08f;

    // Extra fire rate once the player has stood still for stillDelay seconds
    // (Efficient Loader Lv 5), added to fireRateMultiplier.
    public float stillFireRateBonus;
    [Tooltip("Efficient Loader Lv 5: seconds of standing still before the extra fire rate starts.")]
    public float stillDelay = 2f;
    [Tooltip("Effect kept at the player's feet while that extra fire rate is on (e.g. green sparks rising); it stops as soon as they move.")]
    public GameObject stillBonusVfxPrefab;

    // Piercing Rounds Lv 5: bullets pierce every enemy in their path, each
    // one pierced adding 10% damage to the next hit (up to +50%).
    public bool pierceAll;

    // Scrap Scatter Lv 5: bullets burst into this many fragments on their
    // first hit (0 = off).
    public int fragmentCount;

    [Header("Gun model (optional)")]
    [Tooltip("Turned to point at the nearest enemy. The gun hangs off it beside the character, its barrel along this object's blue (Z) arrow.")]
    public Transform gunPivot;

    [Tooltip("Fastest the gun swings round, in degrees per second.")]
    public float maxAimSpeed = 360f;

    [Tooltip("How gently the gun settles onto its target: lower eases in more softly.")]
    public float aimSmoothing = 6f;

    [Tooltip("The gun only fires once it points within this many degrees of its target, so shots leave the barrel. 180 = fire whichever way it points.")]
    public float fireWithinAngle = 30f;

    [Tooltip("Empty object at the tip of the barrel: bullets and the muzzle flash start here.")]
    public Transform muzzle;

    [Tooltip("The part each shot kicks back and tips up (the gun model's parent).")]
    public Transform recoilPart;
    public float recoilDistance = 0.15f;
    [Tooltip("How far the barrel tips up on a shot, in degrees.")]
    public float recoilAngle = 12f;
    [Tooltip("How fast the gun settles back after a shot (1 / seconds).")]
    public float recoilRecovery = 6f;

    // Slower than this (metres a second) counts as standing still.
    private const float StillSpeed = 0.2f;

    private float cooldown;
    private int burstLeft;
    private float burstTimer;
    private Vector3 lastPosition;
    private float stillTime;
    private ParticleSystem[] stillFx;
    private bool stillFxOn;

    /// Efficient Loader Lv 5's extra fire rate is on right now.
    public bool StillBonusActive => stillFireRateBonus > 0f && stillTime >= stillDelay;

    private Vector3 recoilRestPosition;
    private Quaternion recoilRestRotation;
    private float recoil; // 1 right after a shot, back to 0 as it settles
    private float aimError; // degrees between the gun and its target

    private void Start()
    {
        if (recoilPart == null) return;
        recoilRestPosition = recoilPart.localPosition;
        recoilRestRotation = recoilPart.localRotation;
    }

    private void Update()
    {
        AimGun();
        SettleRecoil();

        Vector3 step = transform.position - lastPosition;
        step.y = 0f;
        bool standingStill = step.magnitude <= StillSpeed * Time.deltaTime;
        lastPosition = transform.position;
        stillTime = standingStill ? stillTime + Time.deltaTime : 0f;
        ShowStillBonus(StillBonusActive);

        cooldown -= Time.deltaTime;

        if (burstLeft > 0)
        {
            burstTimer -= Time.deltaTime;
            if (burstTimer <= 0f)
            {
                FireVolley();
                burstLeft--;
                burstTimer = burstGap;
            }
        }

        if (cooldown > 0f) return;
        if (gunPivot != null && aimError > fireWithinAngle) return; // still swinging round
        if (!FireVolley()) return;

        burstLeft = burstCount - 1;
        burstTimer = burstGap;
        float rateBonus = StillBonusActive ? stillFireRateBonus : 0f;
        cooldown = 1f / (fireRate * (fireRateMultiplier + rateBonus));
    }

    /// Starts the standing-still effect when the bonus comes on and stops it
    /// (letting the sparks already out finish) when it goes.
    private void ShowStillBonus(bool on)
    {
        if (stillBonusVfxPrefab == null || on == stillFxOn) return;
        if (stillFx == null)
        {
            GameObject fx = Instantiate(stillBonusVfxPrefab, transform);
            fx.transform.localPosition = new Vector3(0f, PlayerMove.FeetY(transform) - transform.position.y, 0f);
            fx.transform.localRotation = Quaternion.identity;
            stillFx = fx.GetComponentsInChildren<ParticleSystem>();
        }
        stillFxOn = on;
        foreach (var ps in stillFx)
        {
            if (on) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// One bullet at each of the nearest (1 + extraTargets) enemies, aimed
    /// where they are now. False when there is nothing to shoot at.
    private bool FireVolley()
    {
        var targets = FindNearestEnemies(1 + extraTargets);
        if (targets.Count == 0) return false;

        recoil = 1f;

        foreach (var t in targets)
            Shoot(EnemyChase.AimPoint(t.gameObject));
        return true;
    }

    /// The gun eases round to follow the nearest enemy (the auto-shot's
    /// main target).
    private void AimGun()
    {
        aimError = 0f;
        if (gunPivot == null) return;

        GameObject nearest = null;
        float best = float.MaxValue;
        foreach (var e in EnemyChase.Tagged())
        {
            if (!InReach(e, out float d)) continue;
            if (d < best) { best = d; nearest = e; }
        }
        if (nearest == null) return;   // nothing in reach: the gun stays as it points

        // A big swing turns at maxAimSpeed; the last stretch eases in.
        Quaternion target = FlatLookAt(gunPivot.position, nearest.transform.position);
        float angle = Quaternion.Angle(gunPivot.rotation, target);
        float step = Mathf.Min(maxAimSpeed * Time.deltaTime, angle * (1f - Mathf.Exp(-aimSmoothing * Time.deltaTime)));
        gunPivot.rotation = Quaternion.RotateTowards(gunPivot.rotation, target, step);
        aimError = Quaternion.Angle(gunPivot.rotation, target);
    }

    /// Kicked back and tipped up by a shot, easing back to rest.
    private void SettleRecoil()
    {
        recoil = Mathf.MoveTowards(recoil, 0f, recoilRecovery * Time.deltaTime);
        if (recoilPart == null) return;

        float kick = recoil * recoil * (3f - 2f * recoil); // quick to kick, soft to settle
        recoilPart.localPosition = recoilRestPosition + Vector3.back * (recoilDistance * kick);
        recoilPart.localRotation = recoilRestRotation * Quaternion.Euler(-recoilAngle * kick, 0f, 0f);
    }

    /// Facing from 'from' toward 'to', level with the ground.
    private static Quaternion FlatLookAt(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
    }

    /// The nearest 'count' enemies the gun can reach, nearest first.
    private List<Transform> FindNearestEnemies(int count)
    {
        var inReach = new List<KeyValuePair<float, Transform>>();
        foreach (var e in EnemyChase.Tagged())
            if (InReach(e, out float d)) inReach.Add(new KeyValuePair<float, Transform>(d, e.transform));
        inReach.Sort((a, b) => a.Key.CompareTo(b.Key));

        var result = new List<Transform>();
        for (int i = 0; i < Mathf.Min(count, inReach.Count); i++)
            result.Add(inReach[i].Value);
        return result;
    }

    /// Can the gun aim at 'enemy'? 'distance' is how far it is along the ground. The reach is measured to the
    /// edge of its body, so something big counts from where it begins, not from its middle.
    private bool InReach(GameObject enemy, out float distance)
    {
        Vector3 to = enemy.transform.position - transform.position;
        to.y = 0f;
        distance = to.magnitude;
        if (aimRange <= 0f) return true;

        var chase = enemy.GetComponent<EnemyChase>();
        if (chase == null) return distance <= aimRange;
        return chase.reachableFromAnywhere || distance - chase.bodyRadius <= aimRange;
    }

    private void Shoot(Vector3 targetPos)
    {
        AudioManager.Play("Shoot", 0.6f, 0.08f);
        // From the muzzle (or the player) across the ground, but at the
        // target's height, so bullets line up with enemies however high
        // off the ground they are.
        Vector3 start = muzzle != null ? muzzle.position : transform.position;
        Vector3 from = new Vector3(start.x, targetPos.y, start.z);

        Vector3 dir = targetPos - from;
        dir.y = 0f;
        dir.Normalize();

        Bullet b = Bullet.Spawn(from, dir * bulletSpeed, bulletDamage * damageMultiplier, bulletLife, 0.3f);
        b.chainsRemaining = chainLevel;
        b.zapMaterial = zapMaterial;
        b.chainVfxPrefab = chainVfxPrefab;
        b.impactVfxPrefab = impactVfxPrefab;
        b.pierceRemaining = pierceAll ? int.MaxValue : pierceLevel;
        b.damagePerPierce = pierceAll ? 0.1f : 0f;
        b.splitInto = fragmentCount;
        b.UseModel(bulletModelPrefab, bulletModelScale);
        if (pierceAll) TrailFollow.Attach(pierceAllTrailPrefab != null ? pierceAllTrailPrefab : pierceTrailPrefab, b);
        else if (pierceLevel > 0) TrailFollow.Attach(pierceTrailPrefab, b);

        if (muzzle != null) VfxSpawner.Spawn(muzzleVfxPrefab, muzzle.position, muzzle.rotation);
        else VfxSpawner.Spawn(muzzleVfxPrefab, from, Quaternion.identity);
    }
}
