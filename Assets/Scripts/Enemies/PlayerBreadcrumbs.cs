using UnityEngine;
using UnityEngine.AI;

/// The trail the player leaves on the walkable ground: a crumb every few metres, the last few kept. Walkers chase
/// by it (EnemyChase.FindRoute) before they ask the NavMesh for a route:
///
///   1. the player in plain sight (a straight line over the walkable ground, nothing in the way): straight at them;
///   2. the player out of sight but a crumb in sight: to the newest such crumb, then along the trail from it;
///   3. neither: a route worked out on the NavMesh (the costly one - A* over the whole map).
///
/// A line of sight is one NavMesh.Raycast, far cheaper than a route, and the enemies close behind the player - the
/// ones that plan most often - are the ones that nearly always have one of the first two.
///
/// Every piece of the trail can be walked in a straight line: a crumb that cannot be reached that way from the one
/// before it (the player cut a corner closer than a walker can, or was moved) starts the trail again.
public static class PlayerBreadcrumbs
{
    /// Off: walkers find their way by the NavMesh alone (as before there was a trail).
    public static bool On = true;

    private const float Spacing = 2.5f;      // metres the player walks between crumbs
    private const int Kept = 12;             // crumbs remembered (the last 30 m walked)
    private const float TrailRange = 30f;    // only enemies this close to the player look for a crumb
    private const float SameLevel = 2f;      // metres of height between two points that can still be "in sight" (under a bridge and on it are not)
    private const float OnGround = 1.5f;     // how far off the walkable ground the player may be and still leave a crumb

    private static readonly Vector3[] crumbs = new Vector3[Kept];
    private static int newest = -1, held;    // (a ring: newest is the last one written)
    private static Transform leaver;
    private static int frame = -1;

    /// How many crumbs lie on the ground now.
    public static int Count { get { return held; } }

    /// The crumb 'back' places before the newest (0 = the newest).
    public static Vector3 At(int back)
    {
        return crumbs[((newest - back) % Kept + Kept) % Kept];
    }

    /// Called by every walker, every frame: the first call of a frame drops a crumb if the player has gone far
    /// enough from the last one.
    public static void Follow(Transform player, float feetY)
    {
        if (frame == Time.frameCount || player == null) return;
        frame = Time.frameCount;
        if (player != leaver) { leaver = player; held = 0; newest = -1; }   // (a new level's player: a new trail)

        Vector3 feet = player.position;
        feet.y = feetY;
        if (held > 0)
        {
            Vector3 last = At(0);
            float gone = new Vector2(feet.x - last.x, feet.z - last.z).magnitude;
            if (gone < Spacing) { Draw(); return; }
        }
        if (!NavMesh.SamplePosition(feet, out NavMeshHit hit, OnGround, NavMesh.AllAreas)) { Draw(); return; }   // (in the air, off the ground: no crumb)

        // The trail goes on only if this crumb can be walked to, straight, from the last one.
        if (held > 0 && !Sees(At(0), hit.position)) held = 0;
        newest = (newest + 1) % Kept;
        crumbs[newest] = hit.position;
        if (held < Kept) held++;
        Draw();
    }

    /// The way from 'from' to the player at 'to' without asking for a route, written into 'corners' (corner 0 is
    /// 'from', the last is 'to'): straight there, or by the trail. False: there is none (ask the NavMesh).
    /// Both points are on the walkable ground.
    public static bool Route(Vector3 from, Vector3 to, Vector3[] corners, out int count)
    {
        count = 0;
        if (!On || corners == null || corners.Length < Kept + 2) return false;

        if (Sees(from, to))
        {
            corners[0] = from;
            corners[1] = to;
            count = 2;
            return true;
        }

        if (new Vector2(to.x - from.x, to.z - from.z).sqrMagnitude > TrailRange * TrailRange) return false;
        for (int back = 0; back < held; back++)
        {
            if (!Sees(from, At(back))) continue;
            // The newest crumb in sight: to it, on along the trail, and to the player from its end.
            int n = 0;
            corners[n++] = from;
            for (int b = back; b >= 0; b--) corners[n++] = At(b);
            corners[n++] = to;
            count = n;
            return true;
        }
        return false;
    }

    /// 'b' can be walked to from 'a' in a straight line: on the same level, and no edge of the walkable ground
    /// (a wall, a fence, a river bank) between them.
    private static bool Sees(Vector3 a, Vector3 b)
    {
        if (Mathf.Abs(a.y - b.y) > SameLevel) return false;
        return !NavMesh.Raycast(a, b, out NavMeshHit _, NavMesh.AllAreas);
    }

    /// In the editor's Scene view (and the Game view with Gizmos on): the trail as a yellow line.
    private static void Draw()
    {
#if UNITY_EDITOR
        Vector3 up = Vector3.up * 0.3f;
        for (int back = 0; back < held; back++)
        {
            Vector3 c = At(back) + up;
            Debug.DrawLine(c - Vector3.right * 0.25f, c + Vector3.right * 0.25f, Color.yellow);
            Debug.DrawLine(c - Vector3.forward * 0.25f, c + Vector3.forward * 0.25f, Color.yellow);
            if (back + 1 < held) Debug.DrawLine(c, At(back + 1) + up, Color.yellow);
        }
#endif
    }
}
