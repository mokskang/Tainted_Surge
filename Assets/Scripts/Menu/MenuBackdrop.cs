using System.Collections.Generic;
using UnityEngine;

/// The main menu's backdrop: a scene the menu's own camera looks at, in
/// place of a flat picture. The characters stand together on the left -
/// the playable ones side by side, breathing, their weapons floating at
/// their sides, and one more (Top Character) sitting on top of them -
/// with a crowd of monsters closing in from behind and, nearest the
/// camera on the right, a few seen from the back. The title and buttons
/// are drawn over it. It sits on the Main Page object, so it runs while
/// that page is up.
///
/// The set (ground, buildings, cars...) is ordinary scene objects under
/// CharacterStage/CitySet. The monsters are copies of the enemy prefabs
/// made when the menu starts, with everything that makes them enemies
/// taken off - only their looks and their idle animation are left.
/// Move Camera Point to reframe the shot.
public class MenuBackdrop : MonoBehaviour
{
    [Tooltip("The character page's CharacterSelect: it owns the stage and the playable characters.")]
    public CharacterSelect characters;
    [Tooltip("Where the menu's camera stands and looks from.")]
    public Transform cameraPoint;
    public float fieldOfView = 35f;
    [Tooltip("Things of the old flat menu that would cover the scene (the Background picture); they are switched off.")]
    public GameObject[] hide;

    [Header("The characters")]
    [Tooltip("Where the group stands, measured from the middle of the stage (left is -x, towards the camera -z).")]
    public Vector3 groupCentre = new Vector3(-5f, 0f, 0f);
    [Tooltip("Metres between the two at the bottom.")]
    public float spacing = 1.9f;
    [Tooltip("The character that sits on top of the others (its feet at its own origin).")]
    public Transform topCharacter;
    [Tooltip("How high above the ground it sits, and how far it bobs.")]
    public float topHeight = 1.45f;
    public float topBob = 0.05f;

    [Header("The monsters")]
    [Tooltip("The enemy prefabs to make the crowd from.")]
    public GameObject[] monsterPrefabs;
    [Tooltip("How many stand behind and round the characters, facing them.")]
    public int crowd = 26;
    [Tooltip("The ground they stand on: from (x, z) to (x, z), measured like Group Centre.")]
    public Vector2 crowdMin = new Vector2(-18f, 5f), crowdMax = new Vector2(24f, 24f);
    [Tooltip("How many stand nearest the camera, seen from the back.")]
    public int foreground = 7;
    public Vector2 foregroundMin = new Vector2(3f, -16f), foregroundMax = new Vector2(15f, -8.5f);
    [Tooltip("No monster stands nearer the characters than this, or nearer another monster than Monster Gap.")]
    public float clearRadius = 5.5f;
    public float monsterGap = 2.6f;
    [Tooltip("The same crowd every time for the same number.")]
    public int seed = 7;

    private Transform monsters;
    private Vector3 topRest, topScale;
    private bool topKnown;

    private void OnEnable()
    {
        Camera cam = Camera.main;
        if (cam != null && cameraPoint != null)
        {
            cam.transform.SetPositionAndRotation(cameraPoint.position, cameraPoint.rotation);
            cam.fieldOfView = fieldOfView;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 600f);
        }
        if (hide != null)
            foreach (GameObject go in hide)
                if (go != null) go.SetActive(false);

        if (monsters == null) Populate();
        if (monsters != null) monsters.gameObject.SetActive(true);
        if (topCharacter != null) topCharacter.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        // The character page shows one character on its own: no crowd, nobody on top.
        if (monsters != null) monsters.gameObject.SetActive(false);
        if (topCharacter != null) topCharacter.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        float time = Time.unscaledTime;
        if (characters != null) characters.Lineup(spacing, time, groupCentre, true);

        if (topCharacter == null) return;
        if (!topKnown) { topKnown = true; topRest = topCharacter.localPosition; topScale = topCharacter.localScale; }
        float breath = 1f + Mathf.Sin(time * 2.1f + 0.8f) * 0.02f;
        topCharacter.localPosition = topRest + groupCentre + Vector3.up * (topHeight + Mathf.Sin(time * 1.6f) * topBob);
        topCharacter.localScale = new Vector3(topScale.x, topScale.y * breath, topScale.z);
    }

    // ---- the crowd -----------------------------------------------------

    private void Populate()
    {
        if (monsterPrefabs == null || monsterPrefabs.Length == 0 || characters == null || characters.stage == null) return;
        Transform stage = characters.stage.transform;

        // Made switched off, so that nothing on the copies wakes up before it is taken off them.
        var holder = new GameObject("Monsters");
        holder.SetActive(false);
        monsters = holder.transform;
        monsters.SetParent(stage, false);

        var rng = new System.Random(seed);
        var taken = new List<Vector2>();
        Vector3 faceAt = groupCentre;
        Scatter(rng, taken, crowd, crowdMin, crowdMax, faceAt);
        Scatter(rng, taken, foreground, foregroundMin, foregroundMax, faceAt);
    }

    private void Scatter(System.Random rng, List<Vector2> taken, int count, Vector2 min, Vector2 max, Vector3 faceAt)
    {
        var group = new Vector2(groupCentre.x, groupCentre.z);
        int placed = 0;
        for (int tries = 0; tries < count * 40 && placed < count; tries++)
        {
            var at = new Vector2(Mathf.Lerp(min.x, max.x, (float)rng.NextDouble()), Mathf.Lerp(min.y, max.y, (float)rng.NextDouble()));
            if ((at - group).magnitude < clearRadius) continue;
            bool crowded = false;
            foreach (Vector2 other in taken)
                if ((other - at).magnitude < monsterGap) { crowded = true; break; }
            if (crowded) continue;
            // Not inside a car, a lamp post or a building.
            Vector3 world = monsters.TransformPoint(new Vector3(at.x, 1.3f, at.y));
            if (Physics.CheckSphere(world, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;

            GameObject prefab = monsterPrefabs[rng.Next(monsterPrefabs.Length)];
            if (prefab == null) continue;
            taken.Add(at);
            placed++;

            GameObject one = Instantiate(prefab, monsters);
            one.name = prefab.name;
            Strip(one);
            one.transform.localPosition = new Vector3(at.x, 0f, at.y);
            // Facing the characters, give or take a little.
            Vector3 to = new Vector3(faceAt.x - at.x, 0f, faceAt.z - at.y);
            float turn = ((float)rng.NextDouble() - 0.5f) * 30f;
            one.transform.localRotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.back, Vector3.up) * Quaternion.Euler(0f, turn, 0f);
            one.transform.localScale *= Mathf.Lerp(0.9f, 1.15f, (float)rng.NextDouble());

            // Not all moving in step.
            foreach (Animator a in one.GetComponentsInChildren<Animator>(true))
            {
                a.speed = Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble());
                a.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
        }
    }

    /// Takes off a copied enemy everything but its looks: its own scripts
    /// (the game's, not Unity's), then what they stood on - colliders,
    /// bodies, path-finding. Twice over for scripts that need one another.
    private static void Strip(GameObject one)
    {
        for (int pass = 0; pass < 3; pass++)
            foreach (MonoBehaviour script in one.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (script == null) continue;
                string space = script.GetType().Namespace;
                if (string.IsNullOrEmpty(space)) DestroyImmediate(script);
            }
        foreach (Collider c in one.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Rigidbody body in one.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(body);
        foreach (UnityEngine.AI.NavMeshAgent agent in one.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) DestroyImmediate(agent);
        foreach (ParticleSystem p in one.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = p.main;
            main.useUnscaledTime = true;
        }
    }
}
