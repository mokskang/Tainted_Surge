using UnityEngine;

/// Keeps the camera at a fixed spot behind and above the player, always
/// looking at them, and lets the player turn the view around them with Q
/// and E (hold the key to keep turning).
///
/// Where the camera sits is set by 'offset' alone, so moving the player or
/// the camera around in the scene never knocks it off. Turning swings the
/// camera around the player, so the player stays in the middle of the
/// screen. PlayerMove reads the camera's direction, so W always walks up
/// the screen however far the view has been turned.
public class CameraFollow : MonoBehaviour
{
    public Transform target;

    [Tooltip("Where the camera sits relative to the player before any turning: Y = how high, Z = how far behind (negative). Equal Y and Z give a 45-degree view.")]
    public Vector3 offset = new Vector3(0f, 15f, -15f);

    [Header("Turning the view")]
    public KeyCode turnLeftKey = KeyCode.Q;
    public KeyCode turnRightKey = KeyCode.E;

    [Tooltip("Degrees per second while the key is held.")]
    public float turnSpeed = 90f;

    [Tooltip("How quickly the view catches up with the key: higher is snappier, 0 turns instantly.")]
    public float turnSmoothing = 10f;

    // A shake on top of everything (see Shake).
    private static float shakeStrength, shakeSeconds, shakeLeft;

    /// Shakes the view: up to 'strength' metres off, dying away over
    /// 'seconds'. A stronger shake replaces a weaker one. Runs on unscaled
    /// time, so it also shakes while the game is frozen.
    public static void Shake(float strength, float seconds)
    {
        float now = shakeSeconds > 0f ? shakeStrength * (shakeLeft / shakeSeconds) : 0f;
        if (strength < now) return;
        shakeStrength = strength;
        shakeSeconds = shakeLeft = Mathf.Max(0.01f, seconds);
    }

    // A cutscene's hold on the view (see FocusOn).
    private static Transform focus;
    private static Vector3 focusPoint;
    private static float focusZoom = 1f, focusGoal, focusWeight;

    /// The view leaves the player for 'what' and moves in on it ('zoom'
    /// below 1 = closer), gliding over in about half a second; Release sends
    /// it back. Runs on unscaled time, so it works while the game is frozen.
    public static void FocusOn(Transform what, float zoom)
    {
        focus = what;
        if (what != null) focusPoint = what.position;
        focusZoom = zoom;
        focusGoal = 1f;
    }

    public static void Release()
    {
        focus = null;
        focusGoal = 0f;
    }

    // A close-up (see CloseUp).
    private static Transform close;
    private static Vector3 closePoint, closeOffset, closeLook;
    private static float closeGoal, closeWeight, closeSeconds = 0.35f;

    /// The view comes right in on 'what' from 'from' (where the camera stands, measured from it - whichever way
    /// the view is turned), gliding there in 'seconds'; EndCloseUp sends it back. Runs on unscaled time.
    /// 'look': the view is aimed this far off 'what' (not straight at it).
    public static void CloseUp(Transform what, Vector3 from, float seconds = 0.35f, Vector3 look = default(Vector3))
    {
        closeLook = look;
        close = what;
        if (what != null) closePoint = what.position;
        closeOffset = from;
        closeSeconds = Mathf.Max(0.05f, seconds);
        closeGoal = 1f;
    }

    public static void EndCloseUp()
    {
        close = null;
        closeGoal = 0f;
    }

    private float yaw;                // how far the view is turned right now (degrees)
    private float targetYaw;          // how far the keys have asked it to turn

    // LateUpdate runs after Update, so the camera reads the player's
    // position for this frame only after PlayerMove has already moved it.
    private void LateUpdate()
    {
        if (target == null) return;

        UpdateTurn();

        // Swing the offset around the vertical axis through the player,
        // then aim straight at the player.
        Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
        Vector3 centre = target.position;
        float zoom = 1f;
        if (focusGoal > 0f || focusWeight > 0f)
        {
            if (focus != null) focusPoint = focus.position;   // (a focus that is destroyed leaves its last spot)
            focusWeight = Mathf.MoveTowards(focusWeight, focusGoal, Time.unscaledDeltaTime / 0.55f);
            float k = focusWeight * focusWeight * (3f - 2f * focusWeight);
            centre = Vector3.Lerp(centre, focusPoint, k);
            zoom = Mathf.Lerp(1f, focusZoom, k);
        }
        Vector3 from = turn * offset * zoom;
        if (closeGoal > 0f || closeWeight > 0f)
        {
            if (close != null) closePoint = close.position;
            closeWeight = Mathf.MoveTowards(closeWeight, closeGoal, Time.unscaledDeltaTime / closeSeconds);
            float k = closeWeight * closeWeight * (3f - 2f * closeWeight);
            centre = Vector3.Lerp(centre, closePoint, k);
            from = Vector3.Slerp(from, closeOffset, k);
            transform.position = centre + from;
            transform.rotation = Quaternion.LookRotation(centre + closeLook * k - transform.position, Vector3.up);
        }
        else
        {
            transform.position = centre + from;
            transform.rotation = Quaternion.LookRotation(centre - transform.position, Vector3.up);
        }

        if (shakeLeft > 0f)
        {
            shakeLeft -= Time.unscaledDeltaTime;
            float amount = shakeStrength * Mathf.Clamp01(shakeLeft / shakeSeconds);
            // Sideways and up-down on the screen; the aim stays, so the whole picture jolts.
            transform.position += transform.right * Random.Range(-amount, amount) + transform.up * Random.Range(-amount, amount);
        }
    }

    private void UpdateTurn()
    {
        float input = 0f;
        if (Input.GetKey(turnRightKey)) input += 1f;
        if (Input.GetKey(turnLeftKey)) input -= 1f;

        // deltaTime is 0 while the game is frozen (level-up cards, the
        // result screen), so the view stays put then.
        float dt = Time.deltaTime;
        targetYaw += input * turnSpeed * dt;

        // Ease toward the target instead of jumping, so starting and
        // stopping a turn feels smooth.
        float catchUp = turnSmoothing > 0f ? 1f - Mathf.Exp(-turnSmoothing * dt) : 1f;
        yaw = Mathf.Lerp(yaw, targetYaw, catchUp);

        // A full circle changes nothing, so keep the numbers small.
        if (Mathf.Abs(targetYaw) > 360f)
        {
            float wrap = Mathf.Sign(targetYaw) * 360f;
            targetYaw -= wrap;
            yaw -= wrap;
        }
    }
}
