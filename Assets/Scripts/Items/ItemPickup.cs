using UnityEngine;

/// An item lying where an elite or boss fell, bobbing and turning. When the
/// player comes within 'radius' they get an item they don't own yet
/// (ItemSystem), and this goes. It shows the item's own picture, turned to the
/// camera; without one, a look of its own or a small golden cube. A glow, if
/// given, sits still on the ground under it.
public class ItemPickup : MonoBehaviour
{
    public float radius = 1.8f;
    public float bobHeight = 0.25f;
    public float spinSpeed = 90f;

    /// The item it is (settled when it fell). Owned by now, or none: any the player hasn't got.
    public ItemSystem.Item item;

    private bool facesCamera;
    private Transform look;
    private Vector3 lookBase;
    private Transform player;
    private float age;

    public static ItemPickup Create(Vector3 at, GameObject lookPrefab, GameObject glowPrefab, float radius, Sprite picture = null, float pictureSize = 1.7f)
    {
        var go = new GameObject("ItemPickup");
        go.transform.position = at;
        var p = go.AddComponent<ItemPickup>();
        p.radius = radius;
        if (glowPrefab != null) Instantiate(glowPrefab, go.transform).transform.localPosition = Vector3.zero;
        GameObject l;
        if (picture != null)
        {
            // Its picture, standing up and always turned to the camera (the sprite's longer side is one unit).
            l = new GameObject("Picture");
            l.transform.SetParent(go.transform, false);
            l.transform.localScale = Vector3.one * pictureSize;
            var sr = l.AddComponent<SpriteRenderer>();
            sr.sprite = picture;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            p.facesCamera = true;
        }
        else if (lookPrefab != null) l = Instantiate(lookPrefab, go.transform);
        else
        {
            l = Primitives.Create(PrimitiveType.Cube);
            var col = l.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = l.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(1f, 0.82f, 0.3f);
            l.transform.SetParent(go.transform, false);
            l.transform.localScale = Vector3.one * 0.6f;
        }
        l.transform.localPosition = Vector3.up * (picture != null ? 0.35f + pictureSize * 0.5f : 0.8f);
        p.look = l.transform;
        p.lookBase = l.transform.localPosition;
        return p;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (look != null)
        {
            look.localPosition = lookBase + Vector3.up * (Mathf.Sin(age * 2.5f) * bobHeight);
            if (!facesCamera) look.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            else if (Camera.main != null) look.rotation = Camera.main.transform.rotation;
        }

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude > radius) return;

        var items = ItemSystem.Instance;
        ItemSystem.Item got = items == null ? null : item != null ? item : items.RandomUnowned();
        if (got != null) ItemRewardCard.Show(got, "Item found");   // (the card gives it, and has the sound)
        else AudioManager.Play("ItemPickup");
        Destroy(gameObject);
    }
}
