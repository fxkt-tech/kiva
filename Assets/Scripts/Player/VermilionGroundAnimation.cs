using UnityEngine;
using Kiva.Core;
using Kiva.Lobby;

namespace Kiva.Player
{
    internal sealed class VermilionGroundAnimation
    {
        const string Clips = MechDefinition.DefaultFolder + "/GroundMotion/";
        internal const string SharedAudio = MechDefinition.DefaultFolder + "/GroundAudio";
        const string Audio = SharedAudio + "/";
        static readonly float[] DodgeForwardSteps = { .2788f, .5429f, .8183f, 1.0721f };
        static readonly float[] DodgeBackSteps = { .2464f, 1.4021f, 1.9771f };
        static readonly float[] SprintStartLeftSteps = { .0405f, .3048f, .5653f, .8252f };
        static readonly float[] SprintStartRightSteps = { .0351f, .3000f, .5571f, .8268f };
        static readonly float[] SprintStopSteps = { .175f, .8143f, 1.2997f };
        static readonly float[] SprintToRunSteps = { .2506f, .5869f, .92f };

        readonly VermilionMotion motion;
        readonly AnimationClip[] dodgeForward, dodgeBack, sprintStart, sprintStop, sprintToRun;
        readonly AnimationClip sprintLoop;
        readonly bool authoredProfile;
        readonly float sprintStrideSpeed;
        readonly AudioSource effects, voice;
        readonly AudioClip[] slide, dodgeCloth, sprintCloth, dodgeVoice, sprintVoice;
        GroundMove cue;
        AnimationClip clip;
        float time, phase;
        bool posing, right, clipOnRight;
        int effectVariant, voiceVariant;

        public bool OverridesLanding => cue is GroundMove.DodgeForward or GroundMove.DodgeBack or GroundMove.SprintStart;

        public VermilionGroundAnimation(VermilionMotion motion, PlayerAudio audio, MechDefinition profile, AssetScope assets)
        {
            this.motion = motion;
            authoredProfile = profile;
            sprintStrideSpeed = profile ? profile.StrideSpeeds.sprint : 0;
            string folder = profile ? profile.AssetFolder + "/GroundMotion/" : Clips;
            string dodgePrefix = profile ? profile.ActionPrefix : "a_actor_lady_";
            string stopPrefix = profile ? profile.ActionPrefix : "a_actor_azrila_";
            AnimationClip[] LoadPair(string stem) => new[]
            {
                assets.Get<AnimationClip>(stem + "l"),
                assets.Get<AnimationClip>(stem + "r")
            };
            dodgeForward = LoadPair(folder + dodgePrefix + "battle_dodge_f_");
            dodgeBack = LoadPair(folder + dodgePrefix + "battle_dodge_b_");
            sprintStart = LoadPair(folder + "a_actor_lady_sprint_dash_");
            sprintStop = LoadPair(folder + stopPrefix + "sprint_stop_");
            sprintToRun = LoadPair(folder + "a_actor_lady_sprint_to_run_");
            sprintLoop = assets.Get<AnimationClip>(folder + (profile ? "a_actor_lady_sprint_loop" : "ember_sprint_loop"));
            effects = audio.CreateSfxSource(audio.gameObject);
            slide = assets.GetAll<AudioClip>(Audio + "Slide");
            dodgeCloth = assets.GetAll<AudioClip>(Audio + "DodgeCloth");
            sprintCloth = assets.GetAll<AudioClip>(Audio + "SprintCloth");
            if (!authoredProfile)
            {
                voice = AudioManager.Instance.CreateCharacterVoice(audio.gameObject);
                dodgeVoice = assets.GetAll<AudioClip>(Audio + "Chinese/Dodge");
                sprintVoice = assets.GetAll<AudioClip>(Audio + "Chinese/Sprint");
            }
        }

        public void Begin(GroundMove move)
        {
            if (move == GroundMove.None) return;
            cue = move;
            time = 0;
            clipOnRight = right;
            clip = (move switch
            {
                GroundMove.DodgeForward => dodgeForward,
                GroundMove.DodgeBack => dodgeBack,
                GroundMove.SprintStart => sprintStart,
                GroundMove.SprintStop => sprintStop,
                _ => sprintToRun
            })[right ? 1 : 0];
            if (move == GroundMove.SprintStart)
                phase = 0;
            right = !right;
        }

        public void Cancel() => EndPose();

        public void ResumeMovement(bool dodging)
        {
            if (cue == GroundMove.SprintStop || (authoredProfile && cue == GroundMove.DodgeBack && !dodging))
                EndPose();
        }

        public void Reset()
        {
            EndPose();
            effects.Stop();
            if (voice) voice.Stop();
        }

        public bool Pose(bool grounded, bool sprinting, float speed, float dt)
        {
            if (!grounded)
            {
                if (cue != GroundMove.None || posing) Cancel();
                return false;
            }
            bool dodge = cue is GroundMove.DodgeForward or GroundMove.DodgeBack;
            if (clip)
            {
                var (markers, voiceTime) = cue switch
                {
                    GroundMove.DodgeForward => (DodgeForwardSteps, .0476f),
                    GroundMove.DodgeBack => (DodgeBackSteps, .1232f),
                    GroundMove.SprintStart => (clipOnRight ? SprintStartRightSteps : SprintStartLeftSteps, .0247f),
                    GroundMove.SprintStop => (SprintStopSteps, -1f),
                    _ => (SprintToRunSteps, -1f)
                };
                float next = Mathf.Min(clip.length, time + dt);
                if (!authoredProfile && Crossed(time, next, voiceTime))
                    Play(voice, dodge ? dodgeVoice : sprintVoice, .84f);
                if (dodge && Crossed(time, next, cue == GroundMove.DodgeForward ? .0045f : .0117f))
                {
                    Play(effects, slide, .6f);
                    Play(effects, dodgeCloth, .48f);
                }
                if (cue == GroundMove.SprintStart && Crossed(time, next, .0247f))
                    Play(effects, sprintCloth, .45f);
                var footfall = cue == GroundMove.DodgeBack && next >= 1.4021f ||
                    cue == GroundMove.SprintStop && next >= .8143f ? Footfall.Walk : Footfall.Run;
                var step = authoredProfile ? motion.SampleFootfalls(clip, time, next) :
                    CrossedAny(time, next, markers) ? footfall : Footfall.None;
                motion.SampleCombat(clip, next, dt, step, dodge, authoredProfile && !dodge && cue != GroundMove.SprintStop);
                time = next;
                posing = true;
                if (time >= clip.length)
                {
                    cue = GroundMove.None;
                    clip = null;
                }
                return true;
            }
            if (sprinting && sprintLoop)
            {
                float endPhase = phase + (sprintStrideSpeed > 0 ? dt * speed / sprintStrideSpeed : dt);
                bool l = Crossed(phase, endPhase, .2027f + (phase >= .2027f ? sprintLoop.length : 0));
                bool r = Crossed(phase, endPhase, .4693f + (phase >= .4693f ? sprintLoop.length : 0));
                if (l || r) right = l;
                var step = authoredProfile ? motion.SampleFootfalls(sprintLoop, phase, endPhase) :
                    l || r ? Footfall.Run : Footfall.None;
                phase = Mathf.Repeat(endPhase, sprintLoop.length);
                motion.SampleCombat(sprintLoop, phase, dt, step, false, authoredProfile);
                posing = true;
                return true;
            }
            EndPose();
            return false;
        }

        static bool Crossed(float from, float to, float marker) => from < marker && to >= marker;

        static bool CrossedAny(float from, float to, float[] markers)
        {
            foreach (float marker in markers)
                if (Crossed(from, to, marker)) return true;
            return false;
        }

        void EndPose()
        {
            if (posing) motion.EndCombat();
            posing = false;
            cue = GroundMove.None;
            clip = null;
        }

        void Play(AudioSource output, AudioClip[] choices, float volume)
        {
            if (choices.Length == 0) return;
            int variant = output == voice ? voiceVariant++ : effectVariant++;
            output.PlayOneShot(choices[(variant & int.MaxValue) % choices.Length], volume);
        }
    }
}
