using UnityEngine;

/// Finds things on the hand model itself, so its grab and its slam act
/// where the model really is instead of at a guessed distance.
public static class HandRig
{
    /// The bones the palm lies between (found by name anywhere under the hand).
    public const string WristBone = "Wrist";
    public const string KnuckleBone = "Middle_1";

    public static Transform Find(Transform root, string name)
    {
        if (root == null || string.IsNullOrEmpty(name)) return null;
        foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            if (tr.name == name) return tr;
        return null;
    }

    /// The middle of the palm right now: between the wrist and the middle
    /// finger's knuckle. False when the bones aren't there.
    public static bool Palm(Transform wrist, Transform knuckle, out Vector3 palm)
    {
        palm = Vector3.zero;
        if (wrist == null || knuckle == null) return false;
        palm = Vector3.Lerp(wrist.position, knuckle.position, 0.6f);
        return true;
    }

    /// Where the palm is, from the hand's root (its height included), at
    /// 'time' seconds into the clip called 'clipName' (in the world, with
    /// the hand turned as it is now): put the root this far back from a
    /// spot and the palm closes exactly on it - sideways as well as in
    /// front. False when the clip or the bones can't be found.
    public static bool PalmOffsetAt(Animator animator, Transform root, Transform wrist, Transform knuckle,
                                    string clipName, float time, out Vector3 offset)
    {
        offset = Vector3.zero;
        if (animator == null || root == null || wrist == null || knuckle == null || animator.runtimeAnimatorController == null) return false;

        AnimationClip clip = null, idle = null;
        foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
        {
            if (c == null) continue;
            if (c.name == clipName) clip = c;
            if (c.name.EndsWith("Idle")) idle = c;
        }
        if (clip == null) return false;

        clip.SampleAnimation(animator.gameObject, Mathf.Clamp(time, 0f, clip.length));
        Vector3 palm;
        Palm(wrist, knuckle, out palm);
        offset = palm - root.position;   // its height too: how far above the root the palm is
        if (idle != null) idle.SampleAnimation(animator.gameObject, 0f);   // back to rest
        return true;
    }

    /// How far in front of the hand's root (along 'forward', on the ground)
    /// the palm is at 'time' seconds into the clip called 'clipName' -
    /// e.g. where the fingers close in Hand_Grab. The clip is sampled on
    /// the spot and the pose put back, so this can be asked before the
    /// attack is ever played. 'fallback' when the clip or the bones can't
    /// be found.
    public static float ReachAt(Animator animator, Transform root, Transform wrist, Transform knuckle,
                                string clipName, float time, Vector3 forward, float fallback)
    {
        if (animator == null || root == null || wrist == null || knuckle == null || animator.runtimeAnimatorController == null) return fallback;

        AnimationClip clip = null, idle = null;
        foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
        {
            if (c == null) continue;
            if (c.name == clipName) clip = c;
            if (c.name.EndsWith("Idle")) idle = c;
        }
        if (clip == null) return fallback;

        clip.SampleAnimation(animator.gameObject, Mathf.Clamp(time, 0f, clip.length));
        Vector3 palm;
        Palm(wrist, knuckle, out palm);
        Vector3 off = palm - root.position;
        off.y = 0f;
        forward.y = 0f;
        float reach = Vector3.Dot(off, forward.normalized);

        if (idle != null) idle.SampleAnimation(animator.gameObject, 0f);   // back to rest
        return reach > 0.5f ? reach : fallback;
    }
}
