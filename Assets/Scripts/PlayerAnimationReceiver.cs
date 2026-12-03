using UnityEngine;

namespace TambangEmas
{
    /// <summary>
    /// Attached to RootNode alongside Animator to handle StarterAssets AnimationEvents cleanly.
    /// </summary>
    public class PlayerAnimationReceiver : MonoBehaviour
    {
        public void OnFootstep(AnimationEvent animationEvent)
        {
        }

        public void OnLand(AnimationEvent animationEvent)
        {
        }
    }
}
