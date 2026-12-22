using UnityEngine;

/// An elite enemy's own way of moving, on the same object as its
/// EnemyChase. Every frame EnemyChase asks Move first: true means the elite
/// moved (or held still) itself this frame; false hands this frame to the
/// usual chase toward the player. Touching the player hurts either way.
public abstract class EliteMover : MonoBehaviour
{
    /// 'toPlayer' is flat (along the ground); 'distance' its length.
    public abstract bool Move(EnemyChase self, Vector3 toPlayer, float distance);
}
