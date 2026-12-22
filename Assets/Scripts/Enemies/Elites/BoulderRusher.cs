using UnityEngine;

/// Boulder Rusher (Soil elite): walks up to the player like any enemy; once
/// within chargeRange it stops, swells up (the warning), then charges in a
/// straight line the way the player was, fast, for chargeDistance. After a
/// short rest it goes back to walking until the next charge is ready.
public class BoulderRusher : EliteMover
{
    public float chargeRange = 10f;
    [Tooltip("Seconds standing still and swelling up before the charge.")]
    public float windUpTime = 0.7f;
    [Tooltip("How much bigger it swells while winding up.")]
    public float windUpScale = 1.25f;
    [Tooltip("Charge speed, times its walking speed.")]
    public float chargeSpeedMult = 4.5f;
    public float chargeDistance = 14f;
    [Tooltip("Seconds standing still after a charge.")]
    public float restTime = 0.6f;
    [Tooltip("Seconds between the end of one charge and the next wind-up.")]
    public float cooldown = 2.5f;
    [Tooltip("Touching the player while charging hurts this many times as much.")]
    public float chargeDamageMult = 1.5f;

    [Header("Rolling (its Animator)")]
    [Tooltip("How fast the roll plays while charging, winding up and resting (1 = walking).")]
    public float chargeRollSpeed = 3.5f;
    public float windUpRollSpeed = 0.2f;
    public float restRollSpeed = 0.5f;

    private Animator roll;

    public enum State { Walking, WindingUp, Charging, Resting }
    public State Current { get; private set; } = State.Walking;

    private float timer;
    private float cooldownLeft;
    private float travelled;
    private Vector3 chargeDir;
    private Vector3 baseScale;
    private bool scaleKnown;
    private float baseDamage;

    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        if (!scaleKnown) { baseScale = transform.localScale; scaleKnown = true; roll = GetComponentInChildren<Animator>(); }
        float dt = Time.deltaTime;
        if (roll != null)
            roll.speed = Current == State.Charging ? chargeRollSpeed
                       : Current == State.WindingUp ? windUpRollSpeed
                       : Current == State.Resting ? restRollSpeed : 1f;

        switch (Current)
        {
            case State.Walking:
                cooldownLeft -= dt;
                if (cooldownLeft > 0f || distance > chargeRange) return false;
                Current = State.WindingUp;
                timer = 0f;
                return true;

            case State.WindingUp:
                timer += dt;
                self.TurnToward(toPlayer);
                float t = Mathf.Clamp01(timer / windUpTime);
                transform.localScale = baseScale * Mathf.Lerp(1f, windUpScale, 1f - (1f - t) * (1f - t));
                if (timer < windUpTime) return true;
                chargeDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
                chargeDir.y = 0f;
                travelled = 0f;
                baseDamage = self.contactDamage;
                self.contactDamage = baseDamage * chargeDamageMult;
                Current = State.Charging;
                return true;

            case State.Charging:
                Vector3 before = transform.position;
                self.Step(chargeDir, self.moveSpeed * chargeSpeedMult);
                Vector3 moved = transform.position - before;
                moved.y = 0f;
                travelled += moved.magnitude;
                if (travelled < chargeDistance && moved.sqrMagnitude > 0f) return true;
                self.contactDamage = baseDamage;
                Current = State.Resting;
                timer = 0f;
                return true;

            default: // Resting: shrinks back to its own size
                timer += dt;
                transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Mathf.Clamp01(timer / restTime));
                if (timer < restTime) return true;
                transform.localScale = baseScale;
                cooldownLeft = cooldown;
                Current = State.Walking;
                return false;
        }
    }
}
