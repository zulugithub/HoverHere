using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // The animator calls of Helicopter_Main (HELICOPTER_PACK_SPEC.md, chapter 5.2) with the parameter names of today's Animator controllers
    // (Wheel_Status, Wheel_Deflection, DoorsStatus, stick_forward, ...). A scene model's Animator converts implicitly, so the old path is
    // unchanged; a pack channel plays its clips with the legacy Animation of glTFast (HelicopterPackChannel). The member names follow
    // Animator on purpose (parameters, SetTrigger, ...), so the calls in Helicopter_Main stay as they are.
    // ##################################################################################
    /// <summary>
    /// A parameter of a HelicopterAnimator (name and type as in the Animator controllers). Own type, because AnimatorControllerParameter
    /// cannot be given a name outside the editor.
    /// </summary>
    public sealed class HelicopterAnimatorParameter
    {
        public readonly string name;
        public readonly AnimatorControllerParameterType type;

        public HelicopterAnimatorParameter(string name, AnimatorControllerParameterType type)
        {
            this.name = name;
            this.type = type;
        }
    }

    public abstract class HelicopterAnimator
    {
        public abstract HelicopterAnimatorParameter[] parameters { get; }
        public abstract void SetTrigger(string name);
        public abstract void ResetTrigger(string name);
        public abstract void SetFloat(string name, float value);

        /// <summary>
        /// Animator: jumps to the state. Pack channel: finishes the transitions of the layer (-1: all layers) at once - Helicopter_Main
        /// always sets or resets the trigger before it jumps to the end state that belongs to it.
        /// </summary>
        public abstract void Play(string state_name, int layer, float normalized_time);

        public static implicit operator HelicopterAnimator(Animator animator)
        {
            return animator != null ? new Mecanim_Animator(animator) : null;
        }

        private sealed class Mecanim_Animator : HelicopterAnimator
        {
            private static readonly HelicopterAnimatorParameter[] no_parameters = new HelicopterAnimatorParameter[0];
            private readonly Animator animator;

            public Mecanim_Animator(Animator animator)
            {
                this.animator = animator;
            }

            // the Animator may be destroyed with its setup prefab while the reference is still held
            public override HelicopterAnimatorParameter[] parameters
            {
                get
                {
                    if (animator == null)
                        return no_parameters;
                    AnimatorControllerParameter[] source = animator.parameters;
                    var result = new HelicopterAnimatorParameter[source.Length];
                    for (int i = 0; i < source.Length; i++)
                        result[i] = new HelicopterAnimatorParameter(source[i].name, source[i].type);
                    return result;
                }
            }

            public override void SetTrigger(string name)
            {
                if (animator != null)
                    animator.SetTrigger(name);
            }

            public override void ResetTrigger(string name)
            {
                if (animator != null)
                    animator.ResetTrigger(name);
            }

            public override void SetFloat(string name, float value)
            {
                if (animator != null)
                    animator.SetFloat(name, value);
            }

            public override void Play(string state_name, int layer, float normalized_time)
            {
                if (animator != null)
                    animator.Play(state_name, layer, normalized_time);
            }
        }
    }
}
