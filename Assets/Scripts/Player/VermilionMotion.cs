using UnityEngine;

namespace Kiva.Player
{
    internal enum Footfall { None, Walk, Run }

    internal sealed class VermilionMotion
    {
        const string Clips = "Vermilion/Locomotion/";
        const float BlendDuration = .085f, LandingDuration = .31f;
        const float StopSpeed = .17f, StartSpeed = .28f, RunThreshold = 3.05f, RunHysteresis = .25f;
        readonly GameObject model;
        readonly Transform[] joints;
        readonly JointPose[] rest, previous;
        readonly AnimationClip walk, run, standingTakeoff, runningTakeoff, landing;
        AnimationClip current;
        float elapsed, stridePhase, blendAge = BlendDuration;

        public bool Playing => current;
        public bool HasGaits => walk && run;
        public Footfall Step { get; private set; }

        public VermilionMotion(Transform root)
        {
            model = root.gameObject;
            walk = Resources.Load<AnimationClip>(Clips + "ember_walk_loop");
            run = Resources.Load<AnimationClip>(Clips + "ember_run_loop");
            standingTakeoff = Resources.Load<AnimationClip>(Clips + "a_actor_azrila_idle_jump_start_l");
            runningTakeoff = Resources.Load<AnimationClip>(Clips + "a_actor_azrila_run_jump_start_l");
            landing = Resources.Load<AnimationClip>(Clips + "a_actor_azrila_idle_jump_land_l");
            if (!walk && !run && !standingTakeoff && !runningTakeoff) return;
            joints = root.GetComponentsInChildren<Transform>(true);
            rest = new JointPose[joints.Length];
            previous = new JointPose[joints.Length];
            for (int i = 0; i < joints.Length; i++) rest[i] = new JointPose(joints[i]);
        }

        public void BeginJump(bool running)
        {
            var takeoff = (running && runningTakeoff) || !standingTakeoff ? runningTakeoff : standingTakeoff;
            if (takeoff) Change(takeoff);
        }

        public void Reset()
        {
            if (Playing || blendAge < BlendDuration) Restore();
            current = null;
            elapsed = stridePhase = 0;
            blendAge = BlendDuration;
            Step = Footfall.None;
        }

        bool IsTakeoff => Playing && (current == standingTakeoff || current == runningTakeoff);
        bool IsStride => Playing && (current == walk || current == run);

        public void Advance(bool grounded, bool flying, float speed, float dt)
        {
            Step = Footfall.None;
            var next = current;
            if (flying) next = null;
            else if (IsTakeoff) { if (grounded) next = landing; }
            else if (!grounded) next = null;
            else if (!Playing || current != landing || elapsed >= LandingDuration) next = GroundClip(speed);
            if (next != current) Change(next);

            // Curves omitted by the incoming clip must start from the rig's rest pose.
            if (blendAge < BlendDuration) Restore();
            if (Playing) elapsed += dt;
            if (IsStride)
            {
                bool running = current == run;
                float nominal = running ? WorkshopMotor.GroundSpeed : WorkshopMotor.WalkSpeed;
                float endPhase = stridePhase + dt * speed / (nominal * current.length);
                // Normalized OnCustomFootStep events from the original walk and run clips.
                float left = running ? .38042f : .27887f;
                float right = running ? .87850f : .77686f;
                if (Crossed(endPhase, left) || Crossed(endPhase, right))
                    Step = running ? Footfall.Run : Footfall.Walk;
                stridePhase = Mathf.Repeat(endPhase, 1);
            }
            blendAge = Mathf.Min(BlendDuration, blendAge + dt);
        }

        bool Crossed(float endPhase, float marker) => endPhase >= marker + (stridePhase >= marker ? 1 : 0);

        AnimationClip GroundClip(float speed)
        {
            if (speed < (IsStride ? StopSpeed : StartSpeed)) return null;
            float threshold = RunThreshold + (current && current == run ? -RunHysteresis : RunHysteresis);
            return speed >= threshold ? run : walk;
        }

        public bool Sample()
        {
            if (!Playing) return false;
            float rate = current == landing ? 2.3f : 1.55f;
            float time = IsStride ? stridePhase * current.length : Mathf.Min(current.length, elapsed * rate);
            current.SampleAnimation(model, time);
            return true;
        }

        public void Blend()
        {
            if (blendAge >= BlendDuration) return;
            float weight = Mathf.SmoothStep(0, 1, blendAge / BlendDuration);
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                joint.SetLocalPositionAndRotation(Vector3.Lerp(previous[i].position, joint.localPosition, weight),
                    Quaternion.Slerp(previous[i].rotation, joint.localRotation, weight));
            }
        }

        void Change(AnimationClip next)
        {
            for (int i = 0; i < joints.Length; i++) previous[i] = new JointPose(joints[i]);
            if (!IsStride) stridePhase = 0;
            current = next;
            elapsed = blendAge = 0;
        }

        void Restore()
        {
            for (int i = 0; i < joints.Length; i++)
                joints[i].SetLocalPositionAndRotation(rest[i].position, rest[i].rotation);
        }

        readonly struct JointPose
        {
            public readonly Vector3 position;
            public readonly Quaternion rotation;

            public JointPose(Transform joint)
            {
                position = joint.localPosition;
                rotation = joint.localRotation;
            }
        }
    }
}
