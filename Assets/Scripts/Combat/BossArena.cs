using System.Collections.Generic;
using UnityEngine;

/// The "box" a pollution boss fight happens in: a ring of low walls with
/// taller posts that rises out of the ground around the player when the boss
/// appears, keeps the player inside while it stands, and sinks back down once
/// the boss is beaten (Close).
///
/// Built from plain primitives, like the enemies, so there are no prefabs or
/// materials to set up. Two shared materials tinted with the boss's
/// pollution colour. Colliders are removed - the player is held in by a
/// simple distance clamp, the same manual approach the rest of the project
/// uses for collisions.
///
/// Runs before CameraFollow's LateUpdate, so the camera never sees the
/// player's position for the frame before it was pushed back inside.
[DefaultExecutionOrder(-100)]
public class BossArena : MonoBehaviour
{
    private const int Segments = 64;
    private const int PostEvery = 4;

    private const float WallHeight = 0.7f;
    private const float WallThickness = 0.35f;
    private const float PostHeight = 2.6f;
    private const float PostSize = 0.55f;

    private const float RiseTime = 0.6f;
    private const float SinkTime = 0.5f;

    // Keeps the player's body (not just its centre) inside the wall.
    private const float PlayerMargin = 0.8f;

    private struct Part
    {
        public Transform transform;
        public float height;
    }

    private readonly List<Part> parts = new List<Part>();
    private Material wallMaterial;
    private Material postMaterial;

    private Transform player;
    private Vector3 center;
    private float radius;
    private float progress; // 0 = flat on the ground, 1 = fully risen
    private bool closing;

    public static BossArena Create(Vector3 center, float radius, Color color, Transform player)
    {
        // center.y is the ground the walls stand on.
        var go = new GameObject("BossArena");
        go.transform.position = center;

        var arena = go.AddComponent<BossArena>();
        arena.center = center;
        arena.radius = radius;
        arena.player = player;
        arena.Build(color);
        arena.Apply(0f);
        return arena;
    }

    /// Frees the player straight away and lowers the walls.
    public void Close()
    {
        closing = true;
    }

    private void Update()
    {
        if (!closing && progress >= 1f) return;

        float step = Time.deltaTime / (closing ? SinkTime : RiseTime);
        progress = Mathf.Clamp01(progress + (closing ? -step : step));

        float eased = 1f - (1f - progress) * (1f - progress); // ease-out
        Apply(eased);

        if (closing && progress <= 0f) Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (closing || player == null) return;

        Vector3 offset = player.position - center;
        offset.y = 0f;

        float limit = radius - PlayerMargin;
        if (offset.sqrMagnitude <= limit * limit) return;

        Vector3 inside = center + offset.normalized * limit;
        PlayerMove.Teleport(player, new Vector3(inside.x, player.position.y, inside.z));
    }

    private void OnDestroy()
    {
        if (wallMaterial != null) Destroy(wallMaterial);
        if (postMaterial != null) Destroy(postMaterial);
    }

    private void Build(Color color)
    {
        // Borrow the engine's default primitive material, then make two
        // tinted copies: a darker one for the walls, a brighter one for posts.
        GameObject probe = Primitives.Create(PrimitiveType.Cube);
        Material baseMaterial = probe.GetComponent<Renderer>().sharedMaterial;
        wallMaterial = new Material(baseMaterial);
        wallMaterial.color = Color.Lerp(color, Color.black, 0.15f);
        postMaterial = new Material(baseMaterial);
        postMaterial.color = Color.Lerp(color, Color.white, 0.4f);
        // (seen through the pollution's fog, which would otherwise hide a fence this low)
        wallMaterial.renderQueue = BossFx.OverAmbience;
        postMaterial.renderQueue = BossFx.OverAmbience;
        Destroy(probe);

        float arc = 2f * Mathf.PI * radius / Segments;

        for (int i = 0; i < Segments; i++)
        {
            float angle = i / (float)Segments * Mathf.PI * 2f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 position = center + outward * radius;

            // Looking along 'outward' puts the cube's local X on the
            // tangent, so its length runs along the ring.
            Quaternion facing = Quaternion.LookRotation(outward, Vector3.up);

            // A little longer than the arc so neighbouring walls overlap
            // instead of leaving gaps on the outside of the curve.
            AddPart(position, facing, new Vector3(arc * 1.1f, WallHeight, WallThickness), wallMaterial);

            if (i % PostEvery == 0)
                AddPart(position, facing, new Vector3(PostSize, PostHeight, PostSize), postMaterial);
        }
    }

    private void AddPart(Vector3 position, Quaternion rotation, Vector3 size, Material material)
    {
        GameObject go = Primitives.Create(PrimitiveType.Cube);
        go.name = "ArenaPart";
        Destroy(go.GetComponent<Collider>());

        go.transform.SetParent(transform, true);
        go.transform.position = position;
        go.transform.rotation = rotation;
        go.transform.localScale = new Vector3(size.x, 0.001f, size.z);
        go.GetComponent<Renderer>().sharedMaterial = material;

        parts.Add(new Part { transform = go.transform, height = size.y });
    }

    /// Grows (or lowers) every part from the ground up: 0 is flat, 1 full height.
    private void Apply(float amount)
    {
        foreach (var part in parts)
        {
            float h = Mathf.Max(0.001f, part.height * amount);

            Vector3 scale = part.transform.localScale;
            scale.y = h;
            part.transform.localScale = scale;

            Vector3 position = part.transform.position;
            position.y = center.y + h * 0.5f;
            part.transform.position = position;
        }
    }
}
