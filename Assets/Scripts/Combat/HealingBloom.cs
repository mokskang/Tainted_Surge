using UnityEngine;

/// A flower left on the ground where a Vine Spirit spike killed an enemy
/// (Healing Bloom branch). Walking over it heals the player 'heal' HP and
/// tells the vines, which count flowers toward lowering Soil pollution. It
/// wilts after 'lifetime' if nobody picks it up.
public class HealingBloom : MonoBehaviour
{
    public PlayerVines owner;
    public float heal = 3f;
    public float lifetime = 6f;
    public float pickupRadius = 1.5f;

    private PlayerHealth health;

    private void Update()
    {
        if (owner == null) { Destroy(gameObject); return; }

        lifetime -= Time.deltaTime;
        if (lifetime <= 0f) { Destroy(gameObject); return; }

        Vector3 toPlayer = owner.transform.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.magnitude > pickupRadius) return;

        if (health == null) health = owner.GetComponent<PlayerHealth>();
        if (health != null) health.Heal(heal);
        owner.OnBloomPicked();
        Destroy(gameObject);
    }
}
