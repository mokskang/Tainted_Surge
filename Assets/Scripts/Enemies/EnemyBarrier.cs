using System.Collections.Generic;
using UnityEngine;

/// Something no enemy may be inside, whatever way it moves: put this on it. Walkers already keep out of whatever
/// the NavMesh leaves out - but a flier goes straight at the player, and so does a walker that was stuck (through
/// walls, for a moment), and neither looks at colliders. Every enemy found inside the circle is put back on its
/// rim, a little to the side it was heading, so it goes round.
public class EnemyBarrier : MonoBehaviour
{
    [Tooltip("Metres from this object's position (seen from above). 0 = worked out from its colliders (the narrower of their two sides, halved: the circle that fits inside it, so nobody standing against it is out of the enemies' reach).")]
    public float radius;
    [Tooltip("Added to the radius: how far from it enemies keep.")]
    public float margin = 0f;

    public static readonly List<EnemyBarrier> All = new List<EnemyBarrier>();

    private float reach;

    private void OnEnable()
    {
        reach = radius;
        if (reach <= 0f)
        {
            bool any = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (Collider c in GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!any) bounds = c.bounds; else bounds.Encapsulate(c.bounds);
                any = true;
            }
            if (!any)
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                {
                    if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                    any = true;
                }
            centre = bounds.center;
            reach = Mathf.Min(bounds.extents.x, bounds.extents.z);
        }
        else centre = transform.position;
        reach += margin;
        All.Add(this);
    }

    private Vector3 centre;

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// 'spot' moved out of every barrier it is inside (its height untouched). 'heading' is where it wants to go.
    public static Vector3 KeepOut(Vector3 spot, Vector3 heading)
    {
        for (int i = 0; i < All.Count; i++)
        {
            EnemyBarrier b = All[i];
            if (b == null) continue;
            float dx = spot.x - b.centre.x, dz = spot.z - b.centre.z;
            float far = Mathf.Sqrt(dx * dx + dz * dz);
            if (far >= b.reach) continue;

            Vector3 outward = far > 0.001f ? new Vector3(dx / far, 0f, dz / far) : Vector3.right;
            // What it lost by being pushed back goes sideways, toward where it was heading: it slides round the rim.
            Vector3 side = new Vector3(-outward.z, 0f, outward.x);
            Vector3 to = heading - spot;
            if (side.x * to.x + side.z * to.z < 0f) side = -side;
            Vector3 at = outward * b.reach + side * (b.reach - far);
            at = at.normalized * b.reach;
            spot.x = b.centre.x + at.x;
            spot.z = b.centre.z + at.z;
        }
        return spot;
    }
}
