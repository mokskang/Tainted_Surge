using System.Collections.Generic;
using UnityEngine;

/// What the player wears for each talent chosen: a cowboy hat, a windmill, an anvil on the weapon...
///
/// The list is on the prefab Resources/TalentProps. Each entry is one object for one talent: where it sits is
/// written as it was laid out around the player standing at rest (position and scale in the player's own
/// measure, with the player facing forward). When the talents are put on (Talents.Apply) the objects of the
/// chosen ones are made and hung on the body of the character played - or on the part named in 'attach'
/// (the gun's pivot, so the anvil turns with the aim) - and from then on they move and turn with it.
/// The entries marked 'follows' are not worn at all: they come along behind the player (TalentFollowers).
/// An entry with attach "Boomerang" is not worn: one is put on every sapling GAGA throws (PlayerBoomerang).
public class TalentProps : MonoBehaviour
{
    public const string OnBoomerang = "Boomerang";

    [System.Serializable]
    public class Prop
    {
        [Tooltip("The talent's name, as in Talents (English).")]
        public string talent;
        [Tooltip("The character it is for, as numbered in PlayerCharacter (0 Jiji, 1 MOMO, 2 GAGA); -1 = all of them.")]
        public int character = -1;
        [Tooltip("The part of the player it hangs on, by name (e.g. GunPivot). Empty = the character's body. Boomerang = on each sapling thrown.")]
        public string attach = "";
        [Tooltip("The name of the object this was laid out as in a scene. One still lying in a scene is taken away when the level starts.")]
        public string placedAs = "";
        public GameObject model;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public Vector3 scale = Vector3.one;

        [Header("Following")]
        [Tooltip("Not worn: it comes along behind the player, hopping (TalentFollowers). Position is then only its height off the ground, and attach is not used.")]
        public bool follows;
        [Tooltip("It does not hop: it hangs in the air and drifts up and down.")]
        public bool floats;
        [Tooltip("How high each hop goes, in metres.")]
        public float hopHeight = 0.45f;
        [Tooltip("How fast it hops (1 = as the others).")]
        public float hopSpeed = 1f;
    }

    public Prop[] props;

    private static TalentProps list;
    private static readonly List<GameObject> worn = new List<GameObject>();

    private static TalentProps List
    {
        get { if (list == null) list = Resources.Load<TalentProps>("TalentProps"); return list; }
    }

    private static bool Chosen(string talent)
    {
        foreach (Talents.Talent t in Talents.Chosen) if (t.name == talent) return true;
        return false;
    }

    /// The object a talent is shown by (its picture on the talents' screen): the entry for 'character', or for all.
    public static Prop Of(string talent, int character)
    {
        TalentProps all = List;
        if (all == null || all.props == null) return null;
        foreach (Prop p in all.props)
            if (p.model != null && p.talent == talent && (p.character < 0 || p.character == character)) return p;
        return null;
    }

    /// Takes away the objects still lying in the scene where they were laid out around the player.
    public static void ClearPlaced()
    {
        TalentProps all = List;
        if (all == null || all.props == null) return;
        foreach (Prop p in all.props)
        {
            if (string.IsNullOrEmpty(p.placedAs)) continue;
            GameObject placed = GameObject.Find(p.placedAs);
            if (placed != null && placed.transform.parent == null) Destroy(placed);
        }
    }

    /// Puts the chosen talents' objects on 'player' (and clears away the ones laid out in the scene).
    public static void Wear(GameObject player)
    {
        TalentProps all = List;
        if (all == null || all.props == null || player == null) return;

        ClearPlaced();
        foreach (GameObject old in worn) if (old != null) Destroy(old);
        worn.Clear();

        var who = player.GetComponentInChildren<PlayerCharacter>();
        if (who == null) who = player.GetComponentInParent<PlayerCharacter>();
        int character = who != null ? who.current : -1;
        Transform body = who != null && who.Current != null && who.Current.model != null ? who.Current.model : player.transform;

        // In the order the talents were chosen: the ones that follow line up behind the player in that order.
        var behind = new List<Prop>();
        foreach (Talents.Talent t in Talents.Chosen)
            foreach (Prop p in all.props)
            {
                if (p.model == null || p.talent != t.name) continue;
                if (p.character >= 0 && p.character != character) continue;
                if (p.follows) { behind.Add(p); break; }
                if (p.attach == OnBoomerang) continue;
                Transform on = string.IsNullOrEmpty(p.attach) ? body : Deep(player.transform, p.attach);
                if (on != null) worn.Add(Make(p, on));
            }
        if (behind.Count > 0) worn.Add(TalentFollowers.Begin(player.transform, body, behind).gameObject);
    }

    /// A sapling has been thrown: the objects that ride on it (the anvil) are put on 'sapling'.
    public static void Thrown(Transform sapling)
    {
        TalentProps all = List;
        if (all == null || all.props == null || sapling == null) return;
        foreach (Prop p in all.props)
            if (p.model != null && !p.follows && p.attach == OnBoomerang && Chosen(p.talent)) Make(p, sapling);
    }

    private const string Named = "Talent - ";

    /// Takes the talents' objects off a copy of the player's body (the loading screen's runner).
    public static void Strip(Transform copy)
    {
        var found = new List<GameObject>();
        foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
            if (t != copy && t.name.StartsWith(Named)) found.Add(t.gameObject);
        foreach (GameObject g in found) if (g != null) { g.SetActive(false); Destroy(g); }
    }

    private static GameObject Make(Prop p, Transform on)
    {
        GameObject made = Instantiate(p.model, on);
        made.name = Named + p.talent;
        made.transform.localPosition = p.position;
        made.transform.localRotation = p.rotation;
        made.transform.localScale = p.scale;
        foreach (Collider c in made.GetComponentsInChildren<Collider>()) Destroy(c);
        return made;
    }

    private static Transform Deep(Transform under, string name)
    {
        if (under.name == name) return under;
        foreach (Transform child in under)
        {
            Transform found = Deep(child, name);
            if (found != null) return found;
        }
        return null;
    }
}
