using UnityEngine;

/// <summary>Keeps the chef's supporting hand on the scene's serving plate during Humanoid animation.</summary>
[RequireComponent(typeof(Animator))]
public class ServingChefRig : MonoBehaviour
{
    [SerializeField] private Transform plateGrip;
    [SerializeField, Range(0f, 1f)] private float positionWeight = 1f;
    [SerializeField, Range(0f, 1f)] private float rotationWeight = 0.8f;

    private Animator animator;

    private void Awake() => animator = GetComponent<Animator>();

    private void OnAnimatorIK(int layerIndex)
    {
        if (plateGrip == null || layerIndex != 0)
            return;

        const AvatarIKGoal hand = AvatarIKGoal.LeftHand;
        animator.SetIKPositionWeight(hand, positionWeight);
        animator.SetIKRotationWeight(hand, rotationWeight);
        animator.SetIKPosition(hand, plateGrip.position);
        animator.SetIKRotation(hand, plateGrip.rotation);
    }
}
