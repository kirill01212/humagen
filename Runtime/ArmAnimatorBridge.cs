#if HUMAGEN_ANIMATION
using UnityEngine;

namespace PapaNov.Humagen
{
    /// <summary>Drive the corrective blend shapes of a Humagen character after
    /// animation evaluation. The serialized rig data also works in exported prefabs.</summary>
    [DisallowMultipleComponent]
    public sealed class ArmAnimatorBridge : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] ArmCorrectives correctives;

        internal void Configure(Animator animator, ArmCorrectives correctives)
        {
            this.animator = animator;
            this.correctives = correctives;
        }

        internal void Release()
        {
            animator = null;
            correctives = null;
        }

        void LateUpdate()
        {
            if (animator && animator.enabled) correctives?.Refresh(true);
        }
    }
}
#endif
