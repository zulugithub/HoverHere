using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // One animated channel of a pack (gear, doors, speed brake, special, pilot; HELICOPTER_PACK_SPEC.md, chapter 5.6) on the node that holds
    // its roots. The legacy Animation plays the clips with the layer structure of today's Animator controllers: layer 0 overrides, the
    // further layers are additive (relative to the first frame of the clip).
    //   driven  the input is the clip time, like the Motion Time of the controllers (value 0...1 -> normalized time, clamped)
    //   toggle  the input is a bool; the transition plays towards the end that belongs to it, with speed (first -> last frame) or
    //           speed_reverse (last -> first frame) of the manifest
    // Wheel_Status is true (lowered) at the first frame of its transition, the other toggles (doors, speed brake, special: open) at the last
    // frame - the convention of all helicopter controllers of the game.
    // ##################################################################################
    public sealed class HelicopterPackChannel : MonoBehaviour
    {
        private const string input_true_at_first_frame = "Wheel_Status";

        private sealed class Clip_State
        {
            public PackClip clip;
            public AnimationState state;
            public bool toggle;
            public bool true_at_first_frame;
            public bool value;
            public float time; // normalized clip time
        }

        private readonly List<Clip_State> clips = new List<Clip_State>();
        private AnimatorControllerParameter[] parameters = new AnimatorControllerParameter[0];
        private Animation animation_component;

        public PackChannel Channel { get; private set; }

        /// <summary>The adapter Helicopter_Main uses (animator_wheels_left, animator_doors, ...).</summary>
        public HelicopterAnimator Animator { get; private set; }

        /// <summary>
        /// Adds the legacy Animation with the clips of the channel; a mirrored channel passes the clips of its source channel. Clips that are
        /// missing in the GLB are reported and skipped.
        /// </summary>
        public void Setup(PackChannel channel, List<PackClip> pack_clips, Func<string, AnimationClip> find_clip)
        {
            Channel = channel;
            Animator = new Pack_Animator(this);
            animation_component = gameObject.AddComponent<Animation>();
            animation_component.playAutomatically = false;
            animation_component.cullingType = AnimationCullingType.AlwaysAnimate;

            var inputs = new List<AnimatorControllerParameter>();
            foreach (PackClip pack_clip in pack_clips)
            {
                AnimationClip clip = find_clip(pack_clip.animation);
                if (clip == null)
                {
                    Debug.LogWarning("[HelicopterPack] channel " + channel.id + ": animation " + pack_clip.animation + " is missing in the GLB");
                    continue;
                }
                animation_component.AddClip(clip, pack_clip.animation);
                AnimationState state = animation_component[pack_clip.animation];
                state.layer = pack_clip.layer;
                state.blendMode = pack_clip.blend == "additive" ? AnimationBlendMode.Additive : AnimationBlendMode.Blend;
                state.wrapMode = WrapMode.ClampForever;
                state.speed = 0f;

                bool toggle = pack_clip.mode == "toggle";
                bool true_at_first_frame = pack_clip.input == input_true_at_first_frame;
                clips.Add(new Clip_State
                {
                    clip = pack_clip,
                    state = state,
                    toggle = toggle,
                    true_at_first_frame = true_at_first_frame,
                    value = true_at_first_frame, // the controllers start at the first frame: gear lowered, doors closed
                    time = 0f,
                });
                if (!string.IsNullOrEmpty(pack_clip.input) && !inputs.Exists(p => p.name == pack_clip.input))
                    inputs.Add(new AnimatorControllerParameter { name = pack_clip.input, type = toggle ? AnimatorControllerParameterType.Bool : AnimatorControllerParameterType.Float });
            }
            parameters = inputs.ToArray();
            Apply_States();
        }

        private void OnEnable()
        {
            Apply_States(); // the channel node is switched with the setup
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < clips.Count; i++)
            {
                Clip_State c = clips[i];
                if (!c.toggle || c.state == null)
                    continue;
                float target = Toggle_Target(c);
                if (c.time == target)
                    continue;
                float speed = target > c.time ? c.clip.speed : c.clip.speed_reverse;
                float length = c.state.length;
                c.time = length > 0f && speed > 0f ? Mathf.MoveTowards(c.time, target, dt * speed / length) : target;
                c.state.normalizedTime = c.time;
            }
        }

        private static float Toggle_Target(Clip_State c)
        {
            return c.value == c.true_at_first_frame ? 0f : 1f;
        }

        private void Apply_States()
        {
            for (int i = 0; i < clips.Count; i++)
            {
                Clip_State c = clips[i];
                if (c.state == null)
                    continue;
                c.state.enabled = true;
                c.state.weight = 1f;
                c.state.normalizedTime = c.time;
            }
        }

        private void Set_Toggle(string input, bool value)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i].toggle && clips[i].clip.input == input)
                    clips[i].value = value;
            }
        }

        private void Set_Driven(string input, float value)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                Clip_State c = clips[i];
                if (c.toggle || c.clip.input != input)
                    continue;
                c.time = Mathf.Clamp01(value);
                if (c.state != null)
                    c.state.normalizedTime = c.time;
            }
        }

        private void Finish_Transitions(int layer)
        {
            for (int i = 0; i < clips.Count; i++)
            {
                Clip_State c = clips[i];
                if (!c.toggle || (layer >= 0 && c.clip.layer != layer))
                    continue;
                c.time = Toggle_Target(c);
                if (c.state != null)
                    c.state.normalizedTime = c.time;
            }
        }

        private sealed class Pack_Animator : HelicopterAnimator
        {
            private readonly HelicopterPackChannel channel;

            public Pack_Animator(HelicopterPackChannel channel)
            {
                this.channel = channel;
            }

            public override AnimatorControllerParameter[] parameters => channel.parameters;

            public override void SetTrigger(string name)
            {
                if (channel != null)
                    channel.Set_Toggle(name, true);
            }

            public override void ResetTrigger(string name)
            {
                if (channel != null)
                    channel.Set_Toggle(name, false);
            }

            public override void SetFloat(string name, float value)
            {
                if (channel != null)
                    channel.Set_Driven(name, value);
            }

            public override void Play(string state_name, int layer, float normalized_time)
            {
                if (channel != null)
                    channel.Finish_Transitions(layer);
            }
        }
    }
}
