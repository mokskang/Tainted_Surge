using System.Collections.Generic;
using UnityEngine;

/// The talents' objects that come along behind the player: a short line of them on the player's own path,
/// each hopping as it goes (the anvil low and slow, the hat high and quick; the book hangs in the air instead).
///
/// They keep to one tidy file, evenly spaced, in the order the talents were chosen. From where each was laid
/// out in the scene only its height off the ground, its size and the way it is turned are kept.
///
/// The path the player walked is remembered as a row of points; each follower stands a set distance back along
/// it, so they go round corners the way the player did rather than cutting across. Standing still they keep
/// hopping, smaller. Made by TalentProps.Wear from the entries marked 'follows'.
public class TalentFollowers : MonoBehaviour
{
    [Tooltip("How far behind the player the first one is, and how far each is behind the one before, in metres.")]
    public float firstGap = 3f, gap = 2.5f;
    [Tooltip("Hops a second at hop speed 1.")]
    public float hopsPerSecond = 2.2f;
    [Tooltip("How quickly they close on their place in the line.")]
    public float catchUp = 9f;
    [Tooltip("How much of a hop is left when the player stands still (0 = none).")]
    [Range(0f, 1f)] public float restingHop = 0.35f;

    private class One
    {
        public TalentProps.Prop prop;
        public Transform root, bounce;
        public float phase, lively = 1f;
        public Quaternion way = Quaternion.identity;
    }

    private Transform player, body;
    private float size = 1f;
    private readonly List<One> line = new List<One>();
    private readonly List<Vector3> path = new List<Vector3>();   // oldest first; the last is where the player last was
    private const float Step = 0.2f;
    private const int Longest = 160;

    public static TalentFollowers Begin(Transform player, Transform body, List<TalentProps.Prop> props)
    {
        var f = new GameObject("TalentFollowers").AddComponent<TalentFollowers>();
        f.player = player;
        f.body = body != null ? body : player;
        f.size = player.lossyScale.x;
        for (int i = 0; i < props.Count; i++)
        {
            var one = new One { prop = props[i], phase = i * 0.37f };
            one.root = new GameObject("Follower - " + props[i].talent).transform;
            one.root.SetParent(f.transform, false);
            one.bounce = new GameObject("Bounce").transform;
            one.bounce.SetParent(one.root, false);
            GameObject model = Instantiate(props[i].model, one.bounce);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = props[i].rotation;
            model.transform.localScale = props[i].scale * f.size;
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            f.line.Add(one);
        }
        f.Restart();
        return f;
    }

    /// The line drawn up straight behind the player, as at the start (and after the player is moved far at once).
    private void Restart()
    {
        Vector3 back = -body.forward; back.y = 0f;
        back = back.sqrMagnitude > 0.001f ? back.normalized : Vector3.back;
        path.Clear();
        path.Add(player.position + back * (firstGap + gap * line.Count + 2f));
        path.Add(player.position);
        for (int i = 0; i < line.Count; i++)
        {
            line[i].root.position = Place(i);
            line[i].way = Quaternion.LookRotation(-back, Vector3.up);
        }
    }

    /// Where follower 'i' belongs: its distance back along the path (the player's own height there), then its own height.
    private Vector3 Place(int i)
    {
        float left = firstGap + gap * i;
        Vector3 from = player.position;
        for (int p = path.Count - 1; p >= 0; p--)
        {
            float d = Vector3.Distance(from, path[p]);
            if (d >= left && d > 0.0001f) { from = Vector3.Lerp(from, path[p], left / d); left = 0f; break; }
            left -= d;
            from = path[p];
        }
        return from + Vector3.up * (line[i].prop.position.y * size);
    }

    private void LateUpdate()
    {
        if (player == null) { Destroy(gameObject); return; }

        Vector3 last = path[path.Count - 1];
        float moved = Vector3.Distance(player.position, last);
        if (moved > 8f) Restart();   // (carried off somewhere else: no trail to follow)
        else if (moved >= Step)
        {
            path.Add(player.position);
            if (path.Count > Longest) path.RemoveAt(0);
        }

        float dt = Time.deltaTime;
        for (int i = 0; i < line.Count; i++)
        {
            One one = line[i];
            Vector3 want = Place(i);
            Vector3 to = want - one.root.position;
            bool going = to.magnitude > 0.12f;
            one.root.position = Vector3.Lerp(one.root.position, want, 1f - Mathf.Exp(-catchUp * dt));

            // It faces the way it is going; at rest, the player.
            Vector3 look = going ? to : player.position - one.root.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.0004f)
                one.way = Quaternion.Slerp(one.way, Quaternion.LookRotation(look.normalized, Vector3.up), 1f - Mathf.Exp(-8f * dt));
            one.root.rotation = one.way;

            one.lively = Mathf.MoveTowards(one.lively, going ? 1f : restingHop, 3f * dt);
            one.phase += hopsPerSecond * one.prop.hopSpeed * Mathf.Lerp(0.7f, 1f, one.lively) * dt;
            float t = one.phase - Mathf.Floor(one.phase);

            if (one.prop.floats)
            {
                // Hanging in the air: a slow rise and fall, and a slight roll.
                float wave = Mathf.Sin(one.phase * 0.5f * Mathf.PI);
                one.bounce.localPosition = Vector3.up * (wave * 0.22f);   // (about the height it was laid out at)
                one.bounce.localRotation = Quaternion.Euler(Mathf.Sin(one.phase * 0.37f * Mathf.PI) * 5f, 0f, wave * 6f);
                one.bounce.localScale = Vector3.one;
                continue;
            }

            // A hop: up and down in an arc, stretched in the air and squashed where it lands, leaning into it.
            float arc = 4f * t * (1f - t);
            float height = one.prop.hopHeight * one.lively;
            one.bounce.localPosition = Vector3.up * (arc * height);
            float stretch = Mathf.Lerp(0.84f, 1.08f, arc);
            stretch = Mathf.Lerp(1f, stretch, Mathf.Clamp01(one.lively + 0.3f));
            float wide = 1f / Mathf.Sqrt(stretch);
            one.bounce.localScale = new Vector3(wide, stretch, wide);
            float lean = (0.5f - t) * 2f * Mathf.Clamp(one.prop.hopHeight * 22f, 4f, 22f) * one.lively;
            one.bounce.localRotation = Quaternion.Euler(going ? lean : lean * 0.4f, 0f, 0f);
        }
    }
}
