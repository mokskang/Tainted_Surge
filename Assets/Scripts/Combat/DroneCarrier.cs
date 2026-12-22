using System.Collections.Generic;
using UnityEngine;

/// The big Guardian Drone that floats beside the player, turns its hatch
/// toward the nearest enemy and opens it to let each small drone out.
/// PlayerDrones builds it from carrierPrefab and opens the hatch before
/// every launch.
///
/// The model's parts are found by name, and their pivots don't need setting
/// in Blender: the hatch gets a hinge on the chosen edge, worked out from
/// its bounds, and each rotor spins round its own middle.
public class DroneCarrier : MonoBehaviour
{
    public enum HingeEdge { Top, Bottom, SideA, SideB }

    [HideInInspector] public Transform player;

    [Header("Floating")]
    [Tooltip("Where it floats, from the player (world space, metres).")]
    public Vector3 hoverOffset = new Vector3(1.5f, 2.5f, -0.5f);
    public float followSharpness = 5f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 2f;
    [Tooltip("How fast it turns its hatch toward the nearest enemy, in degrees a second.")]
    public float turnSpeed = 240f;

    [Header("Hatch")]
    public string doorName = "Door";
    [Tooltip("Which edge of the hatch the hinge is on. Bottom drops it down like a ramp, Top lifts it like a garage door, SideA / SideB swing it like a normal door.")]
    public HingeEdge hinge = HingeEdge.Bottom;
    public float doorOpenAngle = 100f;
    [Tooltip("Degrees a second the hatch opens and closes.")]
    public float doorSpeed = 500f;
    [Tooltip("Seconds it stays open after the last drone goes out.")]
    public float stayOpenFor = 0.5f;

    [Header("Rotors")]
    [Tooltip("Every part whose name contains this spins.")]
    public string rotorKeyword = "Motor";
    public float rotorSpeed = 1080f;

    private Transform doorPivot;
    private Vector3 doorAxis;
    private float doorSign = 1f;
    private float doorAngle;
    private float openTimer;
    private Vector3 outward = Vector3.forward; // the way the hatch faces, in the carrier's own space
    private Vector3 launchLocal;
    private readonly List<Transform> rotors = new List<Transform>();
    private float rotorSpin;
    private float bobTime;
    private bool built;

    /// Open enough for a drone to come out (always true without a hatch).
    public bool DoorOpen => doorPivot == null || doorAngle >= doorOpenAngle * 0.8f;
    /// Where drones come out: just outside the hatch.
    public Vector3 LaunchPoint => transform.TransformPoint(launchLocal);

    /// Finds the hatch and rotors and puts each on its own pivot. Call once,
    /// right after spawning (it straightens the carrier first).
    public void Build()
    {
        if (built) return;
        built = true;
        transform.rotation = Quaternion.identity;

        Vector3 bodyCenter = transform.InverseTransformPoint(WorldCenter(transform));

        Transform door = FindPart(transform, doorName);
        if (door != null)
        {
            Bounds b = LocalBounds(door);
            Hinge(b.center, b.extents, bodyCenter, hinge, doorOpenAngle,
                  out Vector3 point, out doorAxis, out float signed, out outward);
            doorSign = signed >= 0f ? 1f : -1f;
            launchLocal = b.center + outward * 0.4f;
            doorPivot = MakePivot(door, point, "Hinge");
        }
        else
        {
            launchLocal = bodyCenter;
        }

        foreach (var part in GetComponentsInChildren<Transform>())
        {
            if (part == transform || string.IsNullOrEmpty(rotorKeyword)) continue;
            if (part.gameObject.name.ToLower().Contains(rotorKeyword.ToLower()))
                rotors.Add(MakePivot(part, LocalBounds(part).center, "Spin"));
        }
    }

    /// Opens the hatch (or keeps it open a little longer).
    public void OpenDoor()
    {
        openTimer = stayOpenFor;
    }

    private void Update()
    {
        if (!built) Build();
        float dt = Time.deltaTime;

        if (player != null)
        {
            bobTime += dt;
            Vector3 target = player.position + hoverOffset + Vector3.up * (Mathf.Sin(bobTime * bobSpeed) * bobAmount);
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followSharpness * dt));
        }

        Transform enemy = NearestEnemy();
        if (enemy != null)
        {
            Vector3 dir = enemy.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                // Turn so the hatch (not the model's own front) faces it.
                Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up) *
                                  Quaternion.Inverse(Quaternion.LookRotation(outward, Vector3.up));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
            }
        }

        openTimer -= dt;
        if (doorPivot != null)
        {
            doorAngle = Mathf.MoveTowards(doorAngle, openTimer > 0f ? doorOpenAngle : 0f, doorSpeed * dt);
            doorPivot.localRotation = Quaternion.AngleAxis(doorAngle * doorSign, doorAxis);
        }

        rotorSpin += rotorSpeed * dt;
        foreach (var r in rotors)
            if (r != null) r.localRotation = Quaternion.AngleAxis(rotorSpin, Vector3.up);
    }

    /// Where a hatch's hinge goes, all in the carrier's own space. The hatch
    /// is taken to face away from the body's middle along the ground; the
    /// hinge sits on the chosen edge, and 'signedAngle' is doorOpenAngle with
    /// the sign that swings the far edge outward rather than into the body.
    public static void Hinge(Vector3 doorCenter, Vector3 doorExtents, Vector3 bodyCenter, HingeEdge edge, float angle,
                             out Vector3 point, out Vector3 axis, out float signedAngle, out Vector3 outward)
    {
        outward = doorCenter - bodyCenter;
        outward.y = 0f;
        outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector3.forward;

        Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
        float halfHeight = doorExtents.y;
        float halfWidth = Mathf.Abs(side.x) * doorExtents.x + Mathf.Abs(side.z) * doorExtents.z;

        Vector3 far;
        switch (edge)
        {
            case HingeEdge.Bottom:
                point = doorCenter - Vector3.up * halfHeight; far = doorCenter + Vector3.up * halfHeight; axis = side; break;
            case HingeEdge.SideA:
                point = doorCenter + side * halfWidth; far = doorCenter - side * halfWidth; axis = Vector3.up; break;
            case HingeEdge.SideB:
                point = doorCenter - side * halfWidth; far = doorCenter + side * halfWidth; axis = Vector3.up; break;
            default:
                point = doorCenter + Vector3.up * halfHeight; far = doorCenter - Vector3.up * halfHeight; axis = side; break;
        }

        Vector3 arm = far - point;
        Vector3 moved = Quaternion.AngleAxis(angle, axis) * arm - arm;
        signedAngle = Vector3.Dot(moved, outward) >= 0f ? angle : -angle;
    }

    /// Puts 'part' under a new pivot at 'localPoint' (carrier space), keeping
    /// where it is in the world, so turning the pivot turns it round there.
    private Transform MakePivot(Transform part, Vector3 localPoint, string suffix)
    {
        var pivot = new GameObject(part.gameObject.name + suffix).transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = localPoint;
        pivot.localRotation = Quaternion.identity;
        part.SetParent(pivot, true);
        return pivot;
    }

    /// The part's renderer bounds in the carrier's own space (the carrier
    /// is unrotated while this runs, so world bounds line up with it).
    private Bounds LocalBounds(Transform part)
    {
        var rend = part.GetComponentInChildren<Renderer>();
        if (rend == null) return new Bounds { min = part.localPosition, max = part.localPosition };
        Bounds w = rend.bounds;
        return new Bounds { min = transform.InverseTransformPoint(w.min), max = transform.InverseTransformPoint(w.max) };
    }

    private static Vector3 WorldCenter(Transform root)
    {
        var rends = root.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return root.position;
        Vector3 min = rends[0].bounds.min, max = rends[0].bounds.max;
        foreach (var r in rends)
        {
            min = Vector3.Min(min, r.bounds.min);
            max = Vector3.Max(max, r.bounds.max);
        }
        return (min + max) * 0.5f;
    }

    private static Transform FindPart(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.gameObject.name == name) return t;
        return null;
    }

    private Transform NearestEnemy()
    {
        Transform nearest = null;
        float best = float.MaxValue;
        foreach (var e in EnemyChase.Tagged())
        {
            float d = (e.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = e.transform; }
        }
        return nearest;
    }
}
