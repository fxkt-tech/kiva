using System;
using System.Collections.Generic;
using UnityEngine;
using Kiva.Core;
using Kiva.Lobby;

namespace Kiva.Player
{
    internal sealed class VermilionMotion
    {
        const float BlendDuration = .085f, MoveAfterLanding = .18f;
        const float StopSpeed = .17f, StartSpeed = .28f, RunThreshold = 2.35f, RunHysteresis = .25f;
        const float RelaxAfterSeconds = 6f;
        readonly GameObject model;
        readonly PlayerAudio audio;
        readonly Transform[] joints;
        readonly JointPose[] rest, previous;
        internal static readonly string[] WalkDirections = { "f", "fr", "br", "b", "bl", "fl" };
        readonly AnimationClip idle, enterRelax, relaxedIdle, walk, run, standingTakeoff, runningTakeoff, landing;
        readonly AnimationClip[] armedWalks;
        readonly AnimationClip walkStart, runStart, walkStop, runStop, runningLanding, sprintTakeoff, sprintLanding;
        readonly AnimationClip walkStopRight, runStopRight, armedStopLeft, armedStopRight;
        readonly Transform leftAnkle, rightAnkle;
        readonly Dictionary<AnimationClip, Vector3> stopStances = new();
        readonly Dictionary<AnimationClip, float[]> stopDistances = new();
        readonly bool authoredProfile;
        readonly MechDefinition.GaitSpeeds gaitSpeeds;
        readonly Dictionary<AnimationClip, AnimationEvent[]> events = new();
        Transform weapon;
        JointPose weaponRest, previousWeapon;
        Transform[] gripJoints;
        JointPose[] armedRunGrip;
        JointPose weaponRunGrip;
        AnimationClip current;
        AnimationClip armedWalk;
        AnimationClip jumpLanding;
        float[] activeStopDistances;
        float stopTime, stopScale;
        float elapsed, idleAge, stridePhase, blendAge = BlendDuration, blendDuration = BlendDuration;

        public bool Playing => current;
        public bool HasGaits => walk && run;
        public bool NeedsLanding => IsTakeoff || (IsLanding && elapsed < current.length);
        public bool CanLeaveLanding => IsLanding && elapsed >= MoveAfterLanding;
        public Footfall Step { get; private set; }

        // The scope must already hold the character's Locomotion folder.
        public VermilionMotion(Transform root, MechDefinition profile, AssetScope assets)
        {
            model = root.gameObject;
            audio = root.GetComponentInParent<PlayerAudio>();
            string clips = (profile ? profile.AssetFolder : MechDefinition.DefaultFolder) + "/Locomotion/";
            string prefix = profile ? profile.ActionPrefix : "a_actor_azrila_";
            authoredProfile = profile;
            gaitSpeeds = profile ? profile.StrideSpeeds : default;
            AnimationClip Load(string name) => assets.Get<AnimationClip>(clips + name);
            walk = Load(profile ? "walk_loop" : "ember_walk_loop");
            run = Load(profile ? "run_loop" : "ember_run_loop");
            standingTakeoff = Load(prefix + "idle_jump_start_l");
            runningTakeoff = Load(prefix + "run_jump_start_l");
            landing = Load(prefix + "idle_jump_land_l");
            if (profile)
            {
                foreach (var stop in profile.GroundStops)
                    if (stop.clip && stop.distance is { Length: > 1 }) stopDistances[stop.clip] = stop.distance;
                idle = Load("idle_loop");
                enterRelax = Load(prefix + "idle_to_relax");
                relaxedIdle = Load(prefix + "relax_loop");
                armedWalks = Array.ConvertAll(WalkDirections, direction => Load("a_actor_lady_battle_walk_loop_" + direction));
                armedWalk = armedWalks[0];
                walkStart = Load("walk_start");
                runStart = Load("run_start");
                walkStop = Load("walk_stop");
                runStop = Load("run_stop");
                walkStopRight = Load("walk_stop_r");
                runStopRight = Load("run_stop_r");
                armedStopLeft = Load(prefix + "battle_walk_stop_l");
                armedStopRight = Load(prefix + "battle_walk_stop_r");
                runningLanding = Load(prefix + "run_jump_land_l");
                sprintTakeoff = Load(prefix + "sprint_jump_start_l");
                sprintLanding = Load(prefix + "sprint_jump_land_l");
            }
            joints = root.GetComponentsInChildren<Transform>(true);
            rest = new JointPose[joints.Length];
            previous = new JointPose[joints.Length];
            for (int i = 0; i < joints.Length; i++) rest[i] = new JointPose(joints[i]);
            if (profile)
            {
                leftAnkle = Array.Find(joints, joint => joint.name == "足首.L");
                rightAnkle = Array.Find(joints, joint => joint.name == "足首.R");
                if (leftAnkle && rightAnkle)
                    foreach (var stop in new[] { walkStop, walkStopRight, runStop, runStopRight, armedStopLeft, armedStopRight })
                    {
                        if (!stop) continue;
                        stop.SampleAnimation(model, 0);
                        stopStances[stop] = AnkleSeparation();
                        Restore();
                    }
            }
        }

        public void BeginJump(bool running, bool sprinting = false)
        {
            var takeoff = sprinting && sprintTakeoff ? sprintTakeoff :
                (running && runningTakeoff) || !standingTakeoff ? runningTakeoff : standingTakeoff;
            jumpLanding = sprinting && sprintLanding ? sprintLanding : running && runningLanding ? runningLanding : landing;
            if (takeoff) Change(takeoff);
        }

        public void Reset()
        {
            if (Playing || blendAge < blendDuration) Restore();
            current = null;
            activeStopDistances = null;
            jumpLanding = null;
            elapsed = idleAge = stridePhase = 0;
            blendAge = blendDuration = BlendDuration;
            Step = Footfall.None;
        }

        bool IsTakeoff => Playing && (current == standingTakeoff || current == runningTakeoff || current == sprintTakeoff);
        bool IsLanding => Playing && (current == landing || current == runningLanding || current == sprintLanding);
        bool IsArmedWalk => armedWalks != null && current && Array.IndexOf(armedWalks, current) >= 0;
        bool IsStride => Playing && (current == walk || current == run || IsArmedWalk);
        bool IsStarting => Playing && (current == walkStart || current == runStart);
        bool IsStopping => Playing && (current == walkStop || current == walkStopRight ||
            current == runStop || current == runStopRight || IsArmedStop);
        bool IsArmedStop => Playing && (current == armedStopLeft || current == armedStopRight);

        public float? StepGroundStop(bool eligible, bool released, float entrySpeed, float dt)
        {
            if (!eligible)
            {
                activeStopDistances = null;
                return null;
            }
            if (activeStopDistances == null)
            {
                if (!released || (!IsStride && !IsStarting) || entrySpeed < StopSpeed) return null;
                var clip = SelectStop();
                if (!clip || !stopDistances.TryGetValue(clip, out var distances)) return null;
                float gaitSpeed = current == run || current == runStart ? WorkshopMotor.GroundSpeed : WorkshopMotor.WalkSpeed;
                Change(clip);
                activeStopDistances = distances;
                stopTime = 0;
                // A short tap or an obstructed stride enters the stop below full gait speed.
                stopScale = Mathf.Clamp01(entrySpeed / gaitSpeed);
            }
            if (stopTime * current.frameRate >= activeStopDistances.Length - 1) return null;
            float from = StopDistance(stopTime);
            stopTime += dt;
            return (StopDistance(stopTime) - from) * stopScale / dt;
        }

        float StopDistance(float time)
        {
            int last = activeStopDistances.Length - 1;
            float frame = Mathf.Min(time * current.frameRate, last);
            int i = (int)frame;
            return Mathf.Lerp(activeStopDistances[i], activeStopDistances[Mathf.Min(i + 1, last)], frame - i);
        }

        public void Advance(bool grounded, bool flying, float speed, float dt,
            bool walking = false, bool moveRequested = false)
        {
            Step = Footfall.None;
            var next = current;
            if (flying) next = null;
            else if (IsTakeoff) { if (grounded) next = jumpLanding; }
            else if (!grounded) next = null;
            else if (!IsLanding || elapsed >= current.length ||
                (CanLeaveLanding && speed >= StartSpeed && (!authoredProfile || moveRequested)))
                next = GroundClip(speed, walking);
            if (next != current) Change(next);

            // Curves omitted by the incoming clip must start from the rig's rest pose.
            if (blendAge < blendDuration) Restore();
            if (Playing)
            {
                float previousTime = elapsed;
                bool idleLoop = current == idle || current == relaxedIdle;
                float endTime = elapsed + dt;
                if (current == idle) idleAge += dt;
                elapsed = idleLoop ? Mathf.Repeat(endTime, current.length) : Mathf.Min(current.length, endTime);
                if (authoredProfile && !IsStride)
                    Step = SampleFootfalls(current, previousTime, idleLoop ? endTime : elapsed);
                else if (IsTakeoff && previousTime < .06685f && elapsed >= .06685f)
                    audio?.PlayJumpVoice(false);
                else if (IsLanding)
                {
                    if (previousTime < .07118f && elapsed >= .07118f) audio?.PlayJumpVoice(true);
                    if (previousTime < .67167f && elapsed >= .67167f) Step = Footfall.Walk;
                }
            }
            if (IsStride)
            {
                bool running = current == run;
                float strideSpeed = running ? gaitSpeeds.run : IsArmedWalk ? gaitSpeeds.armedWalk : gaitSpeeds.walk;
                if (!authoredProfile) strideSpeed = running ? WorkshopMotor.GroundSpeed : WorkshopMotor.WalkSpeed;
                float clipDelta = strideSpeed > 0 ? dt * speed / strideSpeed : dt;
                float endPhase = stridePhase + clipDelta / current.length;
                // Normalized OnCustomFootStep events from the original walk and run clips.
                float left = running ? .38042f : .27887f;
                float right = running ? .87850f : .77686f;
                if (authoredProfile)
                    Step = SampleFootfalls(current, stridePhase * current.length, endPhase * current.length);
                else if (Crossed(endPhase, left) || Crossed(endPhase, right))
                    Step = running ? Footfall.Run : Footfall.Walk;
                stridePhase = Mathf.Repeat(endPhase, 1);
            }
            blendAge = Mathf.Min(blendDuration, blendAge + dt);
        }

        bool Crossed(float endPhase, float marker) => endPhase >= marker + (stridePhase >= marker ? 1 : 0);

        AnimationClip GroundClip(float speed, bool walking)
        {
            if (activeStopDistances != null && elapsed < current.length) return current;
            if (speed < (IsStride ? StopSpeed : StartSpeed))
            {
                if (enterRelax && relaxedIdle)
                {
                    if (current == relaxedIdle) return relaxedIdle;
                    if (current == enterRelax) return elapsed < enterRelax.length ? enterRelax : relaxedIdle;
                    if (current == idle && idleAge >= RelaxAfterSeconds) return enterRelax;
                }
                if (IsStopping && elapsed < current.length) return current;
                if (!IsStride && !IsStarting) return idle;
                return SelectStop() ?? idle;
            }
            bool armed = weapon && weapon.gameObject.activeSelf;
            var gait = authoredProfile ? (walking ? armed && armedWalk ? armedWalk : walk : run) :
                (UsesRunGait(speed) ? run : walk);
            var start = walking ? walkStart : runStart;
            if (IsStarting && current == start && elapsed < current.length) return current;
            return start && (!Playing || (!IsStride && !IsStarting && !IsStopping && !IsLanding)) ? start : gait;
        }

        Vector3 AnkleSeparation() => model.transform.InverseTransformVector(leftAnkle.position - rightAnkle.position);

        AnimationClip SelectStop()
        {
            if (current == run || current == runStart) return MatchingStop(runStop, runStopRight);
            return weapon && weapon.gameObject.activeSelf && armedStopLeft
                ? MatchingStop(armedStopLeft, armedStopRight) : MatchingStop(walkStop, walkStopRight);
        }

        AnimationClip MatchingStop(AnimationClip left, AnimationClip right)
        {
            if (!left || !right) return left ? left : right;
            if (!stopStances.TryGetValue(left, out var leftStart) || !stopStances.TryGetValue(right, out var rightStart))
                return left;
            var stance = AnkleSeparation();
            return (stance - rightStart).sqrMagnitude < (stance - leftStart).sqrMagnitude ? right : left;
        }

        public Footfall SampleFootfalls(AnimationClip clip, float from, float to, bool syncLandingToPhysics = true)
        {
            if (!events.TryGetValue(clip, out var markers)) events[clip] = markers = clip.events;
            var footfall = Footfall.None;
            foreach (var marker in markers)
            {
                float at = marker.time;
                if (clip.isLooping && from >= at) at += clip.length;
                if (to < at || from >= at) continue;
                if (marker.functionName == "TriggerVoice")
                    audio?.PlayMovementVoice(marker.stringParameter);
                else if (marker.functionName == "OnCustomFootStep" && marker.stringParameter != "player_fol_fs_slide_short")
                {
                    var name = marker.stringParameter;
                    if (syncLandingToPhysics && name.Contains("_land")) continue;
                    footfall = name.EndsWith("_sprint", StringComparison.Ordinal) || name.EndsWith("_run", StringComparison.Ordinal)
                        ? Footfall.Run : Footfall.Walk;
                }
            }
            return footfall;
        }

        bool UsesRunGait(float speed) =>
            speed >= RunThreshold + (current == run ? -RunHysteresis : RunHysteresis);

        public bool Sample()
        {
            if (!Playing) return false;
            float time = IsStride ? stridePhase * current.length : elapsed;
            current.SampleAnimation(model, time);
            if (authoredProfile && !IsArmedStop && !IsArmedWalk && weapon && weapon.gameObject.activeSelf)
                ApplyWeaponGrip();
            return true;
        }

        public void TrackWeapon(Transform equipped, AnimationClip gripClip)
        {
            weapon = equipped;
            weaponRest = new JointPose(equipped);
            if (!gripClip) return;
            var left = Array.Find(joints, joint => joint.name == "肩P.L");
            var right = Array.Find(joints, joint => joint.name == (authoredProfile ? "手首.R" : "肩P.R"));
            if (!left || !right) return;
            // A one-handed gait supplies its own wrist rotation. Only the fingers need the grip pose.
            gripJoints = authoredProfile
                ? Array.FindAll(joints, joint => joint != right && joint.IsChildOf(right))
                : Array.FindAll(joints, joint => joint.IsChildOf(right) || joint.IsChildOf(left));
            var saved = Array.ConvertAll(joints, joint => new JointPose(joint));
            Restore();
            gripClip.SampleAnimation(model, .4133f);
            armedRunGrip = Array.ConvertAll(gripJoints, joint => new JointPose(joint));
            weaponRunGrip = new JointPose(equipped);
            for (int i = 0; i < joints.Length; i++)
                joints[i].SetLocalPositionAndRotation(saved[i].position, saved[i].rotation);
            equipped.SetLocalPositionAndRotation(weaponRest.position, weaponRest.rotation);
        }

        public bool SampleArmedGait(float speed, float dt, bool allowWalk, bool walking = false, int direction = 0)
        {
            if (authoredProfile)
            {
                if (!HasGaits || (speed < StartSpeed && !IsStride && !IsStarting && !IsStopping)) return false;
                armedWalk = armedWalks[direction] ? armedWalks[direction] : armedWalks[0];
                Advance(true, false, speed, dt, walking);
                if (!IsStride && !IsStarting && !IsStopping) return false;
                Sample();
                Blend();
                return true;
            }
            if (armedRunGrip == null || (!allowWalk && (!run || !UsesRunGait(speed)))) return false;
            Advance(true, false, speed, dt);
            if (!IsStride) return false;
            // Keep the run's original torso and stride, with the sword stance on the arms.
            Sample();
            ApplyWeaponGrip();
            Blend();
            return true;
        }

        void ApplyWeaponGrip()
        {
            if (armedRunGrip == null) return;
            for (int i = 0; i < gripJoints.Length; i++)
                gripJoints[i].SetLocalPositionAndRotation(armedRunGrip[i].position, armedRunGrip[i].rotation);
            weapon.SetLocalPositionAndRotation(weaponRunGrip.position, weaponRunGrip.rotation);
        }

        public void SampleCombat(AnimationClip clip, float time, float dt, Footfall step, bool strike, bool keepGrip = false)
        {
            Step = step;
            if (clip != current) Change(clip, strike ? BlendDuration : .16f);
            Restore();
            clip.SampleAnimation(model, time);
            if (keepGrip && weapon && weapon.gameObject.activeSelf) ApplyWeaponGrip();
            blendAge = Mathf.Min(blendDuration, blendAge + dt);
            Blend();
        }

        public void EndCombat() => Change(null);

        public void Blend()
        {
            if (blendAge >= blendDuration) return;
            float weight = Mathf.SmoothStep(0, 1, blendAge / blendDuration);
            for (int i = 0; i < joints.Length; i++)
                BlendJoint(joints[i], previous[i], weight);
            if (weapon) BlendJoint(weapon, previousWeapon, weight);
        }

        static void BlendJoint(Transform joint, JointPose from, float weight)
        {
            joint.SetLocalPositionAndRotation(Vector3.Lerp(from.position, joint.localPosition, weight),
                Quaternion.Slerp(from.rotation, joint.localRotation, weight));
        }

        void Change(AnimationClip next, float duration = BlendDuration)
        {
            for (int i = 0; i < joints.Length; i++) previous[i] = new JointPose(joints[i]);
            if (weapon) previousWeapon = new JointPose(weapon);
            // The last pose of the left-foot run start lines up with frame 20 of the 40-frame cycle.
            if (runStart && current == runStart && next == run) stridePhase = .5f;
            else if (!IsStride) stridePhase = 0;
            current = next;
            activeStopDistances = null;
            elapsed = idleAge = blendAge = 0;
            blendDuration = duration;
        }

        void Restore()
        {
            for (int i = 0; i < joints.Length; i++)
                joints[i].SetLocalPositionAndRotation(rest[i].position, rest[i].rotation);
            if (weapon) weapon.SetLocalPositionAndRotation(weaponRest.position, weaponRest.rotation);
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
