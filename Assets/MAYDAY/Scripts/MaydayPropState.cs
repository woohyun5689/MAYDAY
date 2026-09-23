using UnityEngine;

namespace Mayday
{
    /// <summary>Keeps props correct even when an external controller calls Animator.Play directly.</summary>
    public sealed class MaydayPropState : StateMachineBehaviour
    {
        public int propMode;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            MaydayActor actor = animator.GetComponent<MaydayActor>();
            if (actor == null) actor = animator.GetComponentInParent<MaydayActor>();
            if (actor != null) actor.SetPropMode(propMode);
        }
    }
}
