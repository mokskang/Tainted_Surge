using UnityEngine;

/// Marks the hand that rises at the end of Level 4 (the guide's true
/// form). It waits switched off in the scene; StoryDirector switches it
/// on for the ending. Needs an Animator with the HandBoss controller.
public class EndingHand : MonoBehaviour
{
    [Tooltip("The palm side of the model faces local -Z: 180 turns it to the player.")]
    public float faceYaw = 180f;
    [Tooltip("How far from the player it comes up. Only used when the grab's reach can't be measured from the model (bones 'Wrist' and 'Middle_1', clip Hand_Grab).")]
    public float distance = 6f;
    [Tooltip("Screen shake when it closes on the player: how hard (metres) and for how long.")]
    public float grabShake = 0.9f;
    public float grabShakeSeconds = 0.9f;
    [Tooltip("A lighter shake while it comes up out of the ground.")]
    public float riseShake = 0.25f;
    [Tooltip("How far under the ground it starts.")]
    public float depth = 14f;
    public float riseSeconds = 1.3f;
    [Tooltip("The moment in the Grab clip the fingers close.")]
    public float grabCloseAt = 1.05f;
    [Tooltip("Fine tuning of where it stands for the grab, in metres: to the right on the screen, and further away from the camera. 0 = its palm closes exactly where the player stands (measured on the model).")]
    public float grabRight;
    public float grabForward;
    [Tooltip("...and lower (metres). 0 = its palm closes at the middle of the player's height.")]
    public float grabDown;
}
