using System;
using UnityEngine;

namespace Mayday
{
    /// <summary>Plays the supplied actions and exposes the prop socket. Movement/physics belongs to the game.</summary>
    [DisallowMultipleComponent]
    public sealed class MaydayActor : MonoBehaviour
    {
        [Serializable]
        public sealed class ActionInfo
        {
            public string name;
            public string motion;
            public bool loop;
            public bool inPlace;
            public float speed;
            public int propMode;
            public string rootMotion;
        }

        [Serializable]
        public sealed class PropBinding
        {
            public string key;
            public int mode;
            public GameObject instance;
        }

        [SerializeField] private Animator animator;
        [SerializeField] private Transform propSocket;
        [SerializeField] private ActionInfo[] actions = Array.Empty<ActionInfo>();
        [SerializeField] private PropBinding[] props = Array.Empty<PropBinding>();

        public Animator Animator => animator;
        public Transform PropSocket => propSocket;
        public ActionInfo[] Actions => (ActionInfo[])actions.Clone();
        public PropBinding[] Props => (PropBinding[])props.Clone();

        public void Configure(Animator target, Transform socket, ActionInfo[] library, PropBinding[] bindings)
        {
            animator = target;
            propSocket = socket;
            actions = library ?? Array.Empty<ActionInfo>();
            props = bindings ?? Array.Empty<PropBinding>();
            SetPropMode(0);
        }

        /// <param name="action">Full take name, e.g. Pilot_Walk, or motion name, e.g. Walk.</param>
        /// <param name="fadeSeconds">Use zero for a hard cut, useful when validating exact contacts.</param>
        public bool Play(string action, float fadeSeconds = 0.1f)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            foreach (ActionInfo info in actions)
            {
                if (!string.Equals(info.name, action, StringComparison.Ordinal) &&
                    !string.Equals(info.motion, action, StringComparison.Ordinal)) continue;
                int hash = UnityEngine.Animator.StringToHash("Base Layer." + info.name);
                if (!animator.HasState(0, hash)) return false;
                SetPropMode(info.propMode);
                if (fadeSeconds <= 0f) animator.Play(hash, 0, 0f);
                else animator.CrossFadeInFixedTime(hash, fadeSeconds, 0, 0f);
                return true;
            }
            return false;
        }

        public void SetPropMode(int mode)
        {
            foreach (PropBinding binding in props)
                if (binding != null && binding.instance != null)
                    binding.instance.SetActive(mode != 0 && binding.mode == mode);
        }
    }
}
