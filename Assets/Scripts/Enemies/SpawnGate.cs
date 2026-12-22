using System.Collections.Generic;
using UnityEngine;

/// An opening enemies come out of (a cave mouth, a burrow, a crack in the
/// cliff). When a scene has any, regular enemies and elites no longer
/// appear in a ring round the player: each one comes out of a gate and
/// walks in from there. A scene without gates plays as before.
///
/// Which gate: one of the 'nearestChoices' closest to the player that is
/// still at least 'minPlayerDistance' away, picked at random - so enemies
/// arrive from the openings round wherever the player is, never from one
/// right beside them.
///
/// Not through gates: pollution bosses (they rise by the player, inside
/// their arena), Can Poppers (they dart across the map), enemies a
/// pollution source sends out, split copies and the altar ambush.
///
/// Set up: an empty object at the opening, on the ground, with this on it.
/// The blue line (seen when it is selected) shows which way they come out.
public class SpawnGate : MonoBehaviour
{
    [Tooltip("Enemies appear within this many metres of the gate (spread across the opening).")]
    public float spread = 2.5f;
    [Tooltip("Not used while the player is closer than this (nothing pops out in their face).")]
    public float minPlayerDistance = 14f;
    [Tooltip("Switch off to close this gate for now.")]
    public bool open = true;

    /// How many of the gates nearest to the player an enemy may come from.
    public static int nearestChoices = 3;

    public static readonly List<SpawnGate> All = new List<SpawnGate>();

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    /// A spot at a gate for the next enemy; false when the scene has no
    /// usable gate (the caller then spawns its usual way).
    public static bool TryPick(Vector3 player, out Vector3 spot)
    {
        spot = player;
        var usable = new List<SpawnGate>();
        foreach (SpawnGate gate in All)
            if (gate != null && gate.open) usable.Add(gate);
        if (usable.Count == 0) return false;

        usable.Sort((a, b) => Flat(a.transform.position - player).sqrMagnitude.CompareTo(Flat(b.transform.position - player).sqrMagnitude));

        // The nearest few that aren't on top of the player.
        var choices = new List<SpawnGate>();
        foreach (SpawnGate gate in usable)
        {
            if (Flat(gate.transform.position - player).magnitude < gate.minPlayerDistance) continue;
            choices.Add(gate);
            if (choices.Count >= Mathf.Max(1, nearestChoices)) break;
        }
        // The player is standing on every gate there is: the farthest one will do.
        if (choices.Count == 0) choices.Add(usable[usable.Count - 1]);

        SpawnGate pick = choices[Random.Range(0, choices.Count)];
        Vector2 off = Random.insideUnitCircle * Mathf.Max(0f, pick.spread);
        spot = pick.transform.position + new Vector3(off.x, 0f, off.y);
        return true;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private void OnDrawGizmos()
    {
        Gizmos.color = open ? new Color(1f, 0.4f, 0.2f, 0.9f) : new Color(0.5f, 0.5f, 0.5f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.2f, spread));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 4f);
        Gizmos.color = new Color(1f, 1f, 0.3f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, minPlayerDistance);
    }
}
