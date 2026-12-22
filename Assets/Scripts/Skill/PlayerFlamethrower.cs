using System.Collections.Generic;
using UnityEngine;

/// Flamethrower (MOMO's own weapon, in place of Jiji's Green Blaster):
/// every sprayInterval seconds it sprays fire toward the mouse pointer (or,
/// with aimWithMouse off, the way the character faces) for sprayDuration
/// seconds, hurting every enemy in the flame each
/// tickInterval. The flame is a wedge on the ground, startWidth wide at the
/// nozzle and 'Width' wide 'Length' metres out; enemies count as in it when
/// any part of their body is. When the nozzle sits out in front of the
/// player (a gun held ahead), the gap between the player and the nozzle
/// burns too, startWidth wide, so enemies pressed up against the player are
/// not missed.
///
/// Its skills (SkillUpgradeUI, the Flamethrower group) change the fields
/// below; it has no level of its own, it is on from the start. Turn the
/// component off for a character that doesn't carry it: its skills are then
/// never offered.
public class PlayerFlamethrower : MonoBehaviour
{
    [Header("Spray")]
    [Tooltip("Seconds between the end of one spray and the start of the next.")]
    public float sprayInterval = 3f;
    public float sprayDuration = 4f;
    public float tickInterval = 0.5f;
    [Tooltip("Damage to each enemy in the flame every tick.")]
    public float tickDamage = 8f;

    [Header("Flame shape")]
    [Tooltip("How far the flame reaches, in metres.")]
    public float length = 5f;
    [Tooltip("How wide the flame is at its far end.")]
    public float width = 3f;
    [Tooltip("How wide the flame is at the nozzle.")]
    public float startWidth = 0.6f;
    [Tooltip("Optional: where the flame comes out (e.g. the tip of a gun model). Empty: nozzleOffset in front of the player, flameHeight above their feet.")]
    public Transform nozzle;
    public float nozzleOffset = 0.6f;
    public float flameHeight = 1f;

    [Header("Aim")]
    [Tooltip("The flame points at the mouse pointer on the ground; the character still faces where it walks. Off: the flame goes the way the character faces.")]
    public bool aimWithMouse = true;
    [Tooltip("Turned to point at the mouse (e.g. FlamePivot, which holds the gun out from the character). Its blue (Z) arrow is the aim.")]
    public Transform aimPivot;
    [Tooltip("How fast the aim swings round to the pointer, in degrees per second.")]
    public float aimTurnSpeed = 900f;

    [Header("Looks (optional)")]
    [Tooltip("The flame: a looping effect pointing along its Z, built to be vfxLength long and vfxWidth wide. It is stretched to the real flame.")]
    public GameObject flameVfxPrefab;
    [Tooltip("High-Pressure Butane's straight jet. Empty: the flame above.")]
    public GameObject jetVfxPrefab;
    public float vfxLength = 5f;
    public float vfxWidth = 3f;
    [Tooltip("Kept on an enemy while it burns (Sticky Fuel).")]
    public GameObject burnVfxPrefab;
    [Tooltip("Kept on a burning enemy once Overheat Detonation is on (e.g. with bubbles rising off it). Empty: the burn effect above.")]
    public GameObject overheatVfxPrefab;
    [Tooltip("Accelerant Lv 5: the flame's colour is multiplied by this once its damage has climbed all the way (deeper, redder fire), easing in as it climbs.")]
    public Color rampTint = new Color(0.95f, 0.42f, 0.28f);
    [Tooltip("Overheat Detonation's blast, built for vfxBlastRadius.")]
    public GameObject blastVfxPrefab;
    public float vfxBlastRadius = 2.5f;

    [Header("Skills (set by the skill cards)")]
    // Added up, not multiplied (two +30% picks make +60%).
    public float damageMultiplier = 1f;
    public float durationMultiplier = 1f;
    public float lengthMultiplier = 1f;
    public float widthMultiplier = 1f;
    // Multiplied: every Accelerant pick cuts what is left by 20%, so it
    // never reaches zero.
    public float cooldownMultiplier = 1f;
    // Sticky Fuel: enemies hit burn for burnSeconds, taking this share of a
    // tick's damage every second (0 = off).
    public float burnFraction;
    public float burnSeconds = 3f;

    [Header("Lv 5 (set by the skill cards)")]
    // Accelerant Lv 5: damage climbs while a spray lasts, to +rampBonus
    // after rampSeconds.
    public float rampBonus;
    public float rampSeconds = 3f;
    // Don't Play with Fire!: two small flames, sideFlameShare as long and
    // as wide as the main one, sideFlameAngle degrees to either side.
    public bool sideFlames;
    public float sideFlameShare = 0.33f;
    public float sideFlameAngle = 45f;
    // High-Pressure Butane: the straight jet look.
    public bool jet;
    // Overheat Detonation: an enemy the fire kills (flame or burn) blows up,
    // dealing blastFraction of a tick's damage to the others within
    // blastRadius (0 = off). Blast kills don't blow up in turn.
    public float blastFraction;
    public float blastRadius = 2.5f;

    private float cooldown;
    private float sprayLeft;
    private float sprayTime;
    private float tickTimer;
    private Transform aim;
    private readonly List<GameObject> flameFx = new List<GameObject>();
    private bool fxUsesJet;
    private PlayerMove move;
    private Vector3 aimDirection = Vector3.forward;

    public bool Spraying => sprayLeft > 0f;
    public float Length => length * lengthMultiplier * PlayerStats.AreaOf(this);
    public float Width => width * widthMultiplier * PlayerStats.AreaOf(this);
    public float Duration => sprayDuration * durationMultiplier;
    public float Cooldown => sprayInterval * cooldownMultiplier * PlayerStats.CooldownOf(this);

    /// A tick's damage now: the skills' bonus, plus Accelerant Lv 5's
    /// climb while spraying.
    public float TickDamage
    {
        get
        {
            return tickDamage * (damageMultiplier + rampBonus * RampFraction);
        }
    }

    /// How far Accelerant Lv 5's climb has got this spray (0 - 1).
    public float RampFraction => rampBonus > 0f && rampSeconds > 0f ? Mathf.Clamp01(sprayTime / rampSeconds) : 0f;

    /// The way the flame points, along the ground: toward the mouse (the aim
    /// pivot's way, or the aim kept here without one), or the way the
    /// character faces.
    public Vector3 Facing
    {
        get
        {
            if (aimWithMouse)
            {
                if (aimPivot == null) return aimDirection;
                Vector3 a = aimPivot.forward;
                a.y = 0f;
                return a.sqrMagnitude > 0.0001f ? a.normalized : aimDirection;
            }
            if (move == null) move = GetComponent<PlayerMove>();
            Transform faced = move != null && move.model != null ? move.model : transform;
            Vector3 f = faced.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }
    }

    /// Where the flame starts.
    public Vector3 Nozzle
    {
        get
        {
            if (nozzle != null) return nozzle.position;
            Vector3 p = transform.position + Facing * nozzleOffset;
            p.y = PlayerMove.FeetY(transform) + flameHeight;
            return p;
        }
    }

    private void OnDisable()
    {
        sprayLeft = 0f;
        ShowFlames(false);
    }

    private void OnDestroy()
    {
        if (aim != null) Destroy(aim.gameObject);
    }

    private void Update()
    {
        AimAtMouse();

        if (!Spraying)
        {
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            StartSpray();
            Burn(); // the first tick lands straight away
            tickTimer = tickInterval;
            return;
        }

        // A spray of Duration seconds lands Duration / tickInterval ticks
        // (4 s: 8), the first at its start; it ends before a tick that would
        // fall right on its last moment.
        sprayLeft -= Time.deltaTime;
        if (sprayLeft <= 0.001f) { EndSpray(); return; }

        sprayTime += Time.deltaTime;
        if (rampBonus > 0f) TintFlames(Color.Lerp(Color.white, rampTint, RampFraction));
        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer += tickInterval;
            Burn();
        }
    }

    private void LateUpdate()
    {
        if (aim == null) return;
        aim.SetPositionAndRotation(Nozzle, Quaternion.LookRotation(Facing, Vector3.up));
    }

    /// Swings the aim (and the pivot holding the gun) toward the spot on the
    /// ground under the mouse pointer, at aimTurnSpeed.
    private void AimAtMouse()
    {
        if (!aimWithMouse) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3? spot = PlayerMove.MouseOnGround(cam, PlayerMove.FeetY(transform));
        if (spot == null) return;

        Vector3 want = spot.Value - transform.position;
        want.y = 0f;
        if (want.sqrMagnitude < 0.01f) return; // pointer right on the player
        Quaternion target = Quaternion.LookRotation(want.normalized, Vector3.up);

        Quaternion from = aimPivot != null ? aimPivot.rotation : Quaternion.LookRotation(aimDirection, Vector3.up);
        Quaternion now = Quaternion.RotateTowards(from, target, aimTurnSpeed * Time.deltaTime);
        if (aimPivot != null) aimPivot.rotation = now;
        aimDirection = now * Vector3.forward;
        aimDirection.y = 0f;
        aimDirection.Normalize();
    }

    private void StartSpray()
    {
        sprayLeft = Duration;
        // One burst of sound per spray: it plays to its own end, however long the flame lasts.
        AudioManager.Play("Flame", 0.7f, 0.03f);
        sprayTime = 0f;
        ShowFlames(true);
    }

    private void EndSpray()
    {
        sprayLeft = 0f;
        cooldown = PlayerStats.NextCooldown(this, Cooldown);
        ShowFlames(false);
    }

    /// One tick: every enemy in the main flame or a side flame is hit once.
    private void Burn()
    {
        Vector3 from = Nozzle;
        Vector3 dir = Facing;
        float damage = TickDamage;
        Vector3 ahead = from - transform.position;
        ahead.y = 0f;
        float back = Mathf.Max(0f, Vector3.Dot(ahead, dir)); // nozzle to player

        var hit = new List<EnemyChase>();
        foreach (var e in EnemyChase.Tagged())
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            if (InAnyFlame(from, dir, e.transform.position, chase.bodyRadius, back)) hit.Add(chase);
        }

        foreach (var chase in hit)
        {
            if (chase == null || chase.IsDead) continue;
            GameObject enemy = chase.gameObject;
            Vector3 at = enemy.transform.position;
            chase.TakeDamage(damage, false);
            if (chase.IsDead) { Detonate(at); continue; }
            if (burnFraction > 0f)
            {
                bool overheat = blastFraction > 0f;
                GameObject look = overheat && overheatVfxPrefab != null ? overheatVfxPrefab : burnVfxPrefab;
                Burning.Apply(enemy, damage * burnFraction, burnSeconds, look, overheat ? (System.Action<Vector3>)Detonate : null);
            }
        }
    }

    /// In the main flame (reaching 'back' metres behind the nozzle too), or
    /// (Don't Play with Fire!) one of the side ones.
    public bool InAnyFlame(Vector3 from, Vector3 dir, Vector3 point, float radius, float back = 0f)
    {
        float len = Length, wid = Width;
        if (InFlame(from, dir, len, startWidth, wid, point, radius, back)) return true;
        if (!sideFlames) return false;
        float sideLen = len * sideFlameShare, sideWid = wid * sideFlameShare, sideStart = startWidth * sideFlameShare;
        return InFlame(from, Quaternion.AngleAxis(sideFlameAngle, Vector3.up) * dir, sideLen, sideStart, sideWid, point, radius)
            || InFlame(from, Quaternion.AngleAxis(-sideFlameAngle, Vector3.up) * dir, sideLen, sideStart, sideWid, point, radius);
    }

    /// A wedge on the ground from 'from' along 'dir': 'startWide' wide at
    /// the start, 'endWide' wide 'len' metres out, plus a strip 'startWide'
    /// wide reaching 'back' metres behind the start. Height is ignored.
    public static bool InFlame(Vector3 from, Vector3 dir, float len, float startWide, float endWide, Vector3 point, float radius, float back = 0f)
    {
        Vector3 d = point - from;
        d.y = 0f;
        dir.y = 0f;
        dir.Normalize();
        float along = Vector3.Dot(d, dir);
        if (along < -back - radius || along > len + radius) return false;
        float side = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, dir)));
        float halfWide = Mathf.Lerp(startWide, endWide, Mathf.Clamp01(along / Mathf.Max(0.0001f, len))) * 0.5f;
        return side <= halfWide + radius;
    }

    /// Overheat Detonation: an enemy the fire killed blows up.
    private void Detonate(Vector3 at)
    {
        if (blastFraction <= 0f) return;

        float r = blastRadius * PlayerStats.AreaOf(this);
        GameObject fx = VfxSpawner.Spawn(blastVfxPrefab, at + Vector3.up * 0.5f, Quaternion.identity);
        if (fx != null && vfxBlastRadius > 0f) fx.transform.localScale *= r / vfxBlastRadius;

        float damage = TickDamage * blastFraction;
        foreach (var e in EnemyChase.Tagged())
        {
            Vector3 offset = e.transform.position - at;
            offset.y = 0f;
            if (offset.magnitude > r) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase != null && !chase.IsDead) chase.TakeDamage(damage, false);
        }
    }

    /// Starts or stops the flame effects (the main one and, with Don't Play
    /// with Fire!, the side ones), letting the fire already out finish.
    private void ShowFlames(bool on)
    {
        GameObject prefab = jet && jetVfxPrefab != null ? jetVfxPrefab : flameVfxPrefab;
        if (prefab == null) return;

        if (on)
        {
            // The flame changed (jet, side flames) since the effects were made.
            int wanted = sideFlames ? 3 : 1;
            if (flameFx.Count != wanted || fxUsesJet != (prefab == jetVfxPrefab)) ClearFlames();
            if (aim == null)
            {
                // Not under the player, so the player's own scale doesn't
                // change the flame's size; LateUpdate keeps it at the nozzle.
                aim = new GameObject("FlameAim").transform;
                aim.SetPositionAndRotation(Nozzle, Quaternion.LookRotation(Facing, Vector3.up));
            }
            if (flameFx.Count == 0)
            {
                fxUsesJet = prefab == jetVfxPrefab;
                flameFx.Add(MakeFlame(prefab, 0f, 1f));
                if (sideFlames)
                {
                    flameFx.Add(MakeFlame(prefab, sideFlameAngle, sideFlameShare));
                    flameFx.Add(MakeFlame(prefab, -sideFlameAngle, sideFlameShare));
                }
            }
            FitFlames();
            TintFlames(Color.white);
        }

        foreach (var fx in flameFx)
        {
            if (fx == null) continue;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                if (on) ps.Play(true);
                else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private GameObject MakeFlame(GameObject prefab, float angle, float share)
    {
        GameObject fx = Instantiate(prefab, aim);
        fx.transform.localPosition = Vector3.zero;
        fx.transform.localRotation = Quaternion.AngleAxis(angle, Vector3.up);
        flameShare[fx] = share;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            baseColor[ps] = ps.main.startColor.color;
        return fx;
    }

    private readonly Dictionary<ParticleSystem, Color> baseColor = new Dictionary<ParticleSystem, Color>();

    /// Every flame effect's particles from now on: their own colour times 'tint'.
    private void TintFlames(Color tint)
    {
        foreach (var pair in baseColor)
        {
            if (pair.Key == null) continue;
            var main = pair.Key.main;
            main.startColor = pair.Value * tint;
        }
    }

    private readonly Dictionary<GameObject, float> flameShare = new Dictionary<GameObject, float>();

    /// Stretches each flame effect to the flame's current size.
    private void FitFlames()
    {
        if (vfxLength <= 0f || vfxWidth <= 0f) return;
        foreach (var fx in flameFx)
        {
            if (fx == null) continue;
            float share = flameShare.TryGetValue(fx, out float s) ? s : 1f;
            float across = Width * share / vfxWidth;
            fx.transform.localScale = new Vector3(across, across, Length * share / vfxLength);
        }
    }

    private void ClearFlames()
    {
        foreach (var fx in flameFx)
            if (fx != null) Destroy(fx);
        flameFx.Clear();
        flameShare.Clear();
        baseColor.Clear();
    }
}
