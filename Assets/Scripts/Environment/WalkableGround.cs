using UnityEngine;
using UnityEngine.AI;

/// Where something for the player to pick up may be put: on ground the player can walk to - not in a river, not off
/// the walkable ground (the NavMesh), not on a patch of it that nothing leads to.
public static class WalkableGround
{
    private const float Search = 3f;       // how far up or down the walkable ground may be from the spot asked about
    private const float Off = 0.4f;        // how far sideways from it the spot may be and still count as on it
    private static NavMeshPath path;

    /// Can someone standing at 'from' (the player) walk to 'spot' and stand there, 'room' metres clear of the
    /// walkable ground's edge? Where the level has no walkable ground baked, only rivers are ruled out.
    public static bool Reachable(Vector3 spot, Vector3 from, float room = 0.5f)
    {
        if (RiverBarrier.Inside(spot.x, spot.z)) return false;
        if (!NavMesh.SamplePosition(from, out NavMeshHit start, 6f, NavMesh.AllAreas)) return true;   // (nothing to ask)

        if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, Search, NavMesh.AllAreas)) return false;
        Vector3 aside = hit.position - spot;
        aside.y = 0f;
        if (aside.sqrMagnitude > Off * Off) return false;
        if (room > 0f && NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < room) return false;

        if (path == null) path = new NavMeshPath();
        return NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    /// 'spot' if the player (at 'from') can walk to it; otherwise the nearest ground they can walk to, looking as
    /// far as 'reach' metres round it; failing that, where the player stands. The height asked for is kept.
    public static Vector3 Nearest(Vector3 spot, Vector3 from, float reach = 12f)
    {
        if (Reachable(spot, from, 0f)) return spot;
        for (float r = 2f; r <= reach; r += 2f)
        {
            if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, r, NavMesh.AllAreas)) continue;
            // (a little further in than the very edge of it)
            Vector3 inward = hit.position - spot;
            inward.y = 0f;
            var near = new Vector3(hit.position.x, spot.y, hit.position.z);
            if (inward.sqrMagnitude > 0.0001f) near += inward.normalized * 0.6f;
            if (Reachable(near, from, 0f)) return near;
            near = new Vector3(hit.position.x, spot.y, hit.position.z);
            if (Reachable(near, from, 0f)) return near;
        }
        return new Vector3(from.x, spot.y, from.z);
    }
}
